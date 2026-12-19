#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "$0")/../.." && pwd -P)"
cd "$root"

if [[ -f "$root/.env.local" ]]; then
  set -a
  # shellcheck disable=SC1091
  source "$root/.env.local"
  set +a
fi

echo "=== REM-EVAL-02 (Multi-Model LLM Benchmark) ==="
missing_eval=()
[[ -z "${GROQ_API_KEY:-}" ]] && missing_eval+=("GROQ_API_KEY")
[[ -z "${OPENAI_API_KEY:-}" ]] && missing_eval+=("OPENAI_API_KEY")
[[ -z "${ANTHROPIC_API_KEY:-}" ]] && missing_eval+=("ANTHROPIC_API_KEY")
if [[ ${#missing_eval[@]} -gt 0 ]]; then
  echo "BLOCKED: Missing external credentials in .env.local: ${missing_eval[*]}"
else
  echo "READY: All LLM API keys present. Running ControlApi LLM evaluation tests..."
  dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --filter "FullyQualifiedName~Evaluation" -nodeReuse:false
fi

echo "=== REM-GH-01 (GitHub App Live Token Exchange) ==="
missing_gh=()
[[ -z "${GITHUB_APP_ID:-}" ]] && missing_gh+=("GITHUB_APP_ID")
[[ -z "${GITHUB_APP_PRIVATE_KEY_PEM:-}" ]] && missing_gh+=("GITHUB_APP_PRIVATE_KEY_PEM")
[[ -z "${GITHUB_INSTALLATION_ID:-}" ]] && missing_gh+=("GITHUB_INSTALLATION_ID")
if [[ ${#missing_gh[@]} -gt 0 ]]; then
  echo "BLOCKED: Missing GitHub App credentials in .env.local: ${missing_gh[*]}"
else
  echo "READY: All GitHub App credentials present. Running GitHub publication tests..."
  dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj -c Release --filter "FullyQualifiedName~GitHub" -nodeReuse:false
fi
