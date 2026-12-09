#!/usr/bin/env bash
set -euo pipefail

if [[ $# -lt 1 ]]; then
  echo "Usage: $0 <path-to-starter-zip>" >&2
  exit 2
fi

ZIP_PATH="$1"
if [[ ! -f "$ZIP_PATH" ]]; then
  echo "CLEANROOM_ERROR: ZIP file not found: $ZIP_PATH" >&2
  exit 1
fi

WORK_DIR="$(mktemp -d)"
trap 'rm -rf "$WORK_DIR"' EXIT

unzip -q "$ZIP_PATH" -d "$WORK_DIR"

if [[ -f "$WORK_DIR/sha256sums.txt" ]]; then
  (cd "$WORK_DIR" && shasum -a 256 -c sha256sums.txt)
fi

SOLUTION_OR_PROJ="$(find "$WORK_DIR" -maxdepth 3 \( -name '*.slnx' -o -name '*.sln' -o -name '*.csproj' \) | head -n 1 || true)"
if [[ -z "$SOLUTION_OR_PROJ" ]]; then
  echo "CLEANROOM_ERROR: No .NET solution or project found in extracted ZIP." >&2
  exit 1
fi

dotnet restore "$SOLUTION_OR_PROJ"
dotnet build "$SOLUTION_OR_PROJ" --configuration Release --no-restore

echo "CLEANROOM_ACCEPTANCE_PASS: $ZIP_PATH"
