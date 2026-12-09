using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusinessForge.ModelGen.Execution.Contracts;
using NJsonSchema.CodeGeneration.CSharp;
using NSwag;
using NSwag.CodeGeneration.CSharp;
using NSwag.CodeGeneration.OperationNameGenerators;
using static BusinessForge.ModelGen.Validation.LanguageIdentifiers;

namespace BusinessForge.ModelGen.Execution.ExternalApi;

public sealed record ExternalClientSource(ExternalClientBinding Binding, string Method, string Path,
    string? IdempotencyHeader, string Source);

/// <summary>Emits one exact operation from an immutable, self-contained OpenAPI document.</summary>
public static class ExternalClientEmitter
{
    public static string Digest(JsonElement specification) => Convert.ToHexStringLower(SHA256.HashData(
        Encoding.UTF8.GetBytes(BusinessIrCompiler.CanonicalizeJson(specification.GetRawText()))));

    public static async Task<ExternalClientSource> EmitAsync(ExternalOperationRef operation, ApiSpecSnapshot spec,
        string targetNamespace, string clientName, CancellationToken cancellationToken = default)
    {
        foreach (var segment in targetNamespace.Split('.')) RequireIdentifier(segment);
        RequireIdentifier(clientName);
        var target = ExternalClientBinder.Resolve(operation, spec);
        var document = await OpenApiDocument.FromJsonAsync(spec.Specification.GetRawText(), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var resolved = document.Operations.Where(item => item.Operation.OperationId == operation.OperationId).ToArray();
        if (resolved.Length != 1 || resolved[0].Path != target.Path ||
            !string.Equals(resolved[0].Method, target.Method, StringComparison.OrdinalIgnoreCase))
            throw Invalid("EXTERNAL_OPERATION_MISMATCH", operation.OperationId);

        foreach (var (path, pathItem) in document.Paths.ToArray())
        {
            if (path != target.Path) document.Paths.Remove(path);
            else foreach (var method in pathItem.Keys.ToArray())
                if (!string.Equals(method, target.Method, StringComparison.OrdinalIgnoreCase)) pathItem.Remove(method);
        }

        var settings = new CSharpClientGeneratorSettings
        {
            ClassName = clientName,
            OperationNameGenerator = new SingleClientFromOperationIdOperationNameGenerator(),
            InjectHttpClient = true,
            DisposeHttpClient = false,
            UseBaseUrl = false,
            GenerateBaseUrlProperty = false,
            CSharpGeneratorSettings = { Namespace = targetNamespace, JsonLibrary = CSharpJsonLibrary.SystemTextJson }
        };
        var source = new CSharpClientGenerator(document, settings).GenerateFile();
        return new(target.Binding, target.Method, target.Path, target.IdempotencyHeader, source);
    }

    internal static InvalidOperationException Invalid(string code, string operationId) => new($"{code}: {operationId}");
}
