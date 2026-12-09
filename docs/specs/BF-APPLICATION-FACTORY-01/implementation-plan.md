# Master Implementation Plan, Dependency Graph & Readiness — BF-APPLICATION-FACTORY-01

## 1. Priority & Dependency Graph

```mermaid
flowchart TD
    P0_1["P0: BF-ONBOARDING-01 (Wizard)"] --> P0_2["P0: BF-BUSINESS-DESIGNER-01"]
    P0_2 --> P0_3["P0: BF-FLOW-STUDIO-01 (Flow Runtime & Canvas)"]
    P0_3 --> P0_4["P0: BF-FACTORY-PIPELINE-01 (BE-08, AR-04, AR-05)"]
    P0_4 --> P0_5["P0: BF-CLEANROOM-ACCEPTANCE-01 (C-06)"]
    P1_1["P1: BF-COMPONENT-CATALOG-01"] --> P1_2["P1: BF-GENERATED-APP-DESIGNER-01"]
    P1_1 --> P1_3["P1: BF-UI-ACCESSIBILITY-01"]
    P0_4 --> P1_4["P1: Observability & Template Catalog"]
    P0_5 --> P2_1["P2: BF-AGENT-WORKFLOW-01 (Multi-Agent & MCP Write)"]
    P0_4 --> P2_2["P2: Multi-Profile & External Integrations"]
```

## 2. Readiness Matrix (Definition of Ready §12)

| Spec Bundle / Task | Status | Blockers / Missing Approvals |
|---|---|---|
| `BF-ONBOARDING-01` | `DRAFT` | Requires user decision on domain starter templates (`Blank`, `CRM`, `HRM`, `Inventory`) |
| `BF-BUSINESS-DESIGNER-01` | `DRAFT` | Requires approval for visual Feature/Query/Command/Workflow form scopes |
| `BF-FLOW-STUDIO-01` | `DRAFT` | Choice of React Flow (`@xyflow/react`) vs custom SVG/HTML canvas needs OSS license decision |
| `BF-COMPONENT-CATALOG-01` | `DRAFT` | Requires splitting Studio vs Generated component manifests in `business/presentation/` |
| `BF-GENERATED-APP-DESIGNER-01` | `DRAFT` | Depends on `BF-COMPONENT-CATALOG-01` |
| `BF-FACTORY-PIPELINE-01` | `DRAFT` | Requires approval to enforce `BE-08` & `AR-04` inside live `ApplicationStarterGenerationExecutor` |
| `BF-CLEANROOM-ACCEPTANCE-01` | `DRAFT` | Depends on `BF-FACTORY-PIPELINE-01` + isolated PostgreSQL test harness |
| `BF-AGENT-WORKFLOW-01` | `DRAFT` | Requires explicit authorization policy before exposing any MCP write tools |
| `BF-UI-ACCESSIBILITY-01` | `DRAFT` | Consolidates `BF-STUDIO-UI-01` + `BF-UI-CONTRAST-01` + `BF-STUDIO-PREFS-01`; awaits visual baseline capture |

## 3. Decisions Required from Project Owner
1. **Canvas Library**: Approve `@xyflow/react` (MIT) in `config/dependencies/dependency-policy.json` or mandate pure React+SVG canvas.
2. **Database-Only Fallback Removal**: Approve removing repository manifest fallback in `ProjectRegistry.cs` and `GenerationEndpoints.cs`.
3. **MCP Write Scope**: Decide which mutations (`save_revision_draft`, `enqueue_generation`) are exposed via MCP with workspace confirmation.
4. **Second Architecture Profile**: Approve target second profile after `modular-monolith-clean-ddd-vslice@1.0.0`.
