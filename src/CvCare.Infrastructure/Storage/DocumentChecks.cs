using System.Text.Json;
using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;
using CvCare.Domain.Jobs;
using CvCare.Domain.Practice;
using CvCare.Domain.Profiles;
using CvCare.Domain.Tailoring;

namespace CvCare.Infrastructure.Storage;

/// <summary>Source-generated nullability doesn't cover collection elements. Validate before binding to the UI.</summary>
internal static class DocumentChecks
{
    public static bool Valid(object value) => value switch
    {
        CareerProfile profile => Profile(profile),
        JobApplication job => job.Posting.Source is not { Valid: false } && Enum.IsDefined(job.Status) && job.Brief.Requirements.All(Requirement)
            && (job.Practice is null || Fits(job.Practice))
            && job.Changes.All(c => c is not null && Enum.IsDefined(c.Status))
            && (job.Changes.Count == 0 || job.Changes[^1].Status == job.Status)
            && (job.Next is null || !job.Closed && Enum.IsDefined(job.Next.Kind))
            && (job.Sent is null || job.Sent.Valid && Draft(job.Sent.Copy))
            && job.Cv.Summary.All(Line) && job.Cv.Roles.All(r => r is not null && r.Lines.All(Line))
            && job.Cv.Education.All(e => e is not null) && job.Cv.Skills.All(s => s is not null)
            && Sections(job.Cv.Sections) && job.Cv.Notes.All(n => n is not null)
            && job.Cv.Matches.All(m => m is not null && Requirement(m.Requirement)
                && m.Evidence.All(e => e is not null) && Enum.IsDefined(m.Coverage))
            && job.Cv.Rejected.All(r => r is not null && r.Reasons.All(s => s is not null))
            && (job.Layout is null || Layout(job.Layout)) && Draft(job.Edition),
        Preferences p => Enum.IsDefined(p.Appearance) && p.DefaultStyle.Valid && p.Connection.Valid && p.Templates.Count <= 50
            && p.OtherProviders.All(c => c is not null && c.Valid && c.Provider != p.Connection.Provider)
            && p.OtherProviders.DistinctBy(c => c.Provider).Count() == p.OtherProviders.Count
            && p.DefaultOrder.All(name => name is not null) && p.DefaultSidebar.All(name => name is not null)
            && p.Templates.All(t => t is not null && Layout(t))
            && p.Templates.DistinctBy(t => t.Name, StringComparer.OrdinalIgnoreCase).Count() == p.Templates.Count
            && JobPreferences.ValidSet(p.JobProfiles) && p.Discovery.Valid && Shortlist.Valid(p.SavedJobs) && Fits(p)
            && p.DismissedJobs.Count <= 500 && p.DismissedJobs.All(id => id is { Length: > 0 and <= 8192 })
            && Draft(p.General),
        _ => false,
    };

    public static bool Fits(Preferences preferences)
    {
        int remaining = 4 * 1024 * 1024;
        int conditions = remaining;
        foreach (var job in preferences.SavedJobs)
        {
            if (job?.Conditions is { } details)
            {
                conditions -= JsonSerializer.SerializeToUtf8Bytes(details, StorageJson.Default.VacancyTerms).Length;
                if (conditions < 0)
                {
                    return false;
                }
            }
            if (job?.Check is { } check)
            {
                remaining -= JsonSerializer.SerializeToUtf8Bytes(check, StorageJson.Default.AdvertCheck).Length;
                if (remaining < 0)
                {
                    return false;
                }
            }
        }
        return true;
    }

    public static bool Fits(PracticeSheet sheet) => sheet.Valid
        && JsonSerializer.SerializeToUtf8Bytes(sheet, StorageJson.Default.PracticeSheet).Length <= PracticeSheet.MaximumBytes;

    private static bool Layout(Template t) => t.Style.Valid && !string.IsNullOrWhiteSpace(t.Name)
        && t.Order.All(name => name is not null) && t.Sidebar.All(name => name is not null);

    private static bool Profile(CareerProfile profile)
    {
        HashSet<FactId> ids = [];
        bool Unique(FactId id) => id.Value is { Length: > 0 and <= 64 } && id.Value.All(char.IsAsciiLetterOrDigit)
            && ids.Add(id);

        return profile.Roles.All(role => role is not null && Unique(role.Id)
                && (role.Period.End is null || role.Period.End >= role.Period.Start)
                && role.Achievements.All(a => a is not null && Unique(a.Id)))
            && profile.Skills.All(skill => skill is not null && Unique(skill.Id))
            && profile.Education.All(e => e is not null && Unique(e.Id)) && Sections(profile.Sections)
            && profile.Sections.SelectMany(s => s.Entries).All(e => Unique(e.Id));
    }

    private static bool Draft(CvDocument? draft) => draft is null || (draft.Style.Valid && draft.Header.All(Paragraph)
        && draft.Sections.All(s => s is not null && s.Items.All(i => i is not null && i.Lines.All(Paragraph))));

    private static bool Paragraph(Paragraph p) => p is not null && Enum.IsDefined(p.Kind)
        && (p.Source is null || (Line(p.Source) && p.Text == p.Source.Text));

    private static bool Requirement(Requirement r) => r is not null && Enum.IsDefined(r.Importance)
        && r.Names.All(name => name is not null);

    private static bool Line(CvLine line) => line is not null && Enum.IsDefined(line.Origin)
        && !string.IsNullOrWhiteSpace(line.Text) && line.Evidence.All(e => e is not null)
        && (line.Origin == LineOrigin.Original || line.Evidence.Count > 0);

    private static bool Sections(IReadOnlyList<ProfileSection> sections) =>
        sections.All(s => s is not null && s.Entries.All(e => e is not null));
}
