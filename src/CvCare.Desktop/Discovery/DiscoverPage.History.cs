namespace CvCare.Desktop.Discovery;

public sealed partial class DiscoverPage
{
    private void History()
    {
        if (Data.History.Count == 0)
        {
            using (Empty(Icons.Search, "No searches yet", "Your last 50 searches and their provider usage will appear here."))
            {
                Button("Go to search", ShowCommand(Screen.Search)).Disabled(Busy);
            }
            return;
        }

        Text("Your last 50 searches. Usage comes from your provider.").Small().Muted().Wrap();
        using (Sheet("log", 16).Role(Role.List).Label("Search history"))
        {
            foreach ((int index, var run) in Data.History.Index())
            {
                if (index != 0)
                {
                    Rule();
                }

                using (Column(id: index, role: Role.ListItem).Gap(6))
                {
                    using (Row().Gap(8).ItemsCenter().WrapItems())
                    {
                        Text(run.Name).Bold().Wrap().Grow().MinWidth(140);
                        Text($"{run.Started.ToLocalTime():dd MMM HH:mm}").Small().Muted();
                    }

                    string jobs = run.NewJobs == 1 ? "1 new job" : $"{run.NewJobs} new jobs";
                    string calls = run.Searches == 1 ? "1 web call" : $"{run.Searches} web calls";
                    Text($"{run.Provider} · {(run.Automatic ? "Automatic" : "Manual")} · {run.Outcome} · {jobs}").Wrap();
                    Text($"{calls} · {run.InputTokens} input and {run.OutputTokens} output tokens")
                        .Small().Muted().Wrap();
                }
            }
        }
    }
}
