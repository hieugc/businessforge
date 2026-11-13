# Business DSL and models

## Schema version 1.0 bootstrap
Manifests live at `business/projects/<slug>.json`, one file per sample project. This initial format is intentionally restricted to type generation and demo features. It is not yet the production IR.

```json
{
  "schemaVersion":"1.0", "project":"sales",
  "types":[{"name":"CustomerStatus","kind":"enum","values":["New","Active"]}],
  "entities":[{"name":"Customer","fields":[
    {"name":"Id","type":"uuid","required":true},
    {"name":"Name","type":"string","required":true},
    {"name":"Status","type":"CustomerStatus","required":true}
  ]}]
}
```

Available primitives: `uuid`, `string`, `int`, `long`, `decimal`, `bool`, `date`, `datetime`. Type representations in bootstrap: `enum`, `constants` (C# static string constants; TS literal union), `recordStruct` with a primitive base. Unknown types cause generation to fail. Production support for smart class/lookup entity, relationships, constraints, nested business types and policies is tracked in `B-02/B-03`.

## Production business feature contract (planned)
A feature is identified by `featureId` and includes version, inputs/outputs, preconditions, validation rules, permission scopes, steps, exceptions, reliability semantics, tests and source mappings. Feature-to-feature calls use stable IDs and typed signatures. A registry validates unknown references and cyclic dependencies. Complex C# is implemented through explicit custom interfaces, not arbitrary code in YAML.

## Consistency
- Project manifests and generated source in `main` are the official source for a released generation.
- Studio drafts have isolated revision IDs and cannot change the official source until apply succeeds.
- Every generated field/feature/test gets a stable ID (not inferred from UI order).
- Generator owns only generated files; custom files are preserved.

## B-01 — Manifest parsing and contract validation

The bootstrap format now has a versioned JSON Schema in `business/schema/project-manifest-v1.schema.json`. The build-time ModelGen tool uses **NJsonSchema 11.6.1 (MIT)** to validate each manifest's structure before generation. Additional BusinessForge-specific semantic checks reject duplicate type/entity/field/feature IDs, unknown field types, invalid identifiers and filename/project mismatches. A new project with `entities: []` is valid.

`dotnet msbuild BusinessForge.Build.proj -t:ValidateBusiness` validates without creating generated artifacts. `GenerateModels` depends on validation, and the generator preflights **all** manifests before writing any output. Contract tests: `tests/schema_contract_smoke.py` (run via `bash scripts/verify.sh`). This validates the existing v1 manifests; producing a full typed Business IR is tracked separately under B-08.
