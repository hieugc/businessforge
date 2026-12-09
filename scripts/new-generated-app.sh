#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd -P "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
usage() {
  echo "Usage: bash scripts/new-generated-app.sh PROJECT [--preflight|--businessforge-starter|--normalized-cleanarchitecture]"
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
    exec python3 scripts/scaffold_preflight.py
    ;;
  --normalized-cleanarchitecture)
    source scripts/quality/node22.sh
    bf_select_node22
    exec python3 scripts/generate_application.py "$manifest" --output "$target" --normalized-cleanarchitecture
    ;;
  --businessforge-starter)
    # This is the separate SDK starter and not upstream CleanArchitecture source.
    exec bash scripts/run-feature.sh "$manifest" --output "$target"
    ;;
  *) usage >&2; exit 2 ;;
esac
