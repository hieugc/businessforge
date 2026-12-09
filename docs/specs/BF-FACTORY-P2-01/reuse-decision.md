# Reuse Decision — BF-FACTORY-P2-01

Decision: EXTEND

## Search evidence
| Search area | Tool | Query | Result paths/IDs | Evidence reference |
|---|---|---|---|---|
| Adapter Registry | ls | `StarterAdapterRegistry.cs` | `src/BusinessForge.Engine/Generation/StarterAdapterRegistry.cs` | `engine-blueprint.md` |
| Internal models | ls | `business/internal/` | `forge_factory_views.json`, `forge_profile_catalog.json`, `forge_template_catalog.json` | `business/internal/` |
| Project manifests | ls | `business/projects/` | `crm.json`, `hrm.json`, `inventory.json` | `business/projects/` |

## Decision rationale
- Chosen capability: Extend `StarterAdapterRegistry`, `bf-pipeline` multi-agent gates, and `business/internal` + `business/projects` manifests.
- Why it satisfies contract: Builds directly on the unified `.NET 10` Engine, MCP server, and existing adapter/profile contracts.
- Rejected alternatives: Forking separate generators per domain or hardcoding domain UIs.
- License and maintenance: Permissive OSS policy (`oss-first-adr.md`).
- Version/pinning: `.NET 10`, `Node 22`, `pnpm@12.4.2`.
