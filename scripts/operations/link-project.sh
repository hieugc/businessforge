#!/usr/bin/env bash
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/../lib/repository.sh"
ROOT="$(bf_repo_root)"
if [[ $# -ne 2 ]]; then
  echo 'Usage: bash scripts/operations/link-project.sh OWNER/REPO|GIT_URL|LOCAL_GIT_PATH slug' >&2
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

(cd "$ROOT" && bf_exec_engine shell-ops check-project-link "$slug")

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

(cd "$ROOT" && bf_exec_engine shell-ops write-project-link "$slug" "$source_ref" "$kind" "$head_sha")

rmdir "$lock_dir"
trap - EXIT
printf 'Linked project %s to %s at %s\n' "$slug" "$dest" "$head_sha"
