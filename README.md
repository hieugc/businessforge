# BusinessForge — executable bootstrap kit

[Active engineering workflow, 83-task registry and Superpowers implementation plan](docs/superpowers/README.md)

A starter control plane and shared model-generation proof for a multi-project, business-driven .NET + React platform.
This is **not** the complete universal business-to-application compiler.

## Requirements (macOS)

- .NET SDK pinned by `global.json` (10.0.100, latest-patch roll-forward), Node.js 22 + npm, Python 3, Git, GitHub CLI (`gh`)
- Docker Desktop/Podman when running generated PostgreSQL projects
- A GitHub account authenticated using `gh auth login`

## Commands in order

```bash
# Extract BusinessForge-Bootstrap.zip, then run:
cd businessforge-bootstrap
bash scripts/clone-references.sh --minimal  # optional --all for more references
bash scripts/init.sh
bash scripts/verify.sh
bash scripts/run-demo.sh                  # Ctrl+C to stop
```

React Studio: http://127.0.0.1:5173 | API health: http://127.0.0.1:5070/health

## Model → .NET + TypeScript using MSBuild

```bash
python3 scripts/modelctl.py init-project sales
python3 scripts/modelctl.py add-entity sales Customer
python3 scripts/modelctl.py add-field sales Customer Name string --required
python3 scripts/modelctl.py add-enum sales CustomerStatus New Active Inactive
python3 scripts/modelctl.py add-field sales Customer Status CustomerStatus --required
dotnet msbuild BusinessForge.Build.proj -t:GenerateModels
# C#: src/BusinessForge.GeneratedModels/Generated/Sales.g.cs
# TS: studio/src/generated/sales.generated.ts
```

`Generated` files are generated-only. Do not manually edit them. Manifest JSON is the source of truth.
Current ModelGen validates manifests and emits C#/TypeScript model files. It does not yet compile a typed Business IR or generate a complete backend/frontend application. The current worker executor stores the pinned manifest as an artifact; AR-05 connects the real application-generation pipeline.

## Application starter and inspection previews (work in progress)

The November 28 implementation adds a real **starter-source** generation path, not yet a production-ready application factory. Build the ModelGen tool in Release first:

```bash
dotnet build tools/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj --configuration Release
dotnet run --no-build --configuration Release --project tools/BusinessForge.ModelGen -- \
  --input business/projects --schema business/schema/project-manifest-v1.schema.json \
  --validate-only true --ef-preview true
dotnet run --no-build --configuration Release --project tools/BusinessForge.ModelGen -- \
  --input business/projects --schema business/schema/project-manifest-v1.schema.json \
  --validate-only true --plan-preview business/architecture/profiles/modular-monolith-clean-ddd-vslice-1.0.0.json
python3 scripts/generate_application.py business/projects/crm.json --output generated-apps/crm-starter --verify
```

The starter uses official .NET SDK templates, project references declared by the plan, generated domain models, EF Core source, pinned React/Vite dependencies and a resource catalog. Existing directories are never overwritten. It enables only a health endpoint; executable business APIs, application auth, migrations and Refine CRUD remain incomplete. The optional `--verify` builds the generated starter; the November 28 commits have not yet passed integrated Release CI.

Other ModelGen operations: `--inspection-preview true` (declared graph and numeric acceptance-example checks), `--migration-review PREVIOUS_MANIFEST_DIRECTORY` (IR risk review only, no SQL or database changes). Studio now calls the login/me endpoints and keeps its session token in memory. Local main publication/receipt adapter: `scripts/main_publication.py --help`; it does not replace the future GitHub App, distributed job leases or server-side quality gate.

## Existing repository / New generated application

```bash
bash scripts/link-project.sh hieugc/crm-platform crm-existing
bash scripts/new-generated-app.sh crm
```

`link-project` clones or symlinks an existing repo into `connected-projects/` (excluded from BusinessForge Git).
`new-generated-app` uses the official CleanArchitecture template pinned to 10.8.0, but full manifest-to-app implementation is a future phase.

## GitHub `main` only, no PR or merge

```bash
gh auth login
bash scripts/github-init.sh OWNER/businessforge
bash scripts/git-push-main.sh BF-CORE-000001 'Bootstrap source, tasks and docs'
```

Push runs tests and full build; refuses divergent remote history, force pushes, rebase and merge.
If the repository exists with unrelated commits, do not push this independent history into it.
The source-of-truth for each linked project remains that project's own `origin/main`.

## Task tracker

```bash
bash scripts/task-status.sh summary
bash scripts/task-status.sh list --phase P1
bash scripts/task-status.sh set B-01 IN_PROGRESS
```

Task register: `tasks/tasks.json` (74 development tasks + 9 bootstrap steps); architecture decisions: `docs/12-oss-first-architecture.md`; implementation blueprint: `docs/14-architecture-engine-blueprint.md`; package/license matrix: `docs/11-resources.md`.

## OSS-first architecture

The selected default is CleanArchitecture (MIT) + permissively licensed .NET packages + React/Vite + Refine (MIT). The package/license comparison and ABP alternative are documented in `docs/12-oss-first-architecture.md`. No production code or dependency was removed as part of this architecture review. Candidate packages are added only when their task is implemented.

## Dependency-first development and code generation

New features must first evaluate maintained OSS packages and official code generators. Use the canonical Business Definition/IR for C#/TypeScript models, EF migrations, OpenAPI/NSwag clients, Refine resources and acceptance tests. Keep custom code only for business-specific adapters and rules. See [AGENTS.md](AGENTS.md), [docs/13-dependency-first-code-generation.md](docs/13-dependency-first-code-generation.md) and [docs/14-architecture-engine-blueprint.md](docs/14-architecture-engine-blueprint.md) for coding rules, reuse-first capabilities and the Architecture Engine plan.
