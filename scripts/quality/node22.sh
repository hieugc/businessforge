#!/usr/bin/env bash
# Source from quality scripts and select the project's supported Node major.
bf_is_supported_node() {
  [[ "$1" =~ ^v22\.([0-9]+)\.[0-9]+$ ]] && (( 10#${BASH_REMATCH[1]} >= 13 ))
}

bf_select_node22() {
  local version candidate
  version="$(node --version 2>/dev/null || true)"
  if bf_is_supported_node "$version"; then return 0; fi
  for candidate in "${NVM_DIR:-$HOME/.nvm}"/versions/node/v22.*/bin \
                   /opt/homebrew/opt/node@22/bin /usr/local/opt/node@22/bin; do
    [[ -x "$candidate/node" && -x "$candidate/npm" ]] || continue
    version="$("$candidate/node" --version 2>/dev/null || true)"
    if bf_is_supported_node "$version"; then export PATH="$candidate:$PATH"; return 0; fi
  done
  echo 'BusinessForge quality checks require Node.js 22.13+ (major 22) and npm.' >&2
  return 1
}
