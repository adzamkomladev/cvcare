using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private readonly SelectState _compareSource = new();
    private Opportunity[] _alternatives = [];
    private SelectOption[] _sourceOptions = [];

    [Command]
    private void Manage(Opportunity job)
    {
        bool open = _manage == job.Identity;
        CloseDetails();
        Hide();
        _comparing = null;
        if (open)
        {
            return;
        }

        _manage = job.Identity;
        var group = Kept.Sources(job);
        var match = group.Select(Kept.Suggest).FirstOrDefault(j => j is not null);
        _alternatives = [.. Kept.Active.Where(j => !group.Contains(j)).OrderByDescending(j => match is not null
            && Kept.Sources(j).Contains(match))];
        _sourceOptions = [.. _alternatives.Select(j => new SelectOption(j.Title, Opportunity.Link(j.Url)!.IdnHost))];
        _compareSource.Selected = 0;
    }

    private void SourceList(Opportunity job, Opportunity[] group, Opportunity? candidate)
    {
        foreach (var (index, member) in group.Index())
        {
            using (Column(id: member.Url).Gap(8))
            {
                if (index > 0)
                {
                    Rule();
                }
                SourceInfo(member, member != job, linked: group.Length > 1);
            }
        }

        if (job.Archived || _alternatives.Length == 0)
        {
            if (!job.Archived && group.Length == 1)
            {
                Text("Save another listing to compare its source.").Muted().Small().Wrap();
            }
            return;
        }
        Rule();
        var other = _alternatives[_compareSource.Selected];
        bool suggested = candidate is not null && Kept.Sources(other).Contains(candidate);
        Text(suggested ? "Possible match · check both listings" : "Compare another saved job").Bold().Wrap();
        Select(_compareSource, _sourceOptions, PickSourceCommand, label: "Compare source").FillWidth().MinHeight(36).Disabled(Busy);
        SourceInfo(other, true, linked: false);
        bool ignored = Kept.AreSeparate(job, other);
        Text("Linking keeps each source and its applications. The first listing becomes preferred.").Small().Muted().Wrap();
        using (Row().Gap(8).WrapItems())
        {
            Button("Link sources", LinkCommand(job), ButtonKind.Primary).Disabled(Busy);
            Button(ignored ? "Undo keep separate" : "Keep separate", SeparateCommand(job)).Disabled(Busy);
        }
    }

    private void SourceInfo(Opportunity source, bool showTitle, bool linked)
    {
        using (Row().ItemsCenter().WrapItems().Gap(10))
        {
            if (showTitle)
            {
                Text(source.Title).Wrap().Bold();
            }
            if (linked && source.Preferred)
            {
                Text("Preferred source").Bold();
            }
            if (source.Check is { } check)
            {
                Text(Status(check)).Small().Wrap();
            }
        }

        Text(source.Url).Small().Muted().Wrap();
        Text(source.Excerpt).Wrap();
        var info = Kept.Fields(source);
        using (Row().Gap(12).ItemsCenter().WrapItems())
        {
            if (showTitle && source.Origin is { } origin)
            {
                Text($"{origin.Search} · {origin.Cv}").Small().Muted().Wrap();
            }
            if (info.Reference.Length > 0)
            {
                Text($"Ref {info.Reference}").Small().Wrap();
            }
            if (info.Location.Length > 0)
            {
                Text(info.Location).Small().Wrap();
            }
            if (source.Deadline is { } date)
            {
                Text($"{source.DateSource} · {date:d MMM yyyy}").Small().Wrap();
            }
        }
        using (Row().Gap(8).ItemsCenter().WrapItems())
        {
            Button("Open source", VisitCommand(source), ButtonKind.Link, label: $"Visit {source.Url}");
            if (linked)
            {
                if (!source.Preferred)
                {
                    Button("Inspect listing", InspectCommand(source), ButtonKind.Link).Disabled(Busy);
                    Button("Make preferred", PreferCommand(source)).Disabled(Busy);
                }
                Button("Unlink", UnlinkCommand(source), ButtonKind.Ghost,
                    label: $"Unlink {Opportunity.Link(source.Url)!.IdnHost}").Disabled(Busy);
            }
        }
    }

    [Command]
    private void Inspect(Opportunity job)
    {
        ShowSaved(job);
        CheckDetails(job);
    }

    [Command]
    private void PickSource() => CloseActions();

    [Command]
    private void Prefer(Opportunity job) => SaveList(Kept.Prefer(job));

    [Command]
    private void Archive(Opportunity job) => SaveList(Kept.Archive(job));

    [Command]
    private void Unlink(Opportunity job) => SaveList(Kept.Unlink(job));

    [Command]
    private void Link(Opportunity job) => SaveList(Kept.Link(job, _alternatives[_compareSource.Selected]));

    [Command]
    private void Separate(Opportunity job)
    {
        var other = _alternatives[_compareSource.Selected];
        SaveList(Kept.Separate(job, other, !Kept.AreSeparate(job, other)));
    }

    private void SaveList(Opportunity[] jobs)
    {
        FilterJobs();
        _spotlight = null;
        Change(p => p with { SavedJobs = jobs });
    }
}
