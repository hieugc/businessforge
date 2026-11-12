# Model generation and MSBuild

## Working bootstrap flow

```bash
python3 scripts/modelctl.py init-project sales
python3 scripts/modelctl.py add-entity sales Customer
python3 scripts/modelctl.py add-field sales Customer Email string --required
python3 scripts/modelctl.py add-enum sales CustomerStatus New Active Disabled
python3 scripts/modelctl.py add-field sales Customer Status CustomerStatus --required
dotnet msbuild BusinessForge.Build.proj -t:GenerateModels
```

Outputs:
- Backend C#: `src/BusinessForge.GeneratedModels/Generated/Sales.g.cs`
- Frontend TS: `studio/src/generated/sales.generated.ts`

Build all (after `bash scripts/init.sh`):

```bash
dotnet msbuild BusinessForge.Build.proj -t:FullBuild
```

`BusinessForge.Build.proj` contains custom targets invoking the generator before build. It does **not** claim that MSBuild natively generates CRUD. Generated code uses no database or API implementation; it proves same manifest to typed C# and TS output with deterministic file names.

## Production target design
`Business IR` → EF mappings/migration diff → domain/application handlers and OpenAPI → TypeScript clients/React resources → generated tests → build/verify. Keep backend and frontend builders separate: MSBuild orchestrates .NET; npm/Vite builds React. For major changes, check custom code compatibility and migration safety before commit.

## Existing repositories
Use `scripts/link-project.sh OWNER/REPO slug` to bring an existing project into an ignored worktree; do not nest upstream Git histories in platform Git. An `import` analyzer will later map EF/Roslyn/OpenAPI/React source to business features; existing projects are never silently re-generated wholesale.

## Reproducible toolchain and dependency pins

- .NET SDK: `global.json` pins 10.0.100 and permits latest patch within that feature band.
- GitHub Actions uses the same `global.json` through `actions/setup-dotnet`.
- Node.js: CI uses the Node 22 LTS line.
- Studio direct dependencies are exact versions in `studio/package.json`; `studio/package-lock.json` locks the full dependency graph.
- Bootstrap uses `npm ci`, not a floating `npm install`.
- Clean Architecture solution template: `Clean.Architecture.Solution.Template::10.8.0`.

Upgrade policy: change direct package versions deliberately, regenerate the lockfile with npm, run the full self-hosted CI workflow, and commit the manifests and lockfile together. Do not silently float template or package versions during bootstrap.
