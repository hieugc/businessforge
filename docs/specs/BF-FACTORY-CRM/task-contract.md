# Task Contract — BF-FACTORY-CRM

## 1. Metadata

- Title: CRM factory clean-room acceptance
- Kind: fullstack acceptance; draft spec ID, not a task-registry row.
- Owner: propose a named fixture/test owner after review; no reservation in this draft.
- Implementation baseline: `e3472238b411a993dc3f47c7dfef407c3a98e094`; raw manifest SHA-256: `60c79e90764ba3b8f48e470240de669694f49516cf6e23edc53467e0d86f0759`. Recompute canonical revision digest at enqueue; do not use the raw file digest for a canonical payload.
- Source: [crm.json](../../../business/projects/crm.json) and [shared factory acceptance](../factory-acceptance.md). Order: First factory acceptance slice; its evidence format is reused by HRM and Inventory.

Status: DRAFT

## 2. Business outcome

A same-workspace authorized fixture opens the eligible Lead list in the extracted app. The expected rows come from pinned seed data and the declared grants, not from whichever rows the app happened to return.

The release outcome is a scoped, downloadable starter built independently in a clean extraction; model/schema evidence is not a claim of a full CRM product.

## 3. Actors and permissions

Owner/Editor (as allowed by Control API) save and enqueue in workspace A; same-workspace Viewer can inspect/download but cannot write; another workspace must not read this project/job/artifact. The generated app has a separate identity and authorization contract. List is granted to Viewer in its own workspace in the manifest; no Editor/Admin entitlement is inferred from the group name.

## 4. Use cases and business rules

| UC ID | Input and action | Observable result |
| --- | --- | --- |
| BF-FACTORY-CRM-UC01 | Workspace A saves the declared CRM definition and enqueues its exact revision | Job pins manifest, profile, toolchain and options; repeated identical enqueue is idempotent. |
| BF-FACTORY-CRM-UC02 | Eligible user requests the verified artifact | ZIP SHA-256 matches saved artifact metadata; clean extraction is buildable. |
| BF-FACTORY-CRM-UC03 | Test fixture starts the generated app | A same-workspace authorized fixture opens the eligible Lead list in the extracted app. The expected rows come from pinned seed data and the declared grants, not from whichever rows the app happened to return. |

## 5. Invariants and data effects

Lead and Contact. Contact.LeadId is optional and the relationship specifies `setNull`. `CRM.LEADS.LIFECYCLE` starts at `New`; do not infer exposed transition endpoints. On disposable PostgreSQL, use an isolated relationship fixture for optional LeadId and `setNull`; verify the Contact survives a parent delete. This SQL/provider test does not imply a public DELETE endpoint. Approval does not allow write to production, modify canonical fixtures, publish or apply a migration to existing user data.

## 6. Error and edge cases

Use shared negative expectations: unauthenticated 401; Viewer write denied; out-of-workspace resource 404; stale revision 409; mismatched generation digest 422; same idempotency key/different input 409; artifact integrity failure must not stream bytes. Domain negative cases: No Lead from workspace B appears in workspace A. No fake HRM lookup: Assign design uses an active member of the same workspace. On the baseline worker export, undeployed Assign is not shown as a working action.

## 7. Scope and non-goals

In scope: staged Release for this fixture, structural/runtime evidence and listed negatives. Out of scope: broad CRUD, deployment, live customer data, automatic migrations or publish, extra domain behavior.

If Assign is commissioned separately, qualify `--http-action CRM.LEADS.ASSIGN`, reviewed bindings and live membership eligibility before accepting it. The worker's pinned options do not select custom actions. Qualify/Convert URLs, notifications, and full CRUD are not promised. Do not use historical CRUD-specific fixtures to redefine this baseline.

## 8. Independent acceptance criteria

| AC ID | Given / When / Then | Proof |
| --- | --- | --- |
| BF-FACTORY-CRM-A01 | Valid declared revision → save/enqueue → job pins canonical digest and profile | Phase R1 |
| BF-FACTORY-CRM-A02 | Worker has valid executed tests → artifact download → hash and staged inventory match | R2 |
| BF-FACTORY-CRM-A03 | ZIP in fresh directory → clean build and isolated runtime → declared CRM assertions hold | R3 and domain cases |
| BF-FACTORY-CRM-A04 | Wrong actor, scope, state or modified artifact → deny with no unintended write | R4 |
| BF-FACTORY-CRM-A05 | Same execution inputs twice → equal semantic plan/source, preserve Custom | R5 |

## 9. Approved assumptions and open questions

No implementation authorization. Prove which grants apply to `CRM.LEADS.LIST` and seed two workspaces before the first run. No permission widening to pass the test. Missing runtime capability or workspace environment is a blocker, not a reason to alter the expected result.

## 10. Traceability

[crm.json](../../../business/projects/crm.json) → UC01–03 → [interface](interface-contract.md) → [backend](backend-spec.md)/[browser](frontend-spec.md) → [test IDs and evidence](test-spec.md).
