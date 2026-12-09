# BusinessForge upgrade using businessfore_v2 as a reference

> Historical implementation notes below may refer to retired Python tools. Use the current [CLI reference](../../guides/cli.md) and check source before running older examples.

Audit base: BusinessForge `38b88875195b26f2faf17635189b97005581ea22`; local
businessfore_v2 `bd7a525ecbae946f0864203eae40795bd1658357`. Both main checkouts
contained local work. No source was copied from the reference. Its linked
blueprint is background, not execution evidence; it was not tracked at the
pinned local reference revision. No reference build was run.

## Phase 0: implementation mapping

| Capability | Main evidence | v2 evidence | Decision |
| --- | --- | --- | --- |
| Canonical input | `project-manifest-v1.schema.json`, `BusinessIrCompiler`, `FeatureMethodRegistry` | `compiler/contracts.ts` defines flows, but its manifest schema does not validate them and lacks reusable Methods | REUSE main; IMPLEMENT versioned optional Flow contract and exact callable references. SKIP v2 schema. |
| Execution flow | `WorkflowBinder` is a state machine; GenerationPlan is a build DAG | `operator-registry.ts`, `graph-simulator.ts`; loop, parallel and retry paths don't prove actual execution semantics | ADAPT graph/trace concepts only; IMPLEMENT typed conditions and progressively enable operators. |
| Generation jobs | `ExecutionGraph`, ModelGen `Execution/AsyncPipeline`, `GenerationArtifacts`, opt-in `ApplicationStarterGenerationExecutor` | `planner.ts`, `orchestrator.ts` schedule sequentially and use staging/hashes and best-effort rollback | REUSE main plan, writer, adapters, leases and artifacts. ADAPT bounded parallel scheduling only after ownership and output isolation are proven. |
| Profiles/emitters | One verified default profile; .NET/EF/OpenAPI/React starter reads and typed extension contracts | Six profile declarations, multiple emitters; declarations are not end-to-end builds | REUSE current target. IMPLEMENT each additional profile only with mapped adapters, conformance and Release regression. SKIP stack substitution. |
| Test/impact | `RevisionDiffer`, `MigrationRiskClassifier`, actual Release verifier; generated-app reports `NotRun` unless backed by real execution | `impact-analyzer.ts`, `ir-diff.ts`, `test-profile-runner.ts`; some probes run tools, others report simulated/hardcoded results | REUSE typed diff and real commands. ADAPT evidence format, IMPLEMENT impact graph, capability checks and test receipts. Never import simulated results as Passed. |
| Studio | `ProjectWorkbench` and `GenerationExplorer` exist | `FlowBuilderView.tsx` has canvas/draft/trace patterns | ADAPT UX when official graph contracts are ready; keep React and shared session client. No separate UI Flow model. |
| MCP | No production MCP server in main | `mcp-service.ts` scopes a custom JSON-RPC tool registry | ADAPT tool/authorization behavior; IMPLEMENT over existing .NET application services, no Node server. |
| Publisher | The publishing contract requires an approved, verified SHA; see the [GitHub guide](../../operations/github-publication.md) | v2 publisher/tests describe leases and receipts | REUSE exact-SHA/no-force protection. IMPLEMENT GitHub App configuration, scoped authorization and audit/retry only after verification. |

## Target ownership and dependency order

Keep .NET 10, ASP.NET Core, EF Core/PostgreSQL, React/TypeScript and the current
Clean Architecture/Modular Monolith/Vertical Slice profile. No new package is
required for the first contract slice: NJsonSchema and System.Text.Json are already in use.

1. Contracts: `business/schema/` and examples in `business/examples/flows/`;
   bind under `src/BusinessForge.ModelGen/Binding/Flows/`; keep typed definitions
   under `src/BusinessForge.ModelGen/IR/Flows/` beside the canonical IR.
2. Engine: simulation over the same typed contracts; add reusable application
   services before ControlApi endpoints or Studio wiring. Runtime Workflow
   transitions and generation execution retain their current owners.
3. Generation: validate plan before staging, build/verify, report real tests and
   retain custom-owned source. Only then add profile-specific emitters.
4. Studio: feature-first views under `features/`, reuse session/permissions;
   no parallel auth/service. Last: shared service integration, MCP, publisher.

## Capability status and evidence

| Task ID | Feature | Status | Files | Tests / evidence |
| --- | --- | --- | --- | --- |
| BF-V2-AUDIT | Reference mapping and ownership | DONE | This document | Pinned local tree inspection |
| BF-V2-FLOW-CONTRACT | Optional Flow contract and legacy digest compatibility | DONE | ModelGen, schema, examples | 6 focused tests: legacy hashes, valid and invalid graphs, branches, callable contracts and diff |
| BF-V2-FLOW-ENGINE | Operator execution, fixtures, bounded async behavior | IN_PROGRESS | ModelGen | Fixture-only If/Switch and step limit passed; callable execution, loops and parallel remain open |
| BF-V2-STUDIO | Native graph editing and trace | IN_PROGRESS | Existing React Studio | 14 definitions rendered under the Studio session shell in Chromium using a session fixture; editor and live routes remain open |
| BF-V2-VIEWS | Scripted standalone model/view prototypes | DONE | Manifest, fixture, run-feature.sh | 14 authenticated GET contracts and .NET/React Release builds verified |
| BF-V2-DELIVERY | Additional profile adapters, test/impact evidence, MCP and publish | TODO | Existing architecture/services/workers | Exact-commit CI, release and real configured service evidence |

Canonical task status remains `tasks/tasks.json`. The phase table is a trace
for this upgrade, not a claim that all linked capabilities are implemented.

## Flow 1.0: current runnable slice

The existing project manifest version stays `1.0`. Its optional
`businessFlows` array has an independently versioned graph contract. Absent or
empty Flow is omitted from the canonical IR. Existing CRM, HRM and Inventory
digests are checked against the pre-change baseline. Business Flow, entity
lifecycle Workflow and build-time GenerationPlan remain distinct.

ModelGen validates the graph and binds exact Feature/Method ID and version
against the existing symbol table. Start/End and typed If/Switch run on local
fixtures; two branches and the switch fallback are deterministic and traced.
A callable can be declared and typed but explicitly returns
`CallableNotExecuted` in simulation. This slice has no loops, parallel/join,
subflow, data mapping, error handling, or live callable side effects. It does
not evaluate arbitrary expressions. The standalone emitter rejects executable
Flow declarations rather than silently emitting incomplete source.

```bash
dotnet run --configuration Release --project src/BusinessForge.ModelGen -- \
  --input business/examples/flows --schema business/schema/project-manifest-v1.schema.json \
  --validate-only true --flow-simulate business/examples/crm-flow-simulation.json
dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --filter FullyQualifiedName~CompiledAsyncFlowTests
```

## Flow 1.1: validation-only parallel groups

An explicit Flow can opt into version 1.1 and use a parallel node
with a join node ID. The fork must have at least two distinct
outgoing parallel edges; all paths must reach its unique join. Cycles,
branches with outside ingress, overlapping branches and nested groups
are rejected before generation. Without trustworthy resource keys, the
binder rejects an effectful branch alongside another that may read or write
the same unknown resource. Read-only and pure branches can validate.
The sequential simulator reports ParallelExecutionNotSupported before
entering any branch. This adds no runtime execution and does not change
legacy Flow 1.0 manifests.

## Model/view inventory and generation

The same JSON manifest format drives
[`forge_factory_views.json`](../../../business/internal/forge_factory_views.json);
its optional fields describe **read-only model/view prototypes**, not the
canonical execution types or a new database for BusinessForge itself. A
[demo fixture](../../../business/fixtures/forge_factory_views.json) labels every row
Prototype; no generated test, MCP tool or publish receipt is fabricated.

| Surface | Models used for script-driven prototype |
| --- | --- |
| Flow editor and simulator | FlowDefinition, OperatorDefinition, FlowNode, FlowConnection, FlowDiagnostic, SimulationRun, ExecutionTraceStep |
| Architecture and generation | ArchitectureTarget, GenerationPlanSummary, ArtifactOwnership |
| Quality and impact | TestProfileSummary, ImpactFinding |
| Integrations and publication | IntegrationCapability, PublicationReceipt |

```bash
# Regenerate the read-only model/view inventory actually mounted in existing Studio.
bash scripts/generation/factory-views.sh --write
bash scripts/generation/factory-views.sh --check
# Generate standalone models, EF, read-only APIs, typed client and generic React lists.
bash scripts/generation/factory-views.sh --output generated-apps/forge-factory-views
```

The Studio page uses the existing login/workspace shell. It displays
definitions, not current workspace records, and does not call the preview
routes. The standalone generator keeps output isolated and never publishes
to GitHub. The command blocks if the output directory already exists.

### Next dependency-ordered tasks

1. Add typed data bindings and bounded loop/subflow semantics, with negative tests for incompatible types and missing bindings.
2. Bind real callable fixtures to the existing registry and define cancellation, join, and error propagation without enabling live side effects.
3. Wire authenticated validation/simulation services into the current Control API and Studio, then test with real session/workspace policies.
