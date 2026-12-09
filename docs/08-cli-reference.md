# BusinessForge CLI reference

Run examples from the repository root. The repository README covers initial setup and the demo. [Repository README](../README.md)

## Project and task tools

| Tool | Purpose |
|---|---|
| `python3 scripts/modelctl.py --help` | Create and edit local manifests and inspect their definitions. |
| `python3 scripts/taskctl.py summary` | Read live task status. Use `list --phase P1` to filter and `show B-08` for one task. |
| `bash scripts/link-project.sh OWNER/REPO slug` | Link an existing repository under `connected-projects/`. |
| `bash scripts/new-generated-app.sh crm` | Scaffold from the pinned Clean Architecture template. |
| `bash scripts/verify.sh` | Run the platform quality gates. |

`scripts/task-status.sh` wraps `taskctl.py`. See the build guide for implemented MSBuild targets and the publication guide for GitHub commands. [Task registry](../tasks/README.md) · [MSBuild guide](04-generation-msbuild.md) · [GitHub publication](05-project-github-main.md)

## Application factory CLI

The Python CLI provides `projects`, `generate`, `diff`, `apply`, `build`, and `test` subcommands. Use `--help` on the CLI or any subcommand.

```bash
python3 scripts/businessforge_cli.py projects list
python3 scripts/businessforge_cli.py projects create --slug demo --name "Demo App"
python3 scripts/businessforge_cli.py projects import ./manifest.json
```

The import command accepts a BusinessForge v1 manifest and preserves its bytes. Use `--root` on a `projects` command to select a separate manifest directory.

```bash
python3 scripts/businessforge_cli.py generate business/projects/crm.json --output /tmp/crm-starter --verify
python3 scripts/businessforge_cli.py build /tmp/crm-starter
```

`generate --verify` builds the generated starter in Release. `build` repeats the build on an existing generated directory. `test` requires a test project in the generated application and reports a failed gate when none exists.

A project can generate a starter from its manifest alone. Pass `--seed-fixture /path/to/fixture.json` to supply demo and test rows for that project. Bundled manifests in `business/projects/` and `business/internal/` use their matching fixture when available. Reference data still comes from the manifest's lookup contracts.

To compare two previously generated directories, run `python3 scripts/businessforge_cli.py diff /tmp/crm-before /tmp/crm-starter`. To apply a reviewed snapshot, supply the trusted SHA-256 of its `reports/source-inventory.json` as `--expected-inventory-sha256`.

```bash
python3 scripts/businessforge_cli.py apply /tmp/crm-starter /tmp/crm-export \
  --expected-inventory-sha256 "$reviewed_inventory_sha256"
```

`apply` verifies the inventory digest and its owned files before publishing to a new directory. [CLI entry point](../scripts/businessforge_cli.py)
