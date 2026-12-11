#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "$0")/../.." && pwd -P)"
cd "$root"
git_repo="${BF_STUDIO_VERIFY_GIT_REPO:-$root}"
base="${BF_STUDIO_VERIFY_BASE:-}"
head="${BF_STUDIO_VERIFY_HEAD:-}"
paths=(
  ':(glob)src/BusinessForge.Studio/src/**/*.css'
  src/BusinessForge.Studio/src/shared
  src/BusinessForge.Studio/src/app/shell
  src/BusinessForge.Studio/src/features/guide
  src/BusinessForge.Studio/src/features/auth/SignIn.tsx
  tests/E2E/studio-a11y-browser.cjs
  tests/E2E/studio-contrast-browser.cjs
  tests/E2E/studio-smoke-playwright.cjs
  tests/E2E/fixtures/studio-guide-control.jsx
  scripts/quality/verify-studio-browser.sh
)

diff_known=false
if [[ -n "$head" ]]; then
  if [[ -n "$base" && ! "$base" =~ ^0+$ ]] &&
    changed="$(git -C "$git_repo" diff --name-only --no-renames "$base" "$head" -- "${paths[@]}")"; then
    diff_known=true
  fi
elif changed="$(git -C "$git_repo" diff --name-only --no-renames HEAD -- "${paths[@]}")" &&
     untracked="$(git -C "$git_repo" ls-files --others --exclude-standard -- "${paths[@]}")"; then
  changed="$changed$untracked"
  diff_known=true
fi
if [[ "$diff_known" == true && -z "$changed" ]]; then
  echo 'NOT RUN: no browser-sensitive Studio changes.'
  exit 0
fi

source scripts/quality/node22.sh
bf_select_node22 || { echo 'BLOCKED: Studio browser verification requires Node 22.' >&2; exit 2; }
result=0
for smoke in studio-a11y-browser studio-contrast-browser; do
  status=0
  node "tests/E2E/$smoke.cjs" || status=$?
  case "$status" in
    0) ;;
    2) if [[ "$result" == 0 ]]; then result=2; fi ;;
    *) result=1 ;;
  esac
done
exit "$result"
