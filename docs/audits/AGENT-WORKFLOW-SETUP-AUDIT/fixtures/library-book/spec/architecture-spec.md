# Architecture and Ownership Specification — BF-SPEC-PILOT-LIB-01

## Placement and verification

- Target profile: `modular-monolith-clean-ddd-vslice` `1.0.0`, with generated .NET, React and PostgreSQL. The owning slice is `Books` in the standalone package. Source baseline and status are in [observations](OBSERVATIONS.md).
- Proposed output folders form the ownership map below. No repository paths are reserved. Verify runtime project references, source/namespace and package restrictions, and package inventory on the actual generated candidate before any app execution. See [test plan](test-spec.md).

## Actual project graph

The graph uses proposed Library project names. No MSBuild-evaluated Library project graph exists in this audit. The pinned profile declares the five-layer direction.

```mermaid
flowchart LR
    FE["Library React SPA"] -->|HTTP| API["Library.Api"]
    API --> APP["Library.Application"]
    API -->|Composition only| INFRA["Library.Infrastructure"]
    APP --> DOMAIN["Library.Domain"]
    INFRA --> APP
    INFRA --> DOMAIN
    INFRA -->|EF Core Npgsql| PG["Disposable PostgreSQL"]
```

## Dependency matrix

| From | To | Allowed | Planned evidence |
| --- | --- | --- | --- |
| React | API contract only | Yes | OpenAPI/client provenance, `T-LIB-01`, archive graph scan |
| API | Application | Yes | Accepted profile report plus MSBuild `-getItem:ProjectReference` per project |
| API | Infrastructure | Composition only | API references and analyzer report |
| Application | Domain | Yes | Application references and analyzer report |
| Infrastructure | Application and Domain | Yes | Infrastructure references and analyzer report |
| Domain | Other runtime layers | No | Domain project empty cross-layer references and forbidden-reference analyzer |
| Any standalone project | Studio or original checkout | No | Safe archive inventory/paths plus standalone locked restore and build |

## Ownership

| Proposed paths in standalone ZIP | Kind/owner | Generator or authority | Edit policy and proof |
| --- | --- | --- | --- |
| `contracts/library.openapi.json`, `src/*/Generated/**`, `frontend/src/generated/**` | Generated, compiler-owned | Versioned definition, typed IR, profile and approved binders | Verify inventory and deterministic regeneration. Change canonical inputs, preserve custom source |
| `src/Library.Domain/Books/**`, `src/Library.Application/Books/**`, `src/Library.Infrastructure/Books/**`, `src/Library.Api/Books/**`, `frontend/src/features/books/**` | Proposed generated Books slice | Existing binders are preferred if they match accepted contract | Verify actual generated/custom ownership before changing anything. No implementation tree is created by this SPEC |
| `src/Library.Infrastructure/Migrations/**` | Generated, independently reviewed | EF Core tooling | Review additive SQL against empty disposable fixture |
| `tests/Library.Acceptance/**` | Proposed acceptance fixture, reviewer-owned | Independent behavior in `BD-LIB-01` | Keep expected values and proof independent of generated implementation |
| Any allowed `Custom/**` | Custom-owned | Qualified extension contract | Preserve bytes. `CR-LIB-05` remains a separate case |

## Impact graph

| Node | Incoming | Outgoing | Proposed effects |
| --- | --- | --- | --- |
| `LibraryRoutes`, `BookCreatePage`, `BookDetailPage` | Browser create and reload | `OP-LIB-01`, `OP-LIB-02` | Form and data read surfaces |
| `BookEndpoints` | Trusted identity and client | `IF-LIB-01` | Authorize server side |
| `BookUseCases` | API | Domain Book and `IF-LIB-02` | Normalize, validate and save or query |
| `EfBookStore` | Application port | `LibraryDbContext`, `DB-LIB-01` | Single insert or scoped select |
| Worker export | Pinned project/revision/job/attempt | `generated-source.zip`, receipts | Existing candidate path only |

## Required checks

After separate authorization, capture the actual profile and toolchain SHA, project-reference graph, compiler/analyzer and source ownership reports, generated/custom inventory and candidate SHA. Confirm forbidden packages/references and all changes within reviewed reservation. Compare normalized inventories on two approved identical inputs. Source-only inspection is the current evidence level. The standalone candidate and every runtime check are `NotRun`.
