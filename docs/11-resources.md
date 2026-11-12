# Upstream references

| Component | Upstream | Usage |
|---|---|---|
| Clean Architecture | https://github.com/jasontaylordev/CleanArchitecture | .NET10/React/PostgreSQL app template; `dotnet new ca-sln` |
| Refine | https://github.com/refinedev/refine | React CRUD resources; install npm dependency later |
| React Flow | https://github.com/xyflow/xyflow | Interactive graph after P6 |
| Stateless | https://github.com/dotnet-state-machine/stateless | .NET state transitions after P3 |
| MSBuild docs | https://learn.microsoft.com/visualstudio/msbuild/msbuild-targets | Target invocation |
| GitHub CLI | https://cli.github.com/manual/gh_repo_create | Create GitHub repo from local source |

Do not vendor upstream source into the platform Git repository; clone shallow reference copies outside tracked source. Check licenses and pin versions before production use.
