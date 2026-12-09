# Task Contract — BF-ONBOARDING-01

Status: DRAFT
- **Reuse**: Extends `ProjectCreateForm` (`src/BusinessForge.Studio/src/features/projects/ProjectCreateForm.tsx`), `useProjectCatalog.ts`, `createProject` (`shared/api/session-api.ts`), and `ProjectEndpoints.cs` (`POST /api/projects`, `POST /api/projects/{projectId}/revisions`).
- **Entry Modes**:
  1. **Quick Start**: Step 1 Project Source (`Blank` / `Start From Template` / `Import Definition` / `Existing Repo`) → Step 2 Domain & Entities → Step 3 Features & Permissions → Step 4 UI & Architecture Profile (`modular-monolith-clean-ddd-vslice@1.0.0`) → Step 5 Review & Generate (`enqueueGeneration`).
  2. **Advanced Mode**: Jumps directly into `ProjectWorkbench` with resumable wizard state persisted in session/local draft until saved as an immutable `ProjectRevision`.
- **Non-goals**: No new backend wizard tables; uses existing `POST /api/projects`, `POST /api/projects/{projectId}/revisions/validate`, `POST /api/projects/{projectId}/revisions`, and `POST /api/projects/{projectId}/generation-jobs`.
