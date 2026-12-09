#!/usr/bin/env bash
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/../lib/repository.sh"
ROOT="$(bf_repo_root)"
usage() {
  echo "Usage: bash scripts/generation/new-generated-app.sh PROJECT [--preflight|--businessforge-starter|--normalized-cleanarchitecture]"
}
if [[ "${1:-}" == --help ]]; then usage; exit 0; fi
if [[ $# -lt 1 || $# -gt 2 ]]; then usage >&2; exit 2; fi
slug="$1"
[[ "$slug" =~ ^[a-z][a-z0-9_]{0,62}$ ]] || { usage >&2; exit 2; }
mode="${2:---preflight}"
manifest="$ROOT/business/projects/$slug.json"
[[ -f "$manifest" && ! -L "$manifest" ]] || { echo "No regular business manifest: $slug" >&2; exit 1; }
parent="$ROOT/generated-apps"
target="$parent/$slug"
[[ ! -L "$parent" && ! -e "$target" && ! -L "$target" ]] || { echo "Refusing to overwrite or follow $target" >&2; exit 1; }
cd "$ROOT"
case "$mode" in
  --preflight)
    bf_exec_engine probe-template-deps
    ;;
  --normalized-cleanarchitecture)
    echo "Normalized Clean Architecture export is not available through this wrapper; use --preflight or --businessforge-starter." >&2
    exit 2
    ;;
  --businessforge-starter)
    # This is the separate SDK starter and not upstream CleanArchitecture source.
    exec bash scripts/run-feature.sh "$manifest" --output "$target"
    ;;
  *) usage >&2; exit 2 ;;
esac
