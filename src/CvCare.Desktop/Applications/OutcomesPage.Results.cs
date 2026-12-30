using CvCare.Domain.Applications;

namespace CvCare.Desktop.Applications;

internal sealed partial class OutcomesPage
{
    private void Results()
    {
        if (_report.Total.Jobs.Count == 0)
        {
            Heading("No dated applications match", "Try a longer period or clear a filter. Drafts are excluded.");
        }
        else
        {
            using (Sheet("searches", 10))
            {
                Heading("Results by search", "An application can reach both interview and offer. Still applied means its current status is Applied.");
                if (!Compact)
                {
                    using (Row().ItemsCenter().Gap(8).PadX(8))
                    {
                        Text("Search").Small().Muted().Grow();
                        ColumnName("Applied");
                        ColumnName("Interviewed");
                        ColumnName("Offers");
                        ColumnName("Still applied");
                    }
                }

                foreach (var row in _report.Groups.Take(_visible))
                {
                    Counts(row, row.PlanId?.ToString() ?? row.Name);
                }

                if (_report.Groups.Count > _visible)
                {
                    Button("More searches", MoreCommand);
                }

                Rule();
                Counts(_report.Total, "total");
            }

            Distribution(_report.Total);
        }

        if (_report.Undated.Count > 0)
        {
            Button($"Missing applied date ({_report.Undated.Count})", ShowUndatedCommand).AlignSelf(Align.Start);
            Text("These applications are outside the totals. Open Details to add a date.").Small().Muted().Wrap();
        }
    }

    private bool Compact => Below(950) || CurrentUi.TextScale > 1.15f;

    private void ColumnName(string label) => Text(label).Id(label).Width(98).Small().Muted().TextAlign(TextAlign.End);

    private void Counts(OutcomeGroup group, string index)
    {
        using (Row(id: index, role: Role.Button, label: $"Inspect {group.Name}").OnClick(InspectCommand(group))
            .Gap(8).Pad(8).Radius(Colors.Radius).HoverFill(Colors.Well)
            .Direction(Compact ? Axis.Column : Axis.Row))
        {
            Text(group.Name).Bold().TextColor(Colors.AccentText).Grow().Wrap();
            if (Compact)
            {
                Text($"{group.Jobs.Count} applied · {group.Interviewed} interviewed · {group.Offers} offers · {group.StillApplied} still applied")
                    .Wrap();
            }
            else
            {
                Number(group.Jobs.Count);
                Number(group.Interviewed);
                Number(group.Offers);
                Number(group.StillApplied);
            }
        }
    }

    private void Number(int count, [System.Runtime.CompilerServices.CallerLineNumber] int id = 0) =>
        Text($"{count}").Id(id).Width(98).TextAlign(TextAlign.End);

    private void Distribution(OutcomeGroup group)
    {
        Heading("CV sent", "Different roles and small samples make comparisons uncertain.");
        foreach (var versions in group.Jobs.GroupBy(j => j.Record.Sent))
        {
            using (Row(id: (int?)versions.Key ?? -1).ItemsCenter().Gap(10).WrapItems())
            {
                Text(VersionName(versions.Key)).Width(130).Bold();
                Text($"{versions.Count()} applied · {versions.Count(j => j.Record.Interviewed)} interviewed · {versions.Count(j => j.Record.Offer)} offers")
                    .Wrap();
            }
        }

        int partial = group.Jobs.Count(j => j.Record.Partial);
        if (partial > 0)
        {
            Text($"Incomplete status histories · {partial}. Earlier milestones may be missing.").TextColor(Colors.Warning).Wrap();
        }
    }

    private static string VersionName(SentVersion? value) => value switch
    {
        SentVersion.Checked => "Checked CV",
        SentVersion.Edited => "Saved edits",
        SentVersion.Other => "Another CV",
        SentVersion.Unsure => "Unsure",
        _ => "Unconfirmed",
    };

    private void Records(OutcomeGroup group)
    {
        if (group.Jobs[0].Record.AppliedOn is not null)
        {
            Text($"{group.Jobs.Count} applied · {group.Interviewed} interviewed · {group.Offers} offers · {group.StillApplied} still applied")
                .Bold().Wrap();
            if (group.PlanId is { } plan)
            {
                Text(_plans!.Any(p => p.Id == plan)
                    ? group.Interviewed == 0 ? "No interviews recorded here yet. Review how the role and location match your search."
                        : "Review the roles that reached interview before changing this search."
                    : "This saved search has been removed. Its original name is shown.").Muted().Wrap();
            }
        }

        foreach (var entry in group.Jobs.Take(_visible))
        {
            using (Row(id: entry.Id.Value).Gap(10).ItemsCenter().WrapItems())
            {
                using (Column().Grow().MinWidth(150).Gap(4))
                {
                    Button(entry.Title, VisitCommand(entry.Id.Value), ButtonKind.Link, label: $"Open {entry.Title}").AlignSelf(Align.Start);
                    Text($"{entry.Company} · {VersionName(entry.Record.Sent)}").Small().Muted().Wrap();
                    if (entry.Record.AppliedOn is { } date)
                    {
                        Text($"Applied {date:d MMM yyyy}").Small().Wrap();
                    }

                    if (entry.Record.Partial)
                    {
                        Text("Incomplete history").Small().TextColor(Colors.Warning);
                    }
                }

                if (entry.Record.Interviewed)
                {
                    Text("Interviewed").Small();
                }

                if (entry.Record.Offer)
                {
                    Text("Offer recorded").Small();
                }

                Badge(entry.Status.ToString(), entry.Status.Kind);
            }
        }

        if (group.Jobs.Count > _visible)
        {
            Button("More records", MoreCommand);
        }
    }

    [Command]
    private void Visit(string id) => visit(id);

    [Command]
    private void More() => _visible += 30;

    [Command]
    private void ShowUndated() => Inspect(new(null, "Missing applied date", _report.Undated));

    [Command]
    private void Inspect(OutcomeGroup group) => (_selection, _visible) = (group, 30);
}
