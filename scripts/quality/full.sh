#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "$0")/../.." && pwd -P)"
cd "$root"
source scripts/quality/node22.sh
bf_select_node22
pnpm --dir src/BusinessForge.Studio install --frozen-lockfile --ignore-scripts
pnpm --dir quality/frontend install --frozen-lockfile --ignore-scripts
BUSINESSFORGE_VERIFY_EF_MIGRATIONS=1 bash scripts/verify.sh
