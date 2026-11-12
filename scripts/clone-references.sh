#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
mode="${1:---minimal}"
if [[ "$mode" != '--minimal' && "$mode" != '--all' ]]; then echo 'Usage: clone-references.sh [--minimal|--all]' >&2; exit 2; fi
mkdir -p "$ROOT/.references" "$ROOT/.businessforge"
clone_one() {
  local name="$1"
  local url="$2"
  local target="$ROOT/.references/$name"
  if [[ -d "$target/.git" ]]; then
    echo "Reference exists: $name (left unchanged)"
  elif [[ -e "$target" ]]; then
    echo "Reference target exists but is not a git clone: $target" >&2; exit 1
  else
    git clone --depth 1 "$url" "$target"
  fi
  printf '%s\t%s\t%s\n' "$name" "$url" "$(git -C "$target" rev-parse HEAD)" >> "$ROOT/.businessforge/reference-lock.tsv"
}
: > "$ROOT/.businessforge/reference-lock.tsv"
clone_one 'CleanArchitecture' 'https://github.com/jasontaylordev/CleanArchitecture.git'
if [[ "$mode" == '--all' ]]; then
  clone_one 'refine' 'https://github.com/refinedev/refine.git'
  clone_one 'xyflow' 'https://github.com/xyflow/xyflow.git'
  clone_one 'stateless' 'https://github.com/dotnet-state-machine/stateless.git'
fi
echo 'Clones live only in .references (gitignored); application dependencies use official packages.'
