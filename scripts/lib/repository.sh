#!/usr/bin/env bash
# Locate the checkout from this file, not the caller's directory.
bf_repo_root() {
    cd -P "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P
}

# These are final dispatchers; use dotnet/MSBuild for project behavior.
bf_exec_engine() {
    local repo
    repo="$(bf_repo_root)"
    exec dotnet run --project "$repo/src/BusinessForge.Engine/BusinessForge.Engine.csproj" --configuration Release -- "$@"
}
