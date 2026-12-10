# Backend Technical Specification — BF-FACTORY-PIPELINE-01

Status: DRAFT. Defines the missing Studio-to-starter contract; no runtime changes approved by writing this document.

## 1. Current evidence and gap

At local HEAD `0663bb1`, ControlApi enqueues immutable generation inputs; `Program.cs` selects a manifest executor by default or `ApplicationStarterGenerationExecutor` when starter is enabled. Starter source generation, Release checks and ZIP creation already have code. Studio's existing request does not let the user explicitly choose which output to request; the deployment setting decides. The inspected local job showed `Completed` and only one artifact, `manifest.json`: no source ZIP and no runnable application. Do not confuse missing Studio wiring with “no backend at all”.

## 2. HTTP contracts and artifact meaning

| Operation | Current | Proposed slice |
|---|---|---|
| GET `/api/projects/{id}/generation-options` | Not present | Viewer within workspace only. Typed mode list, saved head ID/digest, profile, availability and safe blocker codes. No side effects or public toolchain/secret data. |
| POST `/api/projects/{id}/generation-jobs` | Editor; header `Idempotency-Key`; body `manifestVersion`, `manifestSha256`; backend pins options from configuration | Extend body with optional wire `packageKind: "manifest" \\| "fullstack"` and `revisionId`. Studio always sends explicit type. Fullstack requires saved head revision, matching digest/profile and capability. Legacy omitted mode preserves documented deployment behavior; never automatically downgrade explicit fullstack. |
| GET `/api/generation-jobs/{jobId}` | Viewer; project-workspace fencing and job status/artifact refs | Return effective packageKind when known, immutable candidate fingerprint, optional stage receipts and safe failure code. Legacy results: classify from verified inventory, otherwise Unknown; do not infer from Completed. |
| GET metadata / content under `/api/generation-jobs/{jobId}/artifacts/{artifactId}` | Artifact ref and verified read are separate operations | Manifest stays JSON. Source ZIP has kind `starter-source`, name `generated-source.zip`, content type `application/zip`, checksum/size and attachment headers. Keep binary response success shape; known missing/integrity errors get safe typed ProblemDetails and trace where implemented. |

POST success: **202 + Location** for new job, **200** for same key + identical candidate. 400 malformed request/key; 401 no valid session, 403 missing role, 404 outside workspace without disclosure; 409 reused key for different candidate, or proposed explicit revision stale; 422 missing saved revision, mismatched digest or unsupported requested profile; 503 temporary service unavailable. Preserve existing legacy digest-mismatch status 422. Proposed stable codes: `REVISION_REQUIRED`, `REVISION_CONFLICT`, `MANIFEST_DIGEST_MISMATCH`, `PACKAGE_KIND_UNSUPPORTED`, `GENERATION_UNAVAILABLE`, `ARTIFACT_MISSING`, `ARTIFACT_INTEGRITY_MISMATCH`. Transitional old codes map in client; do not silently change every API.

Request/candidate example:
```json
{
  "packageKind": "fullstack",
  "revisionId": "11111111-1111-4111-8111-111111111111",
  "manifestVersion": "1.0",
  "manifestSha256": "<64 lowercase hex characters>"
}
```

## 3. Interface and implementation boundaries

- Proposed `Task<GenerationAdmission> ResolveAsync(WorkspaceContext actor, ProjectId projectId, CreateGenerationJobRequest request, CancellationToken ct)` in ControlApi admission seam, reusing ProjectRegistry, ProjectRevisionStore and ArchitectureProfileCatalog. Never trust workspace/role from request.
- Proposed `IGenerationExecutor Resolve(GenerationPackageKind kind)` for worker composition. Manifest and starter remain separate named executors; when both are supported, dispatch uses the persisted effective mode, not a global flag read at execution time. No fallback if the capability is changed after enqueue; mark blocked with diagnostic.
- Existing `GenerationJobRegistry.CreateAsync(...)` and lease fencing remain ownership boundary. Pin revision ID where applicable, exact snapshot bytes/digest, profile/version and toolchain identity, requested/effective mode in candidate/options; decide backward-compatible JSON options vs minimal reviewed schema migration before implementation.
- Existing `GenerationArtifactStore.OpenVerifiedReadAsync(...)` keeps scoped archive verification. Do not stream files that fail size/hash or are outside the authorized job.

## 4. Call graph and persistence

Editor → options (read) → explicit POST → permission + head/digest + profile check → registry pins candidate + idempotency → worker takes lease → exact mode → generate/verify → staged ZIP/hash → finalize job with artifact refs. A validation or denial writes no job. Replay never creates a second row. No migration, deploy or publish as a side effect. CleanRoomPassed is separate from ZIP built.

## 5. Required frontend behavior

Studio offers **Xuất định nghĩa** and **Sinh app .NET + React** separately, shows prerequisites before queueing, and displays revision/profile/mode. Completed + only manifest displays **Đã xuất định nghĩa**, not **Đã sinh ứng dụng**. Fullstack offering is disabled with reason when unavailable. Request and errors preserve current draft. Show **Tải ZIP mã nguồn** only when valid source archive metadata exists; show safe failure if actual content fails; preview JSON remains secondary. Do not link user to raw protected API. DRAFT has no new runtime behavior.

## 6. Definition of done and independent acceptance

| ID | Given / When | Then |
|---|---|---|
| G-API01 | Explicit manifest request, completed worker | One manifest artifact and correct Studio label, no source ZIP action |
| G-API02 | Saved blank-project revision with supported .NET/React profile; fullstack selected | 202, identical replay 200, app source ZIP with backend/frontend/build and test inventory; verified checksum |
| G-API03 | Fullstack disabled or unsupported; explicit request | 422 for unsupported profile/mode or scoped 503 for temporary service outage; no silent manifest job |
| G-API04 | Viewer POST, foreign workspace, stale revision, reused key with different mode | 403/404/409 as scoped; no unrelated DB mutation |
| G-API05 | Job metadata 200 but ZIP missing or corrupt | 503, specific code and trace; UI never says download success |
| G-API06 | Verified ZIP extracted separately, no Studio process/checkout dependencies | Run actual UI → generated API → disposable PostgreSQL on one declared operation; record independent evidence |

All six cases above **NotRun**. Focused suites use disposable artifacts/DB and do not re-run the user's live job. See [clean-room acceptance](../BF-CLEANROOM-ACCEPTANCE-01/README.md).
