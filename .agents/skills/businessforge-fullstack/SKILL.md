---
name: businessforge-fullstack
description: Plan, implement, or review a BusinessForge feature across Business Definition or IR, ASP.NET Core, PostgreSQL, and React Studio. Use when changing a model, API, generated starter, or Studio workflow.
---

These are technical rules only. Task selection, approval and gates come from the [pipeline skill](../businessforge-pipeline/SKILL.md). Run its Step 0 first and follow its end-to-end mode. Nothing in this file adds a stop point. Sections 1–3 prepare and verify one scoped contract. When it is already approved, continue through sections 4–5 without another approval. A spec-only request ends with the documents. Background: [fullstack workflow](../../../docs/guides/fullstack-workflow.md), [five-layer blueprint](../../../docs/architecture/engine-blueprint.md#five-runtime-layers), [code style](../../../docs/guides/code-style.md).

## 1. Turn the spec into a contract before code

Go from spec to a typed contract, then a test, then the implementation. Don't jump from spec straight to implementation.

1. Read the task's contract in `docs/contracts/` (index: [README](../../../docs/contracts/README.md)). Copy each acceptance case as a row with an ID, input, expected outcome, and the layer that owns it.
2. If generation is involved, trace each row to its stable ID in the Business Definition/IR. Add requirements to the versioned definition first. Never put them only in code.
3. Write or update the **typed interface** in the owning module before implementing: a C# interface or TS type. Reuse existing types and compile it. Don't register placeholder adapters or switch live call sites until implementation and tests exist.

## 2. Trace an existing slice before editing

Check the code map in the fullstack workflow against tracked source:

```bash
git grep -n -E 'enqueueGeneration|generation-jobs' -- src/BusinessForge.Studio/src src/BusinessForge.ControlApi/Endpoints
git grep -n 'ApplicationGenerator' -- src/BusinessForge.Engine src/BusinessForge.ControlApi
```

Then run `bash scripts/bf-pipeline.sh discover --task <T> --query <Symbol>` for your feature's symbols.

## 3. Choose what to build, in this order

Record the choice in the run's `reuse-decision.md`.

1. A framework feature or an approved package already in `config/dependencies/dependency-policy.json`.
2. An existing generator or emitter in `src/BusinessForge.Engine/Generation/` or ModelGen.
3. An existing versioned template.
4. A new reusable template or generator, when the same input→output contract repeats. **If you'd write the same shape twice, build a generator.**
5. Custom code, only for BusinessForge-specific semantics. Record why.

A dependency not covered by the agreed scope needs policy approval; when already approved, proceed without another checkpoint. Use an exact version. Add its policy decision and update the lockfile in the same change.

## 4. Rules per layer

| Layer | Must | Must not |
| --- | --- | --- |
| Business Definition / IR | Keep stable IDs. Keep Flow (execution), Workflow (lifecycle) and GenerationPlan separate. | Create a second compiler or a UI-only schema. |
| Engine / generators | Produce deterministic output, preserve custom files, keep fixed text in constants or templates. Tooling is .NET only. | Hand-edit generated files or add Python. |
| .NET API / Application / Domain | Keep dependencies pointing inward: API → Application → Domain ← Infrastructure. Use workspace-scoped authorization. | Put business rules in endpoints. |
| PostgreSQL | Generate EF migrations, review the SQL separately. | Auto-apply destructive migrations. |
| React Studio | Put code in an existing `src/features/<feature>/` folder. Use the `shared/api/session-api` client. Handle loading, empty, error and success states. Keep pure logic in `*.ts` with Node 22 tests. | Use Next.js patterns, request waterfalls, or new UI libraries without approval. |

Handwritten files stay under 400 code lines. Split a file when you touch it if it's over the limit.

**No silent fallback:** fail fast with explicit errors (`RevisionRequired`, `401`/`403`/`409`/`422`, structured diagnostics) instead of falling back to loose files, mock data, or silent defaults.

## 5. Prove the behavior

| Change | Command |
| --- | --- |
| Studio logic | `bash scripts/quality/studio-tests.sh <feature>`; keep new tests under `src/BusinessForge.Studio/tests/<feature>/` for automatic discovery. |
| Studio build / lint | `pnpm --dir src/BusinessForge.Studio run build` · `bash scripts/quality/frontend-lint.sh` |
| Engine / generator | `dotnet test tests/BusinessForge.Engine.Tests -c Release --filter <feature-filter> -nodeReuse:false`. Then generate twice and diff to prove determinism. |
| Control API | `dotnet test tests/BusinessForge.ControlApi.Tests -c Release --filter <feature-filter> -nodeReuse:false` |
| Architecture | `bash scripts/quality/architecture-check.sh backend` or `devops` by scope; use `all` only when both are affected. |

Tests must come from the contract's acceptance rows, not from reading the generated code. Report the exact commands and the real pass/fail counts. Prefer `-nodeReuse:false`; only shut down build servers when no other agent or CI job is using them.
