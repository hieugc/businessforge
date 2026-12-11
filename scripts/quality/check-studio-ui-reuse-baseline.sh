#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "$0")/../.." && pwd -P)"
cd "$root"
source scripts/quality/node22.sh
bf_select_node22

outgoing=
if [[ "${1:-}" == --work-push && ( $# == 3 || $# == 4 ) ]]; then
  git_repo="${4:-$root}"
  outgoing="$(git -C "$git_repo" rev-parse --verify --end-of-options "$2^{commit}")"
  fork="$(git -C "$git_repo" merge-base refs/remotes/origin/main "$outgoing")" || {
    echo 'Cannot verify work/** UI reuse allowances without history for refs/remotes/origin/main.' >&2
    exit 2
  }
  bases=("$fork")
  if [[ ! "$3" =~ ^0+$ ]]; then
    before="$(git -C "$git_repo" rev-parse --verify --end-of-options "$3^{commit}")"
    if [[ "$before" != "$fork" ]]; then bases+=("$before"); fi
  fi
elif [[ "${1:-}" != --work-push && ( $# == 1 || $# == 2 ) ]]; then
  git_repo="${2:-$root}"
  bases=("$(git -C "$git_repo" rev-parse --verify --end-of-options "$1^{commit}")")
else
  echo 'Usage: check-studio-ui-reuse-baseline.sh BASE_REF [git-repository] | --work-push OUTGOING PREVIOUS [git-repository]' >&2
  exit 2
fi

node --input-type=module -e '
  import { execFileSync } from "node:child_process";
  import { existsSync, readFileSync } from "node:fs";
  import { compareUiReuseBaseline, reuseCheckCommand } from "./quality/frontend/studio-ui-reuse-policy.mjs";
  const [repo, outgoing, ...bases] = process.argv.slice(1);
  const file = "quality/frontend/studio-ui-reuse-baseline.json";
  const studio = "src/BusinessForge.Studio/src/";
  const git = (...args) => execFileSync("git", ["-C", repo, ...args], { encoding: "utf8" });
  const readRef = ref => JSON.parse(git("show", ref + ":" + file));
  const candidate = outgoing ? readRef(outgoing) : JSON.parse(readFileSync(file, "utf8"));
  let failed = false;
  for (const base of bases) {
    for (const { file, tag, before, after, component } of compareUiReuseBaseline(readRef(base), candidate)) {
      console.error(file + ": <" + tag + "> allowance grew from " + before + " to " + after +
        " against " + base + "; use " + component + " instead.");
      failed = true;
    }
  }
  const outgoingFiles = outgoing ? new Set(git("ls-tree", "-r", "-z", "--name-only", outgoing, "--", studio).split("\0")) : null;
  const missing = Object.keys(candidate).filter(path => outgoingFiles
    ? !outgoingFiles.has(studio + path)
    : !existsSync(studio + path));
  for (const path of missing) console.error("BFUI002: Remove the stale baseline entry for missing file " + path + ".");
  if (failed || missing.length) {
    console.error("Restore the baseline allowance, reuse the shared component and rerun " + reuseCheckCommand);
    process.exitCode = 1;
  } else {
    console.log("Studio UI reuse baseline did not grow.");
  }
' "$git_repo" "$outgoing" "${bases[@]}"
