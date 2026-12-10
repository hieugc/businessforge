# Interface and Function Contract — BF-SPEC-PILOT-LIB-01

## Boundary declaration

| ID | Interface/type | Namespace/module | Owning layer | Proposed source file under output root | Status |
| --- | --- | --- | --- | --- | --- |
| `IF-LIB-01` | `IBookUseCases`, `BookScope`, `CreateBookInput`, `BookView` | `Library.Application.Books` | Application | `src/Library.Application/Books/IBookUseCases.cs` | PROPOSED |
| `IF-LIB-02` | `IBookStore` | `Library.Application.Books` | Application port | `src/Library.Application/Books/IBookStore.cs` | PROPOSED |
| `IF-LIB-03` | OpenAPI `CreateBookInput`, `BookView`, `BookProblem`; derived `BooksClient` | `frontend/src/generated/library-client.ts` | API contract and React boundary | `contracts/library.openapi.json` and generated client | PROPOSED |

```csharp
namespace Library.Application.Books;

public sealed record BookScope(Guid WorkspaceId, Guid ActorId, BookRole Role);
public enum BookRole { Viewer, Editor }
public sealed record CreateBookInput(string? Title);
public sealed record BookView(Guid Id, string Title);

public interface IBookUseCases
{
    Task<BookView> CreateAsync(BookScope scope, CreateBookInput input, CancellationToken cancellationToken);
    Task<BookView?> ReadAsync(BookScope scope, Guid id, CancellationToken cancellationToken);
}

public interface IBookStore
{
    Task InsertAsync(Domain.Books.Book book, CancellationToken cancellationToken);
    Task<Domain.Books.Book?> FindAsync(Guid workspaceId, Guid id, CancellationToken cancellationToken);
}
```

`Domain.Books.Book` denotes `Library.Domain.Books.Book`, an immutable state-bearing type with `Guid Id`, `Guid WorkspaceId` and validated `string Title`. Expected command failures use typed `BookPermissionException`, `BookValidationException` and `BookStoreUnavailableException` (Application contract), mapped as in [backend](backend-spec.md). `ReadAsync` returns null on a scope miss. HTTP JSON shape validation lives at the API boundary. Domain has no transport or persistence dependency. Browser signatures are generated from `IF-LIB-03` as `createBook(input: CreateBookInput, signal?: AbortSignal): Promise<BookView>` and `readBook(id: string, signal?: AbortSignal): Promise<BookView>`. JSON fields use camel case. Client errors expose the declared ProblemDetails code to the screen.

## Method inventory

| Method ID | Declaration | Caller | Implementation | Effects | Cancellation |
| --- | --- | --- | --- | --- | --- |
| `FN-LIB-01` | `IBookUseCases.CreateAsync` | `BookEndpoints.CreateAsync` after server authorization | `BookUseCases.CreateAsync` | Checks Editor, applies `R-LIB-02`, inserts exactly one row by `FN-LIB-03` on success | Pass request token. A cancel after commit may leave a row |
| `FN-LIB-02` | `IBookUseCases.ReadAsync` | `BookEndpoints.ReadAsync` | `BookUseCases.ReadAsync` | Checks Read grant, queries by trusted workspace and UUID, returns zero or one view | Pass request token |
| `FN-LIB-03` | `IBookStore.InsertAsync` | `FN-LIB-01` | `EfBookStore.InsertAsync` | Add one entity and await `SaveChangesAsync` in one transaction | Pass token to EF |
| `FN-LIB-04` | `IBookStore.FindAsync` | `FN-LIB-02` | `EfBookStore.FindAsync` | Scoped no-tracking SELECT | Pass token to EF |

## Function call graph

```mermaid
flowchart LR
    POST["BookEndpoints.CreateAsync"] --> CREATE["BookUseCases.CreateAsync"]
    CREATE --> TITLE["Book.Create"]
    CREATE --> INSERT["IBookStore.InsertAsync → EfBookStore.InsertAsync"]
    INSERT --> SAVE["LibraryDbContext.SaveChangesAsync"]
    GET["BookEndpoints.ReadAsync"] --> READ["BookUseCases.ReadAsync"]
    READ --> FIND["IBookStore.FindAsync → EfBookStore.FindAsync"]
    FIND --> SQL["LibraryDbContext.Books"]
```

All symbols in the example are proposed. See backend edge checks and `DB-LIB-01` effects.

## Dependency rules

| From | To | Allowed | Reason |
| --- | --- | --- | --- |
| API | Application | Yes | HTTP delegates to use cases |
| API composition | Infrastructure | Yes | `Program.cs` registers persistence through a composition extension |
| Application | Domain | Yes | Applies Book invariant |
| Domain | Infrastructure | No | Domain owns its invariant |
| Infrastructure | Application/Domain | Yes | Implements the inward persistence port |
| Frontend | `IF-LIB-03` over HTTP | Yes | No Studio runtime reference |

## Compile and contract checks

- Planned `dotnet build src/Library.Application/Library.Application.csproj --configuration Release --no-restore -nodeReuse:false` after locked restore from the verified ZIP root. Confirm project paths before execution and halt on material mismatch.
- Proposed `Program.cs` registers `IBookUseCases` to `BookUseCases` and `IBookStore` to `EfBookStore` as scoped with scoped `LibraryDbContext`, then maps authorization-protected endpoints. No runtime wiring was created.
- Contract checks in proposed standalone `tests/Library.Acceptance/Library.Acceptance.csproj`. Run `T-LIB-02` / `T-LIB-03` for expected negative effects and `T-LIB-01` for real call edges. See [test commands](test-spec.md).
