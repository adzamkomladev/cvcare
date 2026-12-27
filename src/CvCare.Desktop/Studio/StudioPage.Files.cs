using CvCare.Application.Export;
using CvCare.Application.Ports;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Studio;

public sealed partial class StudioPage
{
    [Command]
    private void Copy() => Copy(Editions.Markdown(_form.Read()));

    [Command]
    private async void Export()
    {
        CvDocument document = _form.Read();
        if (string.IsNullOrWhiteSpace(Editions.Markdown(document)))
        {
            toasts.Show("Add some content before exporting.", NoticeKind.Warning);
            return;
        }

        PrintPlan plan;
        try
        {
            plan = await Task.Run(() => services.Paper.Plan(document));
            if (plan.ExportProblem is { } message)
            {
                toasts.Show(message, NoticeKind.Warning);
                return;
            }
        }
        catch (StorageException error)
        {
            toasts.Show(error.Message, NoticeKind.Error);
            return;
        }

        FileDialogResult answer = await ShowFileDialog(new FileDialog { Kind = FileDialogKind.Save, FileName = "CV.pdf" });
        if (answer.Path is not { } path)
        {
            return;
        }

        if (!path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            toasts.Show("Choose a name ending in .pdf", NoticeKind.Warning);
            return;
        }

        try
        {
            await services.Paper.WriteAsync(plan, path, CancellationToken.None);
            toasts.Show("PDF exported", NoticeKind.Success);
        }
        catch (StorageException error)
        {
            toasts.Show(error.Message, NoticeKind.Error);
        }
    }

    [Command]
    private async void Save()
    {
        CvDocument document = _form.Read();
        int revision = _revision;
        _saving = true;
        try
        {
            if (_application is { } id)
            {
                await workspace.ChangeAsync(id, job => job with { Edition = document }, CancellationToken.None);
            }
            else
            {
                await workspace.UpdateAsync(p => p with { General = document }, CancellationToken.None);
            }

            if (revision == _revision)
            {
                Changed = false;
            }

            toasts.Show("Draft saved", NoticeKind.Success);
        }
        catch (StorageException error)
        {
            toasts.Show(error.Message, NoticeKind.Error);
        }
        finally
        {
            _saving = false;
        }
    }
}
