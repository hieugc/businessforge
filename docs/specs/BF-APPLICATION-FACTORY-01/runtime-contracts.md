# Runtime, interface and function contracts — BF-APPLICATION-FACTORY-01

Status: DRAFT. Source inspection at HEAD `ce2a0ca8842a4ba6ea18c660e3682796853b158c`, 2026-12-10, with pre-existing shared worktree changes. This is an exact-signature inventory of selected top-level product seams, **not a completed exhaustive inventory of every repository function**. The remaining module-by-module function/caller/test extraction is an explicit acceptance gap. Types below are existing declarations unless marked Proposed. No production interface is introduced by this document. [Business/data](business-and-data.md) defines actors, invariants and persistence; child specs own detailed contracts.

## Ownership and dependencies

| Namespace / source owner | Layer and responsibility | Allowed edge / test source |
| --- | --- | --- |
| `BusinessForge.Application.Features.Projects.Validate` | Application validation port and typed outcomes | Infrastructure implements it; `ValidateRevisionDraftTests.cs` |
| `BusinessForge.Infrastructure.Persistence.Projects` | Infrastructure file-backed project registry/settings | Application project types; `ProjectRegistryWorkspaceScopeTests.cs` |
| `BusinessForge.ControlApi.Endpoints` | HTTP authorization, binding and result mapping | Current direct registry/store calls; `GenerationJobRoutesIntegrationTests.cs` |
| `BusinessForge.ControlApi.Persistence` | Current metadata EF stores and artifact adapter | PostgreSQL/filesystem; `ProjectRevisionStoreTests.cs`, `GenerationJobPersistenceTests.cs` |
| `BusinessForge.ControlApi.Workers` | Current hosting/composition, leasing and starter adapter | Existing metadata/executor seam; `GenerationWorkerRuntimeTests.cs` |
| `BusinessForge.ModelGen.Execution.AsyncPipeline` | Compiler/typed Flow runtime | Validated IR and execution graph; `CompiledAsyncFlowTests.cs` |
| `BusinessForge.Application.Abstractions.Execution` | Scheduled job, external operation, extension and outbox ports | Infrastructure adapters; execution-specific tests required per adapter |
| `BusinessForge.Engine.Quality` | Task pipeline, receipts and local handoff | Versioned configuration and bounded commands; `AgentPipelinePortTests.cs` |

Current worker/persistence types in ControlApi are observed placement, not evidence that all use cases have migrated to Application. New cross-layer use cases define Application ports before wiring; avoid an unrelated architectural rewrite. Reuse EF Core/Npgsql, ASP.NET authorization, existing ModelGen, approved generators/templates and catalog ports. No custom CRUD framework, second business compiler or scheduler.

```mermaid
flowchart LR
    Studio -->|authenticated requests| HTTP[ControlApi endpoints]
    HTTP --> V[IProjectRevisionValidator]
    V --> M[ModelGen compiler / typed IR]
    HTTP --> R[ProjectRevisionStore]
    HTTP --> J[GenerationJobRegistry]
    J --> DB[(Metadata PostgreSQL)]
    R --> DB
    Worker[GenerationWorker] --> J
    Worker --> E[IGenerationExecutor]
    E --> Starter[ApplicationStarterGenerationExecutor]
    Starter --> G[IStarterSourceGenerator]
    G --> Engine[Engine / approved templates]
    Starter --> Artifacts[GenerationArtifactStore]
    HTTP --> Artifacts
    Artifacts --> Files[(Scoped artifact files)]
```

## Exact interface and function inventory

These signatures preserve current names, generic types, defaults and cancellation. Signature blocks omit method modifiers only where a declaration is an interface member. Associated tests are source associations, not proof of every branch.

F-01 — `Application/Features/Projects/Validate/IProjectRevisionValidator.cs`, public Application port:

```csharp
Task<ProjectRevisionValidation> ValidateAsync(
    string projectId, string canonicalSnapshot, CancellationToken cancellationToken);
```

Caller: revision validate/commit endpoints. Adapter: `Infrastructure/Validation/ModelGenProjectRevisionValidator.cs`. Output status Accepted/Rejected/Unavailable plus code/path/message diagnostics. No save; missing compiler/schema cannot become Accepted. Cancellation propagates. Compiler output is sanitized. Tests: `ValidateRevisionDraftTests.cs`. AF-B02.

F-02..04 — `ControlApi/Persistence/ProjectRevisionStore.cs`, public concrete persistence adapter:

```csharp
public Task<ProjectRevision> CommitAsync(
    Guid workspaceId, string projectId, Guid? expectedBaseRevisionId,
    string canonicalSnapshot, string digest,
    CancellationToken cancellationToken = default);
public Task<ProjectRevision?> GetHeadAsync(
    Guid workspaceId, string projectId, CancellationToken cancellationToken = default);
public Task<ProjectRevision?> GetAsync(
    Guid workspaceId, string projectId, Guid revisionId,
    CancellationToken cancellationToken = default);
```

Commit validates scope/slug/size/hash, opens transaction/project advisory lock, compares base, appends immutable row. Throws ArgumentException, RevisionConflictException or database/cancellation failure; endpoint maps expected errors. Reads are no-tracking and workspace/project scoped. Security is endpoint authority plus scoped predicates, not caller-supplied workspace trust. Related tests: `ProjectRevisionStoreTests.cs`, `ValidateRevisionDraftTests.cs`. AF-B03.

F-05 — `ControlApi/Persistence/GenerationJobRegistry.cs`, fullest public creation overload (two existing shorter overloads omit options and optionally profile):

```csharp
public Task<(GenerationJob Job, bool Created)> CreateAsync(
    Guid workspaceId, string idempotencyKey, string projectId, string manifestVersion,
    string manifestSha256, string manifestSnapshot, PinnedArchitectureProfile profile,
    PinnedGenerationOptions options, CancellationToken cancellationToken = default);
```

Caller GenerationEndpoints; pins exact snapshot, profile/toolchain/options and request fingerprint. One unique workspace/key; identical replay returns Created=false; changed candidate throws IdempotencyConflictException. No generator execution in HTTP request. Profile validation and digest verification precede insert. Cancellation passed to EF. Related tests `GenerationJobPersistenceTests.cs`, `GenerationJobRoutesIntegrationTests.cs`. AF-B05.

F-06..11 — same registry:

```csharp
public Task<GenerationJob?> GetAsync(Guid workspaceId, Guid jobId, CancellationToken cancellationToken = default);
public Task<GenerationArtifact?> GetArtifactAsync(Guid workspaceId, Guid jobId, Guid artifactId, CancellationToken cancellationToken = default);
public Task<GenerationJob?> ClaimNextAsync(string workerId, CancellationToken cancellationToken = default);
public Task<bool> RenewLeaseAsync(Guid jobId, string workerId, int attemptCount, CancellationToken cancellationToken = default);
public Task CompleteAsync(Guid jobId, string workerId, int attemptCount, IReadOnlyCollection<GenerationArtifactInput> artifacts, CancellationToken cancellationToken = default);
public Task FailAsync(Guid jobId, string workerId, int attemptCount, string failureCode, string failureDetail, CancellationToken cancellationToken = default);
```

Reads filter workspace and artifact/job relation. Claim uses transactional SKIP LOCKED and increments attempt; exhausted expired jobs fail. Renewal atomically requires unexpired worker/attempt. Complete verifies artifact metadata then saves artifacts/status; Fail requeues or terminates and sanitizes failure. Both throw InvalidOperationException for ownership missing at read time. **Gap:** completion/failure ordinary tracked SaveChanges can race reclaim after ownership read; lease expiry is not included in those reads. Require an independently verified stale-finalizer race test before claiming complete attempt fencing. Tests `GenerationJobPersistenceTests.cs`, `GenerationWorkerRuntimeTests.cs`. AF-B06/07.

F-12 — `ControlApi/Workers/GenerationWorker.cs`, existing public interface:

```csharp
Task<IReadOnlyCollection<GenerationArtifactInput>> GenerateAsync(GenerationJob job, CancellationToken cancellationToken);
```

`IGenerationExecutor` implementations are `PinnedManifestGenerationExecutor` and `ApplicationStarterGenerationExecutor`; host composition chooses executor. Worker calls GenerateAsync with linked cancellation, independently renews lease, calls CompleteAsync, logs job/workspace/attempt with ActivitySource `BusinessForge.GenerationWorker`. Shutdown leaves lease for recovery; loss of renewal cancels work. Failure logs exception type, persists safe detail. Caller must not log snapshot/secret/process output. Manifest executor writes only manifest.json: Completed does not promise a ZIP. Tests `GenerationWorkerRuntimeTests.cs`, `GenerationPublishGateSafetyTests.cs`.

F-13 — `ControlApi/Workers/IStarterSourceGenerator.cs`, internal adapter:

```csharp
Task GenerateAsync(string manifestPath, string profilePath, string targetPath, CancellationToken cancellationToken);
```

Caller starter executor; `EngineStarterSourceGenerator` implements. Starter validates pinned options/profile/toolchain and manifest hash, limits source size/file count, emits attempt-prefixed inventory/ZIP and verifies source. Trusted repository root is build-tool location, not implicit business data. Inputs must be materialized from pinned DB snapshots. Related tests `GenerationWorkerRuntimeTests.cs`. Independent extracted app runtime remains BF-CLEANROOM-ACCEPTANCE-01 acceptance, not interface existence.

F-14..16 — `ControlApi/Persistence/GenerationArtifactStore.cs`:

```csharp
public Task<GenerationArtifactInput> WriteAsync(Guid workspaceId, Guid jobId, string kind, string relativePath, Stream content, CancellationToken cancellationToken = default);
public Task<GenerationArtifactInput> DescribeAsync(Guid workspaceId, Guid jobId, string kind, string relativePath, CancellationToken cancellationToken = default);
public Task<VerifiedGenerationArtifact> OpenVerifiedReadAsync(Guid workspaceId, GenerationArtifact artifact, CancellationToken cancellationToken = default);
```

Filesystem effects: write temporary file then atomic move; describe computes SHA256/length; open verifies metadata then returns stream/content type. Path scope and metadata lookup must both hold. IOException/InvalidDataException → endpoint 503; no partial success. Caller owns returned stream disposal. Hash/read reopening requires integrity/race coverage; do not claim an immutable storage guarantee from checksum alone. Related tests `GenerationJobRoutesIntegrationTests.cs`, `GenerationJobPersistenceTests.cs`. AF-B07.

F-17 — `ModelGen/Execution/AsyncPipeline/AsyncFlowCompiler.cs`:

```csharp
public static Task<CompiledAsyncFlow> CompileAsync(string manifestDirectory, string schemaPath,
    string projectId, string flowId, int maxDegree = 4, int maxNodes = 256,
    int maxResultBytes = 1_048_576);
```

Compiles with ManifestCompiler → selects validated IR snapshot → feature/method registry → graph validation → mapper → bounded compiled Flow. Unknown project/Flow/diagnostics throw InvalidOperationException. This method has no CancellationToken parameter; do not invent cancellation support. Runtime capability must be determined from mapper/runtime and endpoint/source/standalone tests, separately from proposed canvas operators. Tests `CompiledAsyncFlowTests.cs`; local edited Flow endpoints/runtime require separate candidate verification. AF-B04.

F-18..21 — `Application/Features/Catalog/WorkspaceCatalogContracts.cs`, reusable existing catalog ports:

```csharp
Task<CatalogResult<CatalogPage<TRecord>>> ListAsync(CatalogActor actor, CatalogPageRequest request, CancellationToken cancellationToken);
Task<CatalogResult<CatalogResource<TRecord>>> GetAsync(CatalogActor actor, Guid id, CancellationToken cancellationToken);
Task<CatalogResult<CatalogResource<TRecord>>> CreateAsync(CatalogActor actor, TCreate input, CancellationToken cancellationToken);
Task<CatalogResult<CatalogResource<TRecord>>> UpdateAsync(CatalogActor actor, Guid id, string? expectedETag, TUpdate input, CancellationToken cancellationToken);
```

Owners `IWorkspaceCatalogReader<TRecord>` and `IWorkspaceCatalogWriter<TRecord, in TCreate, in TUpdate>`. Apply trusted actor scope before count/page; no implicit delete. CatalogStatus includes Forbidden/NotFound/Invalid/PreconditionRequired/Conflict. These are declarations; listing them does not establish a fully wired project database catalog. Adapter-specific tests and API bindings remain inventory work.

## HTTP and data contracts

Existing `ControlApi/Contracts/GenerationContracts.cs` declares:

```csharp
public sealed record CreateGenerationJobRequest(string ManifestVersion, string ManifestSha256);
public sealed record GenerationArtifactResponse(Guid Id, string Kind, string RelativePath, string Sha256, long SizeBytes);
```

GenerationJobResponse contains Id/Status/ProjectId/ManifestVersion/ManifestSha256/AttemptCount/timestamps/ArtifactRefs plus optional profile/toolchain/options hashes and GenerationOptions. Current request has neither revisionId nor explicit packageKind; those are **proposed** in [pipeline specification](../BF-FACTORY-PIPELINE-01/README.md). The backend-spec.md companion is still a local draft.

| Current route | Authority / behavior | Test association |
| --- | --- | --- |
| POST `/api/projects` | Editor; CreateProjectRequest(Slug,Name,Description); project creation does not itself prove revision+job atomic onboarding | ProjectRegistryWorkspaceScopeTests |
| GET `/api/projects`, `/{projectId}`, `/{projectId}/manifest` | Workspace project discovery/read; file-backed registry remains a DB-only remediation concern | ProjectRegistryWorkspaceScopeTests |
| GET `/api/projects/{projectId}/revisions/head`, `/revisions/{revisionId}` | Authorized scoped revision reads | ProjectRevisionStoreTests |
| POST `/api/projects/{projectId}/revisions/validate`, `/revisions` | Validate or CAS append; rejected candidate must not mutate head | ValidateRevisionDraftTests |
| GET `/api/projects/{projectId}/revisions/{revisionId}/permission-review`; POST `/revision-approvals` | Revision-specific review/approval; never permission auto-approval | Revision approval tests must be linked per case |
| GET/PUT `/api/projects/{projectId}/settings` | Scoped architecture/settings read/write | Project endpoint/settings tests must be linked per case |
| POST `/api/projects/{projectId}/generation-jobs` | Editor; one Idempotency-Key; current head/version/digest check; 202 new, 200 replay, 409 key conflict, 422 missing required revision/digest/options, 400 bad argument, 503 unavailable | GenerationJobRoutesIntegrationTests |
| GET `/api/generation-jobs/{jobId}` and `/artifacts/{artifactId}` | Viewer, workspace scoped; 404 when absent/foreign | GenerationJobRoutesIntegrationTests |
| GET `/api/generation-jobs/{jobId}/artifacts/{artifactId}/content` | Viewer; verified file stream; corruption/missing →503 | GenerationJobRoutesIntegrationTests |

Exact endpoint delegate parameter signatures remain in owning source; they are not typed public application interfaces. Full HTTP inventory for auth, membership, GitHub, MCP, catalog and operations is outstanding. Flow route is under active shared edits and must be tested at final candidate before its runtime support is promoted.

## Event and agent handoff contracts

Existing execution ports in `Application/Abstractions/Execution/ExecutionRuntimePorts.cs`:

```csharp
public sealed record OutboxEnvelope(WorkspaceProject Scope, Guid MessageId, string CommandKey,
    string EventType, string EventVersion, JsonElement Payload, string TraceId, string? CorrelationId);
Task<AppendOutcome> AppendAsync(OutboxEnvelope message, CancellationToken cancellationToken);
Task<DispatchOutcome> DispatchAsync(OutboxClaim claim, CancellationToken cancellationToken);
Task<bool> TryRecordAsync(WorkspaceProject scope, Guid messageId, string consumerId, CancellationToken cancellationToken);
Task<ContractResult<ScheduledJobId>> EnqueueAsync(JobScheduleRef schedule, DateTimeOffset fireTimeUtc, ScheduledJobPayload payload, CancellationToken cancellationToken);
Task<JobClaim?> ClaimAsync(string workerId, TimeSpan lease, CancellationToken cancellationToken);
Task<JobOutcome> RunAsync(JobClaim claim, CancellationToken cancellationToken);
```

Owners respectively IOutboxWriter/IOutboxDispatcher/IInbox/IScheduledJobDispatcher/IJobExecutor. Outbox append shares caller business transaction; inbox record shares consumer transaction; message/consumer dedup plus fence protects retries. These are business execution events/jobs, distinct from generation workers. No public persisted generation stage event stream was established by this inspection. Proposed generation receipts must bind job/attempt/stage/candidate/start/end/status/artifact hashes without pretending log messages are a durable stream.

Agent handoff reuses `scripts/bf-pipeline.sh` and `Engine/Quality/AgentPipelineCli.cs`; current `public static int Run(string[] args)` dispatches bounded pipeline commands. Proposed product workbench requires persisted authorized task/spec version, ownership/lease, dependency DAG, model/tool/skill versions, checkpoints and independent reviews. Do not imply current local receipt files already supply multi-user transactional orchestration. Stable task ID + candidate/spec digest + last successful step + next action must survive model/session change; secrets and hidden reasoning are excluded.

```mermaid
flowchart TD
    Requirement --> Spec[Versioned spec and acceptance cases]
    Spec --> Review[Independent review]
    Review --> Ready[Scope claim / reuse / ready]
    Ready --> Agent[Bounded implementation]
    Agent --> Evidence[Candidate SHA and test receipts]
    Evidence --> Independent[Independent business acceptance]
    Independent --> Maintainer[Maintainer release review]
```

## Priority gaps and inventory completion gate

1. P0 independent candidate: stale completion/failure after reclaim in GenerationJobRegistry; write a deterministic two-context PostgreSQL race test, then atomically finalize owned unexpired attempt and artifact metadata. Reuse EF transactions/conditional SQL; no new lease engine. Owned scope can remain registry plus persistence tests. Must pass pipeline ready/review before source edits.
2. P0 contract mismatch: revision/project slug permits hyphens while starter ValidateManifest requires `[a-z][a-z0-9_]*`. Choose canonical identifier/display slug mapping against schema and emitter requirements before implementation; do not merely weaken SQL/C# identifier safety.
3. P0 DB-only admission is configurable (`Generation:RequireDatabaseRevision`); fallback branch still calls GetManifestSnapshotAsync. Required factory target is explicit missing-revision failure for Studio→ZIP, with pinned sample data lineage and no file substitution.
4. P0 explicit fullstack selection/stage reporting and extracted-app acceptance need candidate-bound proof. An executor/ZIP or Completed status is insufficient.
5. Remaining exhaustive inventory must cover all declared and callable functions in Domain/Application/Infrastructure/ControlApi/ModelGen/Engine, constructors/overloads, exact source location, callers/callees, input/output, security/validation, exceptions/cancellation, transactions/effects/logging and a meaningful corresponding test or explicit MISSING test. Generate declaration discovery using existing .NET/Roslyn tooling where available; review mappings manually. An unreviewed regex signature dump is not completion.

Verification for this pass: source inspection and document creation only. Unit/integration/API/database/browser/clean-room checks NOTRUN; no source changes, services, migrations, publish or release performed by this document owner.
