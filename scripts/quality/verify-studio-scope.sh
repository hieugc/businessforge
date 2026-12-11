#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "$0")/../.." && pwd -P)"
cd "$root"
source scripts/quality/node22.sh
bf_select_node22

if [[ "$#" != 1 || -z "$1" ]]; then
  echo 'Usage: verify-studio-scope.sh GROUP[,GROUP] (studio-model, studio-generation, shared-ui)' >&2
  exit 2
fi
IFS=, read -r -a features <<< "$1"
studio=src/BusinessForge.Studio
model=false
for feature in "${features[@]}"; do
  case "$feature" in
    studio-model) model=true ;;
    studio-generation|shared-ui) ;;
    *) printf 'Unknown Studio test scope: %s\n' "$feature" >&2; exit 2 ;;
  esac
done
bash scripts/quality/studio-tests.sh --list "$1"
pnpm --dir "$studio" install --frozen-lockfile --ignore-scripts
pnpm --dir quality/frontend install --frozen-lockfile --ignore-scripts
bash scripts/quality/frontend-lint.sh
bash scripts/quality/verify-studio-browser.sh
pnpm --dir "$studio" run build
bash scripts/quality/studio-tests.sh "$1"
if [[ "$model" == true && -n "${BF_SMOKE_PLAYWRIGHT_MODULE:-}" ]]; then
  node tests/E2E/studio-model-draft-browser-smoke.cjs
fi
