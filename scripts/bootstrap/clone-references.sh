#!/usr/bin/env bash
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/../lib/repository.sh"
ROOT="$(bf_repo_root)"
mode="${1:---minimal}"
if [[ "$#" -gt 1 ]] || [[ "$mode" != '--minimal' && "$mode" != '--all' && "$mode" != '--support-studio' && "$mode" != '--ui-libraries' ]]; then
  echo 'Usage: clone-references.sh [--minimal|--all|--support-studio|--ui-libraries]' >&2
  exit 2
fi

if [[ "$mode" == '--support-studio' ]]; then
  target="$ROOT/references/support_businessforge"
  url='https://github.com/hieugc/support_businessforge.git'
  revision='aa3172134644e29f2a4c09d5a335e7585cda9f1c'

  if [[ -L "$target" ]]; then
    printf 'Support reference path is a symlink: %s\n' "$target" >&2
    exit 1
  elif [[ -e "$target" ]]; then
    if [[ ! -d "$target/.git" ]] || [[ "$(git -C "$target" remote get-url origin)" != "$url" ]]; then
      printf 'Support reference has an unexpected repository or origin: %s\n' "$target" >&2
      exit 1
    fi
    if [[ "$(git -C "$target" rev-parse HEAD)" != "$revision" ]] || git -C "$target" symbolic-ref -q HEAD >/dev/null; then
      printf 'Support reference must be at detached HEAD %s: %s\n' "$revision" "$target" >&2
      exit 1
    fi
  else
    mkdir -p "$ROOT/references"
    git clone "$url" "$target"
    git -C "$target" checkout --detach "$revision"
  fi

  if [[ -n "$(git -C "$target" status --porcelain)" ]]; then
    printf 'Support reference has local changes: %s\n' "$target" >&2
    exit 1
  fi
  printf 'Support reference verified at %s: %s\n' "$revision" "$target"
  exit 0
fi

mkdir -p "$ROOT/.references" "$ROOT/.businessforge"
lock_file="$ROOT/.businessforge/reference-lock.tsv"
: > "$lock_file"

clone_one() {
  local name="$1"
  local url="$2"
  local target="$ROOT/.references/$name"

  if [[ -d "$target/.git" ]]; then
    echo "Reference exists: $name (left unchanged)"
  elif [[ -e "$target" ]]; then
    echo "Reference target exists but is not a git clone: $target" >&2
    exit 1
  else
    git clone --depth 1 "$url" "$target"
  fi

  printf '%s\t%s\t%s\n' "$name" "$url" "$(git -C "$target" rev-parse HEAD)" >> "$lock_file"
}

if [[ "$mode" != '--ui-libraries' ]]; then
  # Required backend application template.
  clone_one 'CleanArchitecture' 'https://github.com/jasontaylordev/CleanArchitecture.git'
fi

if [[ "$mode" == '--ui-libraries' ]]; then
  mkdir -p "$ROOT/.references/ui-libraries"
  clone_one 'ui-libraries/shadcn-ui' 'https://github.com/shadcn-ui/ui.git'
  clone_one 'ui-libraries/blocks' 'https://github.com/ephraimduncan/blocks.git'
  clone_one 'ui-libraries/untitled-ui-react' 'https://github.com/untitleduico/react.git'
  clone_one 'ui-libraries/tremor' 'https://github.com/tremorlabs/tremor.git'
  clone_one 'ui-libraries/coss-ui' 'https://github.com/cosscom/ui.git'
  clone_one 'ui-libraries/shadcn-admin' 'https://github.com/satnaing/shadcn-admin.git'
  clone_one 'ui-libraries/refine' 'https://github.com/refinedev/refine.git'
fi

if [[ "$mode" == '--all' ]]; then
  # Frontend frameworks and visualization.
  clone_one 'refine' 'https://github.com/refinedev/refine.git'
  clone_one 'xyflow' 'https://github.com/xyflow/xyflow.git'

  # Business schema, source generation and code analysis.
  clone_one 'NJsonSchema' 'https://github.com/RicoSuter/NJsonSchema.git'
  clone_one 'scriban' 'https://github.com/scriban/scriban.git'
  clone_one 'roslyn' 'https://github.com/dotnet/roslyn.git'
  clone_one 'NSwag' 'https://github.com/RicoSuter/NSwag.git'

  # Backend validation, mapping and workflow.
  clone_one 'FluentValidation' 'https://github.com/FluentValidation/FluentValidation.git'
  clone_one 'Mapster' 'https://github.com/MapsterMapper/Mapster.git'
  clone_one 'stateless' 'https://github.com/dotnet-state-machine/stateless.git'

  # Persistence and background execution.
  clone_one 'efcore' 'https://github.com/dotnet/efcore.git'
  clone_one 'efcore.pg' 'https://github.com/npgsql/efcore.pg.git'
  clone_one 'quartznet' 'https://github.com/quartznet/quartznet.git'

  # Observability and automated testing.
  clone_one 'opentelemetry-dotnet' 'https://github.com/open-telemetry/opentelemetry-dotnet.git'
  clone_one 'testcontainers-dotnet' 'https://github.com/testcontainers/testcontainers-dotnet.git'
  clone_one 'playwright' 'https://github.com/microsoft/playwright.git'
fi

echo "Reference clones and pinned commit SHAs recorded in $lock_file"
echo 'These are source references only; generated applications consume NuGet/npm packages, not these clone folders.'
