# Repository configuration

| Directory | Owns | Consumers |
| --- | --- | --- |
| [dependencies](dependencies/dependency-policy.json) | Package and license decisions; not package version locks | Engine `audit-dependencies` and `probe-template-deps` |
| [integrations](integrations/connected-projects.json) | Registry written by the project-link command | Engine `shell-ops`, Bash `scripts/operations/link-project.sh` |
| [agent-pipeline](agent-pipeline/tool-registry.json) | Approved tool registry and starter templates for task, reuse, interface, architecture, backend, frontend, and test specs | Engine invoked by `scripts/bf-pipeline.sh` |

Business definitions, architecture profiles and the generator toolchain lock
belong under `business/`. Architectural rules belong under `architecture/rules/`.
Keep credentials, machine-specific environment settings, and pipeline run
output out of versioned configuration.

Move a config with its consumers, tests and documentation in the same change.
See the [architecture blueprint](../docs/architecture/engine-blueprint.md) and
[quality gates](../docs/operations/quality-gates.md).
