# BusinessForge

BusinessForge is a .NET control plane and React Studio for turning versioned
Business Definitions into standalone .NET/React starter apps. The Studio and
Control API are not the generated application. Supported starter generation
does not imply that a product is ready to release.

[Documentation index](docs/README.md) · [Architecture blueprint](docs/architecture/engine-blueprint.md) · [Agent rules](AGENTS.md) · [Task registry](tasks/README.md)

## Repository map

For repeatable Codex/Antigravity tasks, use the [shared agent pipeline](docs/guides/agent-pipeline.md).

| Path | Purpose |
| --- | --- |
| `business/` | Business manifests, fixtures and generator architecture profiles. |
| `src/` | Platform code, including ModelGen, Engine and the real `BusinessForge.Studio`. |
| `architecture/` | Machine-checked rules and architecture decisions. |
| `docs/` | Blueprint, API contracts, guides and operational procedures. |
| [`scripts/`](scripts/README.md) | Stable entrypoints; implementations grouped by setup, generation, quality and operations. |
| `tools/`, `quality/`, `tests/` | Build and quality tooling, and acceptance tests. |
| `tasks/tasks.json` | The source of task status; not a substitute for release evidence. |

## Requirements (macOS)

- Bash, Git, .NET SDK **10.0.404** (latest patch in the pinned feature band),
  and Node.js **22.13+ within major 22**, with pnpm **12.4.2**. Use the versions and
  lockfiles in the repository rather than upgrading dependencies locally.
  If pnpm is not on PATH, see the [official pnpm installation instructions](https://pnpm.io/installation) and select the pinned version.
- Ruby/Psych for the existing workflow YAML parser; Docker with a running
  daemon for tests that provision PostgreSQL. The agent and DevOps gates run in .NET. Neither PostgreSQL test data nor
  credentials should come from a live workspace.
- Playwright and Chromium for browser acceptance. Set
  `BF_SMOKE_PLAYWRIGHT_MODULE` to a local Playwright module path for quality
  profiles that support it. A browser launching on its own is not app E2E evidence.
- GitHub CLI authentication is needed only for GitHub operations that use it,
  not for local bootstrap, lint or model generation.

## Commands in order

From the repository root:

```bash
bash scripts/init.sh                   # Restore locked pnpm dependencies and bootstrap
bash scripts/bootstrap/install-git-hooks.sh      # Opt-in per checkout; do not replace personal hooks
bash scripts/quality/frontend-lint.sh  # Quick Studio check
bash scripts/operations/task-status.sh summary    # Read the live registry
```

To run the demo in an environment configured for local development, use Bash
to select Node 22 before starting Studio:

```bash
bash -c 'source scripts/quality/node22.sh && bf_select_node22 && ASPNETCORE_ENVIRONMENT=Development bash scripts/run-demo.sh'
```

Studio: [localhost:5173](http://127.0.0.1:5173/). API:
[health](http://127.0.0.1:5070/health) and
[Swagger UI](http://127.0.0.1:5070/swagger) in Development.
Use your workspace's configured account; never commit `.env.local`.

Frontend dependency installs use `pnpm install --frozen-lockfile --ignore-scripts`.
Studio and lint have independent lockfiles with a shared local pnpm store;
generated frontend packages have their own reproducible lockfile.
JavaScript registry references still use the term “npm registry.”

Optional: [Studio and API performance measurements](quality/performance/README.md).

## Tool readiness


| Step | Tool to use now | What it proves |
| --- | --- | --- |
| Discover and plan | Git search, [fullstack workflow](docs/guides/fullstack-workflow.md), `taskctl`, [feature contracts](docs/contracts/README.md) | Find existing code and scope the change. Task status is not an acceptance receipt. |
| Validate and generate platform code | ModelGen and [MSBuild targets](docs/guides/generation-and-msbuild.md) | Validate manifests and generate model/catalog output from declared inputs. |
| Generate a standalone starter | Engine `generate-app` via the command below | Generates source and, with `--verify`, runs starter verification. It does not prove a clean installation from ZIP. |
| Verify changes | Engine fast/source-size gates, Studio ESLint, focused .NET/Studio tests, dependency audit and `bash scripts/verify.sh` | [Quality gates](docs/operations/quality-gates.md) describe scope. Run focused checks for a feature; run full verification when required by the change or release. |
| Validate and release a product | PostgreSQL/Playwright acceptance and the [release checks](docs/operations/acceptance.md) | Requires evidence for the generated app, on the tested revision. Do not infer coverage from a green platform build or from an existing ZIP. |

Where the optional local pilot launcher is installed, `businessforge-pilot doctor`, `lint` and
`contracts` are local conveniences, not repository dependencies. The Mac
preflight confirmed .NET, Node 22/pnpm, Docker and Chromium; lint and the
focused contract suite passed. The launcher is outside this repository.

## Model → .NET + TypeScript using MSBuild

Edit an approved manifest under `business/projects/`, or use the Engine
`modelctl` commands in the [CLI reference](docs/guides/cli.md). Then run:

```bash
dotnet msbuild BusinessForge.Build.proj -t:ValidateBusiness
dotnet msbuild BusinessForge.Build.proj -t:GenerateModels
```

Edit canonical inputs, not generator-owned output. Keep custom app code in
the supported extension points.

## Application factory CLI

Use a destination that **does not exist**:

```bash
bash -c 'source scripts/quality/node22.sh && bf_select_node22 &&
  dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj -c Release -- generate-app \
    business/projects/crm.json --output generated-apps/crm-starter --verify'
```

Inspect `reports/generation-result.json`, `reports/test-report.json` and
`reports/source-inventory.json` in the output. A test marked `NotRun` is not a
pass. This command does not deploy an app or apply database migrations.

**Local baseline (2026-12-09, `2d3421f`):** the CRM command generated into a
fresh temporary directory and reported `StarterVerified` with Release build,
architecture conformance and generated tests passed. It reported
`productionReady: false`. This run did not exercise CRM through a browser
against a fresh database or verify a clean-room ZIP.

The Bash shortcut is `bash scripts/run-feature.sh business/projects/crm.json --output generated-apps/crm-starter`.
It uses the same Engine; the local Mac launcher's `generate-crm` command calls
this wrapper. It does not run the full platform quality suite. Run the
platform verifier separately for platform changes.

**Known gaps:** Per-feature
scaffolding, automated reuse/evidence enforcement, independent two-model
acceptance and clean-room ZIP acceptance are **not verified as one complete
workflow**. An installed tool is not evidence that these gates ran.

For dependency changes or publication, follow the
[dependency policy](docs/architecture/generation/dependency-and-generation-policy.md)
and [GitHub publication guide](docs/operations/github-publication.md).
