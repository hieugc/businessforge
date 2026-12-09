#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd -P "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
cd "$ROOT"
exec dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj --configuration Release -- taskctl "$@"
