#!/usr/bin/env bash
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/../lib/repository.sh"
ROOT="$(bf_repo_root)"
repo="${1:-}"
[[ "$repo" =~ ^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$ ]] || { echo 'Usage: bash scripts/operations/github-init.sh OWNER/REPO' >&2; exit 2; }
cd "$ROOT"
command -v gh >/dev/null || { echo 'Install GitHub CLI (brew install gh)' >&2; exit 1; }
gh auth status >/dev/null
if [[ -d .git ]]; then
  [[ "$(git rev-parse --show-toplevel)" == "$ROOT" ]] || { echo 'Not the repository root' >&2; exit 1; }
  [[ "$(git symbolic-ref --quiet --short HEAD)" == 'main' ]] || { echo 'Existing repository must already be on main' >&2; exit 1; }
else
  git init -b main
fi
if gh repo view "$repo" >/dev/null 2>&1; then
  echo "GitHub repository already exists: $repo"
else
  gh repo create "$repo" --private --description 'BusinessForge business-driven full-stack generator'
fi
remote="https://github.com/$repo.git"
if git remote get-url origin >/dev/null 2>&1; then
  actual="$(git remote get-url origin)"
  case "$actual" in
    "$remote"|"git@github.com:$repo.git") : ;;
    *) echo "origin points to different repository: $actual" >&2; exit 1 ;;
  esac
else
  git remote add origin "$remote"
fi
echo "Configured origin: $remote (branch: main). No push performed yet."
