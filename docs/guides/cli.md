# BusinessForge CLI reference

Run from the repository root. Use the [quickstart](../../README.md#commands-in-order)
for setup and [quality gates](../operations/quality-gates.md) for verification.

## Project and task tools

| Task | Command |
| --- | --- |
| Inspect CRM manifest | `dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj -c Release -- modelctl show crm` |
| Read the task registry | `bash scripts/operations/task-status.sh summary` or `bash scripts/operations/task-status.sh list` |
| Link an existing repo | `bash scripts/operations/link-project.sh OWNER/REPO slug` |
| Run platform Release checks | `bash scripts/verify.sh` |

## Application factory CLI

Use the .NET Engine directly. Choose a new output directory and use Node 22:

```bash
source scripts/quality/node22.sh
bf_select_node22
dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj -c Release -- generate-app \
  business/projects/crm.json --output /tmp/bf-crm-starter --verify
```

`--profile <path>` selects an architecture profile; `--previous <dir>` supplies
a previous source tree. `--verify` is generation/build verification, not a
clean-room release acceptance receipt. This is app generation, not an
in-repo feature scaffolder. See the [MSBuild guide](generation-and-msbuild.md)
for generation inside BusinessForge.

The Bash shortcut is `bash scripts/run-feature.sh MANIFEST --output NEW_DIRECTORY`.
It invokes the verified .NET starter generator and accepts `--previous-source`,
`--seed-fixture`, and repeatable `--http-action FEATURE_ID` options. HTTP action
binding is opt-in. The wrapper does not run full platform verification.
`scripts/generation/new-generated-app.sh PROJECT --businessforge-starter` delegates to
it; `--preflight` runs the Engine's template dependency probe. The legacy
`--normalized-cleanarchitecture` export mode is not available here.
The previous Python CLI, import modes, reports and examples
are documented in the [historical CLI reference](https://github.com/hieugc/businessforge/blob/2d3421f418cf6e87ab6bf8c7e956ac1fe404ee6d/docs/08-cli-reference.md);
they are not commands for the current checkout.
