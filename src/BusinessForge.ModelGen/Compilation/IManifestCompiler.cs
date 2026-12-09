using System.Text.Json;

namespace BusinessForge.ModelGen.Compilation;

internal interface IManifestCompiler
{
    Task<CompiledManifests> CompileAsync(string inputDirectory, string schemaPath);
    IReadOnlyDictionary<string, BusinessIrSnapshot> CompilePrevious(CompiledManifests current, string previousDirectory);
}

internal sealed record ValidatedManifest(string Path, JsonElement Root);

internal sealed record CompiledManifests(
    NJsonSchema.JsonSchema Schema,
    IReadOnlyList<ValidatedManifest> Manifests,
    IReadOnlyDictionary<string, WorkflowContract> Workflows,
    IReadOnlyDictionary<string, PermissionMatrix> Permissions,
    IReadOnlyList<RuleContract> Rules,
    IReadOnlyList<BusinessIrSnapshot> Snapshots);
