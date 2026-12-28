using CvCare.Application.Ai;
using CvCare.Domain.Common;
using CvCare.Domain.Jobs;

namespace CvCare.Application.Tailoring.Stages;

/// <summary>Stage 1: what does the advert ask for? Keeps only requirements the advert really contains.</summary>
internal sealed class JobReader(StageRunner runner, AdvertAnalysis? analysis)
{
    public async Task<StageResult<JobBrief>> ReadAsync(JobPosting posting, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (analysis?.Find(posting, runner.Options.Effort) is { } cached)
        {
            return new StageOutput<JobBrief>(cached);
        }

        PromptInput input = new PromptInput().Section("job_advert", posting.Text);
        StageResult<JobBrief> result = await runner.RunAsync(Stage.ReadJob, input, cancellation) switch
        {
            StageOutput<ReadJobAnswer>(var answer) => ToBrief(posting, answer),
            AiFailure failure => failure,
        };
        if (result is StageOutput<JobBrief>(var brief))
        {
            analysis?.Remember(posting, runner.Options.Effort, brief);
        }

        return result;
    }

    private static StageResult<JobBrief> ToBrief(JobPosting posting, ReadJobAnswer answer)
    {
        string advert = Comparable(posting.Text);
        Requirement[] requirements =
        [
            .. answer.Requirements
                .Where(requirement => Comparable(requirement.Quote) is { Length: > 0 } quote
                    && advert.Contains(quote, StringComparison.OrdinalIgnoreCase)
                    && JobTerms.Overlaps(requirement.Text, quote))
                .DistinctBy(r => Comparable(r.Text), StringComparer.OrdinalIgnoreCase)
                .DistinctBy(r => string.Join('\n', [Comparable(r.Quote), .. r.Names.Order(StringComparer.OrdinalIgnoreCase)]), StringComparer.OrdinalIgnoreCase)
                .Select((requirement, index) => new Requirement(
                    new RequirementId($"q{index + 1}"),
                    PromptInput.OneLine(requirement.Text),
                    PromptInput.OneLine(requirement.Quote),
                    [.. requirement.Names.Where(name =>
                        name.Length > 0 && JobTerms.Contains(requirement.Quote, name))],
                    requirement.Importance)),
        ];
        return requirements.Length > 0
            ? new StageOutput<JobBrief>(new JobBrief(answer.Title.Trim(), answer.Company.Trim(), requirements))
            : new AiFailure(
                AiFailureReason.NothingFound,
                "No requirements were found in that text. Paste the whole job advert and try again.");
    }

    // Line breaks and typographic quotes change when text is pasted or copied out by a model; the words don't.
    private static string Comparable(string text) => PromptInput.OneLine(text)
        .Replace('’', '\'').Replace('‘', '\'').Replace('“', '"').Replace('”', '"').Replace('–', '-').Replace('—', '-');
}
