#!/usr/bin/env bash
# Compile the canonical catalog manifest and emit its Studio view inventory.
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/../lib/repository.sh"
ROOT="$(bf_repo_root)"
cd "$ROOT"
case "${1:---check}" in
    --check|--write) [[ $# -le 1 ]] || exit 2 ;;
    --output)
        [[ $# -eq 2 ]] || exit 2
        exec bash scripts/run-feature.sh business/internal/forge_factory_views.json --output "$2"
        ;;
    *) echo "Usage: bash scripts/generation/factory-views.sh [--check|--write|--output NEW_DIRECTORY]" >&2; exit 2 ;;
esac
scratch="$(mktemp -d "${TMPDIR:-/tmp}/bf-factory-views.XXXXXX")"
trap 'rm -rf -- "$scratch"' EXIT
mkdir "$scratch/input"
cp business/internal/forge_factory_views.json "$scratch/input"
dotnet build src/BusinessForge.ModelGen/BusinessForge.ModelGen.csproj --configuration Release --verbosity quiet >&2
dotnet src/BusinessForge.ModelGen/bin/Release/net10.0/BusinessForge.ModelGen.dll \
    --input "$scratch/input" --schema business/schema/project-manifest-v1.schema.json \
    --validate-only true --ir-preview true > "$scratch/ir.json"
dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj --configuration Release -- \
    factory-views "$scratch/ir.json" src/BusinessForge.Studio/src/features/factory-views/factory-views.generated.ts "${1:---check}"
