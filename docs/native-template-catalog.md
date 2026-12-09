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
| `scripts/generate_template_catalog.py` | Selects native outputs from the existing ModelGen/EF/API pipeline and adapts them to the Control API namespace and literal role claim. |
| `src/BusinessForge.ControlApi/Composition/TemplateCatalogModule.cs` | Hand-owned database binding and route wiring. Never overwritten by generation. |

```bash
bash scripts/generate-template-catalog.sh         # regenerate nine repo files
bash scripts/generate-template-catalog.sh --check # verify checked-in bytes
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

`python3 tests/E2E/shared_template_database_smoke.py` verifies the shared mode
on one disposable PostgreSQL database, including catalog creation, setup replay,
metadata tables, and isolation between two workspace schemas.

For a no-write smoke against the already seeded database, set
`BF_TEMPLATE_SMOKE_CONNECTION` privately and run:

```bash
python3 tests/E2E/native_template_catalog_smoke.py
```

The smoke starts the real Control API with a temporary workspace, logs in,
checks the seeded record, and verifies blank input gives a field-level 400
without adding a row.

### Concurrent edits

The manifest opts into detail GET and full replacement PUT for the Template
text fields. A detail response supplies a strong `ETag`; an editor must send
that exact value in `If-Match`. The generated endpoint reuses the existing
validator, verifies workspace and Update grants, and atomically compares the
previous values at the EF update. Missing precondition returns 428; stale
or conflicting versions return 412 without writing. No edit-form or delete
route is implied by this backend increment.

`python3 tests/Integration/template_update_smoke.py` generates the catalog
and verifies the emitted endpoint against disposable PostgreSQL, including a
two-writer case in which one update succeeds and the other is rejected.
