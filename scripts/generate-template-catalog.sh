#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
cd "$root"
exec dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj --configuration Release -- template-catalog "$@"
