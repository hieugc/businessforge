#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
cd "$root"
if [[ "$#" == 0 ]]; then
  set -- "${BF_TEST_PROFILE:-}" "${BF_TEST_WORKSPACE_ID:-}" "${BF_TEST_PROJECT_ID:-}" \
    "${BF_TEST_REVISION_ID:-}" "${BF_TEST_MANIFEST_SHA256:-}"
fi
if [[ "$#" != 5 ]]; then
  echo 'Usage: bash scripts/quality/run-profile.sh PROFILE WORKSPACE_GUID PROJECT REVISION_GUID MANIFEST_SHA256' >&2
  exit 2
fi
export MSBUILDDISABLENODEREUSE=1
dotnet build tools/BusinessForge.QualityGate -c Release -nodeReuse:false >&2
exec dotnet tools/BusinessForge.QualityGate/bin/Release/net10.0/BusinessForge.QualityGate.dll "$@"
