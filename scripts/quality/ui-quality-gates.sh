#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "$0")/../.." && pwd -P)"
cd "$root"
source scripts/quality/node22.sh
bf_select_node22

mkdir -p artifacts/quality
summary="artifacts/quality/ui-gates-summary.json"

run_gate() {
  local id="$1"; shift
  if "$@" >/dev/null 2>&1; then
    echo "PASS"
  else
    echo "FAIL"
  fi
}

rc01=$(run_gate RC-01 bash -c 'node --test quality/frontend/studio-design-tokens.test.mjs src/BusinessForge.Studio/tests/shared-ui/contrast.test.mjs && diff -q packages/businessforge-ui/tokens.css src/BusinessForge.Studio/src/shared/design-system/tokens.css && grep -q -- "--bf-color-primary" src/BusinessForge.ModelGen/templates/frontend/tokens.css')
rc02=$(run_gate RC-02 bash -c 'bash scripts/quality/frontend-lint.sh && bash scripts/quality/studio-tests.sh shared-ui')

pw_mod="${BF_SMOKE_PLAYWRIGHT_MODULE:-}"
if [[ -z "$pw_mod" && -d "$root/quality/performance/frontend/node_modules/playwright-core" ]]; then
  pw_mod="$root/quality/performance/frontend/node_modules/playwright-core"
fi
if [[ -z "$pw_mod" ]]; then
  pw_mod="$(find "$HOME/.npm/_npx" -maxdepth 4 -name "playwright-core" 2>/dev/null | head -n 1 || true)"
fi

if [[ -n "$pw_mod" && -d "$pw_mod" ]]; then
  export BF_SMOKE_PLAYWRIGHT_MODULE="$pw_mod"
  rc03=$(run_gate RC-03 node tests/E2E/studio-model-draft-browser-smoke.cjs)
  rc04=$(run_gate RC-04 bash -c 'node tests/E2E/studio-a11y-browser.cjs && node tests/E2E/studio-contrast-browser.cjs')
  rc05=$(run_gate RC-05 node tests/E2E/studio-visual-baseline.cjs)
else
  rc03="BLOCKED"
  rc04="BLOCKED"
  rc05="BLOCKED"
fi

if [[ -f docs/evidence/multi-profile/summary.json ]] && grep -q '"status": "PASS"' docs/evidence/multi-profile/summary.json; then
  rc06="PASS"
else
  rc06="NOTRUN"
fi

if [[ -f tests/BusinessForge.Engine.Tests/bin/Release/net10.0/BusinessForge.Engine.Tests.dll ]]; then
  rc07=$(run_gate RC-07 dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~FactoryMcp" -nodeReuse:false)
else
  rc07="NOTRUN"
fi

cat > "$summary" <<JSON
{
  "generatedAtUtc": "$(date -u +%Y-%m-%dT%H:%M:%SZ)",
  "gates": {
    "RC-01": { "name": "Design token consistency", "status": "$rc01" },
    "RC-02": { "name": "Component reuse and architecture boundaries", "status": "$rc02" },
    "RC-03": { "name": "Browser correctness and business interactions", "status": "$rc03" },
    "RC-04": { "name": "Accessibility and responsive behavior", "status": "$rc04" },
    "RC-05": { "name": "Visual baseline", "status": "$rc05" },
    "RC-06": { "name": "Standalone generated application acceptance", "status": "$rc06" },
    "RC-07": { "name": "MCP capability and UI correctness", "status": "$rc07" }
  }
}
JSON

cat "$summary"
[[ "$rc01" != "FAIL" && "$rc02" != "FAIL" && "$rc03" != "FAIL" && "$rc04" != "FAIL" && "$rc07" != "FAIL" ]]
