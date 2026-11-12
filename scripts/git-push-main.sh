#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
generation_id="${1:-}"
message="${2:-Bootstrap BusinessForge source}"
[[ "$generation_id" =~ ^BF-[A-Za-z0-9_-]+-[0-9]{6,}$ ]] || { echo 'Usage: bash scripts/git-push-main.sh BF-CORE-000001 "description"' >&2; exit 2; }
cd "$ROOT"
[[ -d .git ]] || { echo 'Run github-init.sh first' >&2; exit 1; }
[[ "$(git symbolic-ref --quiet --short HEAD)" == 'main' ]] || { echo 'Only main allowed' >&2; exit 1; }
git remote get-url origin >/dev/null || { echo 'origin missing' >&2; exit 1; }
# Don't overwrite concurrent or pre-existing history. No merge/rebase/force-push.
if git ls-remote --exit-code --heads origin main >/dev/null 2>&1; then
  git fetch origin main
  if git rev-parse --verify HEAD >/dev/null 2>&1; then
    git merge-base --is-ancestor origin/main HEAD || { echo 'Remote main diverged. STOP: resync and regenerate from latest main.' >&2; exit 1; }
  else
    echo 'Remote main already contains commits. Do not push unrelated initial history.' >&2; exit 1
  fi
fi
bash scripts/verify.sh
git add -A
if git diff --cached --quiet; then
  echo 'No changes: no new commit.'
else
  git commit -m "[$generation_id] $message" -m "BusinessForge-Generation-ID: $generation_id"
fi
git push -u origin main
local_sha="$(git rev-parse HEAD)"
remote_sha="$(git ls-remote origin refs/heads/main | cut -f1)"
[[ "$local_sha" == "$remote_sha" ]] || { echo 'Push result does not match origin/main' >&2; exit 1; }
python3 - "$ROOT/.businessforge/last-push.json" "$generation_id" "$remote_sha" <<'PY'
import json, sys
from pathlib import Path
path=Path(sys.argv[1]); path.parent.mkdir(parents=True,exist_ok=True)
path.write_text(json.dumps({'generationId':sys.argv[2],'mainSha':sys.argv[3]},indent=2)+'\n')
PY
printf 'SUCCESS main %s  Generation ID %s\n' "$remote_sha" "$generation_id"
