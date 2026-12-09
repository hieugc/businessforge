#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."

if ! command -v docker >/dev/null 2>&1 || ! docker info >/dev/null 2>&1; then
    printf '%s\n' 'T-03 NOT RUN: Docker CLI and an accessible Docker daemon are required.' >&2
    exit 77
fi

dotnet test tests/BusinessForge.ControlApi.Tests/BusinessForge.ControlApi.Tests.csproj \
    -c Release \
    --filter 'FullyQualifiedName~GenerationJobPersistenceTests|FullyQualifiedName~GeneratedEfConstraintsTests'
