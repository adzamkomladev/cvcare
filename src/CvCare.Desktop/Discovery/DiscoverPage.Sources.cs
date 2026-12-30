using CvCare.Application.Discovery;
using CvCare.Application.Ports;
using CvCare.Domain.Applications;
using CvCare.Domain.Common;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private readonly SelectState _source = new();
    private SelectOption[] _options = [];
    private IReadOnlyList<ApplicationSummary>? _applications;
    private JobApplicationId? _selected;
    private CvDocument? _general;
    private object? _origin;
    private bool _edited;
    private JobApplication? Application => workspace.History.Find(_selected);
    private int FirstJob => _general is null ? 1 : 2;
    private int FileIndex => FirstJob + workspace.Applications.Count;
    private bool Imported => _fileName is not null && _source.Selected == FileIndex;

    private void RefreshSources()
    {
        var general = workspace.Preferences.General;
        if (_applications != workspace.Applications || _general != general)
        {
            bool usingFile = _fileName is not null && _applications is not null && _source.Selected == FirstJob + _applications.Count;
            bool usingGeneral = _general is not null && _source.Selected == 1;
            _general = general;
            _applications = workspace.Applications;
            _options = [new("Career profile", "Current roles and skills"),
                .. general is null ? Array.Empty<SelectOption>() : [new SelectOption("General CV", "Saved in CV Studio")],
                .. _applications.Select(a => new SelectOption(a.Title, $"Tailored · {a.Company} · {a.CreatedAt:yyyy-MM-dd}")),
                .. _fileName is null ? Array.Empty<SelectOption>() : [new SelectOption(_fileName, "Imported CV")]];
            int index = _applications.ToList().FindIndex(a => a.Id == _selected);
            if (_selected is not null && index < 0)
            {
                _selected = null;
                _edited = false;
                _origin = null;
            }

            _source.Selected = usingFile ? FileIndex : index >= 0 ? index + FirstJob : usingGeneral && general is not null ? 1 : 0;
        }

        if (_selected is null && !Imported && !Busy)
        {
            object origin = _source.Selected == 1 && general is not null ? general : workspace.Profile;
            if (!ReferenceEquals(_origin, origin))
            {
                _origin = origin;
                _focus.Value = origin is CvDocument document ? SearchFocus.From(document) : SearchFocus.From(workspace.Profile);
            }
        }
    }

    private void CvPicker()
    {
        using (Column().Gap(6).Share(!Below(940)).FillWidth(Below(940)))
        {
            Text("CV to search with").Small().Bold();
            using (Row().Gap(6).ItemsCenter())
            {
                Select(_source, _options, PickCommand, label: "Starting CV").Grow().MinHeight(40).Disabled(Busy);
                Button("Choose file", BrowseCvCommand).MinHeight(40).Disabled(Busy)
                    .Tooltip("Read a PDF, DOCX, TXT or Markdown CV locally");
            }
            if (Application?.Edition is not null)
            {
                Checkbox("Use saved edits", _edited, EditionCommand).Disabled(Busy);
            }
            else if (_options.Length == 1)
            {
                Text("You can also drop a CV here.").Small().Muted().Wrap();
            }
        }
    }

    [Command]
    private void Edition()
    {
        _edited = !_edited;
        if (Application is { } job)
        {
            _focus.Value = _edited && job.Edition is { } edition ? SearchFocus.From(edition) : SearchFocus.From(job.Cv);
        }
    }

    [Command]
    private async void Pick() => await SelectSourceAsync();

    private async Task SelectSourceAsync()
    {
        _problem = null;
        _edited = false;
        _origin = null;
        _selected = null;
        if (Imported)
        {
            _focus.Value = _fileFocus;
            return;
        }

        int index = _source.Selected - FirstJob;
        if (index < 0)
        {
            RefreshSources();
            return;
        }

        _loading = true;
        _focus.Value = "";
        try
        {
            _selected = _applications![index].Id;
            await workspace.OpenAsync(_selected.Value, CancellationToken.None);
            if (Application is { } job)
            {
                _focus.Value = SearchFocus.From(job.Cv);
            }
        }
        catch (StorageException error)
        {
            _problem = error.Message;
        }
        finally
        {
            _loading = false;
        }
    }
}
