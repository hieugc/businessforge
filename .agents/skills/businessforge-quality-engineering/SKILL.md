---
name: businessforge-quality-engineering
description: Use when writing or reviewing acceptance tests, scoped lint, Release checks, API/UI/Playwright evidence, architecture tests, defensive security review or clean-room verification.
---

# businessforge-quality-engineering

Start from the [engineering router](../../../docs/engineering-guidelines/README.md), [repository instructions](../../../AGENTS.md) and [pipeline skill](../businessforge-pipeline/SKILL.md). Read [the owning guideline](../../../docs/engineering-guidelines/testing-guidelines.md) before implementation. Repository gates and explicit user scope override examples.

## Workflow

Map acceptance case IDs to the lowest useful layer. Capture real RED for the intended reason; select focused test groups or verify the .NET runner/filter. Run browser for user-visible interactions and real integration only when needed. For defensive security use the repo checklist and the constrained `businessforge-defensive-review` skill. Report exact observed boundaries.

Keep Studio pure-logic tests under `src/BusinessForge.Studio/tests/<feature>/` for discovery. Prefer `-nodeReuse:false` for .NET tests; shut down build servers only when no other agent or CI job is using them. Use the owning specialist's focused commands and the original reproduction; do not substitute broad green checks.

## Checklist and example

- Confirm scope, acceptance IDs and candidate.
- Record owning files, existing contract and reuse choice.
- Example: For a stale revision, assert exact conflict code and no persisted mutation, then check that Studio retains the draft. For UI-only design review, record viewport, focus, error and screenshot; do not credit an API mocked by Playwright.

## Avoid

No zero-test filter, NotRun-as-Pass, rerunning full CI per iteration, weakening tests to green, or using build-only as standalone acceptance.

## Verify

Report candidate SHA or dirty state, command, case counts and failures/NotRun. Link evidence for clean-room React/API/PostgreSQL separately.
