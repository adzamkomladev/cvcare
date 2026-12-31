using CvCare.Application.Discovery;
using CvCare.Desktop.Look;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private enum SearchKind { Roles, Careers, Employer, Similar }
    private static readonly SelectOption[] Kinds =
    [
        new("Find roles", "Search by job title or skills"),
        new("Explore careers", "Use transferable skills"),
        new("Watch employer", "Focus on one employer"),
    ];
    private static readonly SelectOption[] WithSimilar = [.. Kinds, new("Similar roles", "Use a previous result")];
    private readonly SelectState _mode = new();
    private SearchKind SearchMode
    {
        get => (SearchKind)_mode.Selected;
        set => _mode.Selected = (int)value;
    }

    private readonly TextEditor _employer = new();
    private readonly TextEditor _followUp = new();
    private SearchSpec? _lastSearch;
    private string _reference = "";
    private string _excludedLink = "";
    private bool _refining;
    private bool _showDetails;

    private void Intent()
    {
        string title = SearchMode switch
        {
            SearchKind.Employer => "Which employer?",
            SearchKind.Careers => "What would you like to try?",
            SearchKind.Similar => "Find similar jobs",
            _ => "What kind of job would you like?",
        };
        using (Row().ItemsCenter().WrapItems().Gap(10).Justify(Justify.SpaceBetween))
        {
            Text(title).AsHeading();
            Select(_mode, _reference.Length == 0 ? Kinds : WithSimilar, ChooseKindCommand, label: "Search type")
                .Width(192).MinHeight(36).Disabled(Busy);
        }

        if (SearchMode == SearchKind.Employer)
        {
            TextField(_employer, "Employer name", label: "Employer name").MinHeight(40).FillWidth().Disabled(Busy);
            Text("Only listings naming this employer appear. Save the search to choose a schedule.").Small().Muted().Wrap();
        }
        else if (SearchMode == SearchKind.Similar)
        {
            Text($"Reference keywords · {_reference}").Small().Muted().Wrap();
        }
    }

    [Command]
    private void ChooseKind() => _problem = null;

    private string Query => string.IsNullOrWhiteSpace(_query.Value) ? SearchMode switch
    {
        SearchKind.Careers => "Find alternative careers that match my skills.",
        SearchKind.Employer => "Find openings that match my career focus.",
        SearchKind.Similar => "Find other vacancies with comparable responsibilities and requirements.",
        _ => "",
    } : _query.Value.Trim();

    private void Refinement(Findings results)
    {
        if (_lastSearch is not { } spec)
        {
            return;
        }

        using (Column().Gap(8))
        {
            bool expanded = _showDetails || _refining;
            using (Row().Gap(12).ItemsCenter().Justify(Justify.SpaceBetween).WrapItems())
            {
                string count = _rows.Count == 1 ? "1 result" : $"{_rows.Count} results";
                Text(count).AsHeading();
                if (!expanded && !Below(540))
                {
                    Text(spec.Query).Grow().Ellipsis().Muted();
                }

                Button(_showDetails ? "Hide details" : "Search details", DetailsCommand, ButtonKind.Ghost)
                    .Expanded(_showDetails);
            }

            if (!expanded)
            {
                return;
            }

            Text(spec.Query).Bold().Wrap();
            Text($"Searched with {SourceName(spec)} · {spec.Provider} · {spec.Model}").Small().Wrap();
            if (_showDetails)
            {
                string calls = results.Searches == 1 ? "1 search" : $"{results.Searches} searches";
                Text($"{calls} · {results.InputTokens} input and {results.OutputTokens} output tokens").Small().Muted().Wrap();
            }

            Text($"Career focus · {spec.Focus}").Small().Muted().Wrap();
            SharedCriteria(spec);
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

            if (!_refining)
            {
                return;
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
    private void Details() => _showDetails = !_showDetails;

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
            Run(spec.Refine(_followUp.Value), null, _lastFile);
        }
    }

    [Command]
    private async void Similar(Opportunity job)
    {
        CloseActions();
        if (_screen == Screen.Results && _lastSearch is { } spec)
        {
            await RestoreAsync(spec.Similar(job));
            return;
        }

        CancelSave();
        Show(Screen.Search);
        _query.Value = "";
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
        SearchMode = spec.Explore ? SearchKind.Careers : spec.Employer.Length > 0 ? SearchKind.Employer
            : spec.Reference.Length > 0 ? SearchKind.Similar : SearchKind.Roles;
    }
}
