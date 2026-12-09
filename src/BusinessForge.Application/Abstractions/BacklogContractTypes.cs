namespace BusinessForge.Application.Abstractions;

/// <summary>The workspace is resolved by the caller from an authenticated scope.</summary>
public sealed record WorkspaceProject(Guid WorkspaceId, string ProjectId);

/// <summary>References the exact stored revision and its canonical manifest digest.</summary>
public sealed record RevisionIdentity(WorkspaceProject Project, Guid RevisionId, string ManifestSha256);

/// <summary>Operator-safe diagnostics; paths are relative to the input, never host paths.</summary>
public sealed record ContractDiagnostic(string Code, string Message, string? Path = null);

public enum ContractStatus
{
    Success,
    Rejected,
    Conflict,
    NotFound,
    Forbidden,
    Unavailable,
    Unsupported,
    Cancelled
}

/// <summary>A declaration shared by ports, not a transport error body or an executable adapter.</summary>
public sealed record ContractResult<T>(
    ContractStatus Status,
    T? Value,
    IReadOnlyList<ContractDiagnostic> Diagnostics);
