using CvCare.Application.Ports;
using CvCare.Desktop.Look;
using CvCare.Domain.Profiles;

namespace CvCare.Desktop.Profile;

public sealed partial class ProfilePage
{
    private readonly TextEditor _source = new() { Multiline = true };
    private bool _importing;
    private bool _reading;

    // What to look out for in a form filled from elsewhere, until it is saved.
    private string? _review;
    private bool _described;

    // What would write over unsaved edits, waiting for the user's word.
    private Action? _replace;

    /// <summary>Whether there is something typed that closing would lose.</summary>
    public bool Changed => _edited || !string.IsNullOrWhiteSpace(_story.Value);

    /// <summary>Whether the form holds what isn't saved.</summary>
    internal bool Edited => _edited;

    /// <summary>Gives up what is still being asked of a model.</summary>
    internal void Stop() => _drafting?.Cancel();

    private void ImportNotice()
    {
        if (_review is { } review)
        {
            using (BannerWithContent(NoticeKind.Warning).MaxWidth(PageWidth))
            {
                Text(review).Wrap().Grow();
                Button("View source", _described ? DescribeCommand : ImportCommand);
                Button("Discard", DiscardCommand);
            }
        }
    }

    private void ImportPanel()
    {
        using (Body("import"))
        {
            using (Sheet("import-cv"))
            {
                using (Row().ItemsCenter().Gap(14).WrapItems())
                {
                    using (Column().Grow().MinWidth(230))
                    {
                        Heading("Drop your CV here", "PDF, DOCX, text or Markdown. Files are read locally.");
                    }

                    Button(Symbols.Folder, "Choose a file", BrowseCommand).MinHeight(36).Disabled(_reading);
                }

                Rule();

                using (Field("Source text", null, "Review the imported fields against this text before saving.").FillWidth())
                {
                    TextField(_source, "Paste your CV here or choose a file above").Height(240).PadY(10);
                }

                using (Row().Gap(12).WrapItems())
                {
                    Button("Prefill for review", PrefillCommand, ButtonKind.Primary).Bold().MinHeight(36)
                        .Disabled(_reading || string.IsNullOrWhiteSpace(_source.Value) || _source.Value.Length > 100_000);
                    Button("Cancel", ImportCommand);
                    if (_reading)
                    {
                        Spinner(label: "Reading your CV");
                    }
                }
            }
        }

    }

    private void ReplaceQuestion()
    {
        if (_replace is not null)
        {
            Confirm(
                "Replace unsaved edits?",
                "What you've typed and not saved will be lost.",
                "Replace",
                ReplaceCommand,
                KeepCommand,
                kind: ButtonKind.Destructive);
        }
    }

    [Command]
    private void Import() => _importing = !_importing;

    [Command]
    private void Drop()
    {
        if (Drag.Files is [var path] && workspace.ProfileProblem is null && !_reading)
        {
            _drafting?.Cancel();
            (_importing, _describing) = (true, false);
            ReadFile(path);
        }
    }

    [Command]
    private async void Browse()
    {
        FileDialogResult answer = await ShowFileDialog(new FileDialog { Kind = FileDialogKind.Open });
        if (answer.Path is { } path)
        {
            ReadFile(path);
        }
    }

    private async void ReadFile(string path)
    {
        _reading = true;
        switch (await imports.ReadAsync(path, CancellationToken.None))
        {
            case SourceText source:
                _source.Value = source.Text;
                break;
            case ReadFailure failure:
                toasts.Show(failure.Message, NoticeKind.Warning);
                break;
        }

        _reading = false;
    }

    [Command]
    private void Prefill()
    {
        if (_edited)
        {
            _replace = Fill;
            return;
        }

        Fill();
    }

    [Command]
    private void Discard()
    {
        _source.Value = _story.Value = "";
        ShowSaved();
    }

    [Command]
    private void Keep() => _replace = null;

    [Command]
    private void Replace()
    {
        Action? replace = _replace;
        _replace = null;
        replace?.Invoke();
    }

    private void Fill()
    {
        Adopt(Application.Import.Prefill.Read(_source.Value), "Check every entry against your CV. Saving replaces your profile.");
        _described = _importing = false;
        _part = Part.About;
    }

    private void Adopt(CareerProfile draft, string review)
    {
        _form = new ProfileForm(draft);
        _open = null;
        _missing = draft.Missing;
        _guided |= _missing.Count > 0;
        _review = review;
        Touched();
    }
}
