# Template Catalog: validated creation

The original catalog remains read-only. The new
[`forge_template_validation.json`](../business/internal/forge_template_validation.json)
opts into one Create route using an explicit generated CRUD contract, workspace
scope, and a workspace Create grant. The matching GET returns `canCreate` from
server authorization. Frontend hiding is informational; the API checks the
workspace and role again before writing.

- React generates form fields from manifest-derived metadata. Blank required
  strings are stopped before a request; API field errors reappear on the form.
- The API validates `Name` and `Version` with the generated
  `BusinessValidation` implementation, rejects unknown JSON properties,
  assigns the UUID server-side, and calls EF Core only after validation.
- PostgreSQL enforces required column nullability and the primary key.
  Whitespace is rejected in the form/API; the pilot does not add a DB blank-string check.
- Generated Create is limited to simple string fields. It does not enable
  update/delete, automatic production migration, or external custom rules.

```bash
bash scripts/run-feature.sh business/internal/forge_template_validation.json \
  --output generated-apps/forge-template-validation-dev
python3 tests/Integration/template_validation_smoke.py generated-apps/forge-template-validation-dev
```

The HTTP verification uses temporary PostgreSQL and test-only auth to verify
401/403, field-level 400 without persistence, successful 201, and a database
NOT NULL rejection. The optional Playwright smoke
`tests/E2E/template-validation-browser-smoke.cjs` runs the actual generated
React form against fixture responses. Neither probe replaces a deployed OIDC
identity provider. Keep the generated app on a database dedicated to its
workspace rather than pointing it at the Control API metadata database.

## Local dev migration

The shared local PostgreSQL server can host a dedicated workspace database
such as `businessforge_template_dev`. For the Template Catalog pilot, generate
a review bundle with the existing migration helper, review the SQL and its
SHA-256, then apply it explicitly to that dedicated dev database. Never apply
an initial app migration to the Control API metadata database. Installation
and verification do not auto-apply migrations or repoint any running process.
