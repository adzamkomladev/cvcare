using CvCare.Application.Ai;

namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private readonly TextEditor _query = new() { Multiline = true };
    private readonly TextEditor _focus = new();

    private bool StackPickers => Below(800) || Below(1080) && CurrentUi.TextScale > 1.15f;

    private void SearchForm()
    {
        RefreshSources();
        RefreshProviders();
        using (Sheet("brief", 18))
        {
            using (Column().Gap(10).FillWidth())
            {
                Intent();
                TextField(_query, SearchMode == SearchKind.Roles ? "e.g. Hybrid backend roles near Leeds, £50k or more" : Query,
                    label: "Job search").Height(Below(940) ? 64 : 80).PadY(12).FillWidth().Disabled(Busy);
            }

            using (Row().Gap(18).Direction(StackPickers ? Axis.Column : Axis.Row))
            {
                CvPicker();
                ProviderPicker();
            }

            using (Column().Gap(6).FillWidth())
            {
                Text("Career focus").Small().Bold();
                TextField(_focus, "Roles and skills", label: "Career focus").MinHeight(40).FillWidth().Disabled(Busy);
            }

            Rule();
            if (_available.Length == 0)
            {
                Banner(NoticeKind.Warning, "No web search provider is available.");
                return;
            }

            Connection selected = SelectedConnection;
            bool ready = !Busy && selected.Valid && Query.Length > 0
                && (SearchMode != SearchKind.Employer || !string.IsNullOrWhiteSpace(_employer.Value));
            if (_savingPlan)
            {
                Disclosure(selected);
                ScheduleEditor(ready);
                return;
            }

            bool stack = Below(1040) || CurrentUi.TextScale > 1.15f;
            using (Row().Gap(16).Direction(stack ? Axis.Column : Axis.Row).ItemsCenter())
            {
                using (Column().Share(!stack).FillWidth(stack))
                {
                    Disclosure(selected);
                }

                using (Row().Gap(8).WrapItems().ItemsCenter().AlignSelf(stack ? Align.End : Align.Center))
                {
                    Button("Save search", BeginSaveCommand, ButtonKind.Ghost).MinHeight(40).Disabled(!ready);
                    Button(Icons.Search, "Find jobs", SearchCommand, ButtonKind.Primary).Bold().MinHeight(40).Disabled(!ready);
                }
            }
        }
    }
}
