#!/usr/bin/env bash
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/../lib/repository.sh"
root="$(bf_repo_root)"
cd "$root"
bf_exec_engine template-catalog "$@"
