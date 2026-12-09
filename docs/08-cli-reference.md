# BusinessForge CLI reference

Run examples from the repository root. The repository README covers initial setup and the demo. [Repository README](../README.md)

## Project and task tools

| Tool | Purpose |
|---|---|
| `python3 scripts/modelctl.py --help` | Create and edit local manifests and inspect their definitions. |
| `python3 scripts/taskctl.py summary` | Read live task status. Use `list --phase P1` to filter and `show B-08` for one task. |
| `bash scripts/link-project.sh OWNER/REPO slug` | Link an existing repository under `connected-projects/`. |
| `bash scripts/new-generated-app.sh crm --preflight` | Check the pinned upstream Clean Architecture template without publishing. |
| `bash scripts/new-generated-app.sh crm --businessforge-starter` | Generate and verify the separate BusinessForge SDK starter. |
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

Directory preview does not write anything. Apply copies only the reviewed manifest to the separate catalog, refuses duplicates and digest drift, and does not modify the checkout. This checkout-manifest path does not reverse-engineer source code.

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


### Import from local OpenAPI metadata without a BusinessForge manifest

```bash
python3 scripts/businessforge_cli.py projects import ./existing-app --slug imported_app \
    --openapi-relative api/openapi.json --root /tmp/bf-catalog
python3 scripts/businessforge_cli.py projects import ./existing-app --slug imported_app \
    --openapi-relative api/openapi.json --root /tmp/bf-catalog --apply-sha256 "$reviewed_projection_sha256"
```

Use the metadata preview’s `reviewSha256`, not the input document hash. An existing
canonical manifest takes precedence unless you explicitly select a metadata source.
If there is no canonical manifest and exactly one OpenAPI JSON candidate is found
during the bounded scan, `--slug` alone selects it. Multiple candidates or a
truncated scan require an explicit path.

The preview includes the proposed JSON manifest with field/schema JSON pointers,
assumptions, and unmapped diagnostics. Only conservative scalar fields of OpenAPI
3.0/3.1 object schemas with required conventional UUID/integer `id` are projected;
that key is an assumption to review, not evidence of a database constraint.
Unsupported required fields prevent projecting that entity. References are never
resolved, and paths, operations, authorization, workflows and relationships are
not inferred. EF source files are discovered by filename only, not compiled. Import
does not execute project code, contact the network, edit the checkout, or overwrite
a manifest.

### Import from standalone local TypeScript interfaces

```bash
python3 scripts/businessforge_cli.py projects import ./existing-app --slug customer \
    --typescript-relative src/customer.model.ts --root /tmp/bf-catalog
python3 scripts/businessforge_cli.py projects import ./existing-app --slug customer \
    --typescript-relative src/customer.model.ts --root /tmp/bf-catalog --apply-sha256 "$reviewed_projection_sha256"
```

Select a UTF-8 file within the checkout containing only standalone exported
interfaces, blank lines, and whole-line `//` comments. Put each semicolon-terminated
member on its own line. The initial subset supports `string`, `boolean`, and
`number` (mapped to `double`), optional members, and a required string `id`
as a proposed key. The preview reports source line numbers, original property
names, and unsupported syntax. It does not execute a compiler or resolve
imports. Review the key assumption and numeric precision before applying.

### Import a scalar model exported from a trusted EF Core context

The CLI does not load the checkout's assemblies, build its project, run EF tools,
or connect to a database. Export metadata yourself from a trusted context and
save it as UTF-8 JSON within the source checkout. This is a BusinessForge
interchange format, not native `dotnet ef` output.

```json
{
  "format": "businessforge.ef-core-scalars/v1",
  "entities": [
    {
      "name": "Customer",
      "primaryKey": ["CustomerNumber"],
      "unsupportedFacets": [],
      "properties": [
        {"name": "CustomerNumber", "clrType": "System.Int64", "nullable": false},
        {"name": "Phone", "clrType": "System.String", "nullable": true}
      ]
    }
  ]
}
```

For a trusted exporter, read the entity CLR name, `FindPrimaryKey().Properties`,
and `GetProperties()` from EF's `IModel`. Use each property's CLR full name
(unwrapping `Nullable<T>`) and `IsNullable`. An exporter must flag unsupported
model facets rather than assert they're absent. Flag ownership, inheritance,
relationships, shadow/complex properties, converters, generated/default values
that matter, and other constraints that the scalar projection cannot preserve.
Entities with any flagged facet, unknown property type, or composite/keyless
mapping are reported as unmapped instead of silently projected. The exact
single required key is taken from metadata, not inferred. The manifest is a
starting point for a new app, not a guarantee of existing database compatibility.

```bash
python3 scripts/businessforge_cli.py projects import ./existing-app --slug customer \
    --ef-metadata-relative ef-model.json --root /tmp/bf-catalog
python3 scripts/businessforge_cli.py projects import ./existing-app --slug customer \
    --ef-metadata-relative ef-model.json --root /tmp/bf-catalog --apply-sha256 "$reviewed_projection_sha256"
```

As with OpenAPI and TypeScript imports, only the reviewed hash can apply the
preview to a separate catalog. The CLI never overwrites the source or target.

### Build/test interruption and tool prerequisites

For these commands, use a generated application from a trusted source: builds
and tests can run project code and package build scripts. The process adapter
allows only fixed `dotnet` and `npm` tool IDs, runs Release, and records each
executed step's status and duration. On macOS/Linux, Ctrl-C stops the current
tool process group and produces a partial `Cancelled` receipt (130); a tool
timeout is `TimedOut` (124), and an unavailable required tool is `Blocked`
(127). A normal compiler/test failure retains its exit code. To keep these
diagnostics, pass `--report` with a new filename. Unit/integration are generated
.NET test filters; neither is a complete integration or production release gate.

### Reuse a trusted local Control API catalog

By default, `projects list/create/import` uses the local file catalog, and
checkout imports keep the reviewed-hash flow described above. To list or create
inside the workspace of an **existing** Control API session, pass
`--api-origin http://127.0.0.1:<port>` instead of `--root`. Set
`BF_CONTROL_API_TOKEN` in your environment to the existing session token
(do not paste it as a command-line argument or into a report).

```bash
python3 scripts/businessforge_cli.py projects list --api-origin http://127.0.0.1:5070
python3 scripts/businessforge_cli.py projects create --api-origin http://127.0.0.1:5070 \
    --slug customer-demo --name "Customer Demo"
```

Use only a Control API instance you trust. This mode never follows redirects,
uses no proxy or credential login, and does not fall back to a local write.
The API authorizes the workspace and role from the token; the CLI reports the
resource API path, not the server's storage path. Creation requires the API's
slug format (lowercase letters/digits and internal hyphens). A lost response
does not trigger a retry; list the projects before retrying a create. Import
remains local-only and does not update Control API project manifests.

Build can also record an opt-in, private MSBuild binary log:

```bash
python3 scripts/businessforge_cli.py build "/tmp/generated application" \
    --report /tmp/businessforge-release-report.json \
    --binlog /tmp/businessforge-backend.binlog
```

Use distinct new destinations in existing directories. The backend binlog is
captured even for a normal MSBuild compile error, when MSBuild produces it.
Its receipt records actual byte size and SHA-256. Missing tools, cancellation,
or timeout cannot claim a binlog. Logs are written with private permissions
and omit embedded project imports, but may still contain environment or path
information; inspect them before sharing. The receipt's `sourceSha256`
describes the pre-run build-context scope `build-context-files-v1`: input
project/config files at the application root and regular files under
`src`, `frontend`, and `tests`, excluding known build/cache directories.
It does not attest to host dependencies, the entire runtime environment
or a T-05 release gate.
