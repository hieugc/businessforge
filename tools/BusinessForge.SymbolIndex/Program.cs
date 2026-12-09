using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.SourceAnalysis;

namespace BusinessForge.SymbolIndex;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--verify")
        {
            await RunSelfVerificationAsync();
            Console.WriteLine("SymbolIndex V-01/V-03 verification passed.");
            return 0;
        }
        if (args.Length >= 4 && args[0] == "index")
        {
            var repoRoot = Path.GetFullPath(args[1]);
            var relDef = args[2];
            var projectId = args[3];
            var rev = new SourceRevision("local", new string('0', 40), new RevisionIdentity(new WorkspaceProject(Guid.NewGuid(), projectId), Guid.NewGuid(), new string('0', 64)));
            var indexer = new CSharpIndexer(repoRoot);
            var res = await indexer.IndexAsync(new SourceIndexRequest(rev.ManifestRevision.Project, rev, relDef), CancellationToken.None);
            if (res.Status != ContractStatus.Success || res.Value is null)
            {
                Console.Error.WriteLine(JsonSerializer.Serialize(res.Diagnostics));
                return 2;
            }
            var summary = new
            {
                res.Value.Partial,
                symbolCount = res.Value.Symbols.Count,
                edgeCount = res.Value.Calls.Count,
                generatedCount = res.Value.Symbols.Count(s => s.Declarations.Any(d => d.Ownership == SourceOwnership.Generated)),
                customCount = res.Value.Symbols.Count(s => s.Declarations.Any(d => d.Ownership == SourceOwnership.CustomOwned)),
            };
            Console.WriteLine(JsonSerializer.Serialize(summary));
            return 0;
        }
        if (args.Length >= 4 && args[0] == "graph")
        {
            return await RunGraphCommandAsync(args);
        }
        Console.WriteLine("BusinessForge.SymbolIndex: pass --verify, index <repoRoot> <relativeBuildDef> <projectId>, or graph <repoRoot> <relativeBuildDef> <manifestJson> [rootFeatureId].");
        return 0;
    }

    private static async Task<int> RunGraphCommandAsync(string[] args)
    {
        var repoRoot = Path.GetFullPath(args[1]);
        var relDef = args[2];
        var manifestPath = Path.GetFullPath(args[3]);
        var rootFeatureId = args.Length >= 5 && !string.IsNullOrWhiteSpace(args[4]) ? args[4] : null;
        if (!File.Exists(manifestPath))
        {
            Console.Error.WriteLine(JsonSerializer.Serialize(new[] { new ContractDiagnostic("MANIFEST_NOT_FOUND", "Manifest JSON file was not found.", args[3]) }));
            return 2;
        }
        var manifestBytes = await File.ReadAllBytesAsync(manifestPath);
        using var doc = JsonDocument.Parse(manifestBytes);
        var payload = doc.RootElement.Clone();
        var projectId = payload.TryGetProperty("project", out var prop) && prop.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(prop.GetString())
            ? prop.GetString()!.Trim()
            : "businessforge";
        var manifestSha = Convert.ToHexStringLower(SHA256.HashData(manifestBytes));
        var wsProject = new WorkspaceProject(Guid.NewGuid(), projectId);
        var rev = new SourceRevision("local", new string('0', 40), new RevisionIdentity(wsProject, Guid.NewGuid(), manifestSha));

        var indexer = new CSharpIndexer(repoRoot);
        var idxRes = await indexer.IndexAsync(new SourceIndexRequest(wsProject, rev, relDef), CancellationToken.None);
        if (idxRes.Status != ContractStatus.Success || idxRes.Value is null)
        {
            Console.Error.WriteLine(JsonSerializer.Serialize(idxRes.Diagnostics));
            return 2;
        }

        var irInput = new PinnedAnalysisInput(rev, Path.GetFileName(manifestPath), manifestSha, payload);
        var builder = new BusinessGraphBuilder();
        var mergeRes = await builder.MergeAsync(new MergeBusinessGraphRequest(wsProject, rev, irInput, null, idxRes.Value, null, []), CancellationToken.None);
        if (mergeRes.Status != ContractStatus.Success || mergeRes.Value is null)
        {
            Console.Error.WriteLine(JsonSerializer.Serialize(mergeRes.Diagnostics));
            return 2;
        }

        GraphSlice? slice = null;
        if (rootFeatureId is not null)
        {
            var sliceRes = await builder.GetSliceAsync(new GraphSliceRequest(wsProject, rev, rootFeatureId, GraphDirection.Outbound, 2, 200), CancellationToken.None);
            if (sliceRes.Status != ContractStatus.Success || sliceRes.Value is null)
            {
                Console.Error.WriteLine(JsonSerializer.Serialize(sliceRes.Diagnostics));
                return 2;
            }
            slice = sliceRes.Value;
        }

        var graph = mergeRes.Value;
        var summary = new
        {
            partial = graph.Partial,
            missingInputs = graph.MissingInputs,
            nodeCount = graph.Nodes.Count,
            edgeCount = graph.Edges.Count,
            sliceEdgeCount = slice?.Edges.Count ?? 0,
            nodes = slice?.Nodes ?? graph.Nodes,
            edges = slice?.Edges ?? graph.Edges,
        };
        Console.WriteLine(JsonSerializer.Serialize(summary));
        return 0;
    }

    private static async Task RunSelfVerificationAsync()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bf-symbolindex-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            var projDir = Path.Combine(tempRoot, "SampleApp");
            var genDir = Path.Combine(projDir, "Generated");
            Directory.CreateDirectory(genDir);
            File.WriteAllText(Path.Combine(projDir, "SampleApp.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");
            File.WriteAllText(Path.Combine(projDir, "MissingCheck.slnx"), "<Solution><Project Path=\"SampleApp/SampleApp.csproj\" /><Project Path=\"MissingApp/MissingApp.csproj\" /></Solution>");
            File.WriteAllText(Path.Combine(tempRoot, "MissingCheck.slnx"), "<Solution><Project Path=\"SampleApp/SampleApp.csproj\" /><Project Path=\"MissingApp/MissingApp.csproj\" /></Solution>");
            File.WriteAllText(Path.Combine(tempRoot, "Valid.slnx"), "<Solution><Project Path=\"SampleApp\\SampleApp.csproj\" /></Solution>");

            File.WriteAllText(Path.Combine(genDir, "Lead.g.cs"), """
                // <auto-generated />
                namespace SampleApp;
                public class GeneratedLeadHandler
                {
                    [BusinessFeature("CRM.LEADS.ASSIGN")]
                    public void Handle(Guid leadId) { }
                }
                """);

            File.WriteAllText(Path.Combine(projDir, "LeadService.cs"), """
                namespace SampleApp;
                public class LeadService
                {
                    public void Qualify(Guid id) { }
                    public void Qualify(Guid id, string reason) { }
                    public void Duplicate(Guid id) { }
                    public void RunAssign() { Handle(Guid.Empty); Qualify(Guid.Empty, "ok"); Duplicate(Guid.Empty); MissingCallee(); }
                }
                public class AuxService
                {
                    public void Duplicate(Guid id) { }
                }
                """);

            var wsId = Guid.NewGuid();
            var projectCrm = new WorkspaceProject(wsId, "crm");
            var sha = new string('a', 64);
            var rev = new SourceRevision("repo-1", new string('1', 40), new RevisionIdentity(projectCrm, Guid.NewGuid(), sha));
            var indexer = new CSharpIndexer(tempRoot);

            var validIndex1 = await indexer.IndexAsync(new SourceIndexRequest(projectCrm, rev, "Valid.slnx"), CancellationToken.None);
            var validIndex2 = await indexer.IndexAsync(new SourceIndexRequest(projectCrm, rev, "Valid.slnx"), CancellationToken.None);
            if (validIndex1.Status != ContractStatus.Success || validIndex1.Value is null)
                throw new InvalidOperationException("V-01 valid index failed.");

            var qualifyOverloads = validIndex1.Value.Symbols.Where(s => s.CanonicalSignature.Contains("Qualify(")).ToList();
            if (qualifyOverloads.Count != 2 || qualifyOverloads[0].Id == qualifyOverloads[1].Id)
                throw new InvalidOperationException("V-01 overload distinction failed.");

            var qualifyCall = validIndex1.Value.Calls.SingleOrDefault(c => c.ToId is not null && c.ToId.Contains("Qualify(Guid, string)"));
            if (qualifyCall is null || qualifyCall.Resolution != SymbolResolution.Resolved)
                throw new InvalidOperationException("V-01 arity-based overload resolution failed.");

            var dupCall = validIndex1.Value.Calls.SingleOrDefault(c => c.ToId is not null && c.ToId.Contains("Duplicate("));
            if (dupCall is null || dupCall.Resolution != SymbolResolution.Ambiguous)
                throw new InvalidOperationException("V-01 same-arity ambiguous call check failed.");

            if (!validIndex1.Value.Partial || !validIndex1.Value.Diagnostics.Any(d => d.Code == "UNRESOLVED_CALL"))
                throw new InvalidOperationException("V-01 unresolved call diagnostic check failed.");

            var genOwner = validIndex1.Value.Symbols.Single(s => s.CanonicalSignature.Contains("GeneratedLeadHandler.Handle"))
                .Declarations[0].Ownership;
            var customOwner = qualifyOverloads[0].Declarations[0].Ownership;
            if (genOwner != SourceOwnership.Generated || customOwner != SourceOwnership.CustomOwned)
                throw new InvalidOperationException("V-01 ownership separation failed.");

            if (JsonSerializer.Serialize(validIndex1.Value) != JsonSerializer.Serialize(validIndex2.Value))
                throw new InvalidOperationException("V-01 determinism check failed.");

            var missingIndex = await indexer.IndexAsync(new SourceIndexRequest(projectCrm, rev, "MissingCheck.slnx"), CancellationToken.None);
            if (!missingIndex.Value!.Partial || !missingIndex.Diagnostics.Any(d => d.Code == "MISSING_PROJECT"))
                throw new InvalidOperationException("V-01 missing project diagnostic check failed.");

            // V-03 verification: AssignLead wiring, multi-project isolation, and revision mismatch rejection
            var irJson = JsonSerializer.SerializeToElement(new
            {
                entities = new[] { new { name = "Lead" }, new { name = "Contact" } },
                rules = new object[]
                {
                    new { id = "R-LEAD-1", entityId = "Lead", featureId = "CRM.LEADS.ASSIGN", errorCode = "LEAD_REQUIRED" },
                    new { id = "R-CONTACT-1", entityId = "Contact", errorCode = "CONTACT_DOMAIN" },
                },
                features = new[]
                {
                    new
                    {
                        id = "CRM.LEADS.ASSIGN",
                        name = "AssignLead",
                        entityId = "Lead",
                        steps = new[] { "validate", "call-feature:EnsureLeadAssignable", "external-api:HRM", "save", "background:Notify" },
                    },
                },
            });
            var irInput = new PinnedAnalysisInput(rev, "ir-1", Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("{}"))), irJson);
            var builder = new BusinessGraphBuilder();
            var merged = await builder.MergeAsync(new MergeBusinessGraphRequest(projectCrm, rev, irInput, null, validIndex1.Value, null, []), CancellationToken.None);
            if (merged.Status != ContractStatus.Success || !merged.Value!.Partial)
                throw new InvalidOperationException("V-03 partial TS warning check failed.");

            var slice = await builder.GetSliceAsync(new GraphSliceRequest(projectCrm, rev, "CRM.LEADS.ASSIGN", GraphDirection.Outbound, 2, 50), CancellationToken.None);
            if (slice.Status != ContractStatus.Success || slice.Value!.Edges.Count < 4)
                throw new InvalidOperationException("V-03 AssignLead wiring check failed.");
            if (slice.Value.Edges.Any(e => e.ToId.EndsWith(":R-CONTACT-1", StringComparison.Ordinal)))
                throw new InvalidOperationException("V-03 scoped validate check failed.");
            if (!slice.Value.Edges.Any(e => e.Kind == "calls" && e.ToId == "crm::feature:EnsureLeadAssignable"))
                throw new InvalidOperationException("V-03 call-feature edge check failed.");

            var projectHrm = new WorkspaceProject(wsId, "hrm");
            var revHrm = new SourceRevision("repo-2", new string('2', 40), new RevisionIdentity(projectHrm, Guid.NewGuid(), sha));
            var hrmIndex = await indexer.IndexAsync(new SourceIndexRequest(projectHrm, revHrm, "Valid.slnx"), CancellationToken.None);
            var hrmMerged = await builder.MergeAsync(
                new MergeBusinessGraphRequest(projectHrm, revHrm, new PinnedAnalysisInput(revHrm, "ir-hrm", sha, irJson), null, hrmIndex.Value!, null, []),
                CancellationToken.None);
            if (merged.Value.Nodes.Any(c => hrmMerged.Value!.Nodes.Any(h => h.Id == c.Id)))
                throw new InvalidOperationException("V-03 project namespace isolation failed.");

            var wrongRev = rev with { CommitSha = new string('9', 40) };
            var mismatch = await builder.MergeAsync(
                new MergeBusinessGraphRequest(projectCrm, rev, irInput, null, validIndex1.Value with { Revision = wrongRev }, null, []),
                CancellationToken.None);
            if (mismatch.Status != ContractStatus.Conflict)
                throw new InvalidOperationException("V-03 revision mismatch fail-closed check failed.");
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }
}
