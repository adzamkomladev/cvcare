using CvCare.Application.Ai;
using CvCare.Application.Tailoring.Stages;
using CvCare.Domain.Common;
using CvCare.Domain.Evidence;
using CvCare.Domain.Grounding;
using CvCare.Domain.Jobs;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Tailoring;

public union TailoringResult(TailoredJob, AiFailure);

public sealed record TailoredJob(JobBrief Brief, TailoredCv Cv);

public enum TailoringStep
{
    ReadingAdvert,
    MatchingEvidence,
    Writing,
}

/// <summary>
/// Makes a CV for a job out of a profile. The model reads, matches and words; code decides what is true. Nothing it
/// writes reaches the CV without passing <see cref="ClaimChecker"/>, and names, titles, employers and dates are never
/// asked of it at all.
/// </summary>
public sealed class CvTailor
{
    // Enough to write most careers in one go without tripping a new API key's rate limit.
    private const int RolesAtOnce = 4;

    private readonly JobReader _jobs;
    private readonly EvidenceMatcher _matcher;
    private readonly RoleWriter _roles;
    private readonly SummaryWriter _summary;

    public CvTailor(ILanguageModel model, TailoringOptions? options = null, AdvertAnalysis? analysis = null)
    {
        StageRunner runner = new(model, options ?? new TailoringOptions());
        ClaimGrounder grounder = new(runner);
        _jobs = new JobReader(runner, analysis);
        _matcher = new EvidenceMatcher(runner);
        _roles = new RoleWriter(runner, grounder);
        _summary = new SummaryWriter(runner, grounder);
    }

    /// <summary>Tailors the profile to the advert, saying which step it is on as it goes. Failures to read the advert or
    /// to match it end the run; a failure to word one part leaves that part in the candidate's own words, with a
    /// note.</summary>
    public async Task<TailoringResult> TailorAsync(
        CareerProfile profile, JobPosting posting, Action<TailoringStep> onStep, CancellationToken cancellation)
    {
        if (!profile.HasEvidence)
        {
            return new AiFailure(
                AiFailureReason.NothingFound, "Add some experience, skills or qualifications to your profile.");
        }

        onStep(TailoringStep.ReadingAdvert);
        return await _jobs.ReadAsync(posting, cancellation) switch
        {
            StageOutput<JobBrief>(var brief) => await TailorToAsync(profile, brief, onStep, cancellation),
            AiFailure failure => failure,
        };
    }

    private async Task<TailoringResult> TailorToAsync(
        CareerProfile profile, JobBrief brief, Action<TailoringStep> onStep, CancellationToken cancellation)
    {
        onStep(TailoringStep.MatchingEvidence);
        FactBook facts = FactBook.From(profile);
        return await _matcher.MatchAsync(brief, facts, cancellation) switch
        {
            StageOutput<IReadOnlyList<RequirementMatch>>(var matches) =>
                new TailoredJob(brief, await WriteAsync(profile, brief, facts, matches, onStep, cancellation)),
            AiFailure failure => failure,
        };
    }

    private async Task<TailoredCv> WriteAsync(
        CareerProfile profile,
        JobBrief brief,
        FactBook facts,
        IReadOnlyList<RequirementMatch> matches,
        Action<TailoringStep> onStep,
        CancellationToken cancellation)
    {
        onStep(TailoringStep.Writing);
        ClaimChecker checker = new(facts, brief.Requirements);
        Task<WrittenSummary> summaryWork =
            _summary.WriteAsync(profile.Summary, facts, matches, checker, cancellation);
        Task<WrittenRole[]> roleWork = WriteRolesAsync(profile.Roles, matches, checker, cancellation);
        await Task.WhenAll(summaryWork, roleWork);

        WrittenSummary summary = await summaryWork;
        WrittenRole[] roles = await roleWork;
        TailoredCv cv = new(
            profile.Contact,
            profile.Headline,
            summary.Lines,
            [.. roles.Select(written => written.Role)],
            profile.Education,
            RelevantFirst(profile.Skills, matches),
            matches,
            [.. summary.Rejected, .. roles.SelectMany(written => written.Rejected)],
            [.. roles.Select(written => written.Note).Prepend(summary.Note).OfType<string>()])
        {
            Sections = profile.Sections,
        };
        return cv.CountingOnlyWhatItShows();
    }

    private async Task<WrittenRole[]> WriteRolesAsync(
        IReadOnlyList<Role> roles,
        IReadOnlyList<RequirementMatch> matches,
        ClaimChecker checker,
        CancellationToken cancellation)
    {
        WrittenRole[] written = new WrittenRole[roles.Count];
        ParallelOptions options = new() { MaxDegreeOfParallelism = RolesAtOnce, CancellationToken = cancellation };
        await Parallel.ForAsync(0, roles.Count, options, async (index, token) =>
            written[index] = await _roles.WriteAsync(roles[index], matches, checker, token));
        return written;
    }

    // Skills the job asks for go first; none is added and none is lost.
    private static IReadOnlyList<Skill> RelevantFirst(
        IReadOnlyList<Skill> skills, IReadOnlyList<RequirementMatch> matches)
    {
        HashSet<FactId> cited = [.. matches.SelectMany(match => match.Evidence).Select(citation => citation.Id)];
        return [.. skills.OrderByDescending(skill => cited.Contains(skill.Id))];
    }
}
