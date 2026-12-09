# 02. UI architecture and system boundaries

Canonical references: [system](../platform/system-architecture.md), [blueprint](../engine-blueprint.md), [execution graph](../platform/execution-graph.md), [business schema](../business/business-schema.md), [scaffold graph policy](../../../architecture/rules/scaffold.json). Arrows show calls or dependency direction, not new APIs. Dashed edges indicate proposed distribution or unverified host wiring.

## A. Context, planes and project dependencies

~~~mermaid
flowchart LR
    author[Workspace author/reviewer] --> studio[Studio · Control Plane]
    studio --> api[Control API]
    api --> metadata[(Workspace metadata and revisions)]
    api --> worker[Generation worker · Generation Plane]
    worker --> bundle[Verified starter source and receipts]
    consumer[Business app user] --> product[Generated Application Plane]
    bundle --> product
    bundle --> review[Reviewed publish · Publication Plane]
    review --> github[GitHub main]
    host[MCP host] -. App bridge pending .-> api
~~~

~~~mermaid
flowchart TD
    subgraph Runtime [Five runtime layers]
      UI[Studio or generated React UI] --> HTTP[API/composition]
      HTTP --> APP[Application use cases and ports]
      APP --> DOM[Domain invariants]
      HTTP --> INF[Infrastructure adapters]
      INF --> APP
    end
    HTTP --> ENGINE[BusinessForge.Engine]
    HTTP --> OUTPUT[GeneratedModels projections]
    ENGINE --> GEN[BusinessForge.ModelGen]
    INF --> GEN
    GEN --> IR[Compiler-only typed inputs and emitters]
~~~

C# solution/project dependencies are checked in Release against the scaffold policy; the UI edge is HTTP, not a project reference. API composition owns persistence wiring. Feature UI may consume explicitly permitted adapters; [ADR 0003](../../../architecture/adr/0003-studio-feature-boundaries.md) governs import boundaries. `shared/ui` cannot import app, feature, API/session gateways, or generated entities.

## B. Definition to generated app, and publication

~~~mermaid
flowchart LR
    draft[Versioned Business Definition] --> parse[ModelGen parse and bind]
    parse --> ir[Business IR]
    ir --> plan[GenerationPlan DAG plus pinned profile/toolchain]
    plan --> scaffold[Bootstrap / models / database]
    scaffold --> backend[Backend adapter]
    backend --> frontend[Frontend adapter]
    frontend --> verify[Verify build and inventory]
    verify --> zip[Standalone .NET and React]
    zip --> approval[Independent business acceptance and approval]
    approval --> push[Verified fast-forward main]
~~~

~~~mermaid
sequenceDiagram
    actor U as Editor
    participant W as Studio Workbench
    participant A as Control API
    participant P as Revision/Job stores
    participant G as Generation Worker
    U->>W: Save revision, then Generate
    W->>A: Commit with base revision and snapshot digest
    A->>P: Validate, authorize, append immutable revision
    P-->>W: Committed revision or conflict
    W->>A: Enqueue exact manifest digest with idempotency key
    A->>P: Persist pinned job
    G->>P: Claim lease, validate pinned inputs
    G->>G: Generate and verify active attempt
    W->>A: Fetch job/artifacts by scoped IDs
    A-->>W: Status and verified artifact metadata
~~~

Generation cannot authorize publication. Publication reads the latest Git head, verifies the reviewed snapshot, uses the existing fast-forward policy, and records a receipt; Studio has no new publish button in this scope. See [GitHub publication](../../operations/github-publication.md). Generated runtime UI calls its own generated API only and must start without Studio.

## C. UI component and theme distribution (proposed)

~~~mermaid
flowchart LR
    Spec[Semantic token spec and reviewed source]
    Spec --> S[Studio CSS token output]
    Spec --> T[Versioned standalone template snapshot]
    Host[Host theme] --> M[MCP scoped aliases]
    S --> Primitives[Studio primitives]
    Primitives --> Features[Feature composites and screens]
    T --> Starter[Standalone generated React shell]
    Features --> A[Control API gateway]
    Starter --> B[Generated Web API]
    M -. allowlisted tool bridge .-> C[MCP adapter]
~~~

## D. Maintainability patterns for Studio (proposed extension)

Extend [ADR 0003](../../../architecture/adr/0003-studio-feature-boundaries.md);
do not replace it with a new framework or copy the .NET layers into React.
The public boundary remains the existing Control API. Screens keep their
URLs, roles, stable IDs and business rules. These patterns are for the Studio
control plane, not conventions to impose on generated apps or MCP hosts.

| Pattern | What it owns | Existing example and next split |
| --- | --- | --- |
| Composition root | Mount, session lifetime and screen composition | `app/App.tsx` owns the in-memory session. Keep it thin; do not move workbench state into a global store. |
| Container / Presenter | A container maps feature state and actions; a presenter receives props, renders and emits user intent | `WorkspaceDashboard` currently mixes composition with list rendering. When changing Projects, extract a feature-owned catalog presenter; keep `ProjectCreateForm` if present rather than making a second form. |
| Feature controller hook | Coordinates reads, effects, messages and cancellation; exposes a screen-facing view model | Reuse `useProjectCatalog` and `useProjectDraft`. Extract reducer state only where transitions (history, busy, conflict) warrant it; keep network effects outside the reducer. |
| Command + pure model functions | Typed edits and transition rules; receives values, returns a new value or a diagnostic | `applyModelEdit` already owns draft transformations. Graphs remain projections of the parsed definition, not a second editable model. |
| Port / Adapter | The feature owns the contract; the adapter delegates to typed HTTP transport | Keep `ProjectRevisionGateway` and its injected implementation. Do not create another DTO, generic Repository, event bus or DI framework. |
| Composition + semantic tokens | Reusable visual primitives, no network or permissions | `shared/ui` owns tokens, labels, focus and primitives. Feature owns forms and business permission display. A primitive may have local presentation state, not workspace or draft persistence. |

~~~mermaid
flowchart LR
  Shell["App / session"] --> Container["Workbench container"]
  Container --> Hook["useProjectDraft"]
  Container --> View["Workbench presenter"]
  View --> UI["shared/ui + tokens"]
  Hook --> Model["Pure draft commands / guards"]
  Hook --> Port["ProjectRevisionGateway"]
  Port --> Adapter["Typed session-api adapter"]
  Adapter --> API["Control API: authoritative rules"]
~~~

### Studio layout: shell, standards, and feature ownership

| Location | Owner and responsibility |
| --- | --- |
| `app/` | Mount, session lifetime, global CSS and cross-feature composition. |
| `features/auth/` | Sign In interaction and form state. Other screens stay with their owning feature; the workspace dashboard composes them. |
| `shared/styles/` | Canonical Studio CSS tokens, typography and theme values; load once in the shell. |
| `shared/ui/` | Primitives, composites and feedback that implement the design system; no HTTP imports. |
| `shared/api/` and `shared/contracts/` | Common transport and typed boundaries; a feature's business adapter stays with that feature. |
| `generated/` | Compiler-owned output only. |
| `features/<feature>/assets/` or `shared/assets/` | Add only for assets with a real consumer; don't mix uploads or generated output with handwritten assets. |

State stays with its owner; there is no new global Infrastructure/State store.
Load the same existing token stylesheet before app CSS. This move does not
approve new themes, routes, a package, or a styling framework.

### Example: one Workbench change without moving the whole tree

Names marked proposed below are optional additions within the existing
`features/business-definition/` folder. No empty layer folders, barrel
exports, or sweeping renames. Start with one screen and preserve imports
that already obey the dependency policy.

| File / symbol | Responsibility | Test boundary |
| --- | --- | --- |
| `ProjectWorkbench.tsx` (existing) | Container: select tab, compose existing panels, wire save/generate/leave intent | Browser: dirty Back cancels or leaves only on explicit discard. |
| `WorkbenchView.tsx` (proposed, only if the container remains dense) | Render visible state and callbacks; no HTTP, token or policy calculation | Component/browser: selected tab has focus and an associated panel. |
| `useProjectDraft.ts` (existing) | Own the loaded revision, draft, undo/redo, busy/conflict and mutations. Cancel stale effects on workspace/actor/project change. | Hook/adapter fixture: stale reply cannot replace the next project's state; conflict preserves draft. |
| `workbench-state.ts` (proposed) | Pure event transitions only if needed; never store duplicate derived flags. | Table-driven tests: cancel, discard, invalid draft, save pending, and conflict. |
| `project-revision-gateway.ts` (existing) | Keep `load`, `commit` and `enqueue` signatures; use a fake at the test boundary | Adapter/contract test: existing typed inputs, cancellation, revision/digest and idempotency key remain intact. |

### Invariants and migration order

- One owner per state: App owns session; catalog owns project-query state;
  Workbench owns project revision and draft; visual components own only visual
  controls. Derive `canGenerate` and dirty indicators instead of storing copies.
  UI permissions are affordances; Control API still authorizes every mutation.
- Cancel stale reads and ignore late results for another scope. Save and
  generate are explicit commands; never auto-retry a write after an ambiguous
  response. Keep the existing conflict/reload flow.
- Preserve `app → features → shared`. Feature-to-feature dependencies require
  a reviewed edge in [scaffold policy](../../../architecture/rules/scaffold.json);
  no new imports in the opposite direction. Keep pure modules and presenters
  off the transport; current ESLint verifies architectural edges, not every
  within-feature presenter rule. Add a negative fixture before claiming the
  stronger rule is enforced.
- First protect dirty Back/Reload and fix tab focus in the existing Workbench
  slice ([UIX-05](11-implementation-handoff.md)); then extract presentation from
  Projects when [UIX-04](../../specs/UIX-04/README.md) is in scope. Change tokens
  or integrate a styling library separately, not during a behavior refactor.
- Acceptance: run the relevant Workbench/Projects tests, `frontend-lint.sh`,
  and TypeScript. Then run a focused real-browser fixture covering
  Cancel → keep draft, Discard → leave, keyboard tab traversal, and viewer
  restrictions. Unit tests alone are not browser acceptance. No new package,
  router, endpoint or migration is needed for this design.

## Diagram detail: from component boundaries to publication

### Runtime containers and network boundaries

~~~mermaid
flowchart LR
    browser[Studio React browser] -->|same-origin HTTP in dev| vite[Vite proxy]
    vite --> api[Control API .NET host]
    api --> db[(PostgreSQL metadata · when enabled)]
    api --> fs[Workspace and artifact stores]
    api --> worker[Hosted Generation Worker]
    worker --> engine[.NET Engine and ModelGen]
    genBrowser[Generated React browser] --> genApi[Standalone generated Web host]
    genApi --> businessDb[(Business database)]
~~~

### Studio component calls and state

~~~mermaid
flowchart TD
    main[main.tsx] --> app[App · memory session]
    app --> sign[SignIn · local form]
    app --> dash[WorkspaceDashboard · local selection]
    dash --> catalog[Project catalog hook / gateway]
    dash --> work[ProjectWorkbench · selected project]
    work --> draft[useProjectDraft · local edits and revision state]
    draft --> gateway[ProjectRevisionGateway]
    work --> g[GraphViews · derived state]
    work --> exp[GenerationExplorer · scoped attempt]
    sign --> client[session-api.ts]
    catalog --> client
    gateway --> client
    exp --> client
~~~

### Build-time project reference map

~~~mermaid
flowchart LR
    API[ControlApi] --> App[Application]
    API --> Dom[Domain]
    API --> Infra[Infrastructure]
    API --> Eng[Engine]
    API --> Out[GeneratedModels]
    App --> Dom
    Infra --> App
    Infra --> Gen[ModelGen]
    Eng --> Gen
    API -. analyzer-only .-> Rules[ArchitectureAnalyzer]
~~~

Each arrow corresponds to a reference checked by the scaffold policy; the analyzer edge is compile-time only.

### Generation adapter execution

~~~mermaid
flowchart TD
    plan[Validate plan · pins · adapter registry] --> b[bootstrap]
    b --> m[models]
    m --> d[database]
    d --> be[backend]
    be --> fe[frontend]
    m --> i[inspection]
    fe --> v[verify]
    i --> v
    v --> out[Inventory and verified export]
~~~

This is a simplified dependency view. The versioned plan declares adapter inputs and all exact edges; a feature may not add a step or invent a dependency in UI.

### Standalone generated app

~~~mermaid
flowchart LR
    shell[Generated shell · own pnpm lock] --> typed[Generated typed API client]
    typed --> web[App.Web minimal API]
    web --> app[App.Application]
    app --> domain[App.Domain]
    web --> infra[App.Infrastructure]
    infra --> app
    infra --> db[(PostgreSQL business database)]
    custom[Custom extension slots] --> shell
~~~

### Publication controls

~~~mermaid
flowchart LR
    bundle[Verified starter source] --> check[Clean-room acceptance and reviewed change set]
    check --> remote[Read current GitHub main]
    remote --> compare{Fast-forward and approved candidate?}
    compare -->|No| stop[Reject · keep candidate separate]
    compare -->|Yes| push[Push exact commit]
    push --> verify[Read remote SHA and persist receipt]
~~~

## D. Typed contracts and failure ownership

| Owner and source | Caller → existing interface or function → output | Failure and evidence |
| --- | --- | --- |
| Studio business-definition [gateway](../../../src/BusinessForge.Studio/src/features/business-definition/project-revision-gateway.ts) | `useProjectDraft` → `ProjectRevisionGateway.load(token,projectId,signal): Promise<ProjectManifest>`; `commit(token,projectId,baseRevisionId,canonicalSnapshot,digest,signal): Promise<ProjectRevision>`; `enqueue(token,projectId,schemaVersion,digest,idempotencyKey,signal): Promise<GenerationJob>` | Retain draft on validation/conflict; cancel stale reads; session tests and [real revision smoke](../../../tests/E2E/studio-revision-real-browser-smoke.cjs) |
| Studio [authoring contracts](../../../src/BusinessForge.Studio/src/shared/contracts/studio-authoring.ts) | Feature owns `ApiValidationDesigner` and `GenerationExplorerGateway` via existing adapters; the UI receives preview/diagnostics or scoped job/artifact metadata | An unavailable validator cannot authorize Save. Preserve permission/attempt and integrity errors; existing focused tests in [10](10-ui-quality-gates.md) |
| Control API [worker contract and wiring](../../../src/BusinessForge.ControlApi/Workers/ApplicationStarterGenerationExecutor.cs) | `IGenerationExecutor.GenerateAsync(GenerationJob, CancellationToken): Task<IReadOnlyCollection<GenerationArtifactInput>>`; native adapter calls Engine | Pinned input mismatch and missing reports fail export; [worker tests](../../../tests/BusinessForge.ControlApi.Tests/Services/ApplicationStarterExecutorTests.cs) |
| Engine [frontend adapter](../../../src/BusinessForge.Engine/Generation/Emitters/FrontendGeneration.cs) | `ApplicationGenerator` → `FrontendGeneration.EmitFrontend` emits typed client, shell and standalone build inputs | No manual output edits; deterministic inventory, preserved custom files; [Engine tests](../../../tests/BusinessForge.Engine.Tests/IntegrationAndE2ETests.cs) |
| MCP [transport](../../../src/BusinessForge.Engine/Mcp/FactoryMcpServer.cs) + [typed tools](../../../tools/BusinessForge.Mcp/FactoryTools.cs) | Tool handlers and host prototype are separate. See [07](07-mcp-app-ui.md) for exact proven boundary and intended adapter. | Host transport test and structured delivery are proposed, not inferred from class-level tests |

Project modules outside UI remain documented by their canonical architecture contracts. For any new cross-layer port, use the existing [architecture template](../../../config/agent-pipeline/templates/architecture-spec.md), record exact namespace/signature and test before implementation.
