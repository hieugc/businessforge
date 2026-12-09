#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
slug="${1:-}"
[[ "$slug" =~ ^[a-zA-Z][a-zA-Z0-9_-]*$ ]] || { echo 'Usage: bash scripts/new-generated-app.sh project-slug' >&2; exit 2; }
[[ -f "$ROOT/business/projects/$slug.json" ]] || { echo "No business manifest: $slug" >&2; exit 1; }
target="$ROOT/generated-apps/$slug"
[[ ! -e "$target" ]] || { echo "Refusing to overwrite $target" >&2; exit 1; }
mkdir -p "$ROOT/generated-apps"
dotnet new ca-sln -cf react -db postgresql -o "$target"
cat <<MSG
Created Clean Architecture app template: $target
NOTE: Business-to-application mapping is NOT implemented in the bootstrap.
The working model generator creates C# types in src/BusinessForge.GeneratedModels/Generated
and TypeScript types in src/BusinessForge.Studio/src/generated.
MSG
