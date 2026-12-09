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

Supply both `ConnectionStrings__TemplateCatalog` (a dedicated database such as
`businessforge_template_dev`) and `TemplateCatalog__WorkspaceId` (the existing
workspace that owns it) in the Control API's local environment. Do not put
credentials in Git or reuse the metadata DB. With both settings absent, routes
stay disabled. The configured route uses the existing JWT and membership
validation; requests from other workspaces are denied. Start the normal local
Studio and open **Danh mục Template** after signing in.

For a no-write smoke against the already seeded database, set
`BF_TEMPLATE_SMOKE_CONNECTION` privately and run:

```bash
python3 tests/E2E/native_template_catalog_smoke.py
```

The smoke starts the real Control API with a temporary workspace, logs in,
checks the seeded record, and verifies blank input gives a field-level 400
without adding a row.
