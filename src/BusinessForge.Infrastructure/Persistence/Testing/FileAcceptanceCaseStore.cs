using System.Text.Json;
using System.Text.RegularExpressions;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;

namespace BusinessForge.Infrastructure.Persistence.Testing;

/// <summary>Identity and IR digest read from a trusted, exact stored project revision.</summary>
public sealed record AcceptanceRevisionPin(RevisionIdentity Revision, string? IrDigest);

public interface IAcceptanceRevisionResolver
{
    Task<AcceptanceRevisionPin?> FindAsync(
        WorkspaceProject project, Guid revisionId, CancellationToken cancellationToken);
}

/// <summary>
/// Creates immutable, revision-scoped cases in a service-owned directory. Construct only with
/// the workspace resolved from authenticated context. The root must not be writable by tenants.
/// </summary>
public sealed partial class FileAcceptanceCaseStore(
    string rootDirectory,
    Guid authorizedWorkspaceId,
    IAcceptanceRevisionResolver revisions) : IAcceptanceCaseStore
{
    private const int MaxBytes = 64 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        MaxDepth = 24
    };
    private readonly string _root = Path.GetFullPath(rootDirectory);

    public async Task<ContractResult<VersionedAcceptanceCase>> SaveAsync(
        ScenarioDraft draft, RevisionIdentity expectedRevision, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var project = expectedRevision.Project;
        if (authorizedWorkspaceId == Guid.Empty || project.WorkspaceId != authorizedWorkspaceId)
            return Failure(ContractStatus.Forbidden, "CASE_WORKSPACE_FORBIDDEN", "Workspace does not match the authorized scope.");
        if (expectedRevision.RevisionId == Guid.Empty || !IsDigest(expectedRevision.ManifestSha256) ||
            !SafeProjectId().IsMatch(project.ProjectId) || project.ProjectId.EndsWith('-') || !SafeCaseId().IsMatch(draft.CaseId) ||
            !IsToken(draft.FeatureId) || !IsToken(draft.Profile) ||
            !IsUniqueList(draft.RuleIds) || !IsUniqueList(draft.FixtureRefs))
            return Failure(ContractStatus.Rejected, "INVALID_CASE_IDENTITY", "Case, revision or reference is invalid.");

        ScenarioDraft normalized;
        try
        {
            normalized = draft with
            {
                Given = Normalize(draft.Given),
                Input = Normalize(draft.Input),
                Expected = Normalize(draft.Expected),
                RuleIds = draft.RuleIds.ToArray(), // Rule/trace order is authored behavior.
                FixtureRefs = draft.FixtureRefs.Order(StringComparer.Ordinal).ToArray()
            };
        }
        catch (JsonException)
        {
            return Failure(ContractStatus.Rejected, "INVALID_CASE_JSON", "Case data is missing, ambiguous or exceeds limits.");
        }

        try
        {
            var pin = await revisions.FindAsync(project, expectedRevision.RevisionId, cancellationToken);
            if (pin is null)
                return Failure(ContractStatus.NotFound, "CASE_REVISION_NOT_FOUND", "The scoped project revision was not found.");
            if (pin.Revision.Project != project || pin.Revision.RevisionId != expectedRevision.RevisionId ||
                !IsDigest(pin.Revision.ManifestSha256) || pin.IrDigest is not { } irDigest || !IsDigest(irDigest))
                return Failure(ContractStatus.Unavailable, "CASE_REVISION_UNVERIFIED", "The exact stored revision could not be verified.");
            if (!string.Equals(pin.Revision.ManifestSha256, expectedRevision.ManifestSha256, StringComparison.OrdinalIgnoreCase))
                return Failure(ContractStatus.Conflict, "CASE_REVISION_DIGEST_CONFLICT", "The stored manifest digest differs.");

            var saved = new VersionedAcceptanceCase(normalized,
                pin.Revision with { ManifestSha256 = pin.Revision.ManifestSha256.ToLowerInvariant() },
                1, irDigest.ToLowerInvariant());
            var bytes = JsonSerializer.SerializeToUtf8Bytes(saved, JsonOptions);
            if (bytes.Length > MaxBytes)
                return Failure(ContractStatus.Rejected, "CASE_TOO_LARGE", "The stored case exceeds 64 KiB.");

            cancellationToken.ThrowIfCancellationRequested();
            var directory = Path.Combine(_root, project.WorkspaceId.ToString("N"), project.ProjectId,
                pin.Revision.RevisionId.ToString("N"));
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, draft.CaseId + ".json");
            var gatePath = path + ".lock";
            await using var gate = await AcquireAsync(gatePath, cancellationToken);
            if (gate is null)
                return Failure(ContractStatus.Unavailable, "CASE_STORE_BUSY", "The case store could not acquire its write lock.");
            if (File.Exists(path))
            {
                var existing = await ReadBoundedAsync(path, cancellationToken);
                return existing.AsSpan().SequenceEqual(bytes)
                    ? Success(saved)
                    : Failure(ContractStatus.Conflict, "CASE_ALREADY_EXISTS", "This revision already contains a different case with this ID.");
            }

            var temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    bufferSize: 4096, FileOptions.Asynchronous))
                {
                    await output.WriteAsync(bytes, cancellationToken);
                    await output.FlushAsync(cancellationToken);
                    output.Flush(flushToDisk: true);
                }
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temp, path, overwrite: false);
                return Success(saved);
            }
            finally
            {
                File.Delete(temp);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Failure(ContractStatus.Unavailable, "CASE_STORE_UNAVAILABLE", "The case storage operation failed.");
        }
    }

    private static async Task<FileStream?> AcquireAsync(string path, CancellationToken cancellationToken)
    {
        // Persistent lock name ensures independent processes coordinate on the same file.
        for (var attempt = 0; attempt < 80; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(25), cancellationToken);
            }
        }
        return null;
    }

    private static async Task<byte[]> ReadBoundedAsync(string path, CancellationToken cancellationToken)
    {
        await using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var bytes = new byte[MaxBytes + 1];
        var length = await input.ReadAtLeastAsync(bytes, bytes.Length, false, cancellationToken);
        if (length > MaxBytes)
            throw new IOException("Stored case exceeds configured limit.");
        return bytes[..length];
    }

    private static JsonElement Normalize(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Undefined || element.GetRawText().Length > MaxBytes)
            throw new JsonException("Missing or oversized case data.");
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { MaxDepth = 20 }))
            WriteCanonical(writer, element, 0);
        using var data = JsonDocument.Parse(buffer.ToArray());
        return data.RootElement.Clone();
    }

    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement element, int depth)
    {
        if (depth >= 20)
            throw new JsonException("Case data is nested too deeply.");
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                string? previous = null;
                foreach (var property in element.EnumerateObject().OrderBy(item => item.Name, StringComparer.Ordinal))
                {
                    if (property.Name == previous)
                        throw new JsonException("Duplicate object property.");
                    writer.WritePropertyName(property.Name);
                    WriteCanonical(writer, property.Value, depth + 1);
                    previous = property.Name;
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                    WriteCanonical(writer, item, depth + 1);
                writer.WriteEndArray();
                break;
            case JsonValueKind.Undefined:
                throw new JsonException("Expected valid JSON.");
            default:
                element.WriteTo(writer);
                break;
        }
    }

    private static bool IsDigest(string digest) => digest.Length == 64 && digest.All(Uri.IsHexDigit);
    private static bool IsToken(string token) => token.Length is > 0 and <= 128 && !string.IsNullOrWhiteSpace(token);
    private static bool IsUniqueList(IReadOnlyList<string> values) =>
        values.Count <= 256 && values.All(IsToken) && values.Distinct(StringComparer.Ordinal).Count() == values.Count;

    private static ContractResult<VersionedAcceptanceCase> Success(VersionedAcceptanceCase saved) =>
        new(ContractStatus.Success, saved, []);
    private static ContractResult<VersionedAcceptanceCase> Failure(ContractStatus status, string code, string message) =>
        new(status, null, [new(code, message)]);

    [GeneratedRegex("\\A[a-z0-9][a-z0-9-]{0,62}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex SafeProjectId();

    [GeneratedRegex("\\A[a-z0-9][a-z0-9_-]{0,63}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex SafeCaseId();
}
