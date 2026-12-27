using CvCare.Application.Ports;
using CvCare.Desktop.Look;

namespace CvCare.Desktop.Profile;

public sealed partial class ProfilePage
{
    private readonly TextEditor _source = new() { Multiline = true };
    private bool _importing;
    private bool _reading;
    private bool _imported;
    private bool _replace;

    public bool Changed => _edited;

    private void ImportNotice()
    {
        if (_imported)
        {
            using (BannerWithContent(NoticeKind.Warning).MaxWidth(PageWidth))
            {
                Text("Check every entry against your CV. Saving replaces your profile.").Wrap().Grow();
                Button("View source", ImportCommand);
                Button("Discard", DiscardCommand);
            }
        }
    }

    private void ImportPanel()
    {
        using (Body("import"))
        {
            using (Panel(
                "Import a CV",
                "Drop a PDF, DOCX, text or Markdown file here, or paste the words. It is read on this computer."))
            {
                Button(Symbols.Folder, "Choose a file", BrowseCommand).AlignSelf(Align.Start).Disabled(_reading);

                using (Field("Source text", null, "Next you check every field against this before saving").FillWidth())
                {
                    TextField(_source, "Paste your CV here").Height(260);
                }

                using (Row().Gap(12).WrapItems())
                {
                    Button("Prefill for review", PrefillCommand, ButtonKind.Primary).Bold()
                        .Disabled(_reading || string.IsNullOrWhiteSpace(_source.Value) || _source.Value.Length > 100_000);
                    Button("Cancel", ImportCommand);
                }
            }
        }

        if (_replace)
        {
            Confirm(
                "Replace unsaved edits?",
                "What you've typed and not saved will be lost.",
                "Replace",
                FillCommand,
                CancelFillCommand,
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
            _importing = true;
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
            _replace = true;
            return;
        }

        Fill();
    }

    [Command]
    private void Discard()
    {
        _source.Value = "";
        ShowSaved();
    }

    [Command]
    private void CancelFill() => _replace = false;

    [Command]
    private void Fill()
    {
        var draft = Application.Import.Prefill.Read(_source.Value);
        _form = new ProfileForm(draft);
        _open = null;
        _missing = draft.Missing;
        _guided |= _missing.Count > 0;
        _imported = true;
        Edited();
        _replace = _importing = false;
        _part = Part.About;
    }
}
