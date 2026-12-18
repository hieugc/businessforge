#!/usr/bin/env bash
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib/repository.sh"
ROOT="$(bf_repo_root)"
if [[ "${1:-}" == --help ]]; then
  echo 'Usage: bash scripts/run-demo.sh (Studio 5173, Control API 5070; Ctrl+C to stop)'
  exit 0
fi
[[ $# == 0 ]] || { echo 'Unexpected argument to run-demo.sh' >&2; exit 2; }
source "$ROOT/scripts/quality/node22.sh"
bf_select_node22
command -v dotnet >/dev/null || { echo 'dotnet not installed' >&2; exit 1; }
[[ -d "$ROOT/src/BusinessForge.Studio/node_modules" ]] || { echo 'Run scripts/init.sh first' >&2; exit 1; }
export BUSINESSFORGE_ROOT="$ROOT"
if [[ -f "$ROOT/.env.local" ]]; then
  set -a
  # shellcheck disable=SC1091
  source "$ROOT/.env.local"
  set +a
fi
if [[ -z "${JWT_SECRET:-}" ]]; then
  export JWT_SECRET="$(openssl rand -hex 32)"
fi
cd "$ROOT"
if [[ -n "${ConnectionStrings__Metadata:-}" ]]; then
  dotnet run --project src/BusinessForge.ControlApi --no-launch-profile -- --migrate-metadata
fi
dotnet run --project src/BusinessForge.ControlApi --no-launch-profile --urls http://127.0.0.1:5070 &
api_pid=$!
cleanup() { kill "$api_pid" 2>/dev/null || :; }
trap cleanup EXIT INT TERM
echo 'Studio: http://127.0.0.1:5173  |  API: http://127.0.0.1:5070/health'
pnpm --dir src/BusinessForge.Studio run dev
