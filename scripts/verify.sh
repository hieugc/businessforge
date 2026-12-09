#!/usr/bin/env bash
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/lib/repository.sh"
ROOT="$(bf_repo_root)"
cd "$ROOT"
source scripts/quality/node22.sh
bf_select_node22
[[ -d src/BusinessForge.Studio/node_modules && -d quality/frontend/node_modules ]] || {
  echo 'Install locked Studio and quality dependencies with: bash scripts/init.sh' >&2
  exit 1
}
dotnet restore tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj --locked-mode
dotnet restore tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj --locked-mode
dotnet build src/BusinessForge.Engine/BusinessForge.Engine.csproj --configuration Release --no-restore
dotnet run --no-build --project src/BusinessForge.Engine/BusinessForge.Engine.csproj --configuration Release -- source-size --workspace
bash scripts/quality/frontend-lint.sh
dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj --configuration Release --no-restore -nodeReuse:false
dotnet run --no-build --project src/BusinessForge.Engine/BusinessForge.Engine.csproj --configuration Release -- audit-dependencies
dotnet run --no-build --project src/BusinessForge.Engine/BusinessForge.Engine.csproj --configuration Release -- probe-template-deps

bash scripts/quality/generate_ef_test_fixture.sh

dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj --configuration Release -nodeReuse:false
[[ -f BusinessForge.slnx ]] || { echo 'Run bash scripts/init.sh first (missing BusinessForge.slnx)' >&2; exit 1; }
dotnet msbuild BusinessForge.Build.proj -t:FullBuild -p:Configuration=Release
bash scripts/generation/factory-views.sh --check
bash scripts/generation/generate-template-catalog.sh --check
node --experimental-strip-types --test \
  src/BusinessForge.Studio/tests/session-api.test.mjs \
  src/BusinessForge.Studio/tests/generation-api.test.mjs \
  src/BusinessForge.Studio/tests/model-draft.test.mjs \
  src/BusinessForge.Studio/tests/permission-diff.test.mjs \
  src/BusinessForge.Studio/tests/feature-rule-draft.test.mjs \
  src/BusinessForge.Studio/tests/api-validation-designer.test.mjs
