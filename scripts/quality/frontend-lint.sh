#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "$0")/../.." && pwd -P)"
cd "$root"
source scripts/quality/node22.sh
bf_select_node22
# Archived push snapshots have no .git; pre-push compares them directly.
if [[ -e .git ]]; then bash scripts/quality/check-studio-ui-reuse-baseline.sh HEAD; fi
[[ -x quality/frontend/node_modules/.bin/eslint ]] || {
  echo 'Install quality tooling with: pnpm --dir quality/frontend install --frozen-lockfile --ignore-scripts' >&2
  exit 1
}
node --test --test-reporter=dot quality/frontend/*.test.mjs
exec quality/frontend/node_modules/.bin/eslint --max-warnings 0 \
  --config quality/frontend/eslint.config.mjs src/BusinessForge.Studio/src src/BusinessForge.Studio/vite.config.ts
