#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
command -v dotnet >/dev/null || { echo 'dotnet not installed' >&2; exit 1; }
[[ -d "$ROOT/src/BusinessForge.Studio/node_modules" ]] || { echo 'Run scripts/init.sh first' >&2; exit 1; }
export BUSINESSFORGE_ROOT="$ROOT"
cd "$ROOT"
dotnet run --project src/BusinessForge.ControlApi --no-launch-profile --urls http://127.0.0.1:5070 &
api_pid=$!
cleanup() { kill "$api_pid" 2>/dev/null || :; }
trap cleanup EXIT INT TERM
echo 'Studio: http://127.0.0.1:5173  |  API: http://127.0.0.1:5070/health'
npm --prefix src/BusinessForge.Studio run dev
