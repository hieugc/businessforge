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

[Tiến độ, thứ tự thi công và các điểm tích hợp](../docs/merlin/README.md)

## Detailed task register

### P0 — Foundation

| ID | Task | Acceptance |
|---|---|---|
| [F-01](../docs/merlin/tasks/F-01.md) | Khởi tạo solution .NET và React Studio | Implementation + tests + review |
| [F-02](../docs/merlin/tasks/F-02.md) | Pin version template và các package | Implementation + tests + review |
| [F-03](../docs/merlin/tasks/F-03.md) | Project registry, isolation và project settings | Implementation + tests + review |
| [F-04](../docs/merlin/tasks/F-04.md) | Workspace auth và role permissions | ASP.NET Core Identity/JWT + policy authorization + workspace isolation |
| [F-05](../docs/merlin/tasks/F-05.md) | Metadata DB và generation job registry | EF Core + Npgsql + migrations + job concurrency tests |
| [F-06](../docs/merlin/tasks/F-06.md) | CI, logging, worker runtime | BackgroundService + OpenTelemetry; Quartz only for recurring schedules |
| [F-07](../docs/merlin/tasks/F-07.md) | OSS-first architecture, repository and license decision | ADR + package/license matrix + migration plan |

### P1 — Universal Business Schema

| ID | Task | Acceptance |
|---|---|---|
| [B-01](../docs/merlin/tasks/B-01.md) | Parser DSL, schema validator và contract tests | NJsonSchema + Business Definition adapter + semantic validation |
| [B-02](../docs/merlin/tasks/B-02.md) | Entities, fields, datatypes, relationships | Implementation + tests + review |
| [B-03](../docs/merlin/tasks/B-03.md) | Status representations: enum/constants/struct/class/lookup | Implementation + tests + review |
| [B-04](../docs/merlin/tasks/B-04.md) | CRUD và feature input/output contracts | Implementation + tests + review |
| [B-05](../docs/merlin/tasks/B-05.md) | Workflow/transitions/errors | Implementation + tests + review |
| [B-06](../docs/merlin/tasks/B-06.md) | Roles/permissions/scopes | Implementation + tests + review |
| [B-07](../docs/merlin/tasks/B-07.md) | Field/database/business validators | FluentValidation + async rules + generated acceptance tests |
| [B-08](../docs/merlin/tasks/B-08.md) | IR, revisioning, stable IDs, typed diff | Implementation + tests + review |

### P2 — Database Generator

| ID | Task | Acceptance |
|---|---|---|
| [D-01](../docs/merlin/tasks/D-01.md) | IR to EF Core entity model | EF Core + Npgsql; no custom ORM |
| [D-02](../docs/merlin/tasks/D-02.md) | PK/FK/index/constraints generation | Implementation + tests + review |
| [D-03](../docs/merlin/tasks/D-03.md) | Schema diff và migrations | dotnet-ef migrations + custom safety/approval adapter |
| [D-04](../docs/merlin/tasks/D-04.md) | Seed data và demo fixtures | Implementation + tests + review |
| [D-05](../docs/merlin/tasks/D-05.md) | Migration safety/dry-run approval | Implementation + tests + review |

### P3 — Backend Generator

| ID | Task | Acceptance |
|---|---|---|
| [BE-01](../docs/merlin/tasks/BE-01.md) | Clean Architecture project scaffolding | Reuse MIT template; normalize licensed AutoMapper/MediatR dependencies first |
| [BE-02](../docs/merlin/tasks/BE-02.md) | CRUD commands/queries/DTOs/endpoints | ASP.NET Core + EF Core + DI handlers; OpenAPI contract |
| [BE-03](../docs/merlin/tasks/BE-03.md) | Business action custom API/handler extension | Typed handlers via Microsoft DI; custom orchestration only |
| [BE-04](../docs/merlin/tasks/BE-04.md) | Business validations và domain invariants | FluentValidation + explicit domain invariants |
| [BE-05](../docs/merlin/tasks/BE-05.md) | Workflow to typed C# state transitions | Stateless adapter + typed triggers/guards |
| [BE-06](../docs/merlin/tasks/BE-06.md) | Authorization and resource scope policies | Implementation + tests + review |
| [BE-07](../docs/merlin/tasks/BE-07.md) | Incremental generation, custom code ownership | Implementation + tests + review |

### P4 — Frontend Generator

| ID | Task | Acceptance |
|---|---|---|
| [FE-01](../docs/merlin/tasks/FE-01.md) | React template with routing and layouts | React/Vite + Refine evaluation/integration |
| [FE-02](../docs/merlin/tasks/FE-02.md) | OpenAPI TypeScript client generation | NSwag CLI/MSBuild from OpenAPI |
| [FE-03](../docs/merlin/tasks/FE-03.md) | CRUD List/Create/Edit/Detail templates | Refine resources/hooks/components + custom metadata adapter |
| [FE-04](../docs/merlin/tasks/FE-04.md) | Role-based navigation and workflow actions | Implementation + tests + review |
| [FE-05](../docs/merlin/tasks/FE-05.md) | Custom UI extensions, regenerate protection | Implementation + tests + review |

### P5 — Business Studio

| ID | Task | Acceptance |
|---|---|---|
| [ST-01](../docs/merlin/tasks/ST-01.md) | Multi-project dashboard and repository binding | Implementation + tests + review |
| [ST-02](../docs/merlin/tasks/ST-02.md) | Entity/field/relation graphical editor | Implementation + tests + review |
| [ST-03](../docs/merlin/tasks/ST-03.md) | Feature and Business Rule editor | Implementation + tests + review |
| [ST-04](../docs/merlin/tasks/ST-04.md) | API and validation designer | Implementation + tests + review |
| [ST-05](../docs/merlin/tasks/ST-05.md) | Permissions and revision diff reviewer | Implementation + tests + review |
| [ST-06](../docs/merlin/tasks/ST-06.md) | Code explorer and build/test result views | Implementation + tests + review |

### P6 — Visualization

| ID | Task | Acceptance |
|---|---|---|
| [V-01](../docs/merlin/tasks/V-01.md) | MSBuild/Roslyn C# symbol index | Roslyn symbols/source spans + custom business ID mapping |
| [V-02](../docs/merlin/tasks/V-02.md) | React/TypeScript source mapping | Implementation + tests + review |
| [V-03](../docs/merlin/tasks/V-03.md) | Unified business-to-code graph | Implementation + tests + review |
| [V-04](../docs/merlin/tasks/V-04.md) | React Flow, ERD, Mermaid sequence views | @xyflow/react canvas + custom business graph data |
| [V-05](../docs/merlin/tasks/V-05.md) | Click to source and impact analysis | Implementation + tests + review |

### P7 — Test Engine

| ID | Task | Acceptance |
|---|---|---|
| [T-01](../docs/merlin/tasks/T-01.md) | Rule Test Case Designer + simulation | Implementation + tests + review |
| [T-02](../docs/merlin/tasks/T-02.md) | Generate NUnit domain/unit tests | NUnit or xUnit; generated cases derive from business acceptance scenarios |
| [T-03](../docs/merlin/tasks/T-03.md) | Testcontainers PostgreSQL integration | Testcontainers for .NET + migration/tenant/job tests |
| [T-04](../docs/merlin/tasks/T-04.md) | Playwright end-to-end tests | Microsoft Playwright + generated journey tests |
| [T-05](../docs/merlin/tasks/T-05.md) | Test profile switching and quality gates | Implementation + tests + review |
| [T-06](../docs/merlin/tasks/T-06.md) | Regression, concurrency and regen tests | Implementation + tests + review |

### P8 — GitHub Integration

| ID | Task | Acceptance |
|---|---|---|
| [G-01](../docs/merlin/tasks/G-01.md) | GitHub App connections and scoped tokens | Implementation + tests + review |
| [G-02](../docs/merlin/tasks/G-02.md) | Project-to-repository mapping | Implementation + tests + review |
| [G-03](../docs/merlin/tasks/G-03.md) | Fetch main and generation job lock | Implementation + tests + review |
| [G-04](../docs/merlin/tasks/G-04.md) | Isolated snapshot generation from main | Implementation + tests + review |
| [G-05](../docs/merlin/tasks/G-05.md) | Generation ID, commit and audit metadata | Implementation + tests + review |
| [G-06](../docs/merlin/tasks/G-06.md) | Push main fast-forward only, conflict handling | Implementation + tests + review |
| [G-07](../docs/merlin/tasks/G-07.md) | Remote SHA verification/retry/status | Implementation + tests + review |

### P9 — CLI, Demo, MCP and Release

| ID | Task | Acceptance |
|---|---|---|
| [C-01](../docs/merlin/tasks/C-01.md) | CLI create/import multiple projects | Implementation + tests + review |
| [C-02](../docs/merlin/tasks/C-02.md) | CLI generate/diff/apply | Implementation + tests + review |
| [C-03](../docs/merlin/tasks/C-03.md) | CLI build and test | Implementation + tests + review |
| [C-04](../docs/merlin/tasks/C-04.md) | Aspire demo, seed and artifacts | Implementation + tests + review |
| [C-05](../docs/merlin/tasks/C-05.md) | MacbookLocal MCP adapter | Implementation + tests + review |
| [C-06](../docs/merlin/tasks/C-06.md) | Acceptance tests across CRM, Inventory, HRM and release | Implementation + tests + review |

### EX — Execution Graph Extensions

| ID | Task | Acceptance |
|---|---|---|
| [EX-01](../docs/merlin/tasks/EX-01.md) | Reusable feature/method registry | Implementation + tests + review |
| [EX-02](../docs/merlin/tasks/EX-02.md) | Execution graph DSL/dependency validation | Implementation + tests + review |
| [EX-03](../docs/merlin/tasks/EX-03.md) | Async/await/parallel C# mapping | Implementation + tests + review |
| [EX-04](../docs/merlin/tasks/EX-04.md) | Durable background jobs and scheduling | BackgroundService + Quartz schedules; DB job state remains domain-owned |
| [EX-05](../docs/merlin/tasks/EX-05.md) | Typed external API client/resilience policies | NSwag clients + Microsoft.Extensions.Http.Resilience |
| [EX-06](../docs/merlin/tasks/EX-06.md) | Custom handler/validator registry | Implementation + tests + review |
| [EX-07](../docs/merlin/tasks/EX-07.md) | Outbox/idempotency/execution trace tests | Implementation + tests + review |

### Bootstrap status

| ID | Task | Status |
|---|---|---|
| [BOOT-01](../docs/merlin/tasks/BOOT-01.md) | Clone reference repositories | DONE |
| [BOOT-02](../docs/merlin/tasks/BOOT-02.md) | Create source workspace skeleton | DONE |
| [BOOT-03](../docs/merlin/tasks/BOOT-03.md) | Link an existing external project | TODO |
| [BOOT-04](../docs/merlin/tasks/BOOT-04.md) | Package task registry and roadmap | DONE |
| [BOOT-05](../docs/merlin/tasks/BOOT-05.md) | Package documentation | DONE |
| [BOOT-06](../docs/merlin/tasks/BOOT-06.md) | Model generator proof and MSBuild target (not production compiler) | DONE |
| [BOOT-07](../docs/merlin/tasks/BOOT-07.md) | Implement task status CLI | DONE |
| [BOOT-08](../docs/merlin/tasks/BOOT-08.md) | Initialize GitHub remote | DONE |
| [BOOT-09](../docs/merlin/tasks/BOOT-09.md) | Push initial source to main | DONE |

## Update and inspect

```bash
bash scripts/task-status.sh summary
bash scripts/task-status.sh list --phase P1
bash scripts/task-status.sh set B-01 IN_PROGRESS
bash scripts/task-status.sh show B-01
```

Use DONE only after verifying dependencies and adding evidence; the CLI enforces declared dependencies when transitioning to DONE.
