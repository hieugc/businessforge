# Task Contract — {{TASK_ID}}

## 1. Metadata
- Title: {{TASK_TITLE}}
- Kind: {{TASK_KIND}}
- Owner: {{TASK_OWNER}}
- Source task: `tasks/tasks.json` / {{TASK_ID}}
- Approved Business Definition revision/SHA: [TODO]
- Contract revision/SHA: [TODO]

Status: DRAFT

- Shared context index: docs/guides/agent-context.md
- Canonical manifest and current acceptance evidence: [TODO]

## 2. Business outcome
[Describe observable business outcomes, not implementation choices.]

## 3. Actors and permissions
| Actor/Role | Allowed actions | Denied actions | Scope boundary |
|---|---|---|---|
| [TODO] | | | |

## 4. Use cases and business rules
| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
|---|---|---|---|---|---|
| [TODO] | | | | | |

## 5. Invariants and data effects
- Stable IDs to preserve: [TODO]
- Data created/updated/deleted: [TODO]
- Transaction boundary: [TODO]
- Idempotency/concurrency behavior: [TODO]
- Rejected/denied request leaves DB unchanged: [YES/NO + evidence]
- Audit/event side effects: [TODO]

## 6. Error and edge cases
| Case | Input/state | Expected status/error code | Expected DB state | Retry allowed? |
|---|---|---|---|---|
| Validation failure | | | | |
| Permission denied | | | | |
| Stale revision/concurrency | | | | |
| Duplicate/idempotent request | | | | |
| Dependency unavailable | | | | |

## 7. Scope and non-goals
- In scope: [TODO]
- Explicitly out of scope: [TODO]

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
|---|---|---|---|---|---|
| AC-01 | | | | | |

Record a bounded exit predicate, exact verification command, fixture and non-goals for each implementation unit using `config/agent-pipeline/templates/verifiable-unit.md` before implementation. A broad feature name is not a stop condition.

## 9. Approved assumptions and open questions
- Approved assumptions: [NONE or reference]
- Blocking questions: [NONE or list]
- Behavior changes requiring approval: [TODO]

## 10. Traceability
`Business Definition → UC/Rule → Interface → Function → API/UI → DB effect → Test → Evidence`

Every edge must cite an actual source path/ID or be marked `PROPOSED`.
