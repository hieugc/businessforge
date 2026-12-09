# BF-APPLICATION-FACTORY-01 · Complete Product, UX & Implementation Specification

**DRAFT · Specification Only.** Audited against `main` commit `11a11b984eb358bf6076713eed0b52bd8bb2d45c` (matching `origin/main` `11a11b984eb358bf6076713eed0b52bd8bb2d45c`).

This master specification coordinates all sub-specs required to turn BusinessForge from a partial starter generator into an end-to-end **Application Factory** across Studio UI, Control Plane, ModelGen/Engine, Generated Apps, Clean-Room Acceptance, and AI Agent/MCP tooling.

## Child Specifications
| Spec ID | Focus | Current State | Link |
|---|---|---|---|
| `BF-ONBOARDING-01` | Application Creation Wizard (Quick Start + Advanced) | `PROPOSED` | [README](../BF-ONBOARDING-01/README.md) |
| `BF-BUSINESS-DESIGNER-01` | Full Business Definition Designer & Schema/Diff | `PARTIAL` (Entity/Rule/API/Perm exist) | [README](../BF-BUSINESS-DESIGNER-01/README.md) |
| `BF-FLOW-STUDIO-01` | Visual Workflow & Execution Flow Designer | `PARTIAL` (Existing draft bundle) | [README](../BF-FLOW-STUDIO-01/README.md) |
| `BF-COMPONENT-CATALOG-01` | Reusable Studio & Generated Component Libraries | `PARTIAL` (4 shared primitives + Tailwind + Three) | [README](../BF-COMPONENT-CATALOG-01/README.md) |
| `BF-GENERATED-APP-DESIGNER-01` | Generated React Application UI Designer & Templates | `PARTIAL` (CRUD/QueryShell/tokens templates exist) | [README](../BF-GENERATED-APP-DESIGNER-01/README.md) |
| `BF-FACTORY-PIPELINE-01` | Complete 24-Stage Generation Pipeline | `PARTIAL` (`GenerationPlanCompiler` + `ApplicationGenerator`) | [README](../BF-FACTORY-PIPELINE-01/README.md) |
| `BF-CLEANROOM-ACCEPTANCE-01` | Standalone Application ZIP & Clean-Room Acceptance | `PARTIAL` (`StarterVerified` for CRM only) | [README](../BF-CLEANROOM-ACCEPTANCE-01/README.md) |
| `BF-AGENT-WORKFLOW-01` | 10-Role AI Agent & Read/Write MCP Pipeline | `PROTOTYPE` (`bf-pipeline.sh` + read MCP) | [README](../BF-AGENT-WORKFLOW-01/README.md) |
| `BF-UI-ACCESSIBILITY-01` | Unified Design System, Theme, VI/EN & A11y Gates | `PARTIAL` (`BF-STUDIO-UI-01` + `BF-UI-CONTRAST-01`) | [README](../BF-UI-ACCESSIBILITY-01/README.md) |

## Documents in this Master Spec
- [architecture-spec.md](architecture-spec.md) — Verified inventory (`EXISTING`/`WIRED`/`PARTIAL`/`PROTOTYPE`/`PROPOSED`), 6 runtime planes, Mermaid architecture & dependency graphs.
- [implementation-plan.md](implementation-plan.md) — Priority order (P0/P1/P2), blockers, owner decisions, and Ready vs Blocked readiness matrix.
- [implementation-handoff.md](implementation-handoff.md) — Vertical-slice task breakdown (`T-FAC-01..15`) with copy-pasteable Coding Agent Handoff Prompts.
