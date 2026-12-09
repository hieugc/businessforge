# BusinessForge uses its own generator: Architecture Profile Catalog

## Scope and boundary

Model a read-only catalog of BusinessForge architecture profiles as a Business
Definition. Reuse the existing compiler and generator; do not reverse-engineer
arbitrary C# or replace the existing Control API's trusted profile resolver.
The pilot lives under business/internal so it does not become a fourth Studio
sample or mutate the existing CRM/HRM/Inventory manifests.

## Dependency-first design

Task: prove that one BusinessForge feature can share a single contract instead
of separately maintaining its model, endpoint, API client, and list view.

- Source: business/internal/forge_profile_catalog.json describes the entity,
  a stable callable, its GET route and an explicit workspace Viewer grant.
- Existing scaffolder, no new dependency: generate_application.py, ModelGen,
  official .NET SDK templates, the existing pinned EF Core/Npgsql, and React/Vite
  toolchain. Use the existing architecture profile and GenerationPlan.
- Generator-owned outputs: C# entity and EF context, Minimal API endpoint,
  OpenAPI contract, TypeScript API client and React list. Outputs remain in
  generated-apps or an explicit new output directory. Never hand-edit them.
- Hand-owned boundary: the trusted profile definition and resolution inside the
  Control API, session/workspace authorization, and any adapter to live data.
  The pilot is not connected to that live catalog and does not implement writes.
- Verification: ensure the emitted GET/Viewer contract, model/context/view,
  architecture boundaries and Release builds; compare two output inventories
  generated from the same input for reproducibility.

## Run locally

Build src/BusinessForge.ModelGen in Release and use Node 22, then run:

    python3 tests/Contract/self_generation_profile_catalog_smoke.py \
      --output generated-apps/forge-profile-catalog-pilot

Use a new directory name if that output already exists. This smoke builds and
inspects code; it does not populate a database or claim production readiness.

The extended Release verifier also runs this smoke. The official Web template
is invoked without machine-specific launch settings; choose an explicit port
when running a starter locally (e.g. `--urls http://127.0.0.1:5071`).
