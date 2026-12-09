# Architecture and Ownership Specification — BF-FACTORY-P2-01

## Placement and verification
- Shared implementation standard: [code-style](../../guides/code-style.md)
- Owning source folders:
  - `business/architecture-profiles/` (additional verified profiles)
  - `src/BusinessForge.Engine/Generation/StarterAdapterRegistry.cs` (plugin/adapter extension ABI)
  - `tools/BusinessForge.Mcp/` & `scripts/bf-pipeline.sh` (multi-agent contract orchestration)
  - `business/internal/` & `src/BusinessForge.Studio/src/features/factory-views/` (self-hosted 14 internal views)
  - `business/projects/{hrm,inventory,erp,ecommerce,cad}.json` (domain manifests)
- Relevant automatic gate: `bash scripts/verify.sh` + `bash scripts/quality/architecture-check.sh all`

## Actual project graph
```mermaid
flowchart TD
    AGENTS["Multi-Agent Roles + Multi-Model QA"] --> MCP["BusinessForge.Mcp + bf-pipeline"]
    MCP --> ENGINE["Engine + Plugin Adapters + Multi-Profile"]
    ENGINE --> SELF["Self-Hosted Internal Views (14)"]
    ENGINE --> DOMAINS["HRM / Inventory / ERP / E-commerce / CAD"]
```

## Dependency matrix
| Source project/layer | Target project/layer | Allowed | Evidence command/report |
|---|---|---|---|
| External Plugin | `Engine` public adapter ABI | YES | Interface contract test |
| External Plugin | `Engine` internal emitters | NO | Sealed boundary |

## Ownership
| Path/pattern | Generated / Handwritten / Custom | Owner | Generator | Edit policy | Preservation test |
|---|---|---|---|---|---|
| `business/projects/*.json` | Canonical manifest | unassigned | N/A | Task-reserved | `ValidateBusiness` |
| `business/internal/*.json` | Internal manifest | unassigned | N/A | Task-reserved | `ValidateBusiness` |
