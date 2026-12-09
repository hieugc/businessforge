using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.Infrastructure.ProcessExecution;

namespace BusinessForge.ControlApi.Tests.Services;

public sealed class TestProfileRunnerTests
{
    private static readonly RevisionIdentity Revision = new(new(Guid.NewGuid(), "crm"), Guid.NewGuid(), new string('a', 64));
    private static readonly CapabilitySnapshot Ready = new("10.0.404", true, true);

    [Theory]
    [InlineData("unit", false, false, "unit-contract", SuiteStatus.Passed, false)]
    [InlineData("integration", false, true, "postgres", SuiteStatus.Blocked, false)]
    [InlineData("full", false, true, "release-workspace", SuiteStatus.Blocked, false)]
    [InlineData("full", true, false, "release-workspace", SuiteStatus.Blocked, false)]
    [InlineData("full", true, true, "release-workspace", SuiteStatus.Passed, true)]
    public async Task Profiles_report_capability_gaps_without_running_blocked_suites(string id,
        bool docker, bool browser, string last, SuiteStatus status, bool eligible)
    {
        var calls = new List<string>();
        var runner = new TestProfileRunner((suite, _) =>
        {
            calls.Add(suite.Id);
            return Task.FromResult(Report(suite, SuiteStatus.Passed));
        });
        var plan = runner.Resolve(new(id, Revision), Ready with { DockerAvailable = docker, BrowserAvailable = browser });
        var result = await runner.RunAsync(Assert.IsType<SuitePlan>(plan.Value), default);

        Assert.Equal(eligible, result.EligibleToPublish);
        Assert.Equal((last, status), (result.Suites[^1].SuiteId, result.Suites[^1].Status));
        Assert.Equal(result.Suites.Where(s => s.Status == SuiteStatus.Passed).Select(s => s.SuiteId), calls);
        Assert.Equal(Revision, result.Profile.Revision);
    }

    [Theory]
    [InlineData(SuiteStatus.Failed)]
    [InlineData(SuiteStatus.Skipped)]
    [InlineData(SuiteStatus.TimedOut)]
    public async Task Full_gate_never_treats_required_unsuccessful_suite_as_pass(SuiteStatus status)
    {
        var runner = new TestProfileRunner((suite, _) => Task.FromResult(Report(suite, status)));
        var plan = runner.Resolve(new("full", Revision), Ready).Value!;
        var result = await runner.RunAsync(plan, default);
        Assert.Equal(status, Assert.Single(result.Suites).Status);
        Assert.False(result.EligibleToPublish);
    }

    [Fact]
    public async Task Cancelled_second_suite_leaves_first_result_intact()
    {
        using var cancellation = new CancellationTokenSource();
        var runner = new TestProfileRunner((suite, ct) =>
        {
            if (suite.Id == "postgres")
            {
                cancellation.Cancel();
                ct.ThrowIfCancellationRequested();
            }
            return Task.FromResult(Report(suite, SuiteStatus.Passed));
        });
        var plan = runner.Resolve(new("integration", Revision), Ready).Value!;
        var result = await runner.RunAsync(plan, cancellation.Token);
        Assert.Equal(new[] { SuiteStatus.Passed, SuiteStatus.Cancelled }, result.Suites.Select(s => s.Status));
        Assert.False(result.EligibleToPublish);
    }

    [Fact]
    public async Task User_cannot_replace_suite_command_or_timeout()
    {
        var runner = new TestProfileRunner((_, _) => throw new InvalidOperationException("Not executed"));
        Assert.Equal(ContractStatus.Rejected, runner.Resolve(new("custom", Revision), Ready).Status);
        var trusted = runner.Resolve(new("unit", Revision), Ready).Value!;
        foreach (var unexpected in new[] {
            trusted.Suites[0] with { CommandId = "arbitrary" },
            trusted.Suites[0] with { Timeout = TimeSpan.FromHours(5) } })
        {
            var result = await runner.RunAsync(trusted with { Suites = [unexpected] }, default);
            Assert.Equal("TEST_PLAN_MISMATCH", Assert.Single(result.Suites).Reason);
        }
    }

    private static SuiteReport Report(PlannedSuite suite, SuiteStatus status) =>
        new(suite.Id, status, status == SuiteStatus.Passed ? 0 : null, null, []);
}
