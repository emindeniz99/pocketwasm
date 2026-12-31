#!/usr/bin/env bash
# run.sh [cost]: the sample Windows on the stand-in for Unity. A player goes through the example in JavaScript and in Lua, windows come from a server that is slow, silent, wrong or gone, scripts end in the middle, and parts are destroyed. Half a minute.
# cost: calls, steps and time for a window with 100 parts.
# Needs the SDK of .NET 10.
set -euo pipefail
case "${1:-}" in -*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/windows.XXXX")"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
# Otherwise .NET compiles the main loop once more in the middle.
[ "${1:-}" != cost ] || export DOTNET_TieredCompilation=0
dotnet "$out/bin/windows.dll" "$core/plugins/guests/engines" "$core/unity/Samples/Windows/Resources" "$@"
