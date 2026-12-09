# Task Contract — BF-FACTORY-P0-01

## 1. Metadata
- Title: Application Factory P0/P1 Completion & Clean-Room Acceptance
- Kind: fullstack
- Owner: unassigned
- Source task: Master Feature Audit (`11a11b9`) + `docs/specs/factory-acceptance.md`
- Approved Business Definition revision/SHA: `11a11b9`
- Contract revision/SHA: `PROPOSED`

Status: DRAFT

- Shared context index: [agent-context](../../guides/agent-context.md)
- Canonical manifest and current acceptance evidence: [factory-acceptance](../factory-acceptance.md), [business-baseline](../../architecture/business-baseline.md)

## 2. Business outcome
A user defines a new business domain in BusinessForge Studio, enqueues generation against a pinned database revision, and receives a verified standalone `.NET 10 + React + PostgreSQL` ZIP that builds, passes independent business/permission/DB tests, and runs cleanly without Studio or manual edits to generated files.

## 3. Actors and permissions
| Actor/Role | Allowed actions | Denied actions | Scope boundary |
|---|---|---|---|
| Admin / Editor | Author Business Definition, save revision, enqueue generation, download verified ZIP | Bypass architecture/license gates or mutate another workspace | Workspace-scoped |
| Viewer | Inspect projects, revisions, graphs, and authorized artifacts | Mutate manifests, enqueue jobs, or approve revisions | Read-only workspace |

## 4. Use cases and business rules
| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
|---|---|---|---|---|---|
| FAC-P0-01 | Enqueue generation (`AR-05`) | Saved DB revision + seed digest | Worker executes `BE-08` validators + `AR-04` architecture gate before packaging ZIP | GEN-01, ARCH-01 | Editor+ |
| FAC-P0-02 | Generate frontend (`FE-04`) | Declared capabilities & workflow actions | Emits role-filtered navigation and capability-gated CRUD/workflow actions | FE-04, AUTH-01 | Generated app |
| FAC-P0-03 | Inspect graph/source (`V-04`, `V-05`) | Valid Business IR + pinned commit SHA | Interactive graph/ERD/sequence + authenticated click-to-source preview | VIS-01, VIS-02 | Viewer+ |
| FAC-P0-04 | Clean-room acceptance (`C-06`) | Packaged `generated-source.zip` | Extracted app builds, runs EF migrations, and passes CRM/HRM/Inventory CRUD + browser tests | ACC-01 | CI / QA |

## 5. Invariants and data effects
- Stable IDs to preserve: `project.id`, `revision.id`, `entity.id`, `feature.id`, `rule.id`, `workflow.id`
- Data created/updated/deleted: Pinned `GenerationJob` + `Artifact` receipts; no destructive migration auto-apply
- Transaction boundary: Outbox/Inbox + atomic staging directory before ZIP commit
- Idempotency/concurrency behavior: `idempotency_key` + `revision.digest` pinned at enqueue; retries use exact pinned snapshot
- Rejected/denied request leaves DB unchanged: YES (`400`/`401`/`403`/`409` leave workspace DB and artifacts untouched)
- Audit/event side effects: SHA-256 inventory + `test-report.json` + `architecture-report.json`

## 6. Error and edge cases
| Case | Input/state | Expected status/error code | Expected DB state | Retry allowed? |
|---|---|---|---|---|
| Architecture violation (`AR-04`) | Generated code violates 5-layer boundary | Job marked `Blocked` / `Failed`; no ZIP published | Unchanged | Fix emitter/template |
| Missing test evidence (`AR-05`) | Test count = 0 or failed tests | `ApplicationStarterGenerationExecutor` refuses ZIP | Unchanged | Fix failing test |
| Stale revision / conflict | Base revision mismatch | `409 Conflict` | Unchanged | Reload & merge |
| Cross-workspace access | Viewer/Editor from workspace B | `403` or `404` | Unchanged | No |

## 7. Scope and non-goals
- In scope: `BE-08`, `FE-04`, `V-04`, `V-05`, `AR-04`, `AR-05`, `C-06`
- Explicitly out of scope: Multi-profile non-default architectures (P2), ERP/E-commerce/CAD manifests (P2), dark-mode theme switching

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
|---|---|---|---|---|---|
| FAC-AC01 | Valid CRM/HRM/Inventory manifests | Enqueue → Worker → ZIP | `BE-08` validators + `AR-04` gate pass; ZIP SHA-256 recorded | T-01 | `IntegrationAndE2ETests` |
| FAC-AC02 | Extracted ZIP in clean-room dir | `dotnet test` + `pnpm build` + Playwright | Independent CRUD, auth, and DB constraints pass | T-02 | Clean-room report |
| FAC-AC03 | Studio Graph & Source Explorer | Click node/edge | Opens pinned source span via authenticated API | T-03 | `v04-v05-ui.test.mjs` |

## 9. Approved assumptions and open questions
- Approved assumptions: Default profile remains `modular-monolith-clean-ddd-vslice@1.0.0`.
- Blocking questions: NONE (each sub-task requires its own `Status: APPROVED` before implementation).
- Behavior changes requiring approval: Wiring `BE-08` and `AR-04` into live `ApplicationGenerator` / `ApplicationStarterGenerationExecutor`.

## 10. Traceability
`docs/specs/factory-acceptance.md` → `FAC-P0-01..04` → `BE-08/FE-04/V-04/V-05/AR-04/AR-05/C-06` → `T-01..T-03`
