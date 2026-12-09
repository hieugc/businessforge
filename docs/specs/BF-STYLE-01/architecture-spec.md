# Architecture and Ownership Specification — BF-STYLE-01

## Placement and verification

Quality tooling only. Proposed scope: .editorconfig, scripts/quality/architecture-check.sh or the existing Engine quality module, checked-in workflow and pre-push dispatch, targeted Engine tests, this bundle and the shared quality guide. Reserve exact files before editing.

## Actual project graph

~~~mermaid
flowchart LR
  H["pre-push archive"] --> D["existing quality dispatcher"]
  C["GitHub verify.yml checkout"] --> D
  D --> S["pinned .NET SDK / Roslyn"]
  S --> E[".editorconfig"]
  D --> F["Studio ESLint / DevOpsChecks (existing)"]
~~~

## Dependency matrix

| Source | Destination | Allowed | Proof |
| --- | --- | --- | --- |
| Git hook / CI | Existing quality command | Yes | T-04/T-06 |
| Quality tooling | SDK, candidate file paths/config | Yes | T-01–T-07 |
| Production projects | New quality runtime dependency | No | Release project edges unchanged |

## Ownership

Human-owned configuration, scripts and fixtures only. Preserve generated inventories, any user edits outside agreed paths, packages.lock.json, and package/CI ownership.

## Impact graph

pre-push creates the candidate snapshot; run-scoped-push selects behavior; verify.yml supplies comparison; SDK emits diagnostics. ScopePlanner remains authoritative for test selection; style file selection must not change behavior suite selection.

## Required checks

Validate Release project edges, run targeted tests, and check exact candidate paths. Use rule-level negative proof, not a successful command alone. Candidate SHA and receipt are review artifacts, not introduced here.
