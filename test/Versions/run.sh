#!/usr/bin/env bash
# run.sh [NAME...]: what phones and servers have of before, with the core of today, and next versions of the core with each other. Half a minute. NAME: only those of versions.py. TALK=1: also what is right.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; . "$core/plugins/guests/tools.sh"; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/versions.XXXX")"
last="$(ls "$here/before" | sort -n | tail -1)"; cp -r "$here/before/$last/modules" "$out/modules"; cp "$core/plugins/files/files.wasm" "$core"/plugins/guests/engines/*.wasm "$out/modules/"
python3 "$core/tools/forms.py" -check || { echo "1 tests, 1 wrong, 0 known faults"; exit 1; }
[ $# -gt 0 ] || python3 "$here/validator.py" || { echo "1 tests, 1 wrong, 0 known faults"; exit 1; }
python3 "$here/versions.py" "$out" "$@"
