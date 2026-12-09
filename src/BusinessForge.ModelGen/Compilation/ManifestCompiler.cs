
using System.Text.Json;
using NJsonSchema;
using NJsonSchema.Validation;

namespace BusinessForge.ModelGen.Compilation;

internal sealed class ManifestCompiler : IManifestCompiler
{
    public async Task<CompiledManifests> CompileAsync(string input, string schemaPath)
    {
        if (!Directory.Exists(input)) throw new InvalidOperationException($"Schema directory does not exist: {input}");
        if (!File.Exists(schemaPath)) throw new InvalidOperationException($"Manifest schema does not exist: {schemaPath}");
        var files = Directory.GetFiles(input, "*.json").OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (files.Length == 0) throw new InvalidOperationException("No project manifests found");

        // Validate the whole batch before the CLI can create any output.
        var schema = await JsonSchema.FromJsonAsync(File.ReadAllText(schemaPath));
        var seenValidationProjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var workflowContracts = new Dictionary<string, WorkflowContract>(StringComparer.Ordinal);
        var permissionMatrices = new Dictionary<string, PermissionMatrix>(StringComparer.Ordinal);
        var ruleContracts = new List<RuleContract>();
        var irSnapshots = new List<BusinessIrSnapshot>();
        var manifests = new List<ValidatedManifest>(files.Length);
        foreach (var file in files)
        {
            using var document = ReadValidated(File.ReadAllText(file), file, schema, "schema invalid");
            var contracts = Bind(document.RootElement, file, seenValidationProjects);
            foreach (var workflow in contracts.Workflows)
            {
                if (!workflowContracts.TryAdd(workflow.Id, workflow))
                    throw new InvalidOperationException($"Duplicate workflow id: {workflow.Id}");
            }
            foreach (var matrix in contracts.PermissionMatrices)
            {
                var key = $"{contracts.Project}.{matrix.RoleId}";
                if (!permissionMatrices.TryAdd(key, matrix))
                    throw new InvalidOperationException($"Duplicate permission role: {key}");
            }
            ruleContracts.AddRange(contracts.Rules);
            irSnapshots.Add(BusinessIrCompiler.Compile(document.RootElement, contracts));
            // Emit the same snapshot that was validated, rather than reopening a mutable file.
            manifests.Add(new(file, document.RootElement.Clone()));
        }
        return new(schema, manifests, workflowContracts, permissionMatrices, ruleContracts, irSnapshots);
    }

    public IReadOnlyDictionary<string, BusinessIrSnapshot> CompilePrevious(
        CompiledManifests current, string previousDirectory)
    {
        var previousFiles = Directory.GetFiles(previousDirectory, "*.json")
            .OrderBy(path => path, StringComparer.Ordinal).ToArray();
        if (previousFiles.Length == 0)
            throw new InvalidOperationException("No previous project manifests found");
        var previousSeenProjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var previousByProject = new Dictionary<string, BusinessIrSnapshot>(StringComparer.Ordinal);
        foreach (var previousFile in previousFiles)
        {
            using var document = ReadValidated(File.ReadAllText(previousFile), previousFile, current.Schema, "previous schema invalid");
            var contracts = Bind(document.RootElement, previousFile, previousSeenProjects);
            var snapshot = BusinessIrCompiler.Compile(document.RootElement, contracts);
            previousByProject.Add(snapshot.Ir.ProjectId, snapshot);
        }

        return previousByProject;
    }

    internal static ICollection<ValidationError> ValidateSchema(string raw, JsonSchema schema) => schema.Validate(raw);

    internal static ManifestSemanticContracts Bind(
        JsonElement root, string file, HashSet<string> seenProjects) =>
        BusinessManifestValidator.ValidateSemantics(root, file, seenProjects);

    private static JsonDocument ReadValidated(string raw, string file, JsonSchema schema, string diagnostic)
    {
        var errors = ValidateSchema(raw, schema);
        if (errors.Count > 0)
            throw new InvalidOperationException($"{Path.GetFileName(file)}: {diagnostic}: " +
                string.Join("; ", errors.Select(error => $"{error.Path}: {error.Kind}")));
        return JsonDocument.Parse(raw);
    }
}
