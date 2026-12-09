# Independent Test Specification — BF-BUSINESS-DESIGNER-01

| Test ID | Layer | Given | When | Expected Result | Command |
|---|---|---|---|---|---|
| BD-T01 | Unit | Entity with 0 features | Compile manifest | Zero CRUD routes inferred | `dotnet test tests/BusinessForge.Engine.Tests` |
| BD-T02 | Unit | Duplicate `operationId` | `upsertFeatureOperation` | Rejected with diagnostic without mutating draft | `node --test tests/workbench/feature-operation-draft.test.mjs` |
| BD-T03 | Integration | Stale revision SHA | `POST /api/projects/{id}/revisions` | `409 Conflict`, unsaved draft preserved | `dotnet test tests/BusinessForge.ControlApi.Tests` |
