# Template Catalog: second BusinessForge self-generation pilot

The canonical input is [the Template Catalog manifest](../business/internal/forge_template_catalog.json).
It defines a read-only workspace-scoped list for Viewer and uses an isolated
[demo fixture](../business/fixtures/forge_template_catalog.json). This pilot does
not replace the live template registry, add write routes, or change Studio.

From the repository root, after running the normal dependency setup:

```bash
bash scripts/run-feature.sh business/internal/forge_template_catalog.json \
  --output generated-apps/forge-template-catalog-pilot
```

The runner reuses the pinned generator and quality gate. It generates and builds
in a temporary directory, checks repo lint/tests, then verifies the source
inventory and publishes to a **new** local directory. With
`--previous-source DIRECTORY`, it carries forward supported custom C# sources
and prints an artifact diff before publication. Existing output is never
overwritten. The runner never stages, commits, or pushes.

The generated model, EF context, GET endpoint, typed client and React list are
generator-owned. Change the manifest, not the output. This is a starter, not a
production deployment. Generated output is ignored by Git; review and commit
the intended manifest, fixture, tests and/or tooling separately.

Focused repeatability and contract check under Node 22:

```bash
python3 tests/Contract/self_generation_template_catalog_smoke.py
```

With Docker running, verify the generated endpoint against temporary PostgreSQL:

```bash
python3 tests/Integration/template_catalog_runtime_smoke.py generated-apps/forge-template-catalog-pilot
```

The probe uses the emitted endpoint and test-only authentication on loopback;
it checks anonymous denial, role and workspace isolation, and the Viewer
response. It does not verify a deployed OIDC provider or a browser session.
