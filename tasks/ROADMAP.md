# BusinessForge — Roadmap (69 development tasks + 9 bootstrap tasks)

> Status is controlled by `python3 scripts/taskctl.py`; tasks default to TODO unless execution evidence exists.

| Phase | Focus | Tasks |
|---|---|---:|
| P0 | Foundation | 7 |
| P1 | Universal Business Schema | 8 |
| P2 | Database Generator | 5 |
| P3 | Backend Generator | 7 |
| P4 | Frontend Generator | 5 |
| P5 | Business Studio | 6 |
| P6 | Visualization | 5 |
| P7 | Test Engine | 6 |
| P8 | GitHub Integration | 7 |
| P9 | CLI, Demo, MCP and Release | 6 |
| EX | Execution Graph Extensions | 7 |
| BOOT | Bootstrap Operations | 9 |

## Detailed task register

### P0 — Foundation

| ID | Task | Acceptance |
|---|---|---|
| `F-01` | Khởi tạo solution .NET và React Studio | Implementation + tests + review |
| `F-02` | Pin version template và các package | Implementation + tests + review |
| `F-03` | Project registry, isolation và project settings | Implementation + tests + review |
| `F-04` | Workspace auth và role permissions | ASP.NET Core Identity/JWT + policy authorization + workspace isolation |
| `F-05` | Metadata DB và generation job registry | EF Core + Npgsql + migrations + job concurrency tests |
| `F-06` | CI, logging, worker runtime | BackgroundService + OpenTelemetry; Quartz only for recurring schedules |
| `F-07` | OSS-first architecture, repository and license decision | ADR + package/license matrix + migration plan |

### P1 — Universal Business Schema

| ID | Task | Acceptance |
|---|---|---|
| `B-01` | Parser DSL, schema validator và contract tests | NJsonSchema + Business Definition adapter + semantic validation |
| `B-02` | Entities, fields, datatypes, relationships | Implementation + tests + review |
| `B-03` | Status representations: enum/constants/struct/class/lookup | Implementation + tests + review |
| `B-04` | CRUD và feature input/output contracts | Implementation + tests + review |
| `B-05` | Workflow/transitions/errors | Implementation + tests + review |
| `B-06` | Roles/permissions/scopes | Implementation + tests + review |
| `B-07` | Field/database/business validators | FluentValidation + async rules + generated acceptance tests |
| `B-08` | IR, revisioning, stable IDs, typed diff | Implementation + tests + review |

### P2 — Database Generator

| ID | Task | Acceptance |
|---|---|---|
| `D-01` | IR to EF Core entity model | EF Core + Npgsql; no custom ORM |
| `D-02` | PK/FK/index/constraints generation | Implementation + tests + review |
| `D-03` | Schema diff và migrations | dotnet-ef migrations + custom safety/approval adapter |
| `D-04` | Seed data và demo fixtures | Implementation + tests + review |
| `D-05` | Migration safety/dry-run approval | Implementation + tests + review |

### P3 — Backend Generator

| ID | Task | Acceptance |
|---|---|---|
| `BE-01` | Clean Architecture project scaffolding | Reuse MIT template; normalize licensed AutoMapper/MediatR dependencies first |
| `BE-02` | CRUD commands/queries/DTOs/endpoints | ASP.NET Core + EF Core + DI handlers; OpenAPI contract |
| `BE-03` | Business action custom API/handler extension | Typed handlers via Microsoft DI; custom orchestration only |
| `BE-04` | Business validations và domain invariants | FluentValidation + explicit domain invariants |
| `BE-05` | Workflow to typed C# state transitions | Stateless adapter + typed triggers/guards |
| `BE-06` | Authorization and resource scope policies | Implementation + tests + review |
| `BE-07` | Incremental generation, custom code ownership | Implementation + tests + review |

### P4 — Frontend Generator

| ID | Task | Acceptance |
|---|---|---|
| `FE-01` | React template with routing and layouts | React/Vite + Refine evaluation/integration |
| `FE-02` | OpenAPI TypeScript client generation | NSwag CLI/MSBuild from OpenAPI |
| `FE-03` | CRUD List/Create/Edit/Detail templates | Refine resources/hooks/components + custom metadata adapter |
| `FE-04` | Role-based navigation and workflow actions | Implementation + tests + review |
| `FE-05` | Custom UI extensions, regenerate protection | Implementation + tests + review |

### P5 — Business Studio

| ID | Task | Acceptance |
|---|---|---|
| `ST-01` | Multi-project dashboard and repository binding | Implementation + tests + review |
| `ST-02` | Entity/field/relation graphical editor | Implementation + tests + review |
| `ST-03` | Feature and Business Rule editor | Implementation + tests + review |
| `ST-04` | API and validation designer | Implementation + tests + review |
| `ST-05` | Permissions and revision diff reviewer | Implementation + tests + review |
| `ST-06` | Code explorer and build/test result views | Implementation + tests + review |

### P6 — Visualization

| ID | Task | Acceptance |
|---|---|---|
| `V-01` | MSBuild/Roslyn C# symbol index | Roslyn symbols/source spans + custom business ID mapping |
| `V-02` | React/TypeScript source mapping | Implementation + tests + review |
| `V-03` | Unified business-to-code graph | Implementation + tests + review |
| `V-04` | React Flow, ERD, Mermaid sequence views | @xyflow/react canvas + custom business graph data |
| `V-05` | Click to source and impact analysis | Implementation + tests + review |

### P7 — Test Engine

| ID | Task | Acceptance |
|---|---|---|
| `T-01` | Rule Test Case Designer + simulation | Implementation + tests + review |
| `T-02` | Generate NUnit domain/unit tests | NUnit or xUnit; generated cases derive from business acceptance scenarios |
| `T-03` | Testcontainers PostgreSQL integration | Testcontainers for .NET + migration/tenant/job tests |
| `T-04` | Playwright end-to-end tests | Microsoft Playwright + generated journey tests |
| `T-05` | Test profile switching and quality gates | Implementation + tests + review |
| `T-06` | Regression, concurrency and regen tests | Implementation + tests + review |

### P8 — GitHub Integration

| ID | Task | Acceptance |
|---|---|---|
| `G-01` | GitHub App connections and scoped tokens | Implementation + tests + review |
| `G-02` | Project-to-repository mapping | Implementation + tests + review |
| `G-03` | Fetch main and generation job lock | Implementation + tests + review |
| `G-04` | Isolated snapshot generation from main | Implementation + tests + review |
| `G-05` | Generation ID, commit and audit metadata | Implementation + tests + review |
| `G-06` | Push main fast-forward only, conflict handling | Implementation + tests + review |
| `G-07` | Remote SHA verification/retry/status | Implementation + tests + review |

### P9 — CLI, Demo, MCP and Release

| ID | Task | Acceptance |
|---|---|---|
| `C-01` | CLI create/import multiple projects | Implementation + tests + review |
| `C-02` | CLI generate/diff/apply | Implementation + tests + review |
| `C-03` | CLI build and test | Implementation + tests + review |
| `C-04` | Aspire demo, seed and artifacts | Implementation + tests + review |
| `C-05` | MacbookLocal MCP adapter | Implementation + tests + review |
| `C-06` | Acceptance tests across CRM, Inventory, HRM and release | Implementation + tests + review |

### EX — Execution Graph Extensions

| ID | Task | Acceptance |
|---|---|---|
| `EX-01` | Reusable feature/method registry | Implementation + tests + review |
| `EX-02` | Execution graph DSL/dependency validation | Implementation + tests + review |
| `EX-03` | Async/await/parallel C# mapping | Implementation + tests + review |
| `EX-04` | Durable background jobs and scheduling | BackgroundService + Quartz schedules; DB job state remains domain-owned |
| `EX-05` | Typed external API client/resilience policies | NSwag clients + Microsoft.Extensions.Http.Resilience |
| `EX-06` | Custom handler/validator registry | Implementation + tests + review |
| `EX-07` | Outbox/idempotency/execution trace tests | Implementation + tests + review |

### Bootstrap status

| ID | Task | Status |
|---|---|---|
| `BOOT-01` | Clone reference repositories | DONE |
| `BOOT-02` | Create source workspace skeleton | DONE |
| `BOOT-03` | Link an existing external project | TODO |
| `BOOT-04` | Package task registry and roadmap | DONE |
| `BOOT-05` | Package documentation | DONE |
| `BOOT-06` | Model generator proof and MSBuild target (not production compiler) | DONE |
| `BOOT-07` | Implement task status CLI | DONE |
| `BOOT-08` | Initialize GitHub remote | DONE |
| `BOOT-09` | Push initial source to main | DONE |

## Update and inspect

```bash
bash scripts/task-status.sh summary
bash scripts/task-status.sh list --phase P1
bash scripts/task-status.sh set B-01 IN_PROGRESS
bash scripts/task-status.sh show B-01
```

Use DONE only after verifying dependencies and adding evidence; the CLI enforces declared dependencies when transitioning to DONE.
