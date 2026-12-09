# BusinessForge architecture

Start with the [Business Baseline](business-baseline.md) for purpose, canonical
inputs and release evidence. Read the [Engine Blueprint](engine-blueprint.md)
for compiler, worker and standalone export boundaries. Those two entrypoints
stay at the root so existing runbooks and agents can locate them.

| Folder | Owns | Start here |
| --- | --- | --- |
| `business/` | Product scope, business definitions and schema | [Product scope](business/product-overview.md), [Business schema](business/business-schema.md) |
| `platform/` | Runtime planes, execution/visualization and Flow upgrade notes | [System architecture](platform/system-architecture.md), [Execution graph](platform/execution-graph.md), [Visualization](platform/visualization.md), [Flow upgrade](platform/v2-flow-upgrade.md) |
| `generation/` | Dependency-first, generator/template and OSS-selection policy | [Generation policy](generation/dependency-and-generation-policy.md), [OSS-first decision](generation/oss-first-adr.md) |
| `ui/` | Proposed design system, Studio, generated UI and MCP contracts | [UI specification](ui/README.md), [Implementation handoff](ui/11-implementation-handoff.md) |

Keep executable architecture rules under [architecture/rules](../../architecture/rules/)
and decision records under [architecture/adr](../../architecture/adr/).
The OSS-first decision is retained with the generator's linked policy; do not
duplicate it in a new ADR. Feature interfaces/API contracts stay in
[docs/contracts](../contracts/). Verification and publication belong in
[docs/operations](../operations/).

When adding a doc, link to its real owner rather than repeating canonical
schema, contracts, rules or release evidence. Mark recommendations as
proposed until reviewed. See the [complete documentation index](../README.md).
