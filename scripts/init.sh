#!/usr/bin/env bash
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib/repository.sh"
ROOT="$(bf_repo_root)"
cd "$ROOT"
source scripts/quality/node22.sh
bf_select_node22
for cmd in dotnet node pnpm git; do
  command -v "$cmd" >/dev/null || { echo "Missing command: $cmd" >&2; exit 1; }
done
if ! dotnet --list-sdks | grep -q '^10\.'; then
  echo 'BusinessForge bootstrap requires .NET SDK 10.x (see global.json)' >&2; exit 1
fi
if [[ ! -f BusinessForge.slnx ]]; then
  dotnet new sln --name BusinessForge
fi
for project in \
  src/BusinessForge.GeneratedModels/BusinessForge.GeneratedModels.csproj \
  src/BusinessForge.ControlApi/BusinessForge.ControlApi.csproj \
  src/BusinessForge.Domain/BusinessForge.Domain.csproj \
  src/BusinessForge.Application/BusinessForge.Application.csproj \
  src/BusinessForge.Infrastructure/BusinessForge.Infrastructure.csproj \
  src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj; do
  if ! dotnet sln BusinessForge.slnx list | grep -q "$(basename "$project")"; then
    dotnet sln BusinessForge.slnx add "$project"
  fi
done
pnpm --dir src/BusinessForge.Studio install --frozen-lockfile --ignore-scripts
pnpm --dir quality/frontend install --frozen-lockfile --ignore-scripts
pnpm --dir quality/performance/frontend install --frozen-lockfile --ignore-scripts
# Install the pinned official application template (not used for the Studio control plane itself).
dotnet new install Clean.Architecture.Solution.Template@10.8.0 --force
# Generate backend and frontend models from the same source-of-truth manifests.
dotnet msbuild BusinessForge.Build.proj -t:GenerateModels
dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj --configuration Release -- taskctl summary
printf '\nBootstrap complete. Next: bash scripts/verify.sh && bash scripts/run-demo.sh\n'
