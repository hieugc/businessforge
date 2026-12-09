using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace BusinessForge.Engine.Generation;

/// <summary>
/// AR-03 adapter registrations and ownership verification for the starter GenerationPlan executor.
/// Replaces scripts/starter_adapter_registry.py.
/// </summary>
public static class StarterAdapterRegistry
{
    public sealed record StarterAdapters(
        Func<AdapterContext, Dictionary<string, object?>> Scaffold,
        Func<AdapterContext, Dictionary<string, object?>> Models,
        Func<AdapterContext, Dictionary<string, object?>> Database,
        Func<AdapterContext, Dictionary<string, object?>> Backend,
        Func<AdapterContext, Dictionary<string, object?>> Frontend,
        Func<AdapterContext, Dictionary<string, object?>> Inspection,
        Func<AdapterContext, Dictionary<string, object?>> Verify);

    public static List<(string StepId, Dictionary<string, object?> Result)> ExecuteStarterPlan(
        JsonObject plan,
        string workspace,
        JsonObject profile,
        string toolchain,
        StarterAdapters adapters,
        CancellationToken cancellationToken = default)
    {
        if (plan["profileId"]?.GetValue<string>() != profile["id"]?.GetValue<string>()
            || plan["profileVersion"]?.GetValue<string>() != profile["version"]?.GetValue<string>())
            throw new InvalidOperationException("Generation plan does not match the selected profile version");

        var expectedToolchainSha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(toolchain)));
        if (plan["toolchainDigest"]?.GetValue<string>() != expectedToolchainSha)
            throw new InvalidOperationException("Generation plan does not match the pinned toolchain");

        var sdks = toolchain.Split(';')
            .Where(s => s.StartsWith("dotnet-sdk:", StringComparison.Ordinal))
            .Select(s => s["dotnet-sdk:".Length..])
            .Where(s => s.Length > 0)
            .ToList();
        if (sdks.Count != 1)
            throw new InvalidOperationException("The pinned toolchain must select exactly one .NET SDK");

        var selectedSteps = ExecutionGraph.ValidateGenerationPlan(plan).ToHashSet(StringComparer.Ordinal);
        var root = Path.GetFullPath(workspace);
        var registrations = new Dictionary<string, (string AdapterId, string Version, Func<AdapterContext, Dictionary<string, object?>> Callback)>(StringComparer.Ordinal)
        {
            ["scaffold"] = ("dotnet-sdk-template", sdks[0], adapters.Scaffold),
            ["models"] = ("modelgen", "1.0.0", adapters.Models),
            ["database"] = ("ef-model-emitter", "1.0.0", adapters.Database),
            ["backend"] = ("minimal-api", "1.0.0", adapters.Backend),
            ["frontend"] = ("react", "1.0.0", adapters.Frontend),
            ["inspection"] = ("business-inspection-emitter", "1.0.0", adapters.Inspection),
            ["verify"] = ("release-verifier", "1.0.0", adapters.Verify),
        };

        var outputs = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var node in plan["outputs"] as JsonArray ?? [])
        {
            if (node is not JsonObject item) continue;
            if (item["owner"]?.GetValue<string>() != "Generated")
                throw new InvalidOperationException("A starter adapter may only claim generator-owned outputs");
            outputs[item["relativePath"]!.GetValue<string>()] = item;
        }

        foreach (var (rel, output) in outputs)
        {
            var owner = output["generatorId"]?.GetValue<string>();
            if (owner == "bootstrap")
            {
                if (output["required"]?.GetValue<bool>() == true && !File.Exists(ExecutionGraph.SafeWorkspacePath(root, rel)))
                    throw new InvalidOperationException($"Required bootstrap output is missing: {rel}");
            }
            else if (owner is null || !selectedSteps.Contains(owner))
            {
                throw new InvalidOperationException($"Declared output {rel} has no selected step");
            }
        }

        foreach (var node in plan["steps"] as JsonArray ?? [])
        {
            if (node is not JsonObject step) continue;
            var id = step["id"]!.GetValue<string>();
            var aid = step["adapterId"]?.GetValue<string>();
            var ver = step["adapterVersion"]?.GetValue<string>();
            if (!registrations.TryGetValue(id, out var reg) || reg.AdapterId != aid || reg.Version != ver)
                throw new InvalidOperationException($"Unavailable adapter {aid}@{ver} for step {id}");
            foreach (var r in step["outputRefs"] as JsonArray ?? [])
            {
                var rel = r!.GetValue<string>();
                if (!outputs.TryGetValue(rel, out var o) || o["generatorId"]?.GetValue<string>() != id)
                    throw new InvalidOperationException($"Step {id} does not own declared output {rel}");
            }
        }

        var registry = new AdapterRegistry();
        foreach (var (adapterId, version, callback) in registrations.Values)
        {
            registry.Register(adapterId, version, ctx =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = callback(ctx);
                cancellationToken.ThrowIfCancellationRequested();
                var stepId = ctx.Step["id"]!.GetValue<string>();
                var verifiedFiles = new List<object>();
                foreach (var (rel, output) in outputs.OrderBy(kv => kv.Key, StringComparer.Ordinal))
                {
                    if (output["generatorId"]?.GetValue<string>() != stepId) continue;
                    var path = ExecutionGraph.SafeWorkspacePath(ctx.Workspace, rel);
                    if (!File.Exists(path))
                    {
                        if (output["required"]?.GetValue<bool>() == true || ctx.DeclaredOutputs.Contains(rel))
                            throw new InvalidOperationException($"Adapter did not produce declared output: {rel}");
                        continue;
                    }
                    var bytes = File.ReadAllBytes(path);
                    verifiedFiles.Add(new
                    {
                        relativePath = rel,
                        sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)),
                        sizeBytes = bytes.Length
                    });
                }
                result["verifiedOutputs"] = verifiedFiles;
                return result;
            });
        }

        return new GenerationOrchestrator(registry)
            .Execute(plan, root)
            .Select(item => (item.StepId, (Dictionary<string, object?>)item.Result!))
            .ToList();
    }

    public static void VerifyStarterOwnership(JsonObject plan, string workspace, IEnumerable<string> carriedCustom)
    {
        var files = GenerationArtifacts.Inventory(workspace)["files"]!.AsObject().Select(kv => kv.Key).ToHashSet(StringComparer.Ordinal);
        if (File.Exists(Path.Combine(workspace, GenerationArtifacts.InventoryPath)))
            files.Add(GenerationArtifacts.InventoryPath);
        var declared = (plan["outputs"] as JsonArray ?? [])
            .Where(o => o?["owner"]?.GetValue<string>() == "Generated")
            .Select(o => o!["relativePath"]!.GetValue<string>())
            .ToHashSet(StringComparer.Ordinal);
        var carried = carriedCustom.ToHashSet(StringComparer.Ordinal);

        if (carried.Overlaps(declared))
            throw new InvalidOperationException("Custom carry-forward collides with generated output");
        foreach (var path in files)
        {
            if (declared.Contains(path)) continue;
            if (!carried.Contains(path) || !GenerationArtifacts.IsCustomSource(path))
                throw new InvalidOperationException($"Undeclared output in staged application: {path}");
        }
    }
}
