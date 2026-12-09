using static BusinessForge.ModelGen.Parsing.CommandLineOptions;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// A deliberately small model-proof generator, not the production business compiler.
// No runtime reflection and no custom files are overwritten.
try
{
    var argsMap = ParseArgs(args);
    var input = Required(argsMap, "input");
    var schemaPath = Required(argsMap, "schema");
    var validateOnly = argsMap.TryGetValue("validate-only", out var validateFlag) && validateFlag == "true";
    if (argsMap.TryGetValue("validate-only", out validateFlag) && validateFlag is not ("true" or "false"))
        throw new ArgumentException("--validate-only must be true or false");
    if (!Directory.Exists(input)) throw new InvalidOperationException($"Schema directory does not exist: {input}");
    if (!File.Exists(schemaPath)) throw new InvalidOperationException($"Manifest schema does not exist: {schemaPath}");
    var files = Directory.GetFiles(input, "*.json").OrderBy(x => x, StringComparer.Ordinal).ToArray();
    if (files.Length == 0) throw new InvalidOperationException("No project manifests found");

    // NJsonSchema validates shape; BusinessForge checks cross-references.
    // All manifests are checked before creating any generated files.
    var schema = await NJsonSchema.JsonSchema.FromJsonAsync(File.ReadAllText(schemaPath));
    var seenValidationProjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var workflowContracts = new Dictionary<string, WorkflowContract>(StringComparer.Ordinal);
    var permissionMatrices = new Dictionary<string, PermissionMatrix>(StringComparer.Ordinal);
    var ruleContracts = new List<RuleContract>();
    var irSnapshots = new List<BusinessIrSnapshot>();
    foreach (var file in files)
    {
        var raw = File.ReadAllText(file);
        var errors = schema.Validate(raw);
        if (errors.Count > 0)
            throw new InvalidOperationException($"{Path.GetFileName(file)}: schema invalid: " +
                string.Join("; ", errors.Select(error => $"{error.Path}: {error.Kind}")));
        using var document = JsonDocument.Parse(raw);
        var contracts = BusinessManifestValidator.ValidateSemantics(document.RootElement, file, seenValidationProjects);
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
    }

    if ((argsMap.ContainsKey("flow-simulate") || argsMap.ContainsKey("workflow-preview") || argsMap.ContainsKey("permissions-preview") ||
         argsMap.ContainsKey("permission-role") || argsMap.ContainsKey("rules-preview") ||
         argsMap.ContainsKey("ir-preview") || argsMap.ContainsKey("ir-diff") || argsMap.ContainsKey("ef-preview") || argsMap.ContainsKey("plan-preview") || argsMap.ContainsKey("inspection-preview") || argsMap.ContainsKey("migration-review") || argsMap.ContainsKey("seed-preview")) && !validateOnly)
        throw new ArgumentException("Preview options require --validate-only true");
    if (argsMap.ContainsKey("state") && !argsMap.ContainsKey("workflow-preview"))
        throw new ArgumentException("--state requires --workflow-preview");
    if (argsMap.ContainsKey("permission-feature") || argsMap.ContainsKey("permission-action"))
    {
        if (!argsMap.ContainsKey("permission-role") ||
            !argsMap.ContainsKey("permission-feature") ||
            !argsMap.ContainsKey("permission-action"))
            throw new ArgumentException("--permission-role, --permission-feature and --permission-action must be provided together");
    }
    if (argsMap.TryGetValue("rules-preview", out var rulesPreviewFlag) && rulesPreviewFlag != "true")
        throw new ArgumentException("--rules-preview must be true");
    if (argsMap.TryGetValue("ir-preview", out var irPreviewFlag) && irPreviewFlag != "true")
        throw new ArgumentException("--ir-preview must be true");
    if ((argsMap.TryGetValue("ir-diff", out var previousInput) || argsMap.TryGetValue("migration-review", out previousInput)) && !Directory.Exists(previousInput))
        throw new InvalidOperationException($"Previous manifest directory does not exist: {previousInput}");
    if (argsMap.TryGetValue("ef-preview", out var efFlag) && efFlag != "true")
        throw new ArgumentException("--ef-preview must be true");
    if (argsMap.TryGetValue("inspection-preview", out var inspectionFlag) && inspectionFlag != "true")
        throw new ArgumentException("--inspection-preview must be true");
    if (new[] { "flow-simulate", "workflow-preview", "permissions-preview", "permission-role", "rules-preview", "ir-preview", "ir-diff", "ef-preview", "plan-preview", "inspection-preview", "migration-review", "seed-preview" }.Count(argsMap.ContainsKey) > 1)
        throw new ArgumentException("Choose only one preview operation");

    if (validateOnly)
    {
        if (argsMap.TryGetValue("flow-simulate", out var scenarioPath))
        {
            using var scenario = JsonDocument.Parse(File.ReadAllText(scenarioPath));
            var request = scenario.RootElement;
            var project = request.GetProperty("project").GetString();
            var flowId = request.GetProperty("flowId").GetString();
            var ir = irSnapshots.SingleOrDefault(s => s.Ir.ProjectId == project)?.Ir;
            var flow = ir?.BusinessFlows?.SingleOrDefault(f => f.Id == flowId)
                ?? throw new InvalidOperationException($"Unknown Flow: {project}/{flowId}");
            using var cancellation = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
            var result = FlowSimulator.Run(flow, request.GetProperty("inputs"),
                request.TryGetProperty("maxSteps", out var limit) ? limit.GetInt32() : 256, cancellation.Token,
                request.TryGetProperty("callableFixtures", out var fixtures) ? fixtures : default);
            Console.WriteLine(JsonSerializer.Serialize(result, ArchitectureProfileCatalog.JsonOptions));
        }
        else if (argsMap.TryGetValue("workflow-preview", out var workflowId))
        {
            var stateId = Required(argsMap, "state");
            if (!workflowContracts.TryGetValue(workflowId, out var workflow))
                throw new InvalidOperationException($"Unknown workflow: {workflowId}");
            var preview = WorkflowBinder.AllowedTransitions(workflow, stateId);
            Console.WriteLine(JsonSerializer.Serialize(preview, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            }));
        }
        else if (argsMap.TryGetValue("permissions-preview", out var roleKey))
        {
            if (!permissionMatrices.TryGetValue(roleKey, out var matrix))
                throw new InvalidOperationException($"Unknown permission role: {roleKey}");
            Console.WriteLine(JsonSerializer.Serialize(matrix, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            }));
        }
        else if (argsMap.TryGetValue("permission-role", out var policyRole))
        {
            var featureId = Required(argsMap, "permission-feature");
            var action = Required(argsMap, "permission-action");
            if (!permissionMatrices.TryGetValue(policyRole, out var matrix))
                throw new InvalidOperationException($"Unknown permission role: {policyRole}");
            var policy = PermissionBinder.GetRequiredPolicy(matrix, featureId, action);
            Console.WriteLine(JsonSerializer.Serialize(policy, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            }));
        }
        else if (argsMap.ContainsKey("rules-preview"))
        {
            Console.WriteLine(JsonSerializer.Serialize(ruleContracts
                .OrderBy(rule => rule.EntityId, StringComparer.Ordinal)
                .ThenBy(rule => rule.Id, StringComparer.Ordinal), new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            }));
        }
        else if (argsMap.TryGetValue("seed-preview", out var fixtureDirectory))
        {
            if (!Directory.Exists(fixtureDirectory))
                throw new InvalidOperationException($"Seed fixture directory does not exist: {fixtureDirectory}");

            var fixtureRoot = Path.GetFullPath(fixtureDirectory);
            var previews = new List<SeedFixturePreview>();
            foreach (var snapshot in irSnapshots)
            {
                var fixturePath = Path.Combine(fixtureRoot, snapshot.Ir.ProjectId + ".json");
                if (!File.Exists(fixturePath))
                    throw new InvalidOperationException($"Seed fixture file not found: {fixturePath}");

                using var fixtureDocument = JsonDocument.Parse(File.ReadAllText(fixturePath));
                previews.Add(SeedFixtureEmitter.Compile(snapshot.Ir, fixtureDocument.RootElement));
            }

            Console.WriteLine(JsonSerializer.Serialize(previews, ArchitectureProfileCatalog.JsonOptions));
        }
        else if (argsMap.ContainsKey("inspection-preview"))
        {
            Console.WriteLine(JsonSerializer.Serialize(irSnapshots.Select(BusinessInspectionEmitter.Emit),
                ArchitectureProfileCatalog.JsonOptions));
        }
        else if (argsMap.TryGetValue("plan-preview", out var profilePath))
        {
            var profile = ArchitectureProfileCatalog.Resolve(File.ReadAllText(profilePath));
            Console.WriteLine(JsonSerializer.Serialize(irSnapshots.Select(snapshot => GenerationPlanCompiler.Compile(snapshot, profile)),
                ArchitectureProfileCatalog.JsonOptions));
        }
        else if (argsMap.ContainsKey("ef-preview"))
        {
            Console.WriteLine(JsonSerializer.Serialize(irSnapshots.Select(snapshot => EfModelEmitter.Emit(snapshot.Ir)),
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        }
        else if (argsMap.ContainsKey("ir-preview"))
        {
            Console.WriteLine(JsonSerializer.Serialize(irSnapshots, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            }));
        }
        else if (argsMap.TryGetValue("ir-diff", out var previousDirectory) || argsMap.TryGetValue("migration-review", out previousDirectory))
        {
            var previousFiles = Directory.GetFiles(previousDirectory, "*.json")
                .OrderBy(path => path, StringComparer.Ordinal).ToArray();
            if (previousFiles.Length == 0)
                throw new InvalidOperationException("No previous project manifests found");
            var previousSeenProjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var previousByProject = new Dictionary<string, BusinessIrSnapshot>(StringComparer.Ordinal);
            foreach (var previousFile in previousFiles)
            {
                var raw = File.ReadAllText(previousFile);
                var errors = schema.Validate(raw);
                if (errors.Count > 0)
                    throw new InvalidOperationException($"{Path.GetFileName(previousFile)}: previous schema invalid: " +
                        string.Join("; ", errors.Select(error => $"{error.Path}: {error.Kind}")));
                using var previousDocument = JsonDocument.Parse(raw);
                var contracts = BusinessManifestValidator.ValidateSemantics(
                    previousDocument.RootElement, previousFile, previousSeenProjects);
                var snapshot = BusinessIrCompiler.Compile(previousDocument.RootElement, contracts);
                previousByProject.Add(snapshot.Ir.ProjectId, snapshot);
            }

            if (argsMap.ContainsKey("migration-review"))
            {
                var reviews = irSnapshots.Select(current => MigrationRiskClassifier.Review(
                    previousByProject.TryGetValue(current.Ir.ProjectId, out var previous) ? previous :
                        throw new InvalidOperationException($"Previous revision missing project: {current.Ir.ProjectId}"), current));
                Console.WriteLine(JsonSerializer.Serialize(reviews, ArchitectureProfileCatalog.JsonOptions));
                return;
            }

            var previews = irSnapshots.Select(current =>
            {
                if (!previousByProject.TryGetValue(current.Ir.ProjectId, out var previous))
                    throw new InvalidOperationException($"Previous revision missing project: {current.Ir.ProjectId}");
                return new BusinessIrDiffPreview(
                    current.Ir.ProjectId,
                    previous.Digest,
                    current.Digest,
                    RevisionDiffer.Compare(previous.Ir, current.Ir));
            }).ToArray();
            Console.WriteLine(JsonSerializer.Serialize(previews, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            }));
        }
        else
        {
            Console.WriteLine($"Validated {files.Length} project manifest(s); no files generated.");
        }
        return;
    }

    var csharpDir = Required(argsMap, "csharp");
    var typescriptDir = Required(argsMap, "typescript");
    Directory.CreateDirectory(csharpDir);
    Directory.CreateDirectory(typescriptDir);
    var seenProjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (var file in files)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        var root = doc.RootElement;
        if (GetString(root, "schemaVersion") != "1.0") throw new InvalidOperationException($"Unsupported schemaVersion in {file}");
        var project = RequireIdentifier(GetString(root, "project"));
        if (!seenProjects.Add(project)) throw new InvalidOperationException($"Duplicate project: {project}");
        var prefix = Pascal(project);
        var types = ReadArray(root, "types");
        var entities = ReadArray(root, "entities");
        var relationships = ReadArray(root, "relationships");
        var navigationProperties = BuildNavigationProperties(entities, relationships);
        var definitions = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var definition in types)
        {
            var name = RequireIdentifier(GetString(definition, "name"));
            if (!definitions.TryAdd(name, definition))
                throw new InvalidOperationException($"Duplicate custom type: {name}");
        }

        var symbols = new Dictionary<string, JsonElement>(definitions, StringComparer.Ordinal);
        foreach (var entity in entities)
        {
            var entityName = RequireIdentifier(GetString(entity, "name"));
            if (!symbols.TryAdd(entityName, entity))
                throw new InvalidOperationException($"Duplicate entity/type: {entityName}");
        }

        var statusContracts = types.ToDictionary(
            type => GetString(type, "name"),
            type => StatusRepresentationEmitter.Bind(type, symbols),
            StringComparer.Ordinal);
        var cs = new StringBuilder("// <auto-generated> BusinessForge.ModelGen — do not edit. </auto-generated>\n#nullable enable\nnamespace BusinessForge.Generated.Models;\n\n");
        var ts = new StringBuilder("// <auto-generated> BusinessForge.ModelGen — do not edit. </auto-generated>\n\n");
        foreach (var type in types.OrderBy(x => GetString(x, "name"), StringComparer.Ordinal))
        {
            var name = GetString(type, "name");
            var generatedName = prefix + name;
            var contract = statusContracts[name];
            cs.Append(StatusRepresentationEmitter.Emit(contract, "csharp", generatedName)).AppendLine();
            ts.Append(StatusRepresentationEmitter.Emit(contract, "typescript", generatedName)).AppendLine();
        }

        if (types.Length > 0) { cs.AppendLine(); ts.AppendLine(); }
        var seenEntities = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entity in entities.OrderBy(x => GetString(x, "name"), StringComparer.Ordinal))
        {
            var name = RequireIdentifier(GetString(entity, "name"));
            if (!seenEntities.Add(name) || definitions.ContainsKey(name)) throw new InvalidOperationException($"Duplicate entity/type: {name}");
            var outputName = prefix + name;
            cs.Append("public sealed partial class ").Append(outputName).Append("\n{\n");
            ts.Append("export interface ").Append(outputName).Append(" {\n");
            var fields = ReadArray(entity, "fields");
            var seenFields = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in fields)
            {
                var fieldName = RequireIdentifier(GetString(field, "name"));
                if (!seenFields.Add(fieldName)) throw new InvalidOperationException($"Duplicate field: {project}.{name}.{fieldName}");
                var fieldType = GetString(field, "type");
                var required = field.TryGetProperty("required", out var req) && req.GetBoolean();
                var csType = CsFieldType(fieldType, definitions, prefix);
                var tsType = TsFieldType(fieldType, definitions, prefix);
                var nullableSuffix = !required ? "?" : "";
                var defaultInitializer = required && csType == "string" ? " = string.Empty;" :
                    required && csType == "byte[]" ? " = System.Array.Empty<byte>();" : "";
                cs.Append("    public ").Append(csType).Append(nullableSuffix).Append(' ').Append(fieldName)
                  .Append(" { get; set; }").Append(defaultInitializer).Append('\n');
                ts.Append("  ").Append(fieldName).Append(required ? ": " : "?: ").Append(tsType)
                  .Append(required ? ";\n" : " | null;\n");
            }

            if (navigationProperties.TryGetValue(name, out var navigations))
            {
                foreach (var navigation in navigations.OrderBy(x => x.Name, StringComparer.Ordinal))
                {
                    var targetType = prefix + navigation.TargetEntity;
                    if (navigation.IsCollection)
                    {
                        cs.Append("    public System.Collections.Generic.ICollection<").Append(targetType).Append("> ")
                          .Append(navigation.Name).Append(" { get; set; } = new System.Collections.Generic.List<")
                          .Append(targetType).Append(">();\n");
                        ts.Append("  ").Append(navigation.Name).Append(": ").Append(targetType).Append("[];\n");
                    }
                    else
                    {
                        cs.Append("    public ").Append(targetType).Append(navigation.Required ? "" : "?").Append(' ')
                          .Append(navigation.Name).Append(" { get; set; }");
                        if (navigation.Required) cs.Append(" = null!;");
                        cs.Append('\n');
                        ts.Append("  ").Append(navigation.Name).Append(navigation.Required ? ": " : "?: ")
                          .Append(targetType).Append(navigation.Required ? ";\n" : " | null;\n");
                    }
                }
            }
            cs.Append("}\n\n");
            ts.Append("}\n\n");
        }
        WriteIfChanged(Path.Combine(csharpDir, prefix + ".g.cs"), cs.ToString());
        WriteIfChanged(Path.Combine(typescriptDir, project + ".generated.ts"), ts.ToString());
        Console.WriteLine($"Generated models for {project}: {entities.Length} entities, {types.Length} custom types");
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"BusinessForge.ModelGen: {ex.Message}");
    Environment.ExitCode = 1;
}

static string GetString(JsonElement obj, string name) => obj.GetProperty(name).GetString() ?? throw new InvalidOperationException($"Missing {name}");
static JsonElement[] ReadArray(JsonElement obj, string name) =>
    obj.TryGetProperty(name, out var value) ? value.EnumerateArray().ToArray() : [];
static string RequireIdentifier(string value)
{
    if (!Regex.IsMatch(value, @"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant) ||
        Keywords.Values.Contains(value))
        throw new InvalidOperationException($"Invalid C#/TypeScript identifier: '{value}'");
    return value;
}
static string Pascal(string value) => char.ToUpperInvariant(value[0]) + value[1..];
static string CsPrimitive(string type) => type switch
{
    "string" => "string", "uuid" => "System.Guid", "short" => "short", "int" => "int",
    "long" => "long", "byte" => "byte", "float" => "float", "double" => "double",
    "decimal" => "decimal", "bool" => "bool", "date" => "System.DateOnly",
    "time" => "System.TimeOnly", "datetime" => "System.DateTimeOffset", "binary" => "byte[]",
    _ => throw new InvalidOperationException("Unsupported primitive: " + type)
};
static string TsPrimitive(string type) => type switch
{
    "string" or "uuid" or "date" or "time" or "datetime" => "string",
    "short" or "int" or "long" or "byte" or "float" or "double" or "decimal" => "number",
    "bool" => "boolean", "binary" => "Uint8Array",
    _ => throw new InvalidOperationException("Unsupported primitive: " + type)
};

static Dictionary<string, List<NavigationProperty>> BuildNavigationProperties(
    JsonElement[] entities, JsonElement[] relationships)
{
    var result = entities.ToDictionary(
        entity => GetString(entity, "name"),
        _ => new List<NavigationProperty>(),
        StringComparer.Ordinal);

    foreach (var relationship in relationships)
    {
        var from = GetString(relationship, "from");
        var to = GetString(relationship, "to");
        var name = GetString(relationship, "name");
        var cardinality = GetString(relationship, "cardinality");
        var inverseName = relationship.TryGetProperty("inverseName", out var inverse)
            ? inverse.GetString()
            : null;
        var foreignKeyRequired = true;

        if (cardinality != "manyToMany")
        {
            var foreignKeyName = GetString(relationship, "foreignKey");
            var dependentName = cardinality == "manyToOne" ? from : to;
            var dependent = entities.Single(entity => GetString(entity, "name") == dependentName);
            var foreignKey = ReadArray(dependent, "fields")
                .Single(field => GetString(field, "name") == foreignKeyName);
            foreignKeyRequired = foreignKey.GetProperty("required").GetBoolean();
        }

        switch (cardinality)
        {
            case "oneToOne":
                result[from].Add(new NavigationProperty(name, to, false, false));
                if (!string.IsNullOrWhiteSpace(inverseName))
                    result[to].Add(new NavigationProperty(inverseName, from, false, foreignKeyRequired));
                break;
            case "oneToMany":
                result[from].Add(new NavigationProperty(name, to, true, true));
                if (!string.IsNullOrWhiteSpace(inverseName))
                    result[to].Add(new NavigationProperty(inverseName, from, false, foreignKeyRequired));
                break;
            case "manyToOne":
                result[from].Add(new NavigationProperty(name, to, false, foreignKeyRequired));
                if (!string.IsNullOrWhiteSpace(inverseName))
                    result[to].Add(new NavigationProperty(inverseName, from, true, true));
                break;
            case "manyToMany":
                result[from].Add(new NavigationProperty(name, to, true, true));
                if (!string.IsNullOrWhiteSpace(inverseName))
                    result[to].Add(new NavigationProperty(inverseName, from, true, true));
                break;
            default:
                throw new InvalidOperationException("Unsupported relationship cardinality: " + cardinality);
        }
    }

    return result;
}
static string CsFieldType(string type, Dictionary<string, JsonElement> definitions, string prefix)
{
    if (definitions.TryGetValue(type, out var definition))
        return GetString(definition, "kind") == "constants" ? "string" : prefix + type;
    return CsPrimitive(type);
}
static string TsFieldType(string type, Dictionary<string, JsonElement> definitions, string prefix) =>
    definitions.ContainsKey(type) ? prefix + type : TsPrimitive(type);
static void WriteIfChanged(string path, string content)
{
    if (File.Exists(path) && File.ReadAllText(path) == content) return;
    File.WriteAllText(path, content, new UTF8Encoding(false));
}
internal static class Keywords
{
internal static readonly HashSet<string> Values = new(StringComparer.Ordinal)
{
    "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while"
};
}

internal sealed record NavigationProperty(string Name, string TargetEntity, bool IsCollection, bool Required);
