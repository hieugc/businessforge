using System.Text.Json;
using System.Text.Json.Nodes;

public sealed class WorkflowScenarioSimulatorTests
{
    private const string Assign = "CRM.LEADS.ASSIGN";
    private const string Qualify = "CRM.LEADS.QUALIFY";
    private const string Workflow = "CRM.LEADS.LIFECYCLE";
    private const string Id = "11111111-1111-4111-8111-111111111111";

    [Fact]
    public void ConvertedLeadAssignmentMatchesDeclaredTerminalRejection()
    {
        var ir = Compile();
        var test = Case(ir, Assign, "Converted", new("Converted", "LEAD_TERMINAL"));
        var result = WorkflowScenarioSimulator.Run(test, ir);
        Assert.Equal("passed", result.Status);
        Assert.Equal(new("Converted", "LEAD_TERMINAL"), result.Actual);
        Assert.Equal(new(Workflow, false, "Converted", "LEAD_TERMINAL"), Assert.Single(result.Trace));

        var changed = Compile(changeTerminalCode: true);
        Assert.Equal("IR_REVISION_MISMATCH", WorkflowScenarioSimulator.Run(test, changed).Reason);
        var mismatch = WorkflowScenarioSimulator.Run(test with { IrDigest = changed.Digest }, changed);
        Assert.Equal("failed", mismatch.Status);
        Assert.Equal("LEAD_TERMINAL", mismatch.Expected.ErrorCode);
        Assert.Equal("LEAD_CLOSED", mismatch.Actual?.ErrorCode);
    }

    [Fact]
    public void GuardedTransitionRequiresExactFixturesAndReportsDeterministicTrace()
    {
        var ir = Compile(guarded: true);
        var test = Case(ir, Qualify, "New", new("Qualified", null));
        var missing = WorkflowScenarioSimulator.Run(test, ir);
        Assert.Equal("unsupported", missing.Status);
        Assert.Equal($"MISSING_GUARD_FIXTURE:{Assign}", missing.Reason);
        Assert.Null(missing.Actual);
        Assert.Empty(missing.Trace);

        var version = ir.Ir.Features.Single(item => item.Id == Assign).Version;
        var fixture = new WorkflowGuardFixture(Assign, version, true);
        Assert.Equal($"GUARD_FIXTURE_VERSION_MISMATCH:{Assign}",
            WorkflowScenarioSimulator.Run(test with { Fixtures = [fixture with { Version = "99.0.0" }] }, ir).Reason);
        Assert.Equal($"DUPLICATE_GUARD_FIXTURE:{Assign}",
            WorkflowScenarioSimulator.Run(test with { Fixtures = [fixture, fixture] }, ir).Reason);
        Assert.Equal("UNUSED_GUARD_FIXTURE:UNKNOWN", WorkflowScenarioSimulator.Run(
            test with { Fixtures = [fixture with { FeatureId = "UNKNOWN" }] }, ir).Reason);

        var allowed = test with { Fixtures = [fixture] };
        var result = WorkflowScenarioSimulator.Run(allowed, ir);
        Assert.Equal("passed", result.Status);
        Assert.Equal(new[] { Assign, "QUALIFY" }, result.Trace.Select(item => item.Id));
        Assert.Equal(result.Trace, WorkflowScenarioSimulator.Run(allowed, ir).Trace);

        var denied = WorkflowScenarioSimulator.Run(test with
        {
            Expected = new("New", "LEAD_GUARD_DENIED"),
            Fixtures = [fixture with { Allowed = false }]
        }, ir);
        Assert.Equal("passed", denied.Status);
        Assert.Equal("LEAD_GUARD_DENIED", denied.Actual?.ErrorCode);
        Assert.All(denied.Trace, item => Assert.False(item.Allowed));
    }

    [Fact]
    public void RejectsMalformedTypedInputsAndDoesNotPretendToExecuteCustomFeature()
    {
        var ir = Compile();
        var test = Case(ir, Assign, "Converted", new("Converted", "LEAD_TERMINAL"));
        foreach (var json in new[] { "{}", "{\"lead-id\":123}", "{\"lead-id\":null}",
                     "{\"lead-id\":\"not-a-guid\"}", $$"""
                         {"lead-id":"{{Id}}","owner-id":"{{Id}}","owner-id":"{{Id}}"}
                         """, $$"""
                         {"lead-id":"{{Id}}","owner-id":"{{Id}}","other":true}
                         """ })
        {
            using var input = JsonDocument.Parse(json);
            Assert.Equal("INVALID_OR_UNSUPPORTED_FEATURE_INPUT",
                WorkflowScenarioSimulator.Run(test with { Input = input.RootElement }, ir).Reason);
        }

        Assert.Equal("UNMODELED_FEATURE_EXECUTION",
            WorkflowScenarioSimulator.Run(test with { GivenState = "New" }, ir).Reason);
    }

    private static WorkflowScenario Case(BusinessIrSnapshot ir, string feature, string state, WorkflowScenarioOutcome expected)
    {
        var input = feature == Assign
            ? new Dictionary<string, string> { ["lead-id"] = Id, ["owner-id"] = Id }
            : new Dictionary<string, string> { ["lead-id"] = Id };
        return new("lead-scenario", ir.Digest, Workflow, feature, state,
            JsonSerializer.SerializeToElement(input), expected, []);
    }

    internal static BusinessIrSnapshot Compile(bool guarded = false, bool changeTerminalCode = false, bool contactFixture = false)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        FileInfo? source = null;
        while (directory is not null)
        {
            source = new FileInfo(Path.Combine(directory.FullName, "business", "projects", "crm.json"));
            if (source.Exists)
                break;
            directory = directory.Parent;
        }
        Assert.True(source?.Exists);
        var manifest = JsonNode.Parse(File.ReadAllText(source!.FullName))!;
        var workflow = manifest["workflows"]!.AsArray().Single(item => (string?)item!["id"] == Workflow)!;
        if (guarded)
        {
            var transition = workflow["transitions"]!.AsArray().Single(item => (string?)item!["id"] == "QUALIFY")!;
            transition["guardIds"] = new JsonArray(JsonValue.Create(Assign));
            transition["errorCode"] = "LEAD_GUARD_DENIED";
        }
        if (changeTerminalCode)
        {
            var terminal = workflow["states"]!.AsArray().Single(item => (string?)item!["id"] == "Converted")!;
            terminal["terminalErrorCode"] = "LEAD_CLOSED";
        }
        if (contactFixture)
            manifest["features"]!.AsArray().Add(JsonNode.Parse("""
                {"id":"CRM.CONTACTS.CREATE","name":"CreateContact","entityId":"Contact","kind":"action",
                 "implementation":"custom","steps":["validate","save"]}
                """));
        var json = JsonSerializer.SerializeToElement(manifest);
        return BusinessIrCompiler.Compile(json, BusinessManifestValidator.ValidateSemantics(json, source.FullName, []));
    }
}
