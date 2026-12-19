#!/usr/bin/env bash
# Structural smoke for the docs-only skill pack; does not start product services.
set -euo pipefail
cd "$(dirname "$0")/../.."
root=.agents/skills
guide=docs/engineering-guidelines
canonical=(product-design ui-engineering dotnet-architecture data-engineering code-generation quality-engineering defensive-review fullstack pipeline)
check_links() (
  local file="$1"
  cd "$(dirname "$file")"
  while IFS= read -r target; do
    case "$target" in ""|https://*|http://*|mailto:*|'#'*) continue;; esac
    target=${target%%#*}
    test -e "$target" || { echo "$file: missing $target" >&2; exit 1; }
  done < <(grep -Eo '\]\([^)]*\)' "$(basename "$file")" | sed -e 's|^](||' -e 's|)$||' || true)
)
# Hard assertions prevent unrelated files from being mistaken for successfully installed skills.
for id in "${canonical[@]}"; do
  f="$root/businessforge-$id/SKILL.md"
  grep -Fxq "name: businessforge-$id" "$f"
  grep -Eq '^description: .+' "$f"
  check_links "$f"
done
for mode in spec build; do
  f="$root/businessforge-$mode/SKILL.md"
  grep -Fxq "name: businessforge-$mode" "$f"
  grep -Eq '^description: .+' "$f"
  check_links "$f"
done
grep -Fxq "name: bf-review" "$root/bf-review/SKILL.md"
check_links "$root/bf-review/SKILL.md"
check_links docs/guides/agent-workflow-modes.md
grep -Fq 'docs/guides/agent-workflow-modes.md' AGENTS.md
names=$(find "$root" -mindepth 2 -maxdepth 2 -name SKILL.md -exec sed -nE "s/^name: *[\"']?([a-zA-Z0-9_-]+)[\"']? *$/\1/p" {} + | sort | uniq -d)
test -z "$names" || { echo "Duplicate skill names: $names" >&2; exit 1; }
for f in "$guide"/*.md; do check_links "$f"; done
grep -Fq 'docs/engineering-guidelines/README.md' AGENTS.md
grep -Fxq '@AGENTS.md' CLAUDE.md
test -f global.json && test -f src/BusinessForge.Studio/package.json && test -f scripts/quality/cleanroom-accept.sh
echo 'PASS: 12 BusinessForge skills, no duplicate names, local links and router.'
