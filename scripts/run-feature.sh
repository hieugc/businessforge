#!/usr/bin/env bash
# Generate a verified starter into a new local directory. Never stage or push.
set -euo pipefail
usage() {
    echo "Usage: bash scripts/run-feature.sh MANIFEST --output NEW_DIRECTORY [--previous-source DIRECTORY] [--seed-fixture FILE] [--http-action FEATURE_ID]"
}
die() { printf '%s\n' "$1" >&2; exit 2; }
if [[ "${1:-}" == --help ]]; then usage; exit 0; fi
[[ $# -ge 3 ]] || { usage >&2; exit 2; }

source "$(dirname "${BASH_SOURCE[0]}")/lib/repository.sh"
ROOT="$(bf_repo_root)"
manifest="$1"
shift
[[ -f "$manifest" ]] || die "Manifest does not exist: $manifest"
case "$manifest" in /*) ;; *) manifest="$PWD/$manifest";; esac
output=
previous=
seed_fixture=
http_actions=()
while [[ $# -gt 0 ]]; do
    flag="$1"
    [[ $# -ge 2 && -n "$2" && "$2" != --* ]] || die "Missing value for $flag"
    case "$flag" in
        --output) [[ -z "$output" ]] || die "Duplicate --output"; output="$2";;
        --previous-source) [[ -z "$previous" ]] || die "Duplicate --previous-source"; previous="$2";;
        --seed-fixture) [[ -z "$seed_fixture" ]] || die "Duplicate --seed-fixture"; seed_fixture="$2";;
        --http-action) http_actions+=("$2");;
        *) die "Unknown option: $flag";;
    esac
    shift 2
done
[[ -n "$output" ]] || die "--output is required"
case "$output" in /*) ;; *) output="$PWD/$output";; esac
[[ ! -e "$output" && ! -L "$output" ]] || die "Output already exists: $output"
args=(--verify)
if [[ -n "$previous" ]]; then
    [[ -d "$previous" ]] || die "Previous source does not exist: $previous"
    previous="$(cd -P "$previous" && pwd -P)"
    args+=(--previous "$previous")
fi
if [[ -n "$seed_fixture" ]]; then
    case "$seed_fixture" in /*) ;; *) seed_fixture="$PWD/$seed_fixture";; esac
    [[ -f "$seed_fixture" ]] || die "Seed fixture does not exist: $seed_fixture"
    args+=(--seed-fixture "$seed_fixture")
fi

# Bash 3.2 on macOS needs the guard for an empty array with nounset.
for action in ${http_actions[@]+"${http_actions[@]}"}; do
    args+=(--http-action "$action")
done

cd "$ROOT"
source scripts/quality/node22.sh
bf_select_node22
git diff --check
git diff --cached --check
# Engine stages, builds, verifies ownership/inventory and publishes to a new path.
bf_exec_engine generate-app "$manifest" --output "$output" "${args[@]}"
