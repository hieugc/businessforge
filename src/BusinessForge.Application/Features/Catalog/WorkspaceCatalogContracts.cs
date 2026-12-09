namespace BusinessForge.Application.Features.Catalog;

/// <summary>Resolved from a trusted authenticated session, never the request body.</summary>
public sealed record CatalogActor(Guid WorkspaceId, Guid UserId);

public sealed record CatalogPageRequest(int Page, int PageSize);
public sealed record CatalogPage<TRecord>(IReadOnlyList<TRecord> Items, long Total, int Page, int PageSize);
public sealed record CatalogResource<TRecord>(TRecord Value, string ETag);

public enum CatalogStatus
{
    Ok,
    Forbidden,
    NotFound,
    Invalid,
    PreconditionRequired,
    Conflict,
}

/// <summary>Expected domain outcomes. HTTP and EF exceptions are not part of the port.</summary>
public sealed record CatalogResult<T>(
    CatalogStatus Status,
    T? Value = default,
    IReadOnlyDictionary<string, string[]>? ValidationErrors = null);

/// <summary>Queries must apply workspace and actor scope before counting or paging.</summary>
public interface IWorkspaceCatalogReader<TRecord>
{
    Task<CatalogResult<CatalogPage<TRecord>>> ListAsync(
        CatalogActor actor, CatalogPageRequest request, CancellationToken cancellationToken);
    Task<CatalogResult<CatalogResource<TRecord>>> GetAsync(
        CatalogActor actor, Guid id, CancellationToken cancellationToken);
}

/// <summary>Only explicitly granted mutations are implemented; no implicit delete capability.</summary>
public interface IWorkspaceCatalogWriter<TRecord, in TCreate, in TUpdate>
{
    Task<CatalogResult<CatalogResource<TRecord>>> CreateAsync(
        CatalogActor actor, TCreate input, CancellationToken cancellationToken);
    Task<CatalogResult<CatalogResource<TRecord>>> UpdateAsync(
        CatalogActor actor, Guid id, string? expectedETag, TUpdate input, CancellationToken cancellationToken);
}
