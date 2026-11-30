#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd -P)"
if [[ $# -ne 2 ]]; then
  echo 'Usage: bash scripts/link-project.sh OWNER/REPO|GIT_URL|LOCAL_GIT_PATH slug' >&2
  exit 2
fi

source_ref="$1"
slug="$2"
[[ "$slug" =~ ^[a-z][a-z0-9_]{0,62}$ ]] || {
  echo 'Invalid project slug; expected [a-z][a-z0-9_]{0,62}' >&2
  exit 2
}
[[ -n "$source_ref" && "$source_ref" != *$'\n'* ]] || {
  echo 'Invalid source reference' >&2
  exit 2
}

projects_root="$ROOT/connected-projects"
config="$ROOT/config/connected-projects.json"
dest="$projects_root/$slug"

if [[ -L "$projects_root" ]]; then
  echo 'Connected-projects directory cannot be a symlink' >&2
  exit 1
fi
mkdir -p "$projects_root"

# A per-slug lock prevents two agents from cleaning up or publishing each other's target.
lock_dir="$projects_root/.$slug.lock"
if ! mkdir "$lock_dir" 2>/dev/null; then
  echo "Project link is already in progress: $slug" >&2
  exit 1
fi
stage="$projects_root/.$slug.tmp.$$"
created_dest=false

cleanup() {
  local status=$?
  trap - EXIT
  if [[ -e "$stage" || -L "$stage" ]]; then
    rm -rf -- "$stage"
  fi
  if (( status != 0 )) && [[ "$created_dest" == true ]] && [[ -e "$dest" || -L "$dest" ]]; then
    rm -rf -- "$dest"
  fi
  rmdir "$lock_dir" 2>/dev/null || true
  exit "$status"
}
trap cleanup EXIT

if [[ -e "$dest" || -L "$dest" ]]; then
  echo "Target already exists: $dest" >&2
  exit 1
fi

python3 - "$config" "$slug" <<'PY'
import json, sys
from pathlib import Path

path = Path(sys.argv[1])
slug = sys.argv[2]
if path.is_symlink() or not path.is_file():
    raise SystemExit("Connected-project registry must be a regular file")
try:
    data = json.loads(path.read_text(encoding="utf-8"))
except (UnicodeDecodeError, json.JSONDecodeError) as error:
    raise SystemExit("Connected-project registry is invalid JSON") from error
if not isinstance(data, dict):
    raise SystemExit("Connected-project registry must be a JSON object")
if slug in data:
    raise SystemExit("Project slug is already registered: " + slug)
PY

kind='clone'
if [[ -d "$source_ref" ]]; then
  source_dir="$(cd -- "$source_ref" && pwd -P)"
  repo_root="$(git -C "$source_dir" rev-parse --show-toplevel 2>/dev/null)" || {
    echo 'Local path is not inside a Git repository' >&2
    exit 1
  }
  source_ref="$(cd -- "$repo_root" && pwd -P)"
  [[ "$source_ref" != "$dest" ]] || {
    echo 'Cannot link a project to its own destination' >&2
    exit 1
  }
  ln -s -- "$source_ref" "$stage"
  kind='local-link'
elif [[ "$source_ref" == https://* || "$source_ref" == ssh://* || "$source_ref" == git@* ]]; then
  git clone -- "$source_ref" "$stage"
elif [[ "$source_ref" == /* || "$source_ref" == ./* || "$source_ref" == ../* || "$source_ref" == "~/"* ]]; then
  echo 'Local source path does not exist' >&2
  exit 1
elif [[ "$source_ref" =~ ^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$ ]]; then
  command -v gh >/dev/null 2>&1 || {
    echo 'GitHub CLI (gh) is required for OWNER/REPO sources' >&2
    exit 1
  }
  gh repo clone "$source_ref" "$stage"
else
  echo 'Source must be OWNER/REPO, a Git URL or an existing local Git directory' >&2
  exit 2
fi

git -C "$stage" rev-parse --is-inside-work-tree >/dev/null
head_sha="$(git -C "$stage" rev-parse HEAD)"
[[ "$head_sha" =~ ^[0-9a-f]{40}$ ]] || {
  echo 'Linked repository has no valid HEAD commit' >&2
  exit 1
}

mv -- "$stage" "$dest"
created_dest=true

python3 - "$config" "$slug" "$source_ref" "$kind" "$head_sha" <<'PY'
import fcntl, hashlib, json, os, stat, sys, tempfile
from pathlib import Path

path = Path(sys.argv[1])
slug, source, kind, head = sys.argv[2:]
if path.is_symlink() or not path.is_file():
    raise SystemExit("Connected-project registry changed during link")

lock_name = "businessforge-connected-projects-" + hashlib.sha256(str(path.resolve()).encode()).hexdigest() + ".lock"
lock_path = Path(tempfile.gettempdir()) / lock_name
with lock_path.open("a+", encoding="utf-8") as lock:
    fcntl.flock(lock.fileno(), fcntl.LOCK_EX)
    data = json.loads(path.read_text(encoding="utf-8"))
    if not isinstance(data, dict) or slug in data:
        raise SystemExit("Project slug was concurrently registered")
    data[slug] = {
        "source": source,
        "kind": kind,
        "worktree": f"connected-projects/{slug}",
        "headSha": head,
    }
    fd, temporary = tempfile.mkstemp(prefix=".connected-projects-", dir=path.parent)
    try:
        with os.fdopen(fd, "w", encoding="utf-8") as stream:
            stream.write(json.dumps(data, ensure_ascii=False, indent=2) + "\n")
            stream.flush()
            os.fsync(stream.fileno())
        os.chmod(temporary, stat.S_IMODE(path.stat().st_mode))
        os.replace(temporary, path)
    except Exception:
        try:
            os.unlink(temporary)
        except FileNotFoundError:
            pass
        raise
PY

rmdir "$lock_dir"
trap - EXIT
printf 'Linked project %s to %s at %s\n' "$slug" "$dest" "$head_sha"
