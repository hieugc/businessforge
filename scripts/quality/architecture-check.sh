#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
cd "$root"
mode="${1:-all}"
case "$mode" in backend|devops|all) ;; *) echo 'Usage: bash scripts/quality/architecture-check.sh [backend|devops|all]' >&2; exit 2 ;; esac
if [[ "$mode" == devops || "$mode" == all ]]; then
    dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj -c Release -- devops-check
    dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj -c Release --filter 'FullyQualifiedName~AgentPipelinePortTests|FullyQualifiedName~DevOpsPortTests' -nodeReuse:false
fi
if [[ "$mode" == backend || "$mode" == all ]]; then
    dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj -c Release --filter 'FullyQualifiedName~ArchitectureAndContractTests|FullyQualifiedName~BackendGateTests' -nodeReuse:false
    dotnet build src/BusinessForge.ControlApi/BusinessForge.ControlApi.csproj -c Release -nodeReuse:false
fi
