using System.Text.Json;
using BusinessForge.ModelGen.Execution.Contracts;

public sealed class RuleSimulatorTests
{
    private static readonly IRuleSimulator Simulator = new RuleSimulator();
    private static readonly RuleFixtureSet NoFixtures = new(new Dictionary<string, JsonElement>());

    [Fact]
    public void NumericRuleUsesBoundCrmOperandAndComparesUnchangedExpectation()
    {
        var ir = WorkflowScenarioSimulatorTests.Compile();
        var scenario = Case(ir, "CRM.LEADS.ASSIGN", "LEAD_AMOUNT_MIN", """{"lead-amount":5}""",
            """{"lead-amount":-1}""", """{"LEAD_AMOUNT_MIN":"AMOUNT_MIN"}""");
        var rejected = Simulator.Run(scenario, ir, NoFixtures);
        Assert.Equal(RuleSimulationStatus.Passed, rejected.Status);
        Assert.Equal("AMOUNT_MIN", Assert.Single(rejected.Trace).Actual?.GetString());

        var mismatch = Simulator.Run(scenario with { Input = Json("""{"lead-amount":0}""") }, ir, NoFixtures);
        Assert.Equal(RuleSimulationStatus.Failed, mismatch.Status);
        Assert.Equal(JsonValueKind.Null, Assert.Single(mismatch.Trace).Actual?.ValueKind);
        Assert.Equal("AMOUNT_MIN", mismatch.Trace[0].Expected.GetString());

        Assert.Equal("UNSUPPORTED_RULE_VALUE", Assert.Single(Simulator.Run(
            scenario with { Input = Json("""{"lead-amount":"-1"}""") }, ir, NoFixtures).Diagnostics).Code);
        Assert.Equal("IR_REVISION_MISMATCH", Assert.Single(Simulator.Run(
            scenario with { IrDigest = "stale" }, ir, NoFixtures).Diagnostics).Code);
    }

    [Fact]
    public void CustomRuleOnlyUsesDeclaredFixtureWithMatchingInput()
    {
        var ir = WorkflowScenarioSimulatorTests.Compile(contactFixture: true);
        var contactFeature = ir.Ir.Features.Single(item => item.Id == "CRM.CONTACTS.CREATE");
        const string fixtureId = "contact-email-domain-fixture";
        var scenario = Case(ir, contactFeature.Id, "CONTACT_EMAIL_DOMAIN", "{}",
            """{"contact-email":"a@example.org"}""", """{"CONTACT_EMAIL_DOMAIN":"EMAIL_DOMAIN_INVALID"}""");
        var missing = Simulator.Run(scenario, ir, NoFixtures);
        Assert.Equal("MISSING_RULE_FIXTURE", Assert.Single(missing.Diagnostics).Code);
        Assert.Empty(missing.Trace);

        RuleFixtureSet Fixture(string email) => new(new Dictionary<string, JsonElement>
        {
            [fixtureId] = Json($$"""{"given":"{{email}}","valid":false}""")
        });
        var declared = scenario with { FixtureRefs = [fixtureId] };
        Assert.Equal("INVALID_RULE_FIXTURE", Assert.Single(
            Simulator.Run(declared, ir, Fixture("b@example.org")).Diagnostics).Code);
        Assert.Equal(RuleSimulationStatus.Passed, Simulator.Run(declared, ir, Fixture("a@example.org")).Status);
    }

    [Fact]
    public void WorkflowAdapterPreservesActualVersusExpectedAndRejectsConflictingEnvelope()
    {
        var ir = WorkflowScenarioSimulatorTests.Compile();
        const string feature = "CRM.LEADS.ASSIGN";
        var input = Json("""
            {"lead-id":"11111111-1111-4111-8111-111111111111","owner-id":"22222222-2222-4222-8222-222222222222"}
            """);
        var preview = new WorkflowScenario("case", ir.Digest, "CRM.LEADS.LIFECYCLE", feature, "Converted", input,
            new("Converted", "DIFFERENT_CODE"), []);
        var scenario = new RuleAcceptanceCase("case", feature, ir.Digest, [], Json("\"Converted\""), input,
            Json("""{"state":"Converted","errorCode":"DIFFERENT_CODE"}"""), [], "fixture-only", preview);
        var result = Simulator.Run(scenario, ir, NoFixtures);
        Assert.Equal(RuleSimulationStatus.Failed, result.Status);
        var step = Assert.Single(result.Trace);
        Assert.Equal("LEAD_TERMINAL", step.Actual?.GetProperty("errorCode").GetString());
        Assert.Equal("DIFFERENT_CODE", step.Expected.GetProperty("errorCode").GetString());
        Assert.Equal("WORKFLOW_CASE_MISMATCH", Assert.Single(
            Simulator.Run(scenario with { Input = Json("{}") }, ir, NoFixtures).Diagnostics).Code);
    }

    private static RuleAcceptanceCase Case(
        BusinessIrSnapshot ir, string feature, string rule, string given, string input, string expected) =>
        new("case", feature, ir.Digest, [rule], Json(given), Json(input), Json(expected), [], "fixture-only");

    private static JsonElement Json(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
