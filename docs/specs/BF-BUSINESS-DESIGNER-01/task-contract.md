# Task Contract — BF-BUSINESS-DESIGNER-01

Status: DRAFT
- **Existing (`EXISTING`/`PARTIAL`)**: `EntityDesigner.tsx`, `model-draft.ts`, `feature-rule-draft.ts`, `ApiValidationDesigner.tsx`, `PermissionDiff.tsx`, `StoredRevisionReview.tsx`, `ManifestCompiler.cs`, `BusinessManifestValidator.cs`.
- **Missing Gaps Covered**:
  1. Visual Enum/Constants/Record/Lookup editor (`Enum`, `Constants`, `RecordStruct`, `Class`, `LookupEntity` with wire values & C#/TS mapping).
  2. Visual Feature / Query / Command / CRUD designer (`operationId`, `method`, `path`, `input`, `output`, `generated|custom`) without requiring raw JSON.
  3. Typed Precision/Scale/Unique/Nullable toggles synchronized directly to `model-draft.ts`.
- **Invariant**: Never infer CRUD endpoints from Entity declarations alone (`docs/architecture/business/business-schema.md`).
