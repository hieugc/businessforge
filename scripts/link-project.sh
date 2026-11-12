#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [[ $# -ne 2 ]]; then echo 'Usage: bash scripts/link-project.sh OWNER/REPO|URL|LOCAL_GIT_PATH slug' >&2; exit 2; fi
source_ref="$1" slug="$2"
[[ "$slug" =~ ^[a-zA-Z][a-zA-Z0-9_-]*$ ]] || { echo 'Invalid project slug' >&2; exit 2; }
dest="$ROOT/connected-projects/$slug"
if [[ -e "$dest" || -L "$dest" ]]; then echo "Target already exists: $dest" >&2; exit 1; fi
mkdir -p "$ROOT/connected-projects"
kind='clone'
if [[ -d "$source_ref" ]]; then
  source_ref="$(cd "$source_ref" && pwd)"
  git -C "$source_ref" rev-parse --is-inside-work-tree >/dev/null || { echo 'Local path is not a git repo' >&2; exit 1; }
  ln -s "$source_ref" "$dest"
  kind='local-link'
elif [[ "$source_ref" == https://* || "$source_ref" == git@* ]]; then
  git clone "$source_ref" "$dest"
elif [[ "$source_ref" == */* ]]; then
  gh repo clone "$source_ref" "$dest"
else
  echo 'Source must be OWNER/REPO, git URL or a local git directory' >&2; exit 2
fi
python3 - "$ROOT/config/connected-projects.json" "$slug" "$source_ref" "$kind" <<'PY'
import json,sys
from pathlib import Path
path=Path(sys.argv[1]); data=json.loads(path.read_text())
data[sys.argv[2]]={'source':sys.argv[3], 'kind':sys.argv[4], 'worktree':f'connected-projects/{sys.argv[2]}'}
path.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n')
PY
printf 'Linked project %s to %s\n' "$slug" "$dest"
