#!/usr/bin/env bash
set -euo pipefail
root="$(git rev-parse --show-toplevel)"
cd "$root"
for hook in pre-commit pre-push; do
  [[ -x ".githooks/$hook" ]] || { echo "Missing executable .githooks/$hook" >&2; exit 1; }
done
configured="$(git config --get core.hooksPath || true)"
if [[ -n "$configured" && "$configured" != ".githooks" ]]; then
  echo 'Existing core.hooksPath preserved; integrate these hooks explicitly instead.' >&2
  exit 1
fi
for hook in pre-commit pre-push; do
  previous="$(git rev-parse --git-path "hooks/$hook")"
  case "$previous" in .githooks/*|"$root"/.githooks/*) continue ;; esac
  if [[ -e "$previous" || -L "$previous" ]]; then
    echo "Existing $hook hook preserved; integrate it explicitly instead." >&2
    exit 1
  fi
done
git config --local core.hooksPath .githooks
echo 'BusinessForge Git hooks enabled for this checkout.'
