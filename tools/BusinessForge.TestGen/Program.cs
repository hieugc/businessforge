using System.Security.Cryptography;
using System.Text;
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
        if (args.Length >= 2 && args[0] == "emit-domain") return await RunEmitDomainAsync(args);
        if (args.Length >= 2 && args[0] == "verify-regen") return await RunVerifyRegenAsync(args[1]);
        if (args.Length >= 2 && args[0] == "emit-journeys") return await RunEmitJourneysAsync(args[1]);
        Console.WriteLine("BusinessForge.TestGen: pass --verify, emit-domain <manifestJson> [--framework xunit|nunit], verify-regen <manifestJson>, or emit-journeys <manifestJson>.");
        return 0;
    }

    private static async Task<int> RunEmitDomainAsync(string[] args)
    {
        if (!TryParseFramework(args, out var framework, out var frameworkName))
        {
            Console.Error.WriteLine("Invalid --framework value. Expected xunit or nunit.");
            return 2;
        }
        var (root, sha) = await LoadManifestAsync(args[1]);
        var bound = DomainTestEmitter.BindCases(ExtractCasesFromManifest(root), root, sha);
        if (bound.Status != ContractStatus.Success || bound.Value is null)
        {
            Console.Error.WriteLine(JsonSerializer.Serialize(bound.Diagnostics));
            return 2;
        }
        var emitted = DomainTestEmitter.Emit(bound.Value, framework);
        Console.WriteLine(JsonSerializer.Serialize(new { emitted.RelativePath, emitted.Sha256, mappingsCount = emitted.Mappings.Count, framework = frameworkName }));
        return 0;
    }

    private static async Task<int> RunVerifyRegenAsync(string manifestArg)
    {
        var manifestPath = Path.GetFullPath(manifestArg);
        var (root, sha) = await LoadManifestAsync(manifestPath);
        var projectId = GetString(root, "project") ?? "app";
        var bound = DomainTestEmitter.BindCases(ExtractCasesFromManifest(root), root, sha);
        if (bound.Status != ContractStatus.Success || bound.Value is null)
        {
            Console.WriteLine(JsonSerializer.Serialize(new { passed = false, domainSha256 = string.Empty, violationsCount = bound.Diagnostics.Count }));
            return 2;
        }
        var first = DomainTestEmitter.Emit(bound.Value, TestFrameworkKind.XUnit);
        var second = DomainTestEmitter.Emit(bound.Value, TestFrameworkKind.XUnit);
        var identical = first.Sha256 == second.Sha256 && first.SourceCode == second.SourceCode;
        var generator = new ManifestRegenerationGenerator(bound.Value, ExtractEntityPaths(root), ExtractCustomPaths(root, projectId));
        var runner = new GenerationRegressionRunner(generator, new OptimisticConcurrencyTarget());
        var rev = new RevisionIdentity(new WorkspaceProject(Guid.NewGuid(), projectId), Guid.NewGuid(), sha);
        var report = await runner.AssertRegenerationAsync(
            new RegenerationCase(rev, manifestPath, 42, "manifest-mutation", new HashSet<string>(StringComparer.Ordinal) { first.RelativePath }),
            CancellationToken.None);
        var passed = identical && report.Passed;
        Console.WriteLine(JsonSerializer.Serialize(new { passed, domainSha256 = first.Sha256, violationsCount = report.Violations.Count + (identical ? 0 : 1) }));
        return passed ? 0 : 2;
    }

    private static async Task<int> RunEmitJourneysAsync(string manifestArg)
    {
        var (root, sha) = await LoadManifestAsync(manifestArg);
        var projectId = GetString(root, "project") ?? "app";
        var (journeys, allowedByRole, deniedByRole) = BuildRoleJourneys(root, projectId, sha);
        var tempArtifacts = Path.Combine(Path.GetTempPath(), $"bf-journeys-{Guid.NewGuid():N}");
        try
        {
            var rev = new RevisionIdentity(new WorkspaceProject(Guid.NewGuid(), projectId), Guid.NewGuid(), sha);
            var fixture = new IsolatedJourneyFixture(new Uri("http://127.0.0.1:5071"));
            var sessions = new Dictionary<string, JourneySession>(StringComparer.Ordinal);
            foreach (var j in journeys)
            {
                var res = await fixture.ResetAsync(rev, Guid.NewGuid(), CancellationToken.None);
                if (res.Status != ContractStatus.Success || res.Value is null) return 2;
                sessions[j.Id] = res.Value;
            }
            if (sessions.Values.Select(s => s.IsolatedWorkspaceRef).Distinct(StringComparer.Ordinal).Count() != journeys.Count) return 2;

            var runner = new IsolatedJourneyRunner(tempArtifacts, (journey, _, step, _) =>
            {
                if (step.Action == JourneyAction.Click)
                {
                    if (deniedByRole.TryGetValue(journey.RoleId, out var denied) && denied.Contains(step.Target))
                        return Task.FromResult(new JourneyStepOutcome(false, "403 Forbidden", "Authorization: Bearer secret_jwt_token_123 \"password\": \"hunter2\""));
                    return Task.FromResult(new JourneyStepOutcome(true, step.Expected ?? "200 OK"));
                }
                if (step.Action == JourneyAction.AssertText)
                {
                    var ok = allowedByRole.TryGetValue(journey.RoleId, out var allow) && allow.Contains(step.Target);
                    return Task.FromResult(new JourneyStepOutcome(ok, ok ? step.Expected ?? "visible" : "403 Forbidden"));
                }
                return Task.FromResult(new JourneyStepOutcome(true, step.Expected ?? "ok"));
            });

            var isolatedVerified = journeys.Count > 0;
            foreach (var journey in journeys)
            {
                var result = await runner.RunAsync(journey, sessions[journey.Id], CancellationToken.None);
                if (journey.Id.EndsWith("-DENIED", StringComparison.Ordinal))
                {
                    if (result.Status != SuiteStatus.Failed || result.SanitizedArtifactRef is null) { isolatedVerified = false; continue; }
                    var logText = await File.ReadAllTextAsync(result.SanitizedArtifactRef);
                    if (logText.Contains("secret_jwt_token_123", StringComparison.Ordinal) || logText.Contains("hunter2", StringComparison.Ordinal))
                        isolatedVerified = false;
                }
                else if (result.Status != SuiteStatus.Passed || result.SanitizedArtifactRef is not null) isolatedVerified = false;
            }
            Console.WriteLine(JsonSerializer.Serialize(new { project = projectId, journeyCount = journeys.Count, isolatedVerified }));
            return isolatedVerified ? 0 : 2;
        }
        finally { if (Directory.Exists(tempArtifacts)) Directory.Delete(tempArtifacts, recursive: true); }
    }

    private static List<DomainCaseSpec> ExtractCasesFromManifest(JsonElement root)
    {
        var specs = new List<DomainCaseSpec>();
        var featureIds = GetArray(root, "features").Select(f => GetString(f, "id")).Where(id => !string.IsNullOrWhiteSpace(id)).Cast<string>().ToList();
        var firstFeature = featureIds.FirstOrDefault() ?? "DEFAULT.FEATURE";
        var featureSet = featureIds.ToHashSet(StringComparer.Ordinal);

        foreach (var rule in GetArray(root, "rules"))
        {
            var id = GetString(rule, "id");
            var entityId = GetString(rule, "entityId");
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(entityId)) continue;
            var errorCode = GetString(rule, "errorCode") ?? "RULE_CHECK";
            var featId = GetString(rule, "featureId") is { Length: > 0 } f && (featureSet.Count == 0 || featureSet.Contains(f)) ? f : firstFeature;
            var fieldId = GetString(rule, "fieldId") ?? string.Empty;
            var examples = GetArray(rule, "examples").ToList();
            if (examples.Count > 0)
            {
                for (var i = 0; i < examples.Count; i++)
                {
                    var valid = examples[i].TryGetProperty("expectedValid", out var ev) && ev.ValueKind == JsonValueKind.True;
                    var givenRaw = examples[i].TryGetProperty("given", out var gv) ? gv.Clone() : JsonSerializer.SerializeToElement<object?>(null);
                    specs.Add(new DomainCaseSpec($"{id}_EX_{i + 1}", entityId, featId, id, JsonSerializer.Serialize(new { fieldId, given = givenRaw }), "{}", valid ? "VALID" : errorCode, null, null));
                }
            }
            else specs.Add(new DomainCaseSpec(id, entityId, featId, id, "{}", "{}", errorCode, null, null));
        }

        foreach (var wf in GetArray(root, "workflows"))
        {
            var wfId = GetString(wf, "id");
            var entityId = GetString(wf, "entityId");
            if (string.IsNullOrWhiteSpace(wfId) || string.IsNullOrWhiteSpace(entityId)) continue;
            foreach (var tr in GetArray(wf, "transitions"))
            {
                var trId = GetString(tr, "id");
                var toState = GetString(tr, "toStateId");
                if (string.IsNullOrWhiteSpace(trId) || string.IsNullOrWhiteSpace(toState)) continue;
                var triggerId = GetString(tr, "triggerId");
                var featId = triggerId is { Length: > 0 } && (featureSet.Count == 0 || featureSet.Contains(triggerId)) ? triggerId : firstFeature;
                specs.Add(new DomainCaseSpec($"{wfId}_{trId}", entityId, featId, null, JsonSerializer.Serialize(new { state = GetString(tr, "fromStateId") ?? string.Empty }), JsonSerializer.Serialize(new { trigger = triggerId ?? trId }), null, toState, null));
            }
            foreach (var st in GetArray(wf, "states"))
            {
                if (!(st.TryGetProperty("terminal", out var term) && term.ValueKind == JsonValueKind.True) || GetString(st, "id") is not { Length: > 0 } stateId) continue;
                var termCode = GetString(st, "terminalErrorCode") ?? "TERMINAL_STATE";
                specs.Add(new DomainCaseSpec($"{wfId}_TERMINAL_{stateId}", entityId, firstFeature, null, JsonSerializer.Serialize(new { state = stateId, terminal = true }), "{}", termCode, null, null));
            }
        }

        if (specs.Count == 0)
        {
            foreach (var entity in GetArray(root, "entities"))
            {
                if (GetString(entity, "name") is not { Length: > 0 } entityName) continue;
                foreach (var field in GetArray(entity, "fields"))
                {
                    var fieldName = GetString(field, "name");
                    if (string.IsNullOrWhiteSpace(fieldName) || string.Equals(fieldName, "Id", StringComparison.Ordinal)) continue;
                    var isUnique = field.TryGetProperty("unique", out var uq) && uq.ValueKind == JsonValueKind.True;
                    var isRequired = field.TryGetProperty("required", out var rq) && rq.ValueKind == JsonValueKind.True;
                    if (!isUnique && !isRequired) continue;
                    var kind = isUnique ? "UNIQUE" : "REQUIRED";
                    specs.Add(new DomainCaseSpec($"{entityName.ToUpperInvariant()}_{fieldName.ToUpperInvariant()}_{kind}", entityName, firstFeature, null, JsonSerializer.Serialize(new { entity = entityName, field = fieldName, constraint = kind.ToLowerInvariant() }), "{}", kind, null, null));
                }
            }
        }
        return specs;
    }

    private static (List<BrowserJourney>, Dictionary<string, HashSet<string>>, Dictionary<string, HashSet<string>>)
        BuildRoleJourneys(JsonElement root, string projectId, string sha)
    {
        var roleParents = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var r in GetArray(root, "roles"))
        {
            if (GetString(r, "id") is not { Length: > 0 } roleId) continue;
            roleParents[roleId] = GetArray(r, "parents").Where(p => p.ValueKind == JsonValueKind.String).Select(p => p.GetString()!).ToList();
        }
        if (roleParents.Count == 0) { roleParents["Viewer"] = []; roleParents["Editor"] = ["Viewer"]; }

        var featuresById = new Dictionary<string, (string Name, string Method)>(StringComparer.Ordinal);
        foreach (var f in GetArray(root, "features"))
        {
            if (GetString(f, "id") is not { Length: > 0 } fid || GetString(f, "name") is not { Length: > 0 } fname) continue;
            var method = f.TryGetProperty("api", out var api) && api.ValueKind == JsonValueKind.Object ? GetString(api, "method") ?? "POST" : "POST";
            featuresById[fid] = (fname, method);
        }

        var directGrants = new Dictionary<string, List<(string FeatureId, string Action)>>(StringComparer.Ordinal);
        foreach (var g in GetArray(root, "grants"))
        {
            if (GetString(g, "roleId") is not { Length: > 0 } rId || GetString(g, "featureId") is not { Length: > 0 } fId) continue;
            directGrants.TryAdd(rId, []);
            directGrants[rId].Add((fId, GetString(g, "action") ?? "Execute"));
        }

        var allowedByRole = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var allWriteTargets = new HashSet<string>(StringComparer.Ordinal);
        var journeys = new List<BrowserJourney>();
        foreach (var roleId in roleParents.Keys.OrderBy(r => r, StringComparer.Ordinal))
        {
            var effective = ExpandRoleHierarchy(roleId, roleParents);
            var steps = new List<JourneyStep> { new("nav-root", JourneyAction.Navigate, $"/projects/{projectId}", null, "200") };
            var allowed = new HashSet<string>(StringComparer.Ordinal);
            var granted = effective.SelectMany(r => directGrants.TryGetValue(r, out var list) ? list : []).OrderBy(x => x.FeatureId, StringComparer.Ordinal).ToList();
            var idx = 0;
            foreach (var (fid, action) in granted)
            {
                if (!featuresById.TryGetValue(fid, out var meta)) continue;
                var isRead = string.Equals(meta.Method, "GET", StringComparison.OrdinalIgnoreCase) || string.Equals(action, "List", StringComparison.OrdinalIgnoreCase) || string.Equals(action, "Read", StringComparison.OrdinalIgnoreCase);
                var target = isRead ? $"list:{meta.Name}" : $"button:{meta.Name}";
                allowed.Add(target);
                if (!isRead) allWriteTargets.Add(target);
                steps.Add(new JourneyStep($"step-{++idx}", isRead ? JourneyAction.AssertText : JourneyAction.Click, target, null, isRead ? meta.Name : $"{meta.Name} succeeded"));
            }
            if (granted.Count == 0 && GetArray(root, "entities").FirstOrDefault() is { ValueKind: JsonValueKind.Object } firstEntity)
            {
                var entityName = GetString(firstEntity, "name") ?? "Entity";
                allowed.Add($"list:{entityName}");
                steps.Add(new JourneyStep("step-list", JourneyAction.AssertText, $"list:{entityName}", null, entityName));
                if (!string.Equals(roleId, "Viewer", StringComparison.OrdinalIgnoreCase))
                {
                    var writeTarget = $"button:Create{entityName}";
                    allowed.Add(writeTarget);
                    allWriteTargets.Add(writeTarget);
                    steps.Add(new JourneyStep("step-create", JourneyAction.Click, writeTarget, null, $"{entityName} created"));
                }
            }
            allowedByRole[roleId] = allowed;
            journeys.Add(new BrowserJourney($"J-{projectId.ToUpperInvariant()}-{roleId}", roleId, sha, TimeSpan.FromSeconds(10), steps));
        }

        var deniedByRole = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var roleId in roleParents.Keys.OrderBy(r => r, StringComparer.Ordinal))
        {
            var denied = allWriteTargets.Except(allowedByRole[roleId], StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
            deniedByRole[roleId] = denied;
            if (denied.Count > 0)
                journeys.Add(new BrowserJourney($"J-{projectId.ToUpperInvariant()}-{roleId}-DENIED", roleId, sha, TimeSpan.FromSeconds(10),
                    [new JourneyStep("step-denied", JourneyAction.Click, denied.OrderBy(t => t, StringComparer.Ordinal).First(), null, "403")]));
        }
        return (journeys, allowedByRole, deniedByRole);
    }

    private static HashSet<string> ExpandRoleHierarchy(string roleId, Dictionary<string, List<string>> roleParents)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>([roleId]);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (visited.Add(current) && roleParents.TryGetValue(current, out var parents))
                foreach (var parent in parents) queue.Enqueue(parent);
        }
        return visited;
    }

    private static List<string> ExtractCustomPaths(JsonElement root, string projectId)
    {
        var paths = GetArray(root, "methods").Select(m => GetString(m, "sourcePath")).Where(s => !string.IsNullOrWhiteSpace(s)).Cast<string>().ToList();
        if (paths.Count == 0) paths.Add($"src/Custom/{projectId}CustomExtensions.cs");
        return paths.Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).ToList();
    }

    private static List<string> ExtractEntityPaths(JsonElement root) =>
        GetArray(root, "entities").Select(e => GetString(e, "name")).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => $"src/Generated/{n}.g.cs").OrderBy(p => p, StringComparer.Ordinal).ToList();

    private static bool TryParseFramework(string[] args, out TestFrameworkKind framework, out string frameworkName)
    {
        framework = TestFrameworkKind.XUnit;
        frameworkName = "xunit";
        for (var i = 2; i < args.Length; i++)
        {
            string? raw = args[i] == "--framework" && i + 1 < args.Length ? args[++i]
                : args[i].StartsWith("--framework=", StringComparison.Ordinal) ? args[i]["--framework=".Length..] : null;
            if (string.Equals(raw, "xunit", StringComparison.OrdinalIgnoreCase)) { framework = TestFrameworkKind.XUnit; frameworkName = "xunit"; }
            else if (string.Equals(raw, "nunit", StringComparison.OrdinalIgnoreCase)) { framework = TestFrameworkKind.NUnit; frameworkName = "nunit"; }
            else return false;
        }
        return true;
    }

    private static async Task<(JsonElement Root, string Sha256)> LoadManifestAsync(string manifestArg)
    {
        var text = await File.ReadAllTextAsync(Path.GetFullPath(manifestArg));
        using var doc = JsonDocument.Parse(text);
        return (doc.RootElement.Clone(), Sha256Text(text));
    }

    private static IEnumerable<JsonElement> GetArray(JsonElement el, string prop) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(prop, out var arr) && arr.ValueKind == JsonValueKind.Array ? arr.EnumerateArray().ToArray() : [];

    private static string? GetString(JsonElement el, string prop) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static string Sha256Text(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private sealed class ManifestRegenerationGenerator(DomainTestPlan plan, IReadOnlyList<string> entityPaths, IReadOnlyList<string> customPaths) : IRegenerationWorkspaceGenerator
    {
        public Task<IReadOnlyList<RegressionFileEntry>> GenerateAsync(RevisionIdentity revision, string fixtureRef, string? mutationRef, CancellationToken cancellationToken)
        {
            var effectivePlan = mutationRef is null ? plan : plan with { RevisionSha = Sha256Text($"{plan.RevisionSha}:{mutationRef}") };
            var emitted = DomainTestEmitter.Emit(effectivePlan, TestFrameworkKind.XUnit);
            var entries = new List<RegressionFileEntry> { new(emitted.RelativePath, RegenerationFileOwner.Generated, emitted.SourceCode) };
            entries.AddRange(entityPaths.Select(p => new RegressionFileEntry(p, RegenerationFileOwner.Generated, $"// <auto-generated revision=\"{plan.RevisionSha}\" />\n")));
            entries.AddRange(customPaths.Select(p => new RegressionFileEntry(p, RegenerationFileOwner.Custom, $"// custom-owned {p}\n")));
            return Task.FromResult<IReadOnlyList<RegressionFileEntry>>(entries);
        }
    }

    private static Task VerifyT02Async()
    {
        var ir = JsonSerializer.SerializeToElement(new { project = "crm", entities = new[] { new { name = "Lead" } }, features = new[] { new { id = "CRM.LEADS.QUALIFY" } } });
        var rejected = DomainTestEmitter.BindCases([new DomainCaseSpec("CASE_NO_EXPECTED", "Lead", "CRM.LEADS.QUALIFY", null, "{}", "{}", null, null, null)], ir, new string('a', 64));
        if (rejected.Status != ContractStatus.Rejected || !rejected.Diagnostics.Any(d => d.Code == "MISSING_EXPECTED")) throw new InvalidOperationException("T-02 missing-expected rejection check failed.");
        var bound = DomainTestEmitter.BindCases([new DomainCaseSpec("LEAD_MIN_AMOUNT", "Lead", "CRM.LEADS.QUALIFY", "R-1", "{\"amount\":-5}", "{}", "MIN_AMOUNT", null, null)], ir, new string('a', 64));
        if (bound.Status != ContractStatus.Success || bound.Value is null) throw new InvalidOperationException("T-02 bind failed.");
        if (DomainTestEmitter.Emit(bound.Value, TestFrameworkKind.XUnit).Sha256 != DomainTestEmitter.Emit(bound.Value, TestFrameworkKind.XUnit).Sha256) throw new InvalidOperationException("T-02 deterministic emit failed.");
        return Task.CompletedTask;
    }

    private static async Task VerifyT04Async()
    {
        var tempArtifacts = Path.Combine(Path.GetTempPath(), $"bf-e2e-{Guid.NewGuid():N}");
        try
        {
            var revSha = new string('b', 64);
            var rev = new RevisionIdentity(new WorkspaceProject(Guid.NewGuid(), "crm"), Guid.NewGuid(), revSha);
            var createdRecords = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var fixture = new IsolatedJourneyFixture(new Uri("http://127.0.0.1:5071"));
            var editorSession = (await fixture.ResetAsync(rev, Guid.NewGuid(), CancellationToken.None)).Value!;
            var viewerSession = (await fixture.ResetAsync(rev, Guid.NewGuid(), CancellationToken.None)).Value!;
            if (editorSession.IsolatedWorkspaceRef == viewerSession.IsolatedWorkspaceRef) throw new InvalidOperationException("T-04 sessions must be isolated.");
            var runner = new IsolatedJourneyRunner(tempArtifacts, (journey, sess, step, _) =>
            {
                if (step.Action == JourneyAction.Click && step.Target == "button:CreateLead")
                {
                    if (journey.RoleId == "Viewer") return Task.FromResult(new JourneyStepOutcome(false, "403 Forbidden", "Authorization: Bearer secret_jwt_token_123 \"password\": \"hunter2\""));
                    createdRecords.TryAdd(sess.IsolatedWorkspaceRef, []); createdRecords[sess.IsolatedWorkspaceRef].Add("Lead#1");
                    return Task.FromResult(new JourneyStepOutcome(true, "Lead#1 created"));
                }
                var persisted = createdRecords.TryGetValue(sess.IsolatedWorkspaceRef, out var rows) && rows.Contains("Lead#1");
                return Task.FromResult(new JourneyStepOutcome(persisted, persisted ? "Lead#1" : "Missing"));
            });
            var edResult = await runner.RunAsync(new BrowserJourney("J-EDITOR", "Editor", revSha, TimeSpan.FromSeconds(10), [new("s1", JourneyAction.Click, "button:CreateLead", null, "Lead#1 created"), new("s2", JourneyAction.AssertText, "list:Leads", null, "Lead#1")]), editorSession, CancellationToken.None);
            var vwResult = await runner.RunAsync(new BrowserJourney("J-VIEWER", "Viewer", revSha, TimeSpan.FromSeconds(10), [new("s1", JourneyAction.Click, "button:CreateLead", null, "403")]), viewerSession, CancellationToken.None);
            if (edResult.Status != SuiteStatus.Passed || edResult.SanitizedArtifactRef is not null) throw new InvalidOperationException("T-04 editor pass/cleanup check failed.");
            if (vwResult.Status != SuiteStatus.Failed || vwResult.SanitizedArtifactRef is null) throw new InvalidOperationException("T-04 viewer failure artifact check failed.");
            var logText = await File.ReadAllTextAsync(vwResult.SanitizedArtifactRef);
            if (logText.Contains("secret_jwt_token_123") || logText.Contains("hunter2")) throw new InvalidOperationException("T-04 artifact credential redaction failed.");
        }
        finally { if (Directory.Exists(tempArtifacts)) Directory.Delete(tempArtifacts, recursive: true); }
    }

    private static async Task VerifyT06Async()
    {
        var runner = new GenerationRegressionRunner(new FakeRegenGenerator(), new OptimisticConcurrencyTarget());
        var projectA = new RevisionIdentity(new WorkspaceProject(Guid.NewGuid(), "crm"), Guid.NewGuid(), new string('c', 64));
        var report = await runner.AssertRegenerationAsync(new RegenerationCase(projectA, "crm.json", 42, "Lead.Amount:scale", new HashSet<string>(["src/Lead.g.cs"])), CancellationToken.None);
        if (!report.Passed || report.Violations.Count > 0) throw new InvalidOperationException("T-06 regeneration custom preservation check failed.");
        var claimReport = await runner.RunConcurrentScenarioAsync(new ConcurrencyCase(projectA, "crm.json", 42, ConcurrentOperation.Claim, 8, TimeSpan.FromSeconds(5)), CancellationToken.None);
        if (claimReport.Committed != 1 || claimReport.Rejected != 7 || claimReport.SideEffects != 1 || claimReport.Violations.Count > 0) throw new InvalidOperationException("T-06 concurrent claim invariant check failed.");
    }

    private sealed class FakeRegenGenerator : IRegenerationWorkspaceGenerator
    {
        public Task<IReadOnlyList<RegressionFileEntry>> GenerateAsync(RevisionIdentity revision, string fixtureRef, string? mutationRef, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<RegressionFileEntry>>([
                new RegressionFileEntry("src/Lead.g.cs", RegenerationFileOwner.Generated, mutationRef ?? "decimal Amount"),
                new RegressionFileEntry("src/Custom/LeadRule.cs", RegenerationFileOwner.Custom, "// custom bytes unchanged"),
            ]);
    }
}
