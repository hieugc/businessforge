#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd -P "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
cd "$ROOT"
python3 -m unittest discover -s tests -p 'test_*.py' -v
python3 scripts/audit_dependencies.py
python3 scripts/probe_template_dependencies.py

bash scripts/generate_ef_test_fixture.sh

dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj --configuration Release
[[ -f BusinessForge.slnx ]] || { echo 'Run bash scripts/init.sh first (missing BusinessForge.slnx)' >&2; exit 1; }
[[ -d studio/node_modules ]] || { echo 'Run bash scripts/init.sh first (missing node_modules)' >&2; exit 1; }
dotnet msbuild BusinessForge.Build.proj -t:FullBuild -p:Configuration=Release
python3 tests/schema_contract_smoke.py
python3 tests/status_contract_smoke.py
python3 tests/workflow_contract_smoke.py
python3 tests/permission_contract_smoke.py
python3 tests/validation_contract_smoke.py
python3 tests/business_ir_contract_smoke.py
python3 tests/feature_method_registry_contract_smoke.py
python3 tests/ef_model_contract_smoke.py
python3 tests/generation_plan_contract_smoke.py
python3 tests/business_inspection_contract_smoke.py
python3 tests/relationship_contract_smoke.py
python3 tests/seed_fixture_contract_smoke.py
node --experimental-strip-types --test studio/tests/session-api.test.mjs studio/tests/generation-api.test.mjs
python3 tests/api_smoke.py

# The real EF scaffolding smoke uses isolated temporary generated source and
# a pinned local tool install; never applies a migration or connects to a DB.
if [[ "${GITHUB_ACTIONS:-}" == "true" || "${BUSINESSFORGE_VERIFY_EF_MIGRATIONS:-}" == "1" ]]; then
  python3 tests/incremental_migration_smoke.py
  python3 tests/backend_generation_smoke.py
  python3 tests/seed_fixture_apply_smoke.py
  python3 tests/self_generation_profile_catalog_smoke.py
fi
