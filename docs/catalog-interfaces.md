# Catalog interfaces before implementation

This increment defines the application boundary only. It does not register
a fake service or redirect the existing generated routes. The next change
implements it and verifies the caller end to end before switching routes.

| Caller | Interface operation | Expected contract |
| --- | --- | --- |
| Control API list GET | `IWorkspaceCatalogReader<T>.ListAsync` | Resolve workspace/actor from the session; filter before total and paging. |
| Control API detail GET | `IWorkspaceCatalogReader<T>.GetAsync` | Return an authorized resource with its strong ETag, or a scope-safe not-found. |
| Control API create POST | `IWorkspaceCatalogWriter<TRecord,TCreate,TUpdate>.CreateAsync` | Use manifest-derived request/validation; create only with an explicit grant. |
| Control API edit PUT | `IWorkspaceCatalogWriter<TRecord,TCreate,TUpdate>.UpdateAsync` | Carry the route UUID and expected ETag separately; validate before an atomic update. |
| React Studio | Existing generated API client calls the Control API | No direct call to Infrastructure, EF, or an unimplemented service. |

Use the existing Business Definition as the source of DTOs and grants. The
generic ports intentionally do not repeat Template fields or depend on
GeneratedModels, EF Core, Npgsql or ASP.NET. Future Infrastructure owns the
adapters and persistence; Control API owns authenticated actor construction,
DI registration, and HTTP status mapping. Cancellation goes through every port.

Implement the PostgreSQL adapter only after both port and expected outcomes
are reviewed. Use real tests for workspace isolation, no implicit write,
validation without a write, and one-winner concurrency; then change generated
composition to call the interface. Do not add DELETE or any other operation
without a separately defined grant and contract.
