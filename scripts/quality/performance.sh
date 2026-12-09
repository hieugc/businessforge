#!/usr/bin/env bash
set -euo pipefail
source "$(dirname "$0")/../lib/repository.sh"
root="$(bf_repo_root)"
perf="$root/quality/performance"
umask 077

usage() {
    echo "Usage: bash scripts/quality/performance.sh install|list|frontend URL NEW_REPORT.json [RUNS]|backend PID NEW_REPORT.json [SECONDS]" >&2
    exit 2
}

new_report() {
    local name="$1"
    [[ "$name" == *.json && ! -e "$name" && ! -L "$name" ]] || {
        echo 'Specify a new .json report path; existing files are never overwritten.' >&2
        exit 2
    }
    printf '%s/%s\n' "$(cd -P "$(dirname -- "$name")" && pwd -P)" "$(basename -- "$name")"
}

case "${1:-}" in
    install)
        [[ $# == 1 ]] || usage
        source "$root/scripts/quality/node22.sh"
        bf_select_node22
        pnpm --dir "$perf/frontend" install --frozen-lockfile --ignore-scripts
        node "$perf/frontend/check-licenses.mjs"
        dotnet tool restore --tool-manifest "$perf/backend/.config/dotnet-tools.json"
        ;;
    list)
        [[ $# == 1 ]] || usage
        cd "$perf/backend"
        exec dotnet tool run dotnet-counters -- ps
        ;;
    frontend)
        [[ $# == 3 || $# == 4 ]] || usage
        source "$root/scripts/quality/node22.sh"
        bf_select_node22
        report="$(new_report "$3")"
        exec node "$perf/frontend/measure.mjs" "$2" "$report" "${4:-3}"
        ;;
    backend)
        [[ $# == 3 || $# == 4 ]] || usage
        pid="$2"
        seconds="${4:-15}"
        [[ "$pid" =~ ^[1-9][0-9]{0,8}$ && "$seconds" =~ ^[1-9][0-9]{0,2}$ ]] || usage
        (( seconds >= 5 && seconds <= 120 )) || usage
        report="$(new_report "$3")"
        duration="$(printf '00:00:%02d:%02d' "$((seconds / 60))" "$((seconds % 60))")"
        temp="$(mktemp -d)"
        trap 'rm -rf -- "$temp"' EXIT
        cd "$perf/backend"
        dotnet tool run dotnet-counters -- collect --process-id "$pid" \
            --duration "$duration" --refresh-interval 1 --format json \
            --counters System.Runtime,Microsoft.AspNetCore.Hosting --output "$temp/backend.json"
        [[ -s "$temp/backend.json" ]] || { echo 'No backend metrics report produced.' >&2; exit 1; }
        ruby -rjson -e 'events = JSON.parse(File.read(ARGV.fetch(0)))["Events"]; abort "No backend counters were recorded." unless events.is_a?(Array) && !events.empty?' "$temp/backend.json"
        (set -o noclobber; cat "$temp/backend.json" > "$report")
        ;;
    *) usage ;;
esac
