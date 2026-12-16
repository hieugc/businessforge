# Backend Technical Specification — BF-FLOW-STUDIO-01

## 1. Runtime and architecture context
BusinessForge.ControlApi + existing PostgreSQL revisions/metadata; ModelGen schema/Flow simulator. No DB schema change required for first slice. Distinguish deployment health from generation artifact integrity and from invalid business definition.

## 2. API contract
| ID / state | Method + path | Expected in scope | Negative and invariant |
|---|---|---|---|
| A01 Existing | POST /api/auth/login; GET /api/auth/me | 200 token then scoped session | 401 without valid auth; same-origin/proxy checks; no log token |
| A02 Existing | GET /api/projects; GET /api/projects/{projectId}/manifest | 200 scoped catalog and canonical snapshot/digest | 404 foreign/missing; verify digest from returned UTF-8 bytes and field types |
| A03 Existing | GET /api/projects/{projectId}/revisions/head | 200 existing head; 204 no revision yet | 404 foreign/missing project, distinct from empty head |
| A04 Existing | POST /api/projects/{projectId}/revisions/validate | 200 accepted, Editor/Admin; head unchanged | 400 shape/digest; 409 stale; 422 semantic; 503 compiler unavailable |
| A05 Existing | POST /api/projects/{projectId}/revisions | 201 with Location, new ID and immutable snapshot | 403 denied, 409 stale, 422 semantic, 503 unavailable; expected DB delta one only after success |
| A06 Proposed | POST /api/projects/{projectId}/flow-simulations | 200 receipt {flowId,sourceDigest,status,trace,diagnostics}; bounded pure fixture | 400 malformed/digest or type-invalid fixture; 403 role, 404 scope, 409 stale, 422 graph/unsupported operator, 503 unavailable |
| A07 Existing | POST /api/projects/{projectId}/generation-jobs; GET /api/generation-jobs/{jobId} | Supported existing profile: 202 queued then terminal; 200 replay with same idempotency key where contract applies | 409 key changed payload; reject stale digest; tests never queue prod/live job |
| A08 Existing | GET /api/generation-jobs/{jobId}/artifacts/{artifactId} and /content | Metadata 200; content 200 with independent digest/size/media | 404 record/scope miss, 503 unreadable or mismatched file; separate from Completed |

A04/A05 reuse {baseRevisionId,canonicalSnapshot,digest}. A06 adds flowId and bounded scalar inputs to that snapshot envelope; no credentials/HTTP destinations. Claim status codes from production evidence only when exact target verified; declare proposed contract tests independently of current implementation.

## 3. Typed interfaces and functions
[Interface contract](interface-contract.md). Check OnCompleted/trace correlation where already implemented; add missing error tests first. Existing auth ProblemDetails doesn't prove all non-auth routes normalized.

## 4. Actual call graph
Existing project registry/workspace accessor → IProjectRevisionValidator → storage. Proposed simulation shares validation bridge then dispatches to fixture FlowSimulator. No auto-call generation from save or simulation.

## 5. Data model and database effects
Existing immutable revision store. Semantic changes commit once with CAS, layout never included. Fixture simulate has 0 writes, 0 external calls. Check response digest/count against known fixture and DB separately.

## 6. Validation, authorization and transaction sequence
Authenticate → enforce role/workspace → bound body and schema → verify SHA/base revision → semantic validate → pure simulation or transactional commit. Bound simulation to allowlist Start/End/If/Switch, max 256 nodes / 1024 edges per schema, proposed max 256 visited steps and 5s server ceiling (cancellable); no arbitrary expressions. Callable nodes can appear read-only; strict simulate reports unsupported until a future typed fixture adapter is approved.

## 7. Test-first specification
See [F-01..F-08](test-spec.md). Use negative contract cases for authorization, cross workspace, CAS, payload, semantic graph, timeout, artifact missing/integrity. First write test that reproduces mismatch before fix.

## 8. Tool plan
Capture endpoint inventory from routing/OpenAPI where declared, reconcile with source and UI invocation, then run targeted Release tests and browser through same origin. Proposed evidence row per path: case ID, HTTP verb/path template/actor fixture/status/media/body checks/side effects/trace/SHA. Server process alive, Swagger page loads, and manifest valid are separate signals.

## 9. Generated/custom ownership
Generated project code out of scope. Existing standalone emitter may reject executable Flow; expect explicit unsupported rather than 200 fake result.

## 10. Observability and security
Safe codes/trace; no raw exception, token, user data or simulation inputs in logs. Readiness vs per-artifact missing distinguished. No writes in shared dev audit.

## 11. Non-goals and unresolved questions
No release/push or full API certification. Other Studio surfaces (template catalog, permission review, scenarios) require their own inventory next; run no destructive checks on current dev workspace.

## 12. Project scope for the existing draft endpoints

`POST /api/projects/{projectId}/flows/validate` and `/flows/simulate` require Editor or Admin. Resolve the project through the same workspace-scoped catalog as the existing project detail endpoint, before validating the graph or invoking simulation. Return 400 for a malformed project ID and the same 404 for a missing project and a project that belongs to another workspace. Keep existing request/response shapes for valid scope, graph diagnostics and trace. These endpoints evaluate only the submitted draft and create no revision. Durable editing is a separate change to the canonical `businessFlows` revision lifecycle under A04/A05.

A04/A05 already support canonical `businessFlows`. The PostgreSQL integration test validates a typed Flow without writing, rejects an invalid edge with 422, commits a valid snapshot with 201, and verifies the original bytes, digest and parent revision on reload. Viewer and out-of-workspace writers receive 403 and 404, and stale commit receives 409. The Studio draft dialog still needs the mapping to canonical `businessFlows` and a save/reload interaction.
