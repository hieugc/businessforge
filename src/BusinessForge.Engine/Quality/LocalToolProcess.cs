using System.Diagnostics;
using BusinessForge.Engine.Generation;

namespace BusinessForge.Engine.Quality;

internal static class LocalToolProcess
{
    // Only callers with fixed executable names and argument lists use this runner.
    internal static BoundedProcessResult Run(string executable, IEnumerable<string> args, string root, int timeout = 60)
    {
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = root, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Cannot start {executable}");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(timeout * 1000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"{executable} timed out");
        }

        var stdout = output.GetAwaiter().GetResult();
        var stderr = error.GetAwaiter().GetResult();
        if (stdout.Length + stderr.Length > 16_000_000)
            throw new InvalidOperationException($"Output limit exceeded: {executable}");
        return new(process.ExitCode, stdout, stderr);
    }
}
