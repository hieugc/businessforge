#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "$0")/../.." && pwd -P)"
cd "$root"
case "${1:-}" in
  docs)
    dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj --configuration Release --filter "FullyQualifiedName~ArchitectureAndContractTests" -nodeReuse:false
    ;;
  quality)
    bash scripts/quality/architecture-check.sh devops
    dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj --configuration Release --filter "FullyQualifiedName~QualityAndRegistryTests" -nodeReuse:false
    ;;
  crm-lead)
    bash scripts/quality/architecture-check.sh backend
    dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj --configuration Release --filter "FullyQualifiedName~CrmLeadCrudContract" -nodeReuse:false
    ;;
  studio)
    bash scripts/quality/verify-studio-scope.sh "${2:?missing Studio feature group}"
    ;;
  full)
    # The full verifier already runs the backend architecture tests and Release build.
    bash scripts/quality/architecture-check.sh devops
    if [[ -f scripts/quality/node22.sh ]]; then
      source scripts/quality/node22.sh
      bf_select_node22
    fi
    if [[ -f src/BusinessForge.Studio/package-lock.json ]]; then
      npm --prefix src/BusinessForge.Studio ci --no-audit --no-fund
    elif [[ -f src/BusinessForge.Studio/package.json ]]; then
      npm --prefix src/BusinessForge.Studio install --no-audit --no-fund
    fi
    if [[ -f quality/frontend/package-lock.json ]]; then
      npm --prefix quality/frontend ci --no-audit --no-fund
    elif [[ -f quality/frontend/package.json ]]; then
      npm --prefix quality/frontend install --no-audit --no-fund
    fi
    if [[ -f scripts/verify.sh ]]; then
      bash scripts/verify.sh
    else
      if [[ -f tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj ]]; then
        dotnet restore tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj --locked-mode
        dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj --configuration Release --no-restore -nodeReuse:false
      fi
      if [[ -f tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj ]]; then
        dotnet restore tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj --locked-mode
        dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj --configuration Release --no-restore -nodeReuse:false
      fi
      if [[ -f BusinessForge.Build.proj ]]; then
        dotnet msbuild BusinessForge.Build.proj -t:FullBuild -p:Configuration=Release
      else
        dotnet build BusinessForge.slnx --configuration Release
      fi
    fi
    ;;
  *)
    echo "Unknown push test profile: ${1:-}" >&2
    exit 2
    ;;
esac
