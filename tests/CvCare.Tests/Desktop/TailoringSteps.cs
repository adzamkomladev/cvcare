using CvCare.Application.Ai;
using CvCare.Application.Ports;
using CvCare.Infrastructure.Storage;
using CvCare.Tests.Support;

namespace CvCare.Tests.Desktop;

/// <summary>What a user does on the way to a tailored CV and to a better one.</summary>
internal static class TailoringSteps
{
    public static string AddTo(string requirement) => $"Add evidence: {requirement}";

    /// <summary>Saves the sample profile, with one role so that evidence has one place to go, and picks a model.</summary>
    public static async Task PrepareAsync(this TemporaryFolder folder, CancellationToken cancellation)
    {
        await new ProfileStore(folder.Data).SaveAsync(Sample.Profile with { Roles = [Sample.Acme] }, cancellation);
        await new PreferencesStore(folder.Data).SaveAsync(
            new Preferences { Connection = Connection.Default(Provider.Claude) }, cancellation);
    }

    extension(HeadlessHost host)
    {
        public void Press(string name, Role role = Role.Button)
        {
            host.Click(name, role);
            host.Settle();
        }

        public void Tailor(string advert, params ReadOnlySpan<string> choices)
        {
            host.Press("Tailor a CV", Role.Tab);
            host.Click("Job advert", Role.TextField);
            host.Type(advert);
            host.Settle();
            foreach (string choice in choices)
            {
                host.Press(choice, Role.RadioButton);
            }

            host.Click("Tailor my CV", Role.Button);
            host.WaitForCv();
        }

        public void WaitForCv()
        {
            host.WaitFor(() => host.FindAll("Save application").Count > 0);
            host.Settle();
        }

        /// <summary>Adds evidence for a requirement and saves it.</summary>
        public void Prove(string requirement, string words)
        {
            host.Press(AddTo(requirement));
            host.Click("Your evidence", Role.TextField);
            host.Type(words);
            host.Settle();
            host.Press("Save");
        }
    }
}
