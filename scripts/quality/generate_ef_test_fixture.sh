
#!/usr/bin/env bash
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/../lib/repository.sh"
ROOT="$(bf_repo_root)"
cd "$ROOT"
INPUT="$ROOT/tests/fixtures/ef-constraints"
SCHEMA="$ROOT/business/schema/project-manifest-v1.schema.json"
OUTPUT="$ROOT/tests/BusinessForge.ControlApi.Tests/Generated/EfConstraints"

TEMP_TS="$(mktemp -d)"
trap 'rm -rf "$TEMP_TS"' EXIT

echo "===== GENERATE PRODUCTION EF MODELS ====="

dotnet msbuild "$ROOT/BusinessForge.Build.proj" \
  -t:GenerateModels \
  -p:Configuration=Release

echo "===== GENERATE TEST ENTITY MODELS ====="

dotnet run \
  --configuration Release \
  --project "$ROOT/src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj" \
  -- \
  --input "$INPUT" \
  --schema "$SCHEMA" \
  --csharp "$OUTPUT/Models" \
  --typescript "$TEMP_TS"

echo "===== GENERATE TEST DBCONTEXT ====="

dotnet run --no-build --configuration Release --project "$ROOT/src/BusinessForge.Engine/BusinessForge.Engine.csproj" -- export-ef-contexts \
  --input "$INPUT" \
  --schema "$SCHEMA" \
  --output "$OUTPUT/Persistence"

echo "===== FIXTURE GENERATION COMPLETE ====="
