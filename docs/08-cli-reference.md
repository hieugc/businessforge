# CLI reference: implemented vs planned

## Shipped bootstrap commands

```bash
bash scripts/clone-references.sh --minimal     # or --all
bash scripts/init.sh                           # SDK + npm + template + model generation
bash scripts/verify.sh                         # Python tests + MSBuild + TS build
bash scripts/run-demo.sh                       # React + .NET project catalog demo
bash scripts/new-generated-app.sh crm          # CleanArchitecture starter (not full compiler)
bash scripts/link-project.sh OWNER/REPO slug   # existing repo clone/link
python3 scripts/modelctl.py init-project sales
python3 scripts/modelctl.py add-entity sales Customer
python3 scripts/modelctl.py add-field sales Customer Name string --required
python3 scripts/modelctl.py add-enum sales CustomerStatus New Active
python3 scripts/modelctl.py add-field sales Customer Status CustomerStatus --required
python3 scripts/modelctl.py show sales
dotnet msbuild BusinessForge.Build.proj -t:GenerateModels
dotnet msbuild BusinessForge.Build.proj -t:FullBuild
bash scripts/task-status.sh summary
bash scripts/task-status.sh list --phase P1
bash scripts/task-status.sh set B-01 IN_PROGRESS
bash scripts/github-init.sh OWNER/businessforge
bash scripts/git-push-main.sh BF-CORE-000001 'Bootstrap source'
```

## Proposed product CLI (NOT SHIPPED)
`businessforge project create`, `project import`, `validate`, `generate`, `diff`, `build`, `test --mode simulation|unit|integration|e2e|regression`, `demo --profile demo`, `apply`, `status`, `graph`, `package`.

## `.NET + frontend` contract
A manifest is source-of-truth. ModelGen writes deterministic backend C# and frontend TS types, and MSBuild target runs before build. Full generation of EF database, API clients, React forms and rule tests is separate work in the roadmap.
