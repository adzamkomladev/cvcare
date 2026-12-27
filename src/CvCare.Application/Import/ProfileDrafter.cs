using CvCare.Application.Ai;
using CvCare.Application.Tailoring;
using CvCare.Application.Tailoring.Stages;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Application.Import;

public union DraftResult(ProfileDraft, AiFailure);

/// <param name="Profile">What the user's words came to, for them to read over. Saving it is up to them.</param>
/// <param name="Undated">Roles whose dates weren't given to the month, and have to be filled in.</param>
/// <param name="LeftOut">How many things the model gave that couldn't be kept.</param>
public sealed record ProfileDraft(CareerProfile Profile, IReadOnlySet<FactId> Undated, int LeftOut);

/// <summary>Turns a few paragraphs about oneself into a profile. A model sorts the words. Code then copies
/// out only what the user really wrote, because all that is in a profile counts as true from there on.</summary>
public static class ProfileDrafter
{
    public const int Limit = 20_000;

    public static async Task<DraftResult> DraftAsync(string text, ILanguageModel model, CancellationToken cancellation)
    {
        PromptInput input = new PromptInput().Section("about_me", text);
        return await new StageRunner(model, new TailoringOptions()).RunAsync(Stage.DraftProfile, input, cancellation) switch
        {
            StageOutput<ProfileAnswer>(var answer) => Check(new OwnWords(text), answer),
            AiFailure failure => failure,
        };
    }

    private static DraftResult Check(OwnWords words, ProfileAnswer answer)
    {
        HashSet<FactId> undated = [];
        int leftOut = 0;
        string[] employers = [.. answer.Roles.Select(role => words.Said(role.Employer)).Where(name => name.Length > 0)];
        CareerProfile profile = new(
            ContactDetails.Empty with { FullName = Name(answer.FullName) },
            Capital(Keep(answer.Headline, headline => words.Title(headline))),
            string.Join(" ", Sentences(answer.Summary).Select(sentence => $"{sentence.TrimEnd('.')}.")),
            [.. answer.Roles.Select(ToRole).OfType<Role>()],
            [.. answer.Education.Select(ToEducation).OfType<Education>()],
            [.. answer.Skills.Select(skill => Keep(skill, words.Skill)).Where(name => name.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(name => new Skill(FactId.New(), name))]);
        return profile.HasEvidence || profile.Roles.Count > 0
            ? new ProfileDraft(profile, undated, leftOut)
            : new AiFailure(AiFailureReason.NothingFound,
                "There wasn't enough to start from. Say where you worked, what you did there and what you're good at.");

        string Name(string given) => Keep(given, words.Said);

        string Keep(string given, Func<string, string> find)
        {
            string said = find(given);
            leftOut += said.Length == 0 && !string.IsNullOrWhiteSpace(given) ? 1 : 0;
            return said;
        }

        string[] Sentences(IReadOnlyList<string> quotes, Workplace? place = null)
        {
            string[] kept = [.. quotes.Select(quote => words.Copied(quote, place)).OfType<string>()];
            leftOut += quotes.Count - kept.Length;
            return [.. kept.Distinct(StringComparer.OrdinalIgnoreCase)];
        }

        Role? ToRole(RoleAnswer role)
        {
            string employer = Name(role.Employer);
            Workplace place = new(employer, employers);
            string title = Capital(Keep(role.Title, name => words.Title(name, place)));
            if (title.Length + employer.Length == 0)
            {
                leftOut += role.Achievements.Count;
                return null;
            }

            FactId id = FactId.New();
            Period? dates = words.Dates(role.Dates, place);
            if (dates is null)
            {
                undated.Add(id);
            }

            return new Role(id, title, employer, Name(role.Location), dates ?? default,
                [.. Sentences(role.Achievements, place).Select(done => new Achievement(FactId.New(), done))]);
        }

        Education? ToEducation(EducationAnswer education) => Capital(Keep(education.Qualification, words.Qualification)) is { Length: > 0 } qualification
            ? new Education(FactId.New(), qualification, Name(education.Institution), words.Dates(education.Dates))
            : null;
    }

    // A title in the middle of a sentence is written small, and on a CV it isn't.
    private static string Capital(string name) => name.Split(' ')[0].Skip(1).Any(char.IsUpper) || name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];
}
