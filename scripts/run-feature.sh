#!/usr/bin/env bash
# Generate a verified starter into a new local directory. Never stage or push.
set -euo pipefail
usage() {
    echo "Usage: bash scripts/run-feature.sh MANIFEST --output NEW_DIRECTORY [--previous-source DIRECTORY] [--seed-fixture FILE]"
}
die() { printf '%s\n' "$1" >&2; exit 2; }
if [[ "${1:-}" == --help ]]; then usage; exit 0; fi
[[ $# -ge 3 ]] || { usage >&2; exit 2; }

ROOT="$(cd -P "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
manifest="$1"
shift
[[ -f "$manifest" ]] || die "Manifest does not exist: $manifest"
case "$manifest" in /*) ;; *) manifest="$PWD/$manifest";; esac
output=
previous=
seed_fixture=
while [[ $# -gt 0 ]]; do
    flag="$1"
    [[ $# -ge 2 && -n "$2" && "$2" != --* ]] || die "Missing value for $flag"
    case "$flag" in
        --output) [[ -z "$output" ]] || die "Duplicate --output"; output="$2";;
        --previous-source) [[ -z "$previous" ]] || die "Duplicate --previous-source"; previous="$2";;
        --seed-fixture) [[ -z "$seed_fixture" ]] || die "Duplicate --seed-fixture"; seed_fixture="$2";;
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
    python3 -c 'from pathlib import Path; import sys; out, old = map(Path,sys.argv[1:]); sys.exit("Output must be outside previous source") if out.resolve().is_relative_to(old) else None' "$output" "$previous"
    args+=(--previous-source "$previous")
fi
if [[ -n "$seed_fixture" ]]; then
    case "$seed_fixture" in /*) ;; *) seed_fixture="$PWD/$seed_fixture";; esac
    args+=(--seed-fixture "$seed_fixture")
fi

cd "$ROOT"
source scripts/quality/node22.sh
bf_select_node22
scratch="$(mktemp -d "${TMPDIR:-/tmp}/bf-run-feature.XXXXXX")"
trap 'rm -rf -- "$scratch"' EXIT
candidate="$scratch/candidate"
python3 scripts/generate_application.py "$manifest" --output "$candidate" "${args[@]}"
if [[ -n "$previous" ]]; then
    python3 scripts/businessforge_cli.py diff "$previous" "$candidate"
fi
git diff --check
git diff --cached --check
bash scripts/verify.sh
digest="$(python3 -c 'import hashlib,sys; from pathlib import Path; print(hashlib.sha256(Path(sys.argv[1]).read_bytes()).hexdigest())' "$candidate/reports/source-inventory.json")"
python3 scripts/businessforge_cli.py apply "$candidate" "$output" --expected-inventory-sha256 "$digest"
git status --short
