using System.Diagnostics;
using BusinessForge.Application.Abstractions.Execution;

namespace BusinessForge.QualityGate;

internal static class SuiteProcess
{
    private const string TestProject = "tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj";

    internal static async Task<SuiteReport> RunAsync(PlannedSuite suite, CancellationToken ct)
    {
        var command = suite.CommandId switch
        {
            "unit-contract" => new[] { "dotnet", "test", "tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj",
                "-c", "Release", "-nodeReuse:false", "--filter", "FullyQualifiedName~ArchitectureAndContractTests|FullyQualifiedName~BackendGateTests" },
            "postgres" => ["dotnet", "test", TestProject, "-c", "Release", "-nodeReuse:false", "--filter",
                "FullyQualifiedName~DomainScheduleWorkerTests|FullyQualifiedName~PostgresScheduledJobDispatcherTests"],
            "release-workspace" => ["bash", "scripts/quality/full.sh"],
            _ => throw new InvalidOperationException("Unknown suite command.")
        };
        var result = await RunAsync(command, ct, printOutput: true);
        return new(suite.Id, result.ExitCode == 0 ? SuiteStatus.Passed : SuiteStatus.Failed,
            result.ExitCode, result.ExitCode == 0 ? null : "TEST_NONZERO_EXIT", []);
    }

    internal static async Task<(int ExitCode, string Output)> ProbeAsync(string[] command, CancellationToken ct)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        try { return await RunAsync(command, linked.Token, printOutput: false); }
        catch (OperationCanceledException) { return (-1, ""); }
        catch (System.ComponentModel.Win32Exception) { return (-1, ""); }
    }

    private static async Task<(int ExitCode, string Output)> RunAsync(
        string[] command, CancellationToken ct, bool printOutput)
    {
        var info = new ProcessStartInfo(command[0])
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in command.Skip(1)) info.ArgumentList.Add(argument);
        info.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        ct.ThrowIfCancellationRequested();
        using var child = Process.Start(info) ?? throw new InvalidOperationException("Command did not start.");
        var stdout = printOutput ? child.StandardOutput.CopyToAsync(Console.Error, ct) : child.StandardOutput.ReadToEndAsync(ct);
        var stderr = printOutput ? child.StandardError.CopyToAsync(Console.Error, ct) : child.StandardError.ReadToEndAsync(ct);
        try
        {
            await child.WaitForExitAsync(ct);
            await Task.WhenAll(stdout, stderr).WaitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            // Kill only the launched suite tree, never unrelated CI/editor/build hosts.
            try { if (!child.HasExited) child.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            throw;
        }
        return (child.ExitCode, stdout is Task<string> captured ? captured.Result.Trim() : "");
    }

    private static async Task CopyToAsync(this StreamReader source, TextWriter target, CancellationToken ct)
    {
        while (await source.ReadLineAsync(ct) is { } line) await target.WriteLineAsync(line);
    }
}
