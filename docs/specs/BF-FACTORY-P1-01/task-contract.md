# Task Contract — BF-FACTORY-P1-01

## 1. Metadata
- Title: P1 Flow Runtime, Visual Designer, Observability, GitHub App & Generic Generated UI
- Kind: fullstack
- Owner: unassigned
- Source task: Master Feature Audit P1 backlog
- Approved Business Definition revision/SHA: `11a11b9`
- Contract revision/SHA: `PROPOSED`

Status: DRAFT

- Shared context index: [agent-context](../../guides/agent-context.md)
- Canonical manifest and current acceptance evidence: [v2-flow-upgrade](../../architecture/platform/v2-flow-upgrade.md), [git-cli](../../contracts/git-cli.md), [ui-quality-gates](../../architecture/ui/10-ui-quality-gates.md)

## 2. Business outcome
Upgrade BusinessForge from a baseline starter generator into an observable, visually authorable Application Factory with full Flow execution semantics, generic generated domain UIs, complete Studio CSS token migration, and end-to-end GitHub App publication.

## 3. Actors and permissions
| Actor/Role | Allowed actions | Denied actions | Scope boundary |
|---|---|---|---|
| Admin / Editor | Design Flows visually, inspect job/stage/attempt traces, configure GitHub App binding, publish fast-forward commits to `main` | Force-push, overwrite Custom files, or bypass UI/arch gates | Workspace-scoped |
| Viewer | View visual Flows, generation traces, and read-only reports | Edit Flows or trigger GitHub publication | Read-only workspace |

## 4. Use cases and business rules
| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
|---|---|---|---|---|---|
| FAC-P1-01 | Execute Flow 1.1+ | Compiled `ExecutionGraph` with parallel/loops/subflow/error-handlers | Runtime executes callables, data-mapping, loops, and parallel joins deterministically | FLOW-01..04 | Editor+ |
| FAC-P1-02 | Edit Flow in Studio | Valid Business Definition | Drag-and-drop Visual Workflow Designer persists valid nodes/edges with keyboard parity | VIS-03 | Editor+ |
| FAC-P1-03 | Generate generic UI | Domain manifest with list/search/workflow | Emits dashboard, reporting/aggregation, search/filter, and workflow transition UI | GEN-UI-08..11 | Generated app |
| FAC-P1-04 | Inspect generation run | Active or completed `GenerationJob` | Displays structured per-stage/attempt logs, SHA inventory, and timing | OBS-01 | Viewer+ |
| FAC-P1-05 | Publish via GitHub App | Passing acceptance + durable lease | Authenticates GitHub App installation, verifies remote SHA, fast-forward pushes to `main` | GIT-01..04 | Admin / Editor |
| FAC-P1-06 | Run UI Quality Gate | Studio + generated bundle | Verifies visual regression baseline, 100% token usage (no raw legacy CSS), and full a11y checks | RC-01..07 | CI / QA |

## 5. Invariants and data effects
- Stable IDs to preserve: `flow.id`, `node.id`, `job.id`, `attempt.id`, `installation.id`, `commitSha`
- Data created/updated/deleted: Durable `GenerationLease`, `ExecutionTrace`, and Git commit receipts
- Transaction boundary: PostgreSQL lease + Outbox before external GitHub App API call
- Idempotency/concurrency behavior: Parallel Flow joins use deterministic merge order; GitHub push acquires durable DB lease
- Rejected/denied request leaves DB unchanged: YES
- Audit/event side effects: Redacted GitHub receipt + per-stage log hashes

## 6. Error and edge cases
| Case | Input/state | Expected status/error code | Expected DB state | Retry allowed? |
|---|---|---|---|---|
| Flow cycle or missing join | Malformed Flow graph | Compiler rejects with node diagnostic | Unchanged | Fix Flow |
| Stale GitHub lease / non-FF | Remote `main` moved | Reject publication with conflict; require rebase/re-verify | Lease released safely | Re-verify candidate |
| Contrast / visual regression | Token contrast < AA or pixel diff > threshold | UI Quality Gate fails | No publication | Fix CSS/tokens |

## 7. Scope and non-goals
- In scope: Flow runtime upgrades, Visual Workflow Designer, Generic Generated App UI, Generation Observability, GitHub App integration, Full UI Quality Gates
- Explicitly out of scope: Non-default architecture profiles and new domains (`BF-FACTORY-P2-01`)

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
|---|---|---|---|---|---|
| P1-AC01 | Flow with callable, loop, parallel join, and error handler | Executed in Engine runtime | Deterministic trace matches expected outputs | P1-T01 | `Engine.Tests` |
| P1-AC02 | Studio generation job | Polled in `GenerationExplorer` | Per-stage logs, attempt count, and artifact SHA visible | P1-T02 | `generation-explorer.test.mjs` |
| P1-AC03 | GitHub App test fixture | Publish candidate | Durable lease acquired, verified fast-forward commit receipt recorded | P1-T03 | `ControlApi.Tests` |

## 9. Approved assumptions and open questions
- Approved assumptions: All P0 items (`BF-FACTORY-P0-01`) are prerequisites for P1 release gates.
- Blocking questions: Choice of visual canvas library (e.g. React Flow / XYFlow) requires `dependency-policy.json` review before install.
- Behavior changes requiring approval: Distributed GitHub lease migration SQL and any new npm package for visual node editing.

## 10. Traceability
`Master Audit §4.4, §9.5, §10.2, §12, §13.6, §14, §21` → `FAC-P1-01..06` → `P1-T01..T03`
