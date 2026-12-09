using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;

namespace BusinessForge.Infrastructure.ProcessExecution;

/// <summary>Maps trusted profiles to repository-owned suites; plans cannot supply executable arguments.</summary>
public sealed class TestProfileRunner(
    Func<PlannedSuite, CancellationToken, Task<SuiteReport>> execute) : ITestProfileRunner
{
    private static readonly PlannedSuite Unit = new("unit-contract", "unit-contract", TimeSpan.FromMinutes(3), true);
    private static readonly PlannedSuite Integration = new("postgres", "postgres", TimeSpan.FromMinutes(4), true);
    private static readonly PlannedSuite Full = new("release-workspace", "release-workspace", TimeSpan.FromMinutes(15), true);

    public ContractResult<SuitePlan> Resolve(TestProfile profile, CapabilitySnapshot capabilities)
    {
        PlannedSuite[]? suites = profile.ProfileId switch
        {
            "unit" => [Unit],
            "integration" => [Unit, Integration],
            "full" => [Full],
            _ => null
        };
        if (suites is null)
            return new(ContractStatus.Rejected, null, [new("TEST_PROFILE_UNKNOWN", "Expected unit, integration, or full.")]);
        return new(ContractStatus.Success, new(profile, capabilities, Array.AsReadOnly(suites)), []);
    }

    public async Task<GateReport> RunAsync(SuitePlan plan, CancellationToken cancellationToken)
    {
        var canonical = Resolve(plan.Profile, plan.Capabilities).Value;
        if (canonical is null || !canonical.Suites.SequenceEqual(plan.Suites))
            return new(plan.Profile, false, [new("plan", SuiteStatus.Blocked, null, "TEST_PLAN_MISMATCH", [])]);

        var results = new List<SuiteReport>();
        foreach (var suite in canonical.Suites)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                results.Add(new(suite.Id, SuiteStatus.Cancelled, null, "TEST_CANCELLED", []));
                break;
            }
            if (Prerequisite(suite, canonical.Capabilities) is { } reason)
            {
                results.Add(new(suite.Id, SuiteStatus.Blocked, null, reason, []));
                continue;
            }
            using var timeout = new CancellationTokenSource(suite.Timeout);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
            try
            {
                var outcome = await execute(suite, linked.Token);
                linked.Token.ThrowIfCancellationRequested();
                results.Add(outcome.SuiteId == suite.Id
                    ? outcome
                    : new(suite.Id, SuiteStatus.Failed, outcome.ExitCode, "TEST_REPORT_MISMATCH", []));
            }
            catch (OperationCanceledException) when (linked.IsCancellationRequested)
            {
                results.Add(cancellationToken.IsCancellationRequested
                    ? new(suite.Id, SuiteStatus.Cancelled, null, "TEST_CANCELLED", [])
                    : new(suite.Id, SuiteStatus.TimedOut, null, "TEST_TIMEOUT", []));
            }
            catch (Exception)
            {
                results.Add(new(suite.Id, SuiteStatus.Failed, null, "TEST_EXECUTION_FAILED", []));
            }
            if (cancellationToken.IsCancellationRequested) break;
        }
        var release = canonical.Profile.ProfileId == "full" && canonical.Suites.Where(s => s.Required).All(s =>
            results.Any(r => r.SuiteId == s.Id && r.Status == SuiteStatus.Passed));
        return new(canonical.Profile, release, results.AsReadOnly());
    }

    private static string? Prerequisite(PlannedSuite suite, CapabilitySnapshot capabilities)
    {
        if (!Version.TryParse(capabilities.SdkVersion, out var sdk) || sdk.Major != 10)
            return "TEST_DOTNET_SDK_REQUIRED";
        if ((suite.Id is "postgres" or "release-workspace") && !capabilities.DockerAvailable)
            return "TEST_DOCKER_REQUIRED";
        if (suite.Id == "release-workspace" && !capabilities.BrowserAvailable)
            return "TEST_BROWSER_REQUIRED";
        return null;
    }
}
