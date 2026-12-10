# Architecture

Authority: [five runtime layers](../architecture/engine-blueprint.md#five-runtime-layers), [architecture rules](../../architecture/rules/) and [code style](../guides/code-style.md).

Trace one real route, use case, persistence adapter or generator before editing. Record owning project, allowed dependency direction and typed callers. Infrastructure implements Application ports; ModelGen, Engine and generated projections are not interchangeable runtime layers. Feature UI imports obey the Studio dependency rules.

Use the architecture command for the affected scope: `bash scripts/quality/architecture-check.sh backend` for backend or `devops` for workflow tooling. For wider changes follow the approved pipeline. Document any intentional new dependency edge before implementing it.
