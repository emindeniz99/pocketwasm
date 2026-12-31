#!/usr/bin/env bash
# run.sh [pictures FOLDER | cost]: the sample Event demo with the sample Windows on the stand-in for Unity. A finger buys the offer, takes the rewards of seven days and spins the wheel, values and scripts change and fail meanwhile, and the clock goes on. A few seconds.
# pictures: the screens as SVG, as the stand-in draws them. cost: the steps of the script for a new price and other things.
# Needs the SDK of .NET 10. The page around it: ../../tools/page/test-events.mjs.
set -euo pipefail
case "${1:-}" in -*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/event-demo.XXXX")"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
dotnet "$out/bin/events.dll" "$core/plugins/guests/engines" "$core/unity/Samples/EventDemo/Resources" "$@"
