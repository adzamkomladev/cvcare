using System.Diagnostics;

internal static class Tool
{
    public static void Run(string command, params string[] arguments)
    {
        ProcessStartInfo start = new(command) { UseShellExecute = false };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"{command} failed with exit code {process.ExitCode}.");
        }
    }
}
