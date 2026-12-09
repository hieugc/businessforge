# Implementation Plan: [FEATURE]

**Task ID**: [tasks/tasks.json ID] | **Date**: [DATE] | **Spec**: [spec.md]

## Summary

[User outcome, bounded scope and approach]

## Technical Context

[Actual .NET SDK, React/Vite, storage, constraints, dependencies and verification tools; omit unrelated layers.]

## Constitution Check

Before research and again after design, record compliance with the Spec Kit constitution, AGENTS.md, and the BusinessForge layer/quality gates. Record the existing framework, package, generator or template chosen, or why custom code is needed. Specify supported profile/version and file ownership when generating.

## Fullstack Trace

For each story, trace the canonical input to the user-visible behavior and independent acceptance evidence. Use N/A with a reason for unaffected layers.

| Story | Business Definition / IR and validation | Persistence / reviewed migration | .NET API: route, contract, auth and errors | React/Vite: shared client, feature, states | Acceptance tests and commands |
| --- | --- | --- | --- | --- | --- |
| [US1] | [manifest/schema or existing contract] | [data, migration and rollback or N/A] | [route, workspace scope, errors or N/A] | [loading, empty, error, success or N/A] | [fixtures, positive and negative cases] |

Use [the fullstack guide](../../docs/16-fullstack-workflow.md) and trace one existing slice before changing it. Generate repeating model/API/view artifacts only where the generator already supports the contract; identify unsupported output and explicit custom extension points. Never hand-edit generated files or apply destructive migrations automatically.

## Project Structure

List real files and owning layers. Use the existing Domain, Application, Infrastructure, ControlApi, ModelGen and Studio feature folders, not a new generic backend/frontend tree. Keep control-plane features distinct from generated application features.

## Design Artifacts

- Phase 0: `research.md` (reuse decisions and unknowns).
- Phase 1: `data-model.md`, `contracts/` and `quickstart.md` where relevant; explain omissions.
- Phase 2: `tasks.md` comes from the tasks step, not the plan step.

## Verification

List exact focused commands and relevant lint/Release gates. Record expected results and risks, including artifact drift, workspace isolation, and database rollback where applicable.

## Complexity Tracking

[Only for deviations: why needed, simpler alternatives rejected, and review required.]
