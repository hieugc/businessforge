---
name: businessforge-code-generation
description: Use when changing Business Definitions, Business IR, compiler or registry, Architecture Profile, templates, emitters, GenerationPlan, deterministic regen, build orchestration or ZIP artifacts.
---

# businessforge-code-generation

Start from the [engineering router](../../../docs/engineering-guidelines/README.md), [repository instructions](../../../AGENTS.md) and [pipeline skill](../businessforge-pipeline/SKILL.md). Read [the owning guideline](../../../docs/engineering-guidelines/code-generation-guidelines.md) before implementation. Repository gates and explicit user scope override examples.

## Workflow

Find the canonical schema, current IR, active executor, registry and ownership manifest. Identify Flow vs lifecycle Workflow vs build DAG. Change the approved input/template or emitter, not generated output. Generate twice with identical pins, check byte equality and a custom-file canary. Record manifest/ZIP and runtime test independently. Load target-authoring for MSBuild targets or template-validation only for dotnet new templates.

Keep stable business IDs and fixed emitter text in constants or templates. Generation tooling remains .NET; do not add a parallel Python generator. If a stable shape repeats, first check approved framework, generator and template reuse under AGENTS.md.

## Checklist and example

- Confirm scope, acceptance IDs and candidate.
- Record owning files, existing contract and reuse choice.
- Example: Library/Book: Blank Project → pinned revision/job → verified ZIP → clean extraction → browser create/reload + API response + persisted PostgreSQL row. A manifest-only executor produces JSON intentionally; distinguish mode from build failure.

## Avoid

No hand-edited generated files, model-produced arbitrary runtime code or treating CRUD example names as a closed enum. No silent fallback or declaring production readiness after build.

## Verify

Document input and candidate SHA, template/toolchain version, repeated output comparison, preserved custom bytes and separate build/test/extracted runtime outcomes.
