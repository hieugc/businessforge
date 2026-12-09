# Frontend & Call-Graph Specification — BF-ONBOARDING-01

## Wizard Steps Matrix
| Step | Component | Input | Output / API | Validation & Error State |
|---|---|---|---|---|
| 1. Workspace & Source | `WizardSourceStep` | `mode`, `slug`, `name`, `sourceKind` (`blank\|template\|import\|repo`) | Draft `ProjectSeed` | `slug` `[a-z0-9-]`, `409` duplicate slug keeps inputs |
| 2. Domain & Database | `WizardEntitiesStep` | Preset domain or entity list | Initial `Entity[]` IR | Requires >= 1 entity with primary key |
| 3. Features & Rules | `WizardCapabilitiesStep` | Capabilities (`List/Read/Create/Update/Delete`) + role grants | `Feature[]`, `Role[]` | Never infers CRUD without explicit toggle |
| 4. UI & Architecture | `WizardArchitectureStep` | Profile (`modular-monolith-clean-ddd-vslice@1.0.0`) + theme | Selected profile ID/version | Blocks unsupported capability combinations |
| 5. Review & Generate | `WizardReviewStep` | Complete draft | `createProject` → `saveRevision` → `enqueueGeneration` | Live per-step error; Back/Resume without data loss |

```mermaid
flowchart TD
    START["WizardReviewStep.finish()"] --> POST_P["POST /api/projects"]
    POST_P --> VAL["POST /api/projects/{id}/revisions/validate"]
    VAL --> REV["POST /api/projects/{id}/revisions"]
    REV --> GEN["POST /api/projects/{id}/generation-jobs"]
```
