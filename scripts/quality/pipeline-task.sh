#!/usr/bin/env bash
# Shared task dispatcher for local MSBuild and GitHub Actions.
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/../lib/repository.sh"
root="$(bf_repo_root)"
cd "$root"
[[ $# == 1 ]] || { echo 'Expected one pipeline task.' >&2; exit 2; }
case "$1" in
    GenerateTemplateCatalog) exec bash scripts/generation/generate-template-catalog.sh ;;
    CheckTemplateCatalog)    exec bash scripts/generation/generate-template-catalog.sh --check ;;
    VerifyWorkspace)         exec bash scripts/verify.sh ;;
    VerifyWorkspaceFull)     exec bash scripts/quality/full.sh ;;
    *) printf 'Unknown pipeline task: %s\n' "$1" >&2; exit 2 ;;
esac
