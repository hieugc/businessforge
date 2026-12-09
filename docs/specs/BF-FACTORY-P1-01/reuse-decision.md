# Reuse Decision — BF-FACTORY-P1-01

Decision: EXTEND

## Search evidence
| Search area | Tool | Query | Result paths/IDs | Evidence reference |
|---|---|---|---|---|
| Flow & ExecutionGraph | ls | `ExecutionGraph.cs` | `src/BusinessForge.Engine/Generation/ExecutionGraph.cs` | `engine-blueprint.md` |
| GitHub adapters | ls | `src/BusinessForge.ControlApi/GitHub/` | `InstallationConnectionService.cs`, `MainPublisher.cs`, `GenerationLeaseService.cs` | `git-cli.md` |
| UI Quality & Tokens | read_file | `tokens.css` | `src/BusinessForge.Studio/src/shared/design-system/tokens.css` | `03-design-system.md` |

## Decision rationale
- Chosen capability: Extend existing `ExecutionGraph`, `src/BusinessForge.ControlApi/GitHub/*`, `GenerationExplorer`, and `tokens.css`.
- Why it satisfies contract: Preserves all existing adapters and boundaries while filling the verified runtime, visual, observability, and GitHub App gaps.
- Rejected alternatives: Replacing `MainPublisher` or introducing unapproved external orchestrators (e.g. Temporal/Hangfire without ADR).
- License and maintenance: Any new React graph/visual-diff library must pass `oss-first-adr.md` review.
- Version/pinning: `.NET 10`, `Node 22`, `pnpm@12.4.2`.
