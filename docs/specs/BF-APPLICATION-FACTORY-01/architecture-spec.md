# Architecture & Reality Audit — BF-APPLICATION-FACTORY-01

## 1. Six Separated Planes (Strict Runtime Isolation)

```mermaid
flowchart LR
    STUDIO["BusinessForge Studio (React 19 + Vite + Three.js + Tailwind)"] -->|HTTP Bearer| CP["Control Plane (BusinessForge.ControlApi)"]
    CP -->|EF Core| DB[("PostgreSQL MetadataDbContext")]
    CP -->|Enqueue/Execute| GEN["Generation Engine (BusinessForge.Engine + ModelGen)"]
    GEN -->|Emits Standalone ZIP| APP["Generated App (.NET 10 + React + PostgreSQL)"]
    CP -->|GitHub App / Git CLI| PUB["Publication Plane (origin/main)"]
    MCP["AI Agent / MCP (BusinessForge.Mcp)"] -->|Read/Proposal Tools| GEN
```

## 2. Verified Implementation Inventory (`11a11b98`)

| Area | Status | Verified Source / Evidence | Confirmed Gaps |
|---|---|---|---|
| Control Plane Auth & Users | `WIRED` | `SessionEndpoints.cs`, `UserEndpoints.cs`, `WorkspaceAssignmentEndpoints.cs`, `MetadataDbContext.cs` | UI user/workspace admin screens partial |
| Projects, Manifests & Revisions | `WIRED` | `ProjectEndpoints.cs` (`/api/projects/*`, `/revisions/validate`, `/revision-approvals`) | DB-only discovery fallback still exists in `ProjectRegistry.cs` |
| Business Definition & IR Compiler | `EXISTING` | `ManifestCompiler.cs`, `BusinessIrCompiler.cs`, `GenerationPlanCompiler.cs` | Blank/Wizard onboarding UI missing (`BF-ONBOARDING-01`) |
| Entity, Rule, API Validation, Perm Diff UI | `PARTIAL` | `EntityDesigner`, `feature-rule-draft.ts`, `ApiValidationDesigner.tsx`, `PermissionDiff.tsx` | Missing Query/Command/Workflow visual authoring UI |
| Execution Flow 1.1 & Simulation | `PARTIAL` | `ExecutionGraph.cs`, `IAsyncExecutionNodeExecutor`, `BF-FLOW-STUDIO-01/*` | Runtime parallel join, loops (`While/DoWhile/ForEach`), subflows, and visual canvas not wired end-to-end |
| Validators (`BE-08`) | `EXISTING` | `ValidatorEmitter.cs`, `ValidatedCreateEmitter.cs` | Not wired into live `ApplicationGenerator` path for all domains |
| Architecture Gate (`AR-04`) | `EXISTING` | `ArchitectureConformanceValidator.cs`, `BusinessForge.ArchitectureAnalyzer` | Not enforced inside ControlApi ZIP publication path |
| Studio Component Kit & Design System | `PARTIAL` | `shared/ui/{Button,FormField,Panel,Tabs,AppShell,ThemePicker}`, `shared/design-system/{tokens,tailwind}.css` | Missing DataTable, DatePicker, Modal/Drawer primitives, Kanban, Charts; legacy `style.css` still present |
| Studio 3D User Guide & Modal | `PARTIAL` | `UserGuideWorkbench.tsx`, `GuideScene3D.tsx`, `GuideModal.tsx`, `guide-modal.ts` | `GuideModal` wired in `ProjectWorkbench.tsx` (via prop); `WorkspaceDashboard.tsx` wiring pending `BF-STUDIO-PREFS-01` merge |
| Code Visualization & Impact (`V-04`, `V-05`) | `PARTIAL` | `CodeImpactAndPreviewService.cs`, `GraphViews.tsx`, `ICSharpSourceIndexer`, `ITypeScriptSourceIndexer` | Interactive canvas and authenticated Git blob source preview incomplete |
| GitHub Publication (`G-01..07`) | `PARTIAL` | `MainPublisher.cs`, `InstallationConnectionService.cs`, `GenerationLeaseService.cs` | Live GitHub App token exchange & durable PostgreSQL lease unverified |
| MCP Server & App (`BF-MCP-READ-01`) | `PROTOTYPE` | `FactoryMcpServer.cs`, `FactoryTools.cs`, `FactoryApp.tsx`, `descriptor-guard.ts` | Read tools partial (`describe_project`), write tools not approved/implemented |
| Clean-Room ZIP Acceptance (`C-06`) | `PARTIAL` | `IntegrationAndE2ETests.cs` (`StarterVerified` for CRM) | HRM & Inventory lack rule examples; clean-room DB/browser acceptance `NOTRUN` for non-CRM |

## 3. Project Dependency Graph (.NET Solution)

```mermaid
flowchart TD
    API["BusinessForge.ControlApi"] --> APP["BusinessForge.Application"]
    API --> INFRA["BusinessForge.Infrastructure"]
    API --> ENG["BusinessForge.Engine"]
    API --> GENM["BusinessForge.GeneratedModels"]
    INFRA --> APP
    INFRA --> MG["BusinessForge.ModelGen"]
    ENG --> MG
    APP --> DOM["BusinessForge.Domain"]
```
