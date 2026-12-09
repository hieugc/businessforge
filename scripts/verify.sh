#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd -P "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
cd "$ROOT"
source scripts/quality/node22.sh
bf_select_node22
[[ -d src/BusinessForge.Studio/node_modules && -d quality/frontend/node_modules ]] || {
  echo 'Install locked Studio and quality dependencies with: bash scripts/init.sh' >&2
  exit 1
}
dotnet restore tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj --locked-mode
python3 scripts/quality/source_size.py --workspace
bash scripts/quality/frontend-lint.sh
python3 -m unittest discover -s tests -p 'test_*.py' -v
python3 scripts/audit_dependencies.py
python3 scripts/probe_template_dependencies.py

bash scripts/generate_ef_test_fixture.sh

dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj --configuration Release
[[ -f BusinessForge.slnx ]] || { echo 'Run bash scripts/init.sh first (missing BusinessForge.slnx)' >&2; exit 1; }
dotnet msbuild BusinessForge.Build.proj -t:FullBuild -p:Configuration=Release
python3 tests/Contract/schema_contract_smoke.py
python3 tests/Contract/status_contract_smoke.py
python3 tests/Contract/workflow_contract_smoke.py
python3 tests/Contract/workflow_scenario_cli_smoke.py
python3 tests/Contract/permission_contract_smoke.py
python3 tests/Contract/validation_contract_smoke.py
python3 tests/Contract/business_ir_contract_smoke.py
python3 tests/Contract/business_flow_contract_smoke.py
bash scripts/factory-views.sh --check
bash scripts/generate-template-catalog.sh --check
python3 tests/Contract/feature_method_registry_contract_smoke.py
python3 tests/Contract/ef_model_contract_smoke.py
python3 tests/Contract/generation_plan_contract_smoke.py
python3 tests/Contract/business_inspection_contract_smoke.py
python3 tests/Contract/relationship_contract_smoke.py
python3 tests/Contract/seed_fixture_contract_smoke.py
node --experimental-strip-types --test src/BusinessForge.Studio/tests/session-api.test.mjs src/BusinessForge.Studio/tests/generation-api.test.mjs src/BusinessForge.Studio/tests/model-draft.test.mjs src/BusinessForge.Studio/tests/permission-diff.test.mjs
python3 tests/E2E/api_smoke.py
python3 tests/E2E/swagger_ui_smoke.py
if [[ -n "${BF_SMOKE_PLAYWRIGHT_MODULE:-}" ]]; then
  python3 tests/E2E/studio_revision_real_smoke.py
fi

# The real EF scaffolding smoke uses isolated temporary generated source and
# a pinned local tool install; never applies a migration or connects to a DB.
if [[ "${GITHUB_ACTIONS:-}" == "true" || "${BUSINESSFORGE_VERIFY_EF_MIGRATIONS:-}" == "1" ]]; then
  python3 tests/Integration/incremental_migration_smoke.py
  python3 tests/Integration/backend_generation_smoke.py
  python3 tests/Integration/generated_stateless_workflow_smoke.py
  python3 tests/Integration/generated_workflow_postgres_smoke.py
  python3 tests/Integration/generated_action_invariant_smoke.py
  env -u BF_ASSIGN_DEV_PG python3 tests/Integration/generated_crm_workspace_assignment_smoke.py
  python3 tests/Integration/generated_stored_action_validation_smoke.py
  python3 tests/Integration/generated_delete_smoke.py
  python3 tests/Integration/normalized_scaffold_smoke.py
  python3 tests/Integration/generated_resource_policy_smoke.py
  python3 tests/Integration/template_update_smoke.py
  python3 tests/Integration/generated_unique_validation_smoke.py
  python3 tests/Integration/frontend_extension_smoke.py
  python3 tests/Integration/seed_fixture_apply_smoke.py
  python3 tests/Contract/self_generation_profile_catalog_smoke.py
  python3 tests/Contract/self_generation_template_catalog_smoke.py
fi
