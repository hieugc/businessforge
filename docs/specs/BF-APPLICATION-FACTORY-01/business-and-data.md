# Business and data contract — BF-APPLICATION-FACTORY-01

Status: DRAFT, source-backed specification; no release or runtime acceptance implied. Inspection baseline 2026-12-10: HEAD `ce2a0ca8842a4ba6ea18c660e3682796853b158c`; shared working tree contains pre-existing edits. This document does not supersede schema definitions or child contracts. It coordinates [factory acceptance](../factory-acceptance.md), [onboarding](../BF-ONBOARDING-01/README.md), [Flow](../BF-FLOW-STUDIO-01/README.md), [pipeline](../BF-FACTORY-PIPELINE-01/README.md), [clean room](../BF-CLEANROOM-ACCEPTANCE-01/README.md), and [agent workflow](../BF-AGENT-WORKFLOW-01/README.md). Current-state claims below were inspected in source; acceptance cases are NOTRUN in this documentation pass.

## Actors and scope

| Actor | Business authority | Denial rule |
| --- | --- | --- |
| Viewer | Read authorized workspace projects, revisions, jobs and artifact content | Cannot enqueue or commit |
| Editor | Create project, validate/commit revision, configure supported profile, enqueue generation | Cannot assert workspace/role in request payload |
| Admin / maintainer | Manage authorized membership; review acceptance and release | Admin is not automatic independent reviewer |
| Generation worker | Claim one job attempt, renew lease, write attempt artifacts and report outcome | No membership delegation, release approval or destructive migration |
| Coding agent | Consume task/spec and scoped inputs, produce implementation/evidence | No implicit approval, arbitrary write tools, secrets or ownership override |
| Generated application operator | Run extracted published app with its own configuration and database | No dependency on Studio account, checkout or metadata database |

Roles are workspace roles checked by ControlApi authorization. Generated application authorization is a separately generated business permission model. Do not copy Studio roles into generated business permissions implicitly.

## Business definition and use cases

The canonical specification is versioned Business Definition validated to typed Business IR. It owns entities, stable IDs, features/query/commands, invariants, permissions, lifecycle workflows and execution Flows. Architecture profiles and generation options describe how a revision is built. GenerationPlan describes build-time steps; it is neither a business Flow nor an entity lifecycle.

| Requirement / use case | Invariant / exception | Source / child contract | Acceptance |
| --- | --- | --- | --- |
| AF-B01 / create application | Wizard creates authorized project, commits exact validated revision, then enqueues that digest. Persist recoverable progress; no job before saved revision | ProjectEndpoints, ProjectRevisionStore; BF-ONBOARDING-01 | AFD-01: blank project → revision → job; back/retry never duplicates job |
| AF-B02 / design business | Common entity/field/relationship/feature/rule/permission edits update one canonical draft, validate before commit | BF-BUSINESS-DESIGNER-01, IProjectRevisionValidator | AFD-02: valid and rejected edits; rejected/foreign/stale writes change no head |
| AF-B03 / save concurrently | Exact digest matches snapshot; expected base equals head; losing writer gets conflict, preserves draft | ProjectRevisionStore | AFD-03: two writers same base yield exactly one child |
| AF-B04 / execute supported Flow | Compile canonical Flow only; unsupported operators explicit diagnostics; simulation cannot mutate business data | BF-FLOW-STUDIO-01, AsyncFlowCompiler | AFD-04: valid branch and rejected operator; source and standalone capability parity required |
| AF-B05 / generate | Database revision/seed snapshot are authoritative Studio→ZIP inputs; immutable candidate determines retry | GenerationEndpoints, GenerationJobRegistry; factory-acceptance | AFD-05: remove repository fixtures; DB-backed generation works; missing revision fails explicitly |
| AF-B06 / monitor and recover | Pending → Running → Completed or retry Pending / terminal Failed; expired claim increments attempt; old attempt cannot finalize | GenerationWorker, GenerationJobRegistry | AFD-06: reclaim race, crash, cancellation, max-attempt exhaustion |
| AF-B07 / consume artifacts | Completed means executor completed, not clean-room accepted. Download verifies scope/hash/size | GenerationArtifactStore, BF-CLEANROOM-ACCEPTANCE-01 | AFD-07: corrupt/missing ZIP fails; fresh extraction runs UI→API→database |
| AF-B08 / transfer agent work | Approved spec digest, task ownership, base/candidate SHA, last successful step, blocker, next action and evidence survive session/model switch | BF-AGENT-WORKFLOW-01; Engine/Quality | AFD-08: second model resumes without changing scope or rewriting another agent's files |

## State machines and lifecycle

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> Validated: compiler accepts exact digest
    Validated --> Revision: authorized CAS commit
    Revision --> Pending: enqueue immutable candidate
    Pending --> Running: claim attempt
    Running --> Pending: retryable failure
    Running --> Running: expired lease reclaimed / new attempt
    Running --> Failed: attempts exhausted
    Running --> Completed: verified artifact finalization
    Completed --> CleanRoomAccepted: independent extracted-app evidence
    CleanRoomAccepted --> ReleaseReviewed: maintainer review
```

CleanRoomAccepted and ReleaseReviewed are acceptance concepts, not current `generation_jobs.status` values. Revision approval is separately persisted and binds revision/digest. Validation receipts are invalid after draft changes. A new revision never mutates a prior revision or silently retargets a pending job. Retention must not delete pinned inputs needed to reproduce a retained job.

## Actual database and storage boundaries

Current SQL owner is `ControlApi/Persistence/MetadataDbContext.cs` and its migrations. Project registry/settings/manifests currently also use workspace files in `Infrastructure/Persistence/Projects/ProjectRegistry*.cs`; auth membership has `FileWorkspaceMembershipStore`. These are not SQL tables and must not be represented as a completed database-only catalog. Generated CRM/HRM/Inventory EF contexts own application data separately. Domain scheduling uses `Persistence/Scheduling/DomainJobDbContext.cs` and separate migration history. Outbox/inbox adapters are separate execution infrastructure, not generation artifact records.

```mermaid
erDiagram
    generation_jobs ||--o{ generation_artifacts : "job_id FK cascade"
    project_revisions ||--o{ project_revision_approvals : "revision_id FK restrict"
    project_revisions o|..o{ project_revisions : "logical parent_revision_id; no configured FK"
    project_revisions }o..o{ generation_jobs : "logical project and digest; no revision FK"
```

Dotted relationships describe lineage only. No Project/Workspace SQL FK is configured in this metadata context. Workspace isolation is application-query enforcement; no inspected model definition establishes PostgreSQL RLS.

| Table | Columns / mapped types | Constraints and indexes |
| --- | --- | --- |
| `project_revisions` | `id`, `workspace_id` UUID; `project_id` varchar(100); nullable `parent_revision_id` UUID; `base_revision_key` varchar(32); `digest` varchar(64); `canonical_snapshot` text; `created_at` timestamptz | PK id; unique workspace/project/base; workspace/project/created index; append-only update/delete/truncate triggers |
| `project_revision_approvals` | `id`, `workspace_id`, `revision_id`, `approved_by` UUID; project_id varchar(100); digest varchar(64); approved_at timestamptz | PK id; unique workspace/project/revision; revision FK restrict. FK alone does not enforce matching workspace/project/digest |
| `generation_jobs` | id/workspace UUID; idempotency_key varchar(200); project_id/manifest_version varchar(100); manifest_sha256/request_fingerprint varchar(64); manifest_snapshot text; profile id/version varchar(100/50); profile/toolchain/options snapshot text and sha256 varchar(64), nullable; status varchar(32); worker_id varchar(200) nullable; attempt_count integer; lease_expires_at/claimed_at/completed_at nullable timestamptz; failure_code/detail varchar(100/1000) nullable; created_at timestamptz | PK id; unique workspace/idempotency; status/created and status/lease indexes. No revision_id column, no configured status/positive-size CHECK |
| `generation_artifacts` | id/job_id UUID; kind varchar(100); relative_path varchar(1000); sha256 varchar(64); size_bytes bigint; created_at timestamptz | PK id; job FK cascade; unique job/path; content itself is filesystem-owned |
| `domain_scheduled_jobs` | Id/WorkspaceId UUID; ProjectId/ScheduleId text; OccurrenceUtc/DueAtUtc timestamptz; Status text; Attempt integer; Fence bigint; LeaseUntilUtc nullable timestamptz; Worker/OutcomeCode nullable text; HandlerId/HandlerVersion/RevisionDigest text; PayloadJson jsonb | PK Id; unique workspace/project/schedule/occurrence; workspace/project/status/due index |
| `domain_schedule_cursors` | WorkspaceId UUID; ProjectId/ScheduleId text; ThroughUtc timestamptz; Fingerprint varchar(64) | Composite workspace/project/schedule PK |

Provider conventions above are Npgsql mapping expectations, not a substitute for inspecting generated SQL on a disposable PostgreSQL instance. Keep exact column casing from the scheduling model/migration; do not assume snake_case there.

## Transactions, isolation and migration requirements

Revision commit opens an EF transaction, acquires transaction-scoped `pg_advisory_xact_lock(hashtextextended(scope, 0))`, compares current head, inserts and commits. Unique base key supplies a second cross-process exclusion. Isolation level is not explicitly selected: PostgreSQL default is normally Read Committed; record actual fixture/server settings when validating. Approval shares the project lock. Never claim Serializable from advisory locking.

Job creation relies on unique workspace/idempotency plus fingerprint comparison, catches concurrent unique violation and returns the winner only for the identical candidate. Claim opens a transaction and uses `FOR UPDATE SKIP LOCKED`; renewal uses conditional update on worker/attempt/unexpired lease. Current completion/failure read ownership then save tracked state; a concurrent reclaim race must be tested and fixed with transactional row ownership or conditional finalization before asserting full fencing. Artifact filesystem writes and metadata commits are not one distributed transaction: attempt-scoped files, integrity checks, orphan retention/cleanup and recovery are required.

Existing metadata migrations: `20261123000000_InitialMetadata`, `20261124000000_AddGenerationArtifacts`, `20261125000000_AddGenerationJobLeases`, `20261126000000_AddProjectRevisions`, `20261130000000_EnforceProjectRevisionAppendOnly`, `20261130000001_AddArchitectureProfileSnapshots`, `20261209000000_PinGenerationOptions`, `20261209010000_AddProjectRevisionApprovals`. Scheduling: `20261209084929_AddDomainJobScheduling`. Migration creation/review and application remain separate; no destructive migration as a build side effect.

Proposed DB-only remediation must reuse EF/Npgsql and existing catalog ports: database-owned project/settings/catalog revision and pinned seed lineage, explicit migration/backfill from an operator-selected source, composite scope integrity, no live file fallback. Review revision ID persistence vs digest lineage in job admission; do not silently add a second mutable manifest. Missing database/capability → Blocked/503, missing revision → RevisionRequired, stale base → conflict. Existing `Generation:RequireDatabaseRevision` is conditional enforcement, not unconditional proof of this target invariant.

## Backup, tenancy and evidence

Back up metadata, authorized project catalog/settings, membership store and artifact blobs as one recoverable inventory with hashes and candidate lineage. Encrypt backups, restrict restore credentials, verify clean restore on disposable infrastructure, preserve append-only history and rotate secrets separately. RPO/RTO/retention values need an operations decision; none is invented here. Restored jobs must not reuse active worker leases; reconcile files and metadata before resumption. Generated app database backup/restore belongs to its operator and must not require Studio.

Focused existing suites: `ProjectRevisionStoreTests`, `ValidateRevisionDraftTests`, `ProjectRegistryWorkspaceScopeTests`, `GenerationJobPersistenceTests`, `GenerationWorkerRuntimeTests`, `GenerationJobRoutesIntegrationTests`, `GenerationPublishGateSafetyTests`, `CompiledAsyncFlowTests`. Existence is IMPLEMENTED test source, not PASS. Required evidence chain: AF-B requirement → use case above → child rule/architecture → [runtime function](runtime-contracts.md) → API/UI → table/file owner → test ID → candidate-bound independent receipt. No tests or database migrations were run for this document.
