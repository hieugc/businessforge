#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "$0")/../.." && pwd -P)"
cd "$root"
export MSBUILDDISABLENODEREUSE=1
case "${1:-}" in
  docs)
    python3 -m unittest discover -s tests/Architecture -p 'test_*.py'
    ;;
  quality)
    python3 -m unittest tests.Unit.test_local_scope tests.Unit.test_ci_scope tests.Integration.test_quality_gate
    ;;
  crm-lead)
    python3 scripts/crm_lead_crud_contract.py --check
    python3 -m unittest tests.Unit.test_crm_lead_crud_contract
    python3 tests/Integration/generated_crm_lead_crud_smoke.py
    ;;
  studio)
    bash scripts/quality/verify-studio-scope.sh "${2:?missing Studio feature group}"
    ;;
  full)
    bash scripts/quality/full.sh
    ;;
  *)
    echo "Unknown push test profile: ${1:-}" >&2
    exit 2
    ;;
esac
