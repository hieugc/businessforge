# Native Template Catalog

The existing BusinessForge Studio and Control API now share the Template
Catalog defined by the business manifest. No standalone authentication server
or second Control API is used. The standalone starter remains available as a
separate generator proof.

## Edit these source files

| File | Owns |
| --- | --- |
| `business/internal/forge_template_validation.json` | Entity fields, GET/POST contracts and workspace role grants (Viewer reads; Editor and inherited Admin create). |
| `business/fixtures/forge_template_validation.json` | Demo seed data. The existing database migration and seed are separate operator actions. |
| `src/BusinessForge.ModelGen/templates/frontend/CreateForm.tsx` | Shared form template, driven by generated field metadata. |
| `src/BusinessForge.ModelGen/templates/frontend/TemplateCatalogPanel.tsx` | Native Studio list and panel template. |
| [TemplateCatalogGenerator](../../src/BusinessForge.Engine/Generation/TemplateCatalogGenerator.cs) | Selects native outputs from the existing ModelGen/EF/API pipeline and adapts them to the Control API namespace and literal role claim. |
| `src/BusinessForge.ControlApi/Composition/TemplateCatalogModule.cs` | Hand-owned database binding and route wiring. Never overwritten by generation. |

```bash
bash scripts/generation/generate-template-catalog.sh         # regenerate nine repo files
bash scripts/generation/generate-template-catalog.sh --check # verify checked-in bytes
```

Generated owners: `GeneratedModels/Generated/TemplateCatalog/` for model and
EF context; `ControlApi/Generated/TemplateCatalog/` for queries, create route,
and validator; `Studio/src/features/template-catalog/` for generated view, form,
metadata and client. Do not edit generated copies. The verification script
checks drift without writing source files. Generation does not migrate a DB,
wire a running process, commit, or push.

## Run with the dev database

For local development, use one database: set `ConnectionStrings__Metadata`
and `TemplateCatalog__WorkspaceId` for the existing workspace, and leave
`ConnectionStrings__TemplateCatalog` unset. The catalog uses its own
workspace-specific PostgreSQL schema (`bf_templates_<workspace-id>`).
Metadata keeps its existing tables and migration history.

Apply setup explicitly to the reviewed dev database before starting the API:

```bash
dotnet run -c Release --project src/BusinessForge.ControlApi -- --migrate-metadata
dotnet run -c Release --project src/BusinessForge.ControlApi -- --migrate-template-catalog
```

The catalog command creates only the new schema and its initial generated
tables when absent. Repeating it does not alter existing catalog data.
It does not seed or import records from a legacy dedicated database.
Applications already using a dedicated catalog may keep supplying
`ConnectionStrings__TemplateCatalog` and their existing workspace ID.
Without a workspace ID and without a dedicated connection, the catalog
remains disabled. Both modes require the existing workspace permissions.

For a generation-only check, run `bash scripts/generation/generate-template-catalog.sh --check`.
The [native browser smoke](../../tests/E2E/native-template-catalog-browser-smoke.cjs)
requires Node 22, Playwright and a disposable API on loopback seeded with a
`Read-only lookup` record. Set `BF_TEMPLATE_BROWSER_API`,
`BF_TEMPLATE_BROWSER_USER`, `BF_TEMPLATE_BROWSER_PASSWORD` and
`BF_SMOKE_PLAYWRIGHT_MODULE` privately before running:

```bash
bash -c 'source scripts/quality/node22.sh && bf_select_node22 &&
  node tests/E2E/native-template-catalog-browser-smoke.cjs'
```

This checks login, seeded read and client validation without a POST. The
[historical shared-schema probe](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/native-template-catalog.md) has
no equivalent executable in this checkout.

### Concurrent edits

The manifest opts into detail GET and full replacement PUT for the Template
text fields. A detail response supplies a strong `ETag`; an editor must send
that exact value in `If-Match`. The generated endpoint reuses the existing
validator, verifies workspace and Update grants, and atomically compares the
previous values at the EF update. Missing precondition returns 428; stale
or conflicting versions return 412 without writing. No edit-form or delete
route is implied by this backend increment.

The [historical two-writer probe](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/native-template-catalog.md) is retained as evidence at that revision, not a current command.
