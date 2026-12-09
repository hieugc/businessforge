#!/usr/bin/env bash
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/../lib/repository.sh"
cd "$(bf_repo_root)"
root=src/BusinessForge.Studio/tests
list=false
if [[ "${1:-}" == --list ]]; then list=true; shift; fi
if [[ "$#" -gt 1 ]]; then echo 'Usage: studio-tests.sh [--list] [all|group[,group]]' >&2; exit 2; fi
requested="${1-all}"
if [[ -z "$requested" || "$requested" == ,* || "$requested" == *, || "$requested" == *,,* ]]; then
  echo 'Provide all or a comma-separated list of non-empty Studio test groups.' >&2
  exit 2
fi
shopt -s nullglob
groups=()
files=()
if [[ "$requested" == all ]]; then
  files=("$root"/*/*.test.mjs)
  # Refuse to silently omit a suite placed outside its feature group.
  total="$(find "$root" -type f -name '*.test.mjs' -print0 | tr -cd '\000' | wc -c | tr -d '[:space:]')"
  if [[ "${#files[@]}" -ne "$total" ]]; then
    echo 'Place every *.test.mjs one level under tests/<feature>/.' >&2
    exit 2
  fi
else
  IFS=, read -r -a names <<< "$requested"
  for name in "${names[@]}"; do
    case "$name" in
      studio-model) groups+=(auth workbench graph generation) ;;
      studio-generation) groups+=(auth generation) ;;
      all) echo 'Use all on its own.' >&2; exit 2 ;;
      *)
        if [[ ! "$name" =~ ^[a-z][a-z0-9-]*$ ]]; then
          printf 'Invalid Studio test group: %s\n' "$name" >&2
          exit 2
        fi
        groups+=("$name")
        ;;
    esac
  done
  seen=:
  for group in "${groups[@]}"; do
    case "$seen" in *":$group:"*) continue ;; esac
    seen="$seen$group:"
    matches=("$root/$group"/*.test.mjs)
    if [[ "${#matches[@]}" -eq 0 ]]; then
      printf 'Unknown or empty Studio test group: %s\n' "$group" >&2
      exit 2
    fi
    files+=("${matches[@]}")
  done
fi
if [[ "${#files[@]}" -eq 0 ]]; then echo 'No Studio tests found.' >&2; exit 2; fi
if [[ "$list" == true ]]; then printf '%s\n' "${files[@]}"; exit 0; fi
source scripts/quality/node22.sh
bf_select_node22
printf 'Studio tests: %s (%s files)\n' "$requested" "${#files[@]}"
exec node --experimental-strip-types --test "${files[@]}"
