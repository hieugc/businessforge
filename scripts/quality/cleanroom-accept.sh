#!/usr/bin/env bash
set -euo pipefail

if [[ $# -lt 3 ]]; then
  echo "Usage: $0 <path-to-starter-zip> <expected-sha256> <expected-size-bytes> [receipt-out-json] [artifact-id]" >&2
  exit 2
fi

ZIP_PATH="$1"
EXPECTED_SHA256="$2"
EXPECTED_SIZE_BYTES="$3"
RECEIPT_OUT="${4:-}"
ARTIFACT_ID="${5:-}"

if [[ ! -f "$ZIP_PATH" ]]; then
  echo "CLEANROOM_ERROR: ZIP file not found: $ZIP_PATH" >&2
  exit 1
fi

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
WORK_DIR="$(cd "$(mktemp -d)" && pwd -P)"
EXTRACT_DIR="$WORK_DIR/extracted"
trap 'rm -rf "$WORK_DIR"' EXIT

# Extract using BusinessForge.Engine cleanroom-extract (verifies SHA-256, size, path traversal, and ZIP bomb limits)
ARCHIVE_RECEIPT="$(dotnet run --project "$REPO_ROOT/src/BusinessForge.Engine/BusinessForge.Engine.csproj" -c Release --no-restore -v:q -- cleanroom-extract "$ZIP_PATH" "$EXPECTED_SHA256" "$EXPECTED_SIZE_BYTES" "$EXTRACT_DIR" | grep -E '^\{' | tail -n 1)"
echo "$ARCHIVE_RECEIPT"

if [[ -f "$EXTRACT_DIR/sha256sums.txt" ]]; then
  (cd "$EXTRACT_DIR" && shasum -a 256 -c sha256sums.txt)
fi

if [[ ! -f "$EXTRACT_DIR/generation-plan.json" && ! -f "$EXTRACT_DIR/manifest.json" ]]; then
  echo "CLEANROOM_ERROR: Required generation-plan.json or manifest.json not found in extracted archive." >&2
  exit 1
fi

SOLUTION_OR_PROJ="$(find "$EXTRACT_DIR" -maxdepth 3 \( -name '*.slnx' -o -name '*.sln' -o -name '*.csproj' \) | head -n 1 || true)"
if [[ -z "$SOLUTION_OR_PROJ" ]]; then
  echo "CLEANROOM_ERROR: No .NET solution or project found in extracted ZIP." >&2
  exit 1
fi

dotnet restore "$SOLUTION_OR_PROJ" --disable-parallel
dotnet build "$SOLUTION_OR_PROJ" --configuration Release --no-restore -nodeReuse:false

BACKEND_TESTS_STATUS="not_present"
if find "$EXTRACT_DIR" -maxdepth 4 -name '*Tests*.csproj' | grep -q .; then
  dotnet test "$SOLUTION_OR_PROJ" --configuration Release --no-build -nodeReuse:false
  BACKEND_TESTS_STATUS="passed"
fi

FRONTEND_STATUS="not_present"
FRONTEND_PKG="$(find "$EXTRACT_DIR" -maxdepth 4 -name 'package.json' | head -n 1 || true)"
if [[ -n "$FRONTEND_PKG" ]]; then
  FRONTEND_DIR="$(dirname "$FRONTEND_PKG")"
  if [[ -f "$FRONTEND_DIR/pnpm-lock.yaml" ]]; then
    pnpm --dir "$FRONTEND_DIR" install --frozen-lockfile --ignore-scripts
  else
    pnpm --dir "$FRONTEND_DIR" install --ignore-scripts
  fi
  pnpm --dir "$FRONTEND_DIR" run build
  FRONTEND_STATUS="passed"
fi

if [[ -n "$RECEIPT_OUT" ]]; then
  mkdir -p "$(dirname "$RECEIPT_OUT")"
  cat > "$RECEIPT_OUT" <<EOF
{
  "status": "PASS",
  "artifactId": "$ARTIFACT_ID",
  "zipPath": "$ZIP_PATH",
  "expectedSha256": "$EXPECTED_SHA256",
  "expectedSizeBytes": $EXPECTED_SIZE_BYTES,
  "archiveReceipt": $ARCHIVE_RECEIPT,
  "backendBuild": "passed",
  "backendTests": "$BACKEND_TESTS_STATUS",
  "frontendBuild": "$FRONTEND_STATUS",
  "verifiedAtUtc": "$(date -u +%Y-%m-%dT%H:%M:%SZ)"
}
EOF
fi

echo "CLEANROOM_ACCEPTANCE_PASS: $ZIP_PATH"
