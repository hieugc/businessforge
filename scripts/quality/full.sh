#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "$0")/../.." && pwd -P)"
cd "$root"
source scripts/quality/node22.sh
bf_select_node22
npm --prefix src/BusinessForge.Studio ci --no-audit --no-fund
npm --prefix quality/frontend ci --no-audit --no-fund
BUSINESSFORGE_VERIFY_EF_MIGRATIONS=1 bash scripts/verify.sh
