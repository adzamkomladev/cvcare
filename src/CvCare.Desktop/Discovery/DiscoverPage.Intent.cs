using CvCare.Application.Discovery;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private enum SearchKind { Roles, Careers, Employer, Similar }
    private SearchKind _kind;
    private readonly TextEditor _employer = new();
    private readonly TextEditor _followUp = new();
    private SearchSpec? _lastSearch;
    private string _reference = "";
    private string _excludedLink = "";
    private bool _refining;

    private void Intent()
    {
        using (Row().Gap(6).WrapItems())
        {
            KindButton(SearchKind.Roles, "Find roles");
            KindButton(SearchKind.Careers, "Explore careers");
            KindButton(SearchKind.Employer, "Watch employer");
            if (_reference.Length > 0)
            {
                KindButton(SearchKind.Similar, "Similar roles");
            }
        }

        switch (_kind)
        {
            case SearchKind.Employer:
                TextField(_employer, "Employer name", label: "Employer name").MinHeight(40).FillWidth().Disabled(Busy);
                Text("Only listings that name this employer will appear. Save the search to choose how often to check.")
                    .Small().Muted().Wrap();
                break;
            case SearchKind.Careers:
                Text("Explore different career paths using the transferable skills in your chosen CV.").Small().Muted().Wrap();
                break;
            case SearchKind.Similar:
                Text($"Reference keywords shared with the provider · {_reference}").Small().Wrap();
                break;
        }

        Heading(_kind == SearchKind.Careers ? "What would you like to try?" : "What kind of job would you like?",
            "Include location, salary or working hours if they matter to you.");
    }

    private void KindButton(SearchKind kind, string label)
    {
        bool active = _kind == kind;
        Button(label, ChooseKindCommand(kind), active ? ButtonKind.Standard : ButtonKind.Ghost, id: 100 + (int)kind)
            .Bold(active).Disabled(Busy);
    }

    [Command]
    private void ChooseKind(SearchKind kind)
    {
        _kind = kind;
        _problem = null;
    }

    private string Query => string.IsNullOrWhiteSpace(_query.Value) ? _kind switch
    {
        SearchKind.Careers => "Find alternative careers that match my skills.",
        SearchKind.Employer => "Find openings that match my career focus.",
        SearchKind.Similar => "Find other vacancies with comparable responsibilities and requirements.",
        _ => "",
    } : _query.Value.Trim();

    private void Refinement()
    {
        if (_lastSearch is not { } spec)
        {
            return;
        }

        using (Column().Gap(8))
        {
            using (Row().Gap(10).WrapItems().ItemsCenter())
            {
                Button(_refining ? "Cancel refinement" : "Refine search", ToggleRefinementCommand).Disabled(Busy);
                Text($"{spec.Provider} · {spec.Model} · {SourceName(spec)}").Small().Muted().Wrap();
            }
            if (!_refining)
            {
                return;
            }

            Text(spec.Query).Bold().Wrap();
            Text($"Career focus · {spec.Focus}").Small().Muted().Wrap();
            if (spec.Employer.Length > 0)
            {
                Text($"Employer · {spec.Employer}").Small().Wrap();
            }
            else if (spec.Reference.Length > 0)
            {
                Text($"Reference keywords · {spec.Reference}").Small().Wrap();
            }
            else if (spec.Explore)
            {
                Text("Exploring alternative careers").Small().Wrap();
            }

            TextField(_followUp, "For example, keep Leeds but include part-time roles", label: "Follow-up", id: "refine")
                .MinHeight(40).FillWidth().Disabled(Busy);
            Text("Runs a new search with this context. Your saved searches stay unchanged. Provider usage applies.")
                .Small().Muted().Wrap();
            Button("Search again", RefineCommand, ButtonKind.Primary).AlignSelf(Align.Start)
                .Disabled(Busy || string.IsNullOrWhiteSpace(_followUp.Value));
        }
    }

    [Command]
    private void ToggleRefinement()
    {
        _refining = !_refining;
        if (_refining)
        {
            Focus("refine");
        }
    }

    [Command]
    private void Refine()
    {
        if (_lastSearch is { } spec && !string.IsNullOrWhiteSpace(_followUp.Value))
        {
            Run(spec.Refine(_followUp.Value), null);
        }
    }

    [Command]
    private async void Similar(Opportunity job)
    {
        if (_screen == Screen.Results && _lastSearch is { } spec)
        {
            await RestoreAsync(spec.Similar(job));
            return;
        }

        NewSearch();
        RefreshSources();
        RefreshProviders();
        if (_available.Length > 0)
        {
            SetIntent(CurrentSpec().Similar(job));
        }
    }

    private void SetIntent(SearchSpec spec)
    {
        _employer.Value = spec.Employer;
        _reference = spec.Reference;
        _excludedLink = spec.ExcludedLink;
        _kind = spec.Explore ? SearchKind.Careers : spec.Employer.Length > 0 ? SearchKind.Employer
            : spec.Reference.Length > 0 ? SearchKind.Similar : SearchKind.Roles;
    }
}
