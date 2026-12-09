using System.Text.Json;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.GeneratedApp.E2E;
using BusinessForge.GeneratedApp.Regression;

namespace BusinessForge.TestGen;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--verify")
        {
            await VerifyT02Async();
            await VerifyT04Async();
            await VerifyT06Async();
            Console.WriteLine("TestGen T-02/T-04/T-06 verification passed.");
            return 0;
        }
        Console.WriteLine("BusinessForge.TestGen: pass --verify to run T-02/T-04/T-06 verification.");
        return 0;
    }

    private static Task VerifyT02Async()
    {
        var ir = JsonSerializer.SerializeToElement(new
        {
            project = "crm",
            entities = new[] { new { name = "Lead" } },
            features = new[] { new { id = "CRM.LEADS.QUALIFY" } },
        });
        var badCases = new[] { new DomainCaseSpec("CASE_NO_EXPECTED", "Lead", "CRM.LEADS.QUALIFY", null, "{}", "{}", null, null, null) };
        var rejected = DomainTestEmitter.BindCases(badCases, ir, new string('a', 64));
        if (rejected.Status != ContractStatus.Rejected || !rejected.Diagnostics.Any(d => d.Code == "MISSING_EXPECTED"))
            throw new InvalidOperationException("T-02 missing-expected rejection check failed.");

        var cases = new[]
        {
            new DomainCaseSpec("LEAD_MIN_AMOUNT", "Lead", "CRM.LEADS.QUALIFY", "R-1", "{\"amount\":-5}", "{}", "MIN_AMOUNT", null, null),
        };
        var bound = DomainTestEmitter.BindCases(cases, ir, new string('a', 64));
        if (bound.Status != ContractStatus.Success || bound.Value is null)
            throw new InvalidOperationException("T-02 bind failed.");

        var first = DomainTestEmitter.Emit(bound.Value, TestFrameworkKind.XUnit);
        var second = DomainTestEmitter.Emit(bound.Value, TestFrameworkKind.XUnit);
        if (first.Sha256 != second.Sha256 || first.Mappings.Count != 1)
            throw new InvalidOperationException("T-02 deterministic emit failed.");
        return Task.CompletedTask;
    }

    private static async Task VerifyT04Async()
    {
        var tempArtifacts = Path.Combine(Path.GetTempPath(), $"bf-e2e-{Guid.NewGuid():N}");
        try
        {
            var project = new WorkspaceProject(Guid.NewGuid(), "crm");
            var revSha = new string('b', 64);
            var rev = new RevisionIdentity(project, Guid.NewGuid(), revSha);
            var createdRecords = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var fixture = new IsolatedJourneyFixture(new Uri("http://127.0.0.1:5071"));

            var editorSession = (await fixture.ResetAsync(rev, Guid.NewGuid(), CancellationToken.None)).Value!;
            var viewerSession = (await fixture.ResetAsync(rev, Guid.NewGuid(), CancellationToken.None)).Value!;
            if (editorSession.IsolatedWorkspaceRef == viewerSession.IsolatedWorkspaceRef)
                throw new InvalidOperationException("T-04 sessions must be isolated.");

            var runner = new IsolatedJourneyRunner(tempArtifacts, (journey, sess, step, _) =>
            {
                if (step.Action == JourneyAction.Click && step.Target == "button:CreateLead")
                {
                    if (journey.RoleId == "Viewer")
                        return Task.FromResult(new JourneyStepOutcome(false, "403 Forbidden", "Authorization: Bearer secret_jwt_token_123 \"password\": \"hunter2\""));
                    createdRecords.TryAdd(sess.IsolatedWorkspaceRef, []);
                    createdRecords[sess.IsolatedWorkspaceRef].Add("Lead#1");
                    return Task.FromResult(new JourneyStepOutcome(true, "Lead#1 created"));
                }
                var persisted = createdRecords.TryGetValue(sess.IsolatedWorkspaceRef, out var rows) && rows.Contains("Lead#1");
                return Task.FromResult(new JourneyStepOutcome(persisted, persisted ? "Lead#1" : "Missing"));
            });

            var editorJourney = new BrowserJourney("J-EDITOR", "Editor", revSha, TimeSpan.FromSeconds(10), [
                new JourneyStep("s1", JourneyAction.Click, "button:CreateLead", null, "Lead#1 created"),
                new JourneyStep("s2", JourneyAction.AssertText, "list:Leads", null, "Lead#1"),
            ]);
            var viewerJourney = new BrowserJourney("J-VIEWER", "Viewer", revSha, TimeSpan.FromSeconds(10), [
                new JourneyStep("s1", JourneyAction.Click, "button:CreateLead", null, "403"),
            ]);

            var edResult = await runner.RunAsync(editorJourney, editorSession, CancellationToken.None);
            var vwResult = await runner.RunAsync(viewerJourney, viewerSession, CancellationToken.None);
            if (edResult.Status != SuiteStatus.Passed || edResult.SanitizedArtifactRef is not null)
                throw new InvalidOperationException("T-04 editor pass/cleanup check failed.");
            if (vwResult.Status != SuiteStatus.Failed || vwResult.SanitizedArtifactRef is null)
                throw new InvalidOperationException("T-04 viewer failure artifact check failed.");
            var logText = await File.ReadAllTextAsync(vwResult.SanitizedArtifactRef);
            if (logText.Contains("secret_jwt_token_123") || logText.Contains("hunter2"))
                throw new InvalidOperationException("T-04 artifact credential redaction failed.");
        }
        finally
        {
            if (Directory.Exists(tempArtifacts)) Directory.Delete(tempArtifacts, recursive: true);
        }
    }

    private static async Task VerifyT06Async()
    {
        var runner = new GenerationRegressionRunner(new FakeRegenGenerator(), new OptimisticConcurrencyTarget());
        var projectA = new RevisionIdentity(new WorkspaceProject(Guid.NewGuid(), "crm"), Guid.NewGuid(), new string('c', 64));
        var report = await runner.AssertRegenerationAsync(
            new RegenerationCase(projectA, "crm.json", 42, "Lead.Amount:scale", new HashSet<string>(["src/Lead.g.cs"])),
            CancellationToken.None);
        if (!report.Passed || report.Violations.Count > 0)
            throw new InvalidOperationException("T-06 regeneration custom preservation check failed.");

        var claimReport = await runner.RunConcurrentScenarioAsync(
            new ConcurrencyCase(projectA, "crm.json", 42, ConcurrentOperation.Claim, 8, TimeSpan.FromSeconds(5)),
            CancellationToken.None);
        if (claimReport.Committed != 1 || claimReport.Rejected != 7 || claimReport.SideEffects != 1 || claimReport.Violations.Count > 0)
            throw new InvalidOperationException("T-06 concurrent claim invariant check failed.");
    }

    private sealed class FakeRegenGenerator : IRegenerationWorkspaceGenerator
    {
        public Task<IReadOnlyList<RegressionFileEntry>> GenerateAsync(
            RevisionIdentity revision, string fixtureRef, string? mutationRef, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<RegressionFileEntry>>([
                new RegressionFileEntry("src/Lead.g.cs", RegenerationFileOwner.Generated, mutationRef ?? "decimal Amount"),
                new RegressionFileEntry("src/Custom/LeadRule.cs", RegenerationFileOwner.Custom, "// custom bytes unchanged"),
            ]);
    }
}
