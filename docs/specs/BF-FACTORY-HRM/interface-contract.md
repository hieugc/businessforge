# Interface and Function Contract — BF-FACTORY-HRM

## Boundary declaration

| Owner | Existing typed boundary |
| --- | --- |
| Studio `features/business-definition/project-revision-gateway.ts` | `ProjectRevisionGateway` for load/commit/enqueue |
| Control API `Endpoints/ProjectEndpoints.cs`, `Endpoints/GenerationEndpoints.cs` | Existing commit + enqueue requests, job/artifact projections |
| Generated app | Discover actual operations from exported OpenAPI and runtime capability receipt; do not invent a new interface |

## Method inventory

`ProjectRevisionGateway.load(token, projectId, signal): Promise<ProjectManifest>`; `commit(token, projectId, baseRevisionId, canonicalSnapshot, digest, signal): Promise<ProjectRevision>`; `enqueue(token, projectId, schemaVersion, digest, idempotencyKey, signal): Promise<GenerationJob>`. The Studio caller may cancel; a stale response must not replace a later revision. The worker owns staging and publication of immutable artifacts, not these callers.

## Function call graph

~~~mermaid
flowchart LR
    U["ProjectWorkbench / useProjectDraft"] --> G["ProjectRevisionGateway.load/commit/enqueue"]
    G --> H["session-api + Control API"]
    H --> W["GenerationWorker + IGenerationExecutor"]
    W --> V["Artifact store + verified-read path"]
~~~

## Dependency rules

Keep existing DTOs, cancellation and DI registrations. Studio must not access object storage/DB directly. No declared feature, role grant for a generated business action, workflow or rule table. Report emitted model/resource metadata independently from callable operations; never invent a List/Create/Approve route. Resolve any missing outcome by requirement review; create no placeholder live route.

## Compile and contract checks

Build the actual exported project in Release. Use production interfaces in the re-used fixtures. Validate job replay, artifact ID/scope, missing capability and independently expected model behavior. No manifest rule examples. `NotRun` is a blocker; qualify a generated structural suite based on authoritative model constraints, then run a separate real-PostgreSQL fixture.
