using CvCare.Desktop.Components;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Applications;

internal sealed partial class JobAdvert(ToastState toasts) : View
{
    public JobPosting? Posting { get; set; }

    protected override void Render()
    {
        if (Posting?.Source is { } source && Opportunity.Link(source.Url) is { } uri)
        {
            using (Column().Gap(6))
            {
                if (source.Origin is { } origin)
                {
                    Text(origin.Search).Bold().Wrap();
                    Text($"{origin.Cv} · Found {origin.Found.LocalDateTime:d MMM yyyy}").Small().Muted().Wrap();
                }

                Button($"Open {uri.IdnHost}", VisitCommand(source.Url), ButtonKind.Link).AlignSelf(Align.Start).Tooltip(source.Url);
            }
        }

        Text("As it was when you tailored this CV.").Small().Muted().Wrap();
        Text(Posting?.Text ?? "").Wrap().LineHeight(1.5f);
    }

    [Command]
    private void Visit(string url)
    {
        if (!VacancyBrowser.Open(url))
        {
            toasts.Show("Couldn’t open your browser.", NoticeKind.Warning);
        }
    }
}
