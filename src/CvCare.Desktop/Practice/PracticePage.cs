using CvCare.Application;
using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Desktop.Components;
using CvCare.Domain.Applications;
using CvCare.Domain.Practice;

namespace CvCare.Desktop.Practice;

internal sealed partial class PracticePage(
    Workspace workspace, DesktopServices services, JobApplication job, Action leave, Action<Provider> configure, ToastState toasts) : SectionPage
{
    private enum Screen { Brief, Question, Recap, Notes, Consent }
    private enum Decision { None, Discard, Replace, Remove }

    private static readonly SelectOption[] Focuses = [new("Recruiter screen"), new("Technical"), new("Behavioural")];
    private readonly SelectState _focus = new();
    private readonly SelectState _version = new();
    private readonly TextEditor[] _answers = [.. Enumerable.Range(0, 5).Select(_ => new TextEditor { Multiline = true })];
    private readonly bool[] _skipped = new bool[5];
    private readonly PracticeSheet? _saved = job.Practice;
    private PracticeCopy?[] _copies = [];
    private SelectOption[] _options = [];
    private InterviewBrief? _brief;
    private IReadOnlyList<PracticeQuestion> _questions = [];
    private Screen _screen;
    private Decision _decision;
    private int _index;
    private bool _evidence;
    private bool _saving;

    public bool Changed => _saving || _answers.Any(a => a.Value.Length > 0);

    public void Start()
    {
        List<PracticeCopy?> copies = [];
        if (InterviewBrief.Suggested(job) is null)
        {
            copies.Add(null);
        }

        if (job.Sent?.Copy is not null)
        {
            copies.Add(PracticeCopy.Sent);
        }

        copies.Add(PracticeCopy.Checked);
        if (job.Edition is not null)
        {
            copies.Add(PracticeCopy.Edited);
        }

        copies.Add(PracticeCopy.Advert);
        _copies = [.. copies];
        _options = [.. copies.Select(c => new SelectOption(Name(c)))];
        SelectCopy();
    }

    private static string Name(PracticeCopy? copy) => copy switch
    {
        PracticeCopy.Sent => "Sent copy",
        PracticeCopy.Checked => "Checked CV",
        PracticeCopy.Edited => "Saved edits",
        PracticeCopy.Advert => "Advert only",
        _ => "Choose a version",
    };

    protected override void Render()
    {
        using (Content("Interview practice - CV Care"))
        {
            using (Header(_screen switch
            {
                Screen.Consent => "Review before sending",
                Screen.Recap => "Practice recap",
                Screen.Notes => "Practice notes",
                _ => "Interview practice",
            }, $"{job.Brief.Title} · {job.Brief.Company}", ReturnCommand))
            {
                if (_screen == Screen.Brief && _saved is not null)
                {
                    Button("View practice notes", NotesViewCommand);
                }
            }

            using (Body($"{_screen}-{_index}", 16))
            {
                switch (_screen)
                {
                    case Screen.Brief: Brief(); break;
                    case Screen.Question: Question(); break;
                    case Screen.Recap: Recap(); break;
                    case Screen.Notes: Notes(); break;
                    case Screen.Consent: Consent(); break;
                }
            }

            if (_screen == Screen.Consent)
            {
                SendBar();
            }
        }

        if (_decision != Decision.None)
        {
            Confirm(_decision switch
            {
                Decision.Replace => "Replace saved notes?",
                Decision.Remove => "Remove saved notes?",
                _ => "Discard this practice session?",
            }, _decision == Decision.Discard ? "Your unsaved answers will be lost."
                : "This removes the previous practice notes from this application.",
                _decision == Decision.Replace ? "Replace" : _decision == Decision.Remove ? "Remove" : "Discard",
                ProceedCommand, StayCommand, kind: ButtonKind.Destructive);
        }
    }

    [Command]
    private void SelectCopy()
    {
        var layout = job.Layout ?? TemplateCatalog.Default(workspace.Preferences);
        _brief = _copies[_version.Selected] is { } copy
            ? InterviewBrief.Prepare(job, copy, Editions.Create(job.Cv, layout), workspace.Profile) : null;
    }

    [Command]
    private void Return()
    {
        if (_screen == Screen.Consent)
        {
            CancelRequest();
        }
        else if (_screen == Screen.Notes)
        {
            _screen = Screen.Brief;
        }
        else if (!_saving)
        {
            if (Changed)
            {
                _decision = Decision.Discard;
            }
            else
            {
                leave();
            }
        }
    }

    [Command]
    private void Stay() => _decision = Decision.None;

    [Command]
    private void Proceed()
    {
        var decision = _decision;
        Stay();
        if (decision == Decision.Discard)
        {
            leave();
        }
        else
        {
            Persist(decision == Decision.Remove ? null : SheetToSave());
        }
    }

    private async void Persist(PracticeSheet? sheet)
    {
        _saving = true;
        try
        {
            await workspace.ChangeAsync(job.Id, current => current with { Practice = sheet }, CancellationToken.None);
            toasts.Show(sheet is null ? "Practice notes removed." : "Practice notes saved.");
            leave();
        }
        catch (StorageException problem)
        {
            toasts.Show(problem.Message, NoticeKind.Error);
        }
        finally
        {
            _saving = false;
        }
    }
}
