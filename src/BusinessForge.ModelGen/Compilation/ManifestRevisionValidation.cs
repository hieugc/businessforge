using System.Text.Json;
using System.Text.RegularExpressions;
using BusinessForge.ModelGen.Validation;
using NJsonSchema;

namespace BusinessForge.ModelGen.Compilation;

public sealed record ManifestRevisionDiagnostic(string Code, string Path, string Message);

internal sealed record ManifestRevisionAnalysis(
    IReadOnlyList<PermissionMatrix> Permissions, IReadOnlyList<ManifestRevisionDiagnostic> Diagnostics,
    BusinessIrSnapshot? ExecutableSnapshot = null)
{
    internal static ManifestRevisionAnalysis Reject(params ManifestRevisionDiagnostic[] diagnostics) =>
        new([], diagnostics);
}

/// <summary>
/// Validates an existing project's draft using the canonical manifest compiler.
/// This does not generate, normalize, hash or save a revision.
/// </summary>
public static class ManifestRevisionValidation
{
    private const int MaxSnapshotCharacters = 4 * 1024 * 1024;
    private const string SchemaResource = "BusinessForge.ModelGen.ProjectManifestV1";
    private const string ValidationProject = "revision_validation";
    private static readonly Regex ProjectSlug = new("^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\\z",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Lazy<Task<JsonSchema>> EmbeddedSchema = new(LoadEmbeddedSchemaAsync);

    public static async Task<IReadOnlyList<ManifestRevisionDiagnostic>> ValidateAsync(
        string projectId, string canonicalSnapshot, CancellationToken cancellationToken = default) =>
        (await AnalyzeAsync(projectId, canonicalSnapshot, cancellationToken, validateUiFields: true)).Diagnostics;

    /// <summary>
    /// Resolves an exact, executable digest using the canonical compiler. Validation-only
    /// aliases are intentionally excluded because their IR does not carry the original identity.
    /// </summary>
    public static async Task<string?> ReadExecutableDigestAsync(
        string projectId, string canonicalSnapshot, CancellationToken cancellationToken = default) =>
        (await AnalyzeAsync(projectId, canonicalSnapshot, cancellationToken)).ExecutableSnapshot?.Digest;

    internal static async Task<ManifestRevisionAnalysis> AnalyzeAsync(
        string projectId, string canonicalSnapshot, CancellationToken cancellationToken, bool validateUiFields = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrEmpty(projectId) || !ProjectSlug.IsMatch(projectId))
            return ManifestRevisionAnalysis.Reject(new ManifestRevisionDiagnostic("MANIFEST_PROJECT_ID", "#/project", "The project ID is not a valid workspace slug."));
        if (string.IsNullOrWhiteSpace(canonicalSnapshot) || canonicalSnapshot.Length > MaxSnapshotCharacters)
            return ManifestRevisionAnalysis.Reject(new ManifestRevisionDiagnostic("MANIFEST_SIZE", "#", "Provide a nonempty manifest within the 4 MiB snapshot limit."));

        JsonDocument parsed;
        try
        {
            parsed = JsonDocument.Parse(canonicalSnapshot);
        }
        catch (JsonException)
        {
            return ManifestRevisionAnalysis.Reject(new ManifestRevisionDiagnostic("MANIFEST_JSON", "#", "The manifest must be valid JSON."));
        }

        using var literal = parsed;
        var root = literal.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            return ManifestRevisionAnalysis.Reject(new ManifestRevisionDiagnostic("MANIFEST_OBJECT", "#", "The manifest root must be a JSON object."));
        if (HasDuplicateProperty(root))
            return ManifestRevisionAnalysis.Reject(new ManifestRevisionDiagnostic("MANIFEST_DUPLICATE_PROPERTY", "#", "Manifest objects must not repeat property names."));
        if (!MatchesProject(root, projectId))
            return ManifestRevisionAnalysis.Reject(new ManifestRevisionDiagnostic("MANIFEST_PROJECT_MISMATCH", "#/project", "The manifest project must match the route project."));

        // A workspace slug is a persisted identity, not necessarily a legal generated type name.
        // Project an incompatible slug into the compiler ONLY for validation. Neither the view
        // nor its IR is emitted or saved, and this does not add starter generation support.
        var directCompilerIdentity = projectId[0] is >= 'a' and <= 'z' &&
            !projectId.Contains('-') && !LanguageIdentifiers.IsReserved(projectId);
        var compilerProject = directCompilerIdentity ? projectId : ValidationProject;
        var compilerInput = directCompilerIdentity ? canonicalSnapshot : ProjectValidationView(root, compilerProject);
        var schema = await EmbeddedSchema.Value.WaitAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var shapeErrors = ManifestCompiler.ValidateSchema(compilerInput, schema);
        if (shapeErrors.Count != 0)
        {
            return ManifestRevisionAnalysis.Reject(shapeErrors.OrderBy(error => error.Path, StringComparer.Ordinal)
                .ThenBy(error => error.Kind)
                .Take(50)
                .Select(error => new ManifestRevisionDiagnostic(
                    "MANIFEST_SCHEMA_" + error.Kind, string.IsNullOrEmpty(error.Path) ? "#" : error.Path,
                    "Manifest schema violation: " + error.Kind + "."))
                .ToArray());
        }

        BusinessIrSnapshot snapshot;
        try
        {
            using var projection = directCompilerIdentity ? null : JsonDocument.Parse(compilerInput);
            var compilerRoot = projection?.RootElement ?? root;
            var contracts = ManifestCompiler.Bind(compilerRoot, compilerProject + ".json",
                new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            snapshot = BusinessIrCompiler.Compile(compilerRoot, contracts);
        }
        catch (InvalidOperationException error)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var message = error.Message;
            if (!directCompilerIdentity && message.StartsWith(compilerProject, StringComparison.Ordinal) &&
                message.Length > compilerProject.Length && message[compilerProject.Length] is '.' or ':')
                message = projectId + message[compilerProject.Length..];
            return ManifestRevisionAnalysis.Reject(new ManifestRevisionDiagnostic("MANIFEST_SEMANTICS", "#", message));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (validateUiFields && snapshot.Ir.UiDesign is { } uiDesign)
        {
            var fieldDiagnostics = ValidateUiFieldReferences(uiDesign, snapshot.Ir.Entities, cancellationToken);
            if (fieldDiagnostics.Length > 0)
                return ManifestRevisionAnalysis.Reject(fieldDiagnostics);
        }
        return new ManifestRevisionAnalysis(snapshot.Ir.Permissions, [], directCompilerIdentity ? snapshot : null);
    }

    private static ManifestRevisionDiagnostic[] ValidateUiFieldReferences(
        JsonElement design, IReadOnlyList<EntityIr> entities, CancellationToken cancellationToken)
    {
        var resources = IndexUiReferences(entities, entity => entity.StableId, entity => entity.Name);
        var fieldsByResource = entities.ToDictionary(entity => entity.StableId,
            entity => IndexUiReferences(entity.Fields, field => field.StableId, field => field.Name),
            StringComparer.Ordinal);

        var diagnostics = new List<ManifestRevisionDiagnostic>();
        foreach (var collection in new[] { "formFields", "tableColumns" })
        {
            if (!design.TryGetProperty(collection, out var bindings) || bindings.ValueKind != JsonValueKind.Array)
                continue;

            var index = -1;
            foreach (var binding in bindings.EnumerateArray())
            {
                cancellationToken.ThrowIfCancellationRequested();
                index++;
                if (binding.ValueKind != JsonValueKind.Object)
                    continue;

                var path = $"#/uiDesign/{collection}/{index}";
                var matchingResources = resources[ReadReference(binding, "resourceId")];
                var resourceCount = matchingResources.Count();
                if (resourceCount != 1)
                {
                    diagnostics.Add(UiFieldReferenceDiagnostic(path + "/resourceId", "resource", resourceCount));
                }
                else
                {
                    var fields = fieldsByResource[matchingResources.First().StableId];
                    var fieldCount = fields[ReadReference(binding, "fieldKey")].Count();
                    if (fieldCount != 1)
                        diagnostics.Add(UiFieldReferenceDiagnostic(path + "/fieldKey", "field", fieldCount));
                }

                if (diagnostics.Count == 50)
                    return diagnostics.ToArray();
            }
        }
        return diagnostics.ToArray();
    }

    private static ILookup<string, T> IndexUiReferences<T>(
        IEnumerable<T> items, Func<T, string> stableId, Func<T, string> name) =>
        items.SelectMany(item => new[] { stableId(item), name(item) }.Distinct(StringComparer.Ordinal)
                .Select(key => (Key: key, Item: item)))
            .ToLookup(entry => entry.Key, entry => entry.Item, StringComparer.Ordinal);

    private static string ReadReference(JsonElement binding, string property) =>
        binding.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : string.Empty;

    private static ManifestRevisionDiagnostic UiFieldReferenceDiagnostic(string path, string target, int matches) =>
        matches == 0
            ? new("UI_DESIGN_FIELD_REFERENCE_MISSING", path,
                $"The bound {target} no longer exists. Check Entities or select a different {target} in App Designer.")
            : new("UI_DESIGN_FIELD_REFERENCE_AMBIGUOUS", path,
                $"The bound {target} matches multiple identifiers. Choose an unambiguous {target} in App Designer.");

    private static async Task<JsonSchema> LoadEmbeddedSchemaAsync()
    {
        using var schemaStream = typeof(ManifestRevisionValidation).Assembly.GetManifestResourceStream(SchemaResource)
            ?? throw new InvalidOperationException("The canonical manifest schema is not embedded.");
        using var reader = new StreamReader(schemaStream);
        return await JsonSchema.FromJsonAsync(await reader.ReadToEndAsync());
    }

    private static bool MatchesProject(JsonElement root, string projectId)
    {
        if (!root.TryGetProperty("project", out var identity) || identity.ValueKind != JsonValueKind.String)
            return false;
        try
        {
            return string.Equals(identity.GetString(), projectId, StringComparison.Ordinal);
        }
        catch (InvalidOperationException)
        {
            return false; // JSON with an undecodable escaped identity must not reach the compiler.
        }
    }

    private static bool HasDuplicateProperty(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            return value.EnumerateObject().Any(property => !names.Add(property.Name) || HasDuplicateProperty(property.Value));
        }
        return value.ValueKind == JsonValueKind.Array && value.EnumerateArray().Any(HasDuplicateProperty);
    }

    private static string ProjectValidationView(JsonElement root, string compilerProject)
    {
        using var bytes = new MemoryStream();
        using (var writer = new Utf8JsonWriter(bytes))
        {
            writer.WriteStartObject();
            foreach (var property in root.EnumerateObject())
            {
                if (property.NameEquals("project"))
                    writer.WriteString("project", compilerProject);
                else
                    property.WriteTo(writer);
            }
            writer.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(bytes.GetBuffer(), 0, checked((int)bytes.Length));
    }
}
