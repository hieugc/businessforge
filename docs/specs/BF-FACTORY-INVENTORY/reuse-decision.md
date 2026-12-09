# Reuse Decision — BF-FACTORY-INVENTORY

Decision: EXTEND

## Search evidence

| Source | What to reuse |
| --- | --- |
| [inventory.json](../../../business/projects/inventory.json) | Optional input for explicitly populating a disposable test database |
| [Backend generation](../../../docs/contracts/backend-generation.md) | Existing worker, template and adapter safeguards |
| [Starter worker browser fixture](../../../tests/E2E/starter-worker-browser-smoke.cjs) | Existing CRM Studio→ZIP cap, extend only after reviewed parameterization |
| [Engine starter tests](../../../tests/BusinessForge.Engine.Tests/IntegrationAndE2ETests.cs) | Existing deterministic inventory check; Release verified in that fixture only for CRM |
| [shared factory acceptance](../factory-acceptance.md) | Primary-source methods for provider evidence and frozen installs |

## Decision rationale

Reuse the existing typed endpoints and worker → Engine/ModelGen path with the pinned database snapshot. Extend the fixture/reporting, not the compiler's business definitions. No dependency addition. No manifest rule examples. `NotRun` is a blocker; qualify included generated structural tests and keep PostgreSQL behavior assertions separate from model annotations.

## If creating a reusable tool/template

No new generator, profile, UI framework, published action, or replacement integration framework. Reuse current fixtures with explicit per-project data. Proposals for fixture files are not existing paths.
