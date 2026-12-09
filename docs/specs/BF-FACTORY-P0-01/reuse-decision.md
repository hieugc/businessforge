# Reuse Decision — BF-FACTORY-P0-01

Decision: EXTEND

## Search evidence
| Search area | Tool | Query | Result paths/IDs | Evidence reference |
|---|---|---|---|---|
| Generation pipeline | git grep | `ApplicationGenerator` | `src/BusinessForge.Engine/Generation/ApplicationGenerator.cs` | `fullstack-workflow.md` |
| Architecture gate | ls | `BusinessForge.ArchitectureAnalyzer` | `tools/BusinessForge.ArchitectureAnalyzer/` | `engine-blueprint.md` |
| Studio Graph | ls | `src/features/graph/` | `GraphViews.tsx`, `manifest-to-graph.ts`, `impact-analysis.ts` | `engine-blueprint.md` |

## Decision rationale
- Chosen capability: Extend existing `ApplicationGenerator`, `ApplicationStarterGenerationExecutor`, `BusinessForge.ArchitectureAnalyzer`, and `features/graph/`.
- Why it satisfies contract: Reuses pinned `.NET 10` emitters, `FluentValidation`, `Stateless`, `NJsonSchema`, and `NSwag` without introducing unapproved packages.
- Rejected alternatives: Building a second compiler or custom ORM/validator framework.
- License and maintenance: All existing dependencies are approved in `config/dependencies/dependency-policy.json`.
- Version/pinning: `.NET 10` + `pnpm@12.4.2` + `Node 22`.
