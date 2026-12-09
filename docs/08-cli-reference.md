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

The file import command accepts a BusinessForge v1 manifest and preserves its bytes. Use `--root` on a `projects` command to select a separate manifest directory. To import from a local Git checkout that already has a BusinessForge manifest, preview it first, then supply the reviewed hash:

```bash
python3 scripts/businessforge_cli.py projects import ./existing-app \
  --manifest-relative business.json --root /tmp/bf-catalog
python3 scripts/businessforge_cli.py projects import ./existing-app \
  --manifest-relative business.json --root /tmp/bf-catalog --apply-sha256 "$reviewed_manifest_sha256"
```

Directory preview does not write anything. Apply copies only the reviewed manifest to the separate catalog, refuses duplicates and digest drift, and does not modify the checkout. This does not reverse-engineer EF, OpenAPI, or TypeScript source into a new manifest.

```bash
python3 scripts/businessforge_cli.py generate business/projects/crm.json --output /tmp/crm-starter --verify
python3 scripts/businessforge_cli.py build /tmp/crm-starter
```

`generate --verify` builds the generated starter in Release. `build` repeats the build on an existing generated directory. Both `build` and `test` accept `--report NEW_FILE.json` to retain machine-readable step diagnostics, including on a failure. `test` runs each project under `tests/` directly, even if it is outside `App.slnx`, and requires real TRX counters showing at least one passing test per project. Empty, skipped, missing, or malformed results cannot pass.

```bash
python3 scripts/businessforge_cli.py test /tmp/crm-starter --profile unit --report /tmp/crm-unit.json
```

Profiles are `all` (default), `unit` (VSTest filter `Category=Unit`), and `integration` (`Category=Integration`). Projects without a matching test fail the selected gate. This is a local adapter, not the complete platform test-profile engine.

Focused verification: `python3 -m unittest tests.Unit.test_businessforge_cli -v`; real Release/compiler/TRX verification: `python3 tests/Integration/businessforge_cli_smoke.py`.

A project can generate a starter from its manifest alone. Pass `--seed-fixture /path/to/fixture.json` to supply demo and test rows for that project. Bundled manifests in `business/projects/` and `business/internal/` use their matching fixture when available. Reference data still comes from the manifest's lookup contracts.

To compare two previously generated directories, run `python3 scripts/businessforge_cli.py diff /tmp/crm-before /tmp/crm-starter`. To apply a reviewed snapshot, supply the trusted SHA-256 of its `reports/source-inventory.json` as `--expected-inventory-sha256`.

```bash
python3 scripts/businessforge_cli.py apply /tmp/crm-starter /tmp/crm-export \
  --expected-inventory-sha256 "$reviewed_inventory_sha256"
```

`apply` verifies the reviewed inventory bytes and each owned file both before and after staging. It rejects symlink sources or drift and publishes only to a new directory; it is not an in-place merge. [CLI entry point](../scripts/businessforge_cli.py)

For a digest-bound review that also detects changes to the previous snapshot:

```bash
python3 scripts/businessforge_cli.py diff /tmp/crm-before /tmp/crm-starter --receipt /tmp/crm-review.json
python3 scripts/businessforge_cli.py apply /tmp/crm-starter /tmp/crm-export \
  --expected-inventory-sha256 "$reviewed_inventory_sha256" --previous /tmp/crm-before \
  --review /tmp/crm-review.json --expected-review-sha256 "$reviewed_diff_sha256"
```

Record the `reviewSha256` returned at preview. Apply rechecks base and candidate bytes before publication and reports conflicting paths without creating the destination. Store the receipt outside the two source trees; the CLI never overwrites an existing receipt.
