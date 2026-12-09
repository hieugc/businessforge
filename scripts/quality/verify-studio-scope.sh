#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "$0")/../.." && pwd -P)"
cd "$root"
source scripts/quality/node22.sh
bf_select_node22

if [[ "$#" != 1 || -z "$1" ]]; then
  echo 'Usage: bash scripts/quality/verify-studio-scope.sh studio-model[,studio-generation]' >&2
  exit 2
fi
IFS=, read -r -a features <<< "$1"
studio=src/BusinessForge.Studio
# Both entry points depend on session handling. The editor also invokes generation
# after a committed revision, so its impact includes generation API tests.
tests=("$studio/tests/session-api.test.mjs" "$studio/tests/generation-api.test.mjs")
model=false
for feature in "${features[@]}"; do
  case "$feature" in
    studio-model) model=true ;;
    studio-generation) ;;
    *) printf 'Unknown Studio test scope: %s\n' "$feature" >&2; exit 2 ;;
  esac
done
if [[ "$model" == true ]]; then tests+=("$studio/tests/model-draft.test.mjs" "$studio/tests/permission-diff.test.mjs"); fi
pnpm --dir "$studio" install --frozen-lockfile --ignore-scripts
pnpm --dir quality/frontend install --frozen-lockfile --ignore-scripts
bash scripts/quality/frontend-lint.sh
pnpm --dir "$studio" run build
node --experimental-strip-types --test "${tests[@]}"
if [[ "$model" == true && -n "${BF_SMOKE_PLAYWRIGHT_MODULE:-}" ]]; then
  node tests/E2E/studio-model-draft-browser-smoke.cjs
fi
