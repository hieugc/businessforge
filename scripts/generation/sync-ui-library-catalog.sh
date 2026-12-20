#!/usr/bin/env bash
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/../lib/repository.sh"
ROOT="$(bf_repo_root)"
source "$ROOT/scripts/quality/node22.sh"
bf_select_node22
exec node "$ROOT/scripts/generation/sync-ui-library-catalog.mjs" "$ROOT"
