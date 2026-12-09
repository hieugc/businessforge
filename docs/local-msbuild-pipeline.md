# BusinessForge local pipeline

MSBuild is the dispatcher. The existing pinned tools and scripts remain the
implementation, so a local run checks the same code as the CI quality gate.

```bash
dotnet msbuild BusinessForge.Build.proj -t:GenerateTemplateCatalog
dotnet msbuild BusinessForge.Build.proj -t:CheckTemplateCatalog
dotnet msbuild BusinessForge.Build.proj -t:CatalogPipeline
dotnet msbuild BusinessForge.Build.proj -t:VerifyWorkspaceFull
```

| Target | Steps |
| --- | --- |
| GenerateTemplateCatalog | Compile the catalog manifest and regenerate its nine native outputs. |
| CheckTemplateCatalog | Independently regenerate and compare without editing repo files. |
| CatalogPipeline | Regenerate the native catalog, then run lint, tests and Release build. |
| VerifyWorkspace | Run the existing local quality gate without regenerating native files. |
| VerifyWorkspaceFull | Install locked npm dependencies and enable extended generation checks, as the pre-push gate does. |

macOS/Linux default to Bash. Windows defaults to PowerShell 7, whose wrapper
delegates to the same Git for Windows Bash dispatcher. That route still
requires the toolchain already used by the scripts (.NET SDK, Node 22,
Python, and Docker for PostgreSQL tests); it is not a Bash-free Windows port.

The dispatcher can also be called directly with
`bash scripts/pipeline-task.sh CheckTemplateCatalog` or
`pwsh -File scripts/pipeline-task.ps1 -Task CheckTemplateCatalog`.
Use `-p:PipelineShell=bash` or `-p:PipelineShell=pwsh` to select explicitly.
These tasks never commit, push, apply migrations, or make a running service
reconnect to a different database.
