# Task Contract — UIX-04

## 1. Metadata
- Title: Studio Sign In and Projects baseline
- Kind: fullstack specification (existing backend contract; no backend change proposed)
- Owner: unassigned; do not claim or implement from this reference.
- Source task: UIX-04 (proposed in [implementation handoff](../../architecture/ui/11-implementation-handoff.md), not a registry row).
- Approved Business Definition revision/SHA: not applicable to this factory-shell task; review the [Business Baseline](../../architecture/business-baseline.md) and obtain explicit scope approval.
- Contract revision/SHA: source comparison baseline `9eb1393c18554b92ee12ab23794dc9f49a19a2ef`; no new contract approved.
- Shared context index: [agent context](../../guides/agent-context.md).
- Canonical manifest and current acceptance evidence: create uses the existing v1 project scaffold; [Studio contracts](../../contracts/frontend-studio.md). Existing tests listed in [test-spec.md](test-spec.md).

Status: DRAFT

## 2. Business outcome
An authorized user can sign in, see only projects in their workspace, and open a project. An eligible Editor/Admin can create a project and see it after refresh without requiring a new API or expanded permission.

## 3. Actors and permissions
| Actor/Role | Allowed actions | Denied actions | Scope boundary |
| --- | --- | --- | --- |
| Unauthenticated | Submit Sign In | List/open/create | Session absent |
| Viewer | List/open permitted projects | Create/update/delete in this slice | Server-derived workspace |
| Editor/Admin | List/open/create | Access another workspace through client input | Same workspace; server enforces policy |

## 4. Use cases and business rules
| UC ID | Trigger | Preconditions | Main result | Rule IDs | Permission |
| --- | --- | --- | --- | --- | --- |
| UIX04-UC01 | Submit credentials | User has a valid active account | Verified identity in memory | AUTH-01: login and identity required | Anonymous submit, authenticated workspace afterward |
| UIX04-UC02 | Enter dashboard or refresh | Valid session | Scope-filtered list; open by stable project ID | CATALOG-01: server workspace | Viewer+ |
| UIX04-UC03 | Submit create | Valid name/slug/description and permission | Created project appears on refresh | CATALOG-02: unique slug within workspace; CATALOG-03: denied/invalid means no project mutation | Editor+ |

## 5. Invariants and data effects
- Stable IDs to preserve: Project ID/slug and server-derived workspace ID.
- Data created/updated/deleted: create through existing registry only; no edit/delete and no new PostgreSQL schema. A first registry read may initialize workspace-local state; do not equate that with a project mutation.
- Transaction boundary: existing file registry gate and atomic file writes, not an EF transaction.
- Idempotency/concurrency behavior: no new token. Concurrent/duplicate same slug has at most one successful project; loser gets `409`.
- Rejected/denied request leaves DB unchanged: yes for the business records in this slice; verify isolated workspace registry/manifest/settings, not a proxy UI assertion.
- Audit/event side effects: no change; no credential or token evidence.

## 6. Error and edge cases
| Case | Input/state | Expected status/error code | Expected DB state | Retry allowed? |
| --- | --- | --- | --- | --- |
| Validation failure | Invalid project fields | `400` after server validation, or client blocks | No project mutation | Correct fields first |
| Permission denied | Viewer submits POST | `403` | No project mutation | No, unless permission changes |
| Session ended | Protected request without valid identity | `401` | No project mutation | Reauthenticate |
| Duplicate/idempotent request | Same slug in workspace | `409`, no overwrite | Existing record unchanged | Use a new slug |
| Dependency unavailable | Network/`5xx` | Visible error; no false success | Do not infer persisted state on timeout | Reload/list first before retrying a write |

## 7. Scope and non-goals
- In scope: Sign In, Projects list/create, navigation into existing Workbench, existing roles, statuses and approved UI presets.
- Explicitly out of scope: Workbench editor, Guide 3D, generator, MCP, DB migration, new routes, package or branch changes.

## 8. Independent acceptance criteria
| AC ID | Given | When | Then | Test ID | Evidence |
| --- | --- | --- | --- | --- | --- |
| UIX04-AC01 | Active account | Sign in | Dashboard appears only after identity returns | UIX04-T01/T05 | Redacted request sequence |
| UIX04-AC02 | Workspaces A/B with isolated fixture projects | A lists and refreshes | No B records, stable accessible UI | UIX04-T02/T05 | List response plus browser screenshot |
| UIX04-AC03 | Viewer or duplicate slug | POST attempted | `403`/`409`; no extra project | UIX04-T03/T04 | Registry/manifest snapshots |
| UIX04-AC04 | Editor and unique valid draft | Create and refresh | Exactly one project visible in A | UIX04-T05 | Browser, response and file state |

## 9. Approved assumptions and open questions
- Approved assumptions: no new behavior approved here; existing auth/catalog contracts remain baseline.
- Blocking questions: reviewer must approve layout/copy, named implementation owner, and reviewed file list before READY.
- Behavior changes requiring approval: route/schema, persistence, permission, session-storage or third-party design library changes.

## 10. Traceability
[Business context](../../architecture/business-baseline.md) → UIX04-UC01–03 → [interfaces](interface-contract.md) → [frontend](frontend-spec.md) / [backend](backend-spec.md) → [tests](test-spec.md). All new visual/layout criteria are PROPOSED until reviewed.
