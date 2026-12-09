#!/usr/bin/env bash
set -euo pipefail
root="$(cd -P "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
cd "$root"

check_csharp_style() (
    local path project group parent base head git_root count=0
    local -a files=() projects=() includes=()
    case "${1:-}" in
        --diff)
            [[ $# -eq 3 || $# -eq 4 ]] || { echo 'Usage: architecture-check.sh style --diff BASE HEAD [GIT_ROOT]' >&2; exit 2; }
            base="$2" head="$3" git_root="${4:-$root}"
            # A snapshot has no .git; use the source repository only for revision/path discovery.
            local manifest
            manifest="$(mktemp "${TMPDIR:-/tmp}/bf-style.XXXXXXXX")"
            trap 'rm -f -- "$manifest"' EXIT
            head="$(git -C "$git_root" rev-parse --verify --end-of-options "$head^{commit}")"
            if [[ "$base" =~ ^0{40}$ ]]; then
                git -C "$git_root" ls-tree -r --name-only -z "$head" > "$manifest"
            else
                base="$(git -C "$git_root" rev-parse --verify --end-of-options "$base^{commit}")"
                git -C "$git_root" diff --no-renames --diff-filter=ACMT --name-only -z "$base" "$head" -- > "$manifest"
            fi
            while IFS= read -r -d '' path; do
                case "$path" in *.cs) files+=("$path");; esac
            done < "$manifest"
            ;;
        --)
            shift
            [[ $# -gt 0 ]] || { echo 'Supply at least one repository-relative C# file.' >&2; exit 2; }
            files=("$@")
            ;;
        *) echo 'Usage: architecture-check.sh style -- PATH... | style --diff BASE HEAD [GIT_ROOT]' >&2; exit 2 ;;
    esac

    for path in ${files[@]+"${files[@]}"}; do
        case "/$path/" in
            //*|*/../*|*/./*|*//*|*\\*) printf 'Invalid C# path: %q\n' "$path" >&2; exit 2 ;;
        esac
        case "$path" in
            src/BusinessForge.GeneratedModels/*|*/bin/*|*/obj/*|*.g.cs|*.generated.cs|*/Migrations/*.Designer.cs|*/Migrations/*ModelSnapshot.cs)
                continue ;; # Compiler-owned output, not a style task.
            tests/Integration/*|tests/BusinessForge.GeneratedApp.E2E/*|tests/BusinessForge.GeneratedApp.Regression/*)
                continue ;; # Detached source fixtures; not part of a checked-in MSBuild project.
            src/BusinessForge.*/*.cs|tests/BusinessForge.*/*.cs|tools/BusinessForge.*/*.cs) ;;
            *)
                if [[ "$1" == --diff ]]; then continue; fi
                printf 'Outside the C# style scope: %q\n' "$path" >&2; exit 2 ;;
        esac
        parent="${path%/*}"
        if [[ ! -f "$path" || -L "$path" || "$(cd -P -- "$parent" && pwd -P)" != "$root/$parent" ]]; then
            printf 'Missing or redirected C# file in candidate: %q\n' "$path" >&2; exit 2
        fi
        group="${path#*/}"
        group="${path%%/*}/${group%%/*}"
        project="$group/${group##*/}.csproj"
        if [[ ! -f "$project" || -L "$project" ]]; then
            printf 'Unable to locate the owning project for %q\n' "$path" >&2; exit 2
        fi
        case " ${projects[*]-} " in *" $project "*) ;; *) projects+=("$project");; esac
        ((count+=1))
    done

    if [[ "$count" == 0 ]]; then
        echo 'C# style: no changed handwritten C# files in scope.'
        exit 0
    fi
    for project in "${projects[@]}"; do
        group="${project%/*}"
        includes=()
        for path in "${files[@]}"; do
            case "$path" in
                */bin/*|*/obj/*|*.g.cs|*.generated.cs|*/Migrations/*.Designer.cs|*/Migrations/*ModelSnapshot.cs) ;;
                "$group/"*) includes+=("$path") ;;
            esac
        done
        printf 'C# style: %s (%s files, IDE0161/IDE0065)\n' "$project" "${#includes[@]}"
        dotnet restore "$project" -p:Configuration=Release
        Configuration=Release dotnet format style "$project" --no-restore --verify-no-changes \
            --diagnostics IDE0161 IDE0065 --include "${includes[@]}"
    done
)

mode="${1:-all}"
if [[ "$mode" == style ]]; then
    shift
    check_csharp_style "$@"
    exit $?
fi
case "$mode" in backend|devops|all) ;; *) echo 'Usage: bash scripts/quality/architecture-check.sh [backend|devops|all]' >&2; exit 2 ;; esac
if [[ "$mode" == devops || "$mode" == all ]]; then
    dotnet run --project src/BusinessForge.Engine/BusinessForge.Engine.csproj -c Release -- devops-check
    dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj -c Release --filter 'FullyQualifiedName~AgentPipelinePortTests|FullyQualifiedName~DevOpsPortTests' -nodeReuse:false
fi
if [[ "$mode" == backend || "$mode" == all ]]; then
    dotnet test tests/BusinessForge.Engine.Tests/BusinessForge.Engine.Tests.csproj -c Release --filter 'FullyQualifiedName~ArchitectureAndContractTests|FullyQualifiedName~BackendGateTests' -nodeReuse:false
    dotnet build src/BusinessForge.ControlApi/BusinessForge.ControlApi.csproj -c Release -nodeReuse:false
fi
