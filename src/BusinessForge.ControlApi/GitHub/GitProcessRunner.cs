using System.Diagnostics;
using System.Text.RegularExpressions;

namespace BusinessForge.ControlApi.GitHub;

internal static class GitProcessRunner
{
    internal static readonly Regex CommitShaPattern = new("^[0-9a-f]{40}([0-9a-f]{24})?$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    internal sealed record GitOutput(int ExitCode, string StdOut, string StdErr);

    internal static async Task<GitOutput> RunAsync(string workingDirectory, CancellationToken cancellationToken, params string[] args)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add("core.hooksPath=/dev/null");
        foreach (var arg in args)
            startInfo.ArgumentList.Add(arg);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Không thể khởi chạy tiến trình git.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        return new GitOutput(process.ExitCode, await stdoutTask, await stderrTask);
    }

    internal static async Task<byte[]> RunBytesAsync(string workingDirectory, CancellationToken cancellationToken, params string[] args)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add("core.hooksPath=/dev/null");
        foreach (var arg in args)
            startInfo.ArgumentList.Add(arg);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Không thể khởi chạy tiến trình git.");
        using var memory = new MemoryStream();
        var copyTask = process.StandardOutput.BaseStream.CopyToAsync(memory, cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await Task.WhenAll(copyTask, process.WaitForExitAsync(cancellationToken));
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"git {string.Join(' ', args)} failed: {await stderrTask}");
        return memory.ToArray();
    }

    internal static string OriginArg(Uri origin) => origin.IsFile ? origin.LocalPath : origin.AbsoluteUri;
}
