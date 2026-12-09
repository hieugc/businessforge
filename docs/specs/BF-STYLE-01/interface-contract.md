# Interface and Function Contract — BF-STYLE-01

## Boundary declaration

| ID | Contract | Owner | Status |
| --- | --- | --- | --- |
| IF-01 | Check-only command added to existing quality dispatch; explicit candidate C# path set | Quality (existing dispatcher) | Proposed |
| IF-02 | dotnet format style with explicit includes and --verify-no-changes | SDK | Existing command, proposed caller |

## Method inventory

| ID | Signature | Outcome |
| --- | --- | --- |
| FN-01 | Proposed: bash scripts/quality/architecture-check.sh style -- <repo-relative-cs-path>… | 0 pass, nonzero violation or tool/scope failure |
| FN-02 | dotnet format style <owning-project> --verify-no-changes --no-restore --include <validated paths> --diagnostics <reviewed IDs> | Never rewrites candidate |
| FN-03 | Existing FastGateRunner.Run(string[] args) | Unchanged syntax check only |
No new DI or runtime interface is needed for a pinned SDK invocation. If automation needs a .NET port, declare and compile it before its implementation and review scope again.

## Function call graph

~~~mermaid
flowchart LR
  P["run-scoped-push.sh"] --> A["architecture-check.sh style (proposed)"]
  G["verify.yml"] --> A
  A --> D["dotnet format style"]
~~~

## Dependency rules

Tool invocation only, no API/Application/Domain call edges. Preserve filenames as separate argv; reject empty/ambiguous scopes at checker invocation, absolute paths, paths outside the candidate root and non-owned paths.

## Compile and contract checks

Run local SDK help; prove actual file/rule diagnostics on a negative fixture first. No DI. Existing Engine test project remains the host for dispatcher/selection contract tests.
