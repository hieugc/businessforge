# BusinessForge documentation

Start at the task in the [registry](../tasks/README.md) and follow its contract.
Use [AGENTS.md](../AGENTS.md) for repository rules and the [quickstart](../README.md#commands-in-order) for local setup.

| If you need to… | Read |
| --- | --- |
| Start or resume an agent task without replaying chat | [Agent context](guides/agent-context.md) · [Business baseline](architecture/business-baseline.md) |
| Browse architecture by responsibility | [Architecture index](architecture/README.md) |
| Understand what BusinessForge does and where code belongs | [Product overview](architecture/business/product-overview.md) · [System architecture](architecture/platform/system-architecture.md) · [Engine blueprint](architecture/engine-blueprint.md) |
| Change business behavior or an API | [Business schema](architecture/business/business-schema.md) · [Feature contracts and API schemas](contracts/README.md) |
| Find the right command or work through a feature | [CLI](guides/cli.md) · [Generation and MSBuild](guides/generation-and-msbuild.md) · [Fullstack workflow](guides/fullstack-workflow.md) |
| Keep code style and layer boundaries consistent | [Shared code style](guides/code-style.md) |
| Decide what to reuse | [OSS decision](architecture/generation/oss-first-adr.md) · [Dependency and generation policy](architecture/generation/dependency-and-generation-policy.md) · [Dependency inventory](guides/dependencies.md) |
| Design Studio, generated or MCP UI | [UI specification and design system](architecture/ui/README.md) (proposed) |
| Trace generation, execution, and visualization | [Execution graph](architecture/platform/execution-graph.md) · [Visualization](architecture/platform/visualization.md) · [Flow upgrade scope](architecture/platform/v2-flow-upgrade.md) |
| Work on catalogs | [Native Template Catalog](guides/native-template-catalog.md) · [Self-generation pilots](guides/self-generation-pilots.md) · [Catalog interfaces](contracts/catalog-interfaces.md) |
| Verify changes, review release evidence, or publish | [Quality gates](operations/quality-gates.md) · [Authorization and test profiles](operations/authorization-and-test-profiles.md) · [Acceptance](operations/acceptance.md) · [Security](operations/security.md) · [GitHub publication](operations/github-publication.md) |

- `architecture/`: boundaries and decisions. Distinguish implemented behavior from a design target.
- `contracts/`: feature and API contracts; these paths are referenced by the task registry and tests.
- `specs/`: [versioned task specifications and acceptance cases](specs/README.md).
- `guides/`: current operator and developer commands.
- `operations/`: verification, security, and publication.

## History

For coordination across Codex and Antigravity, use the [shared agent pipeline](guides/agent-pipeline.md).

The [pinned design and verification history](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/superpowers/README.md), [acceptance wave](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/in-progress-acceptance-wave.md) and [Codex handoff](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/contracts/codex-integration-handoff.md) are historical, not current task status.

- [Engineering skill router and versioned guidelines](engineering-guidelines/README.md)
