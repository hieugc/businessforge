# BusinessForge scripts

Each operation has one canonical Bash file. CI, hooks, MSBuild, and agents
call that file directly. Do not add a root wrapper for a script that already
has a canonical path.

| Common operation | Command file |
| --- | --- |
| Install locked dependencies and prepare the checkout | `scripts/init.sh` |
| Run the local demo | `scripts/run-demo.sh` |
| Generate a starter from a business manifest | `scripts/run-feature.sh` |
| Verify the workspace | `scripts/verify.sh` |
| Test all or selected Studio feature groups | `scripts/quality/studio-tests.sh` |
| Coordinate agent tasks and quality receipts | `scripts/bf-pipeline.sh` |

| Directory | Specialized scripts |
| --- | --- |
| `bootstrap/` | Checkout reference repositories and opt in to Git hooks. |
| `generation/` | Starter scaffolding and generation of Studio views and catalogs. |
| `quality/` | Focused checks, optional performance tools, Node 22, fixtures, and the MSBuild task dispatcher. |
| `operations/` | Task registry, linked projects, and explicit GitHub operations. |
| `lib/` | Shared repo resolution and .NET Engine dispatch; not entrypoints. |

`scripts/pipeline-task.ps1` is the Windows adapter into
`scripts/quality/pipeline-task.sh`. It does not implement the tasks again.
Business rules, generation and test selection belong to .NET.
Generation does not publish or apply migrations.

See the [CLI guide](../docs/guides/cli.md),
[generation/MSBuild guide](../docs/guides/generation-and-msbuild.md), and
[quality gates](../docs/operations/quality-gates.md).
