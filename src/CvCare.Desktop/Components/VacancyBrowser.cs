using System.Diagnostics;
using CvCare.Domain.Jobs;

namespace CvCare.Desktop.Components;

internal static class VacancyBrowser
{
    public static bool Open(string url)
    {
        if (Opportunity.Link(url) is not { } uri)
        {
            return false;
        }

        try
        {
            using var browser = Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            return true;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}
