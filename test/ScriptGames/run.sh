#!/usr/bin/env bash
# run.sh [cost | play ADDRESS CODE]: the sample Script Games on the stand-in for Unity. Its games are played to a goal, scripts change and fail while they run, tools/live sends scripts over a real network, and the web page runs in Chromium when Playwright is there. A minute.
# cost: calls, steps and time for each frame of the three games. play: a game without a window that tools/live can talk to, with the address and the code that it prints.
# Needs the SDK of .NET 10 and node.
set -euo pipefail
case "${1:-}" in -*) sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2 ;; esac
here="$(cd "$(dirname "$0")" && pwd)"; core="$here/../.."; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/script-games.XXXX")"; mkdir "$out/live" "$out/page"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
given=("$core/plugins/guests/engines" "$core/unity/Samples/ScriptGames/Resources")
# Otherwise .NET compiles the main loop once more in the middle of a game, 20 ms in one frame, which an app of IL2CPP never does.
[ "${1:-}" != cost ] || export DOTNET_TieredCompilation=0
[ $# = 0 ] || { dotnet "$out/bin/games.dll" "${given[@]}" "$@"; exit; }
code=0
dotnet "$out/bin/games.dll" "${given[@]}" || code=1
node "$here/live.mjs" "$out/bin/games.dll" "${given[@]}" "$out/live" || code=1
modules="${NODE_PATH:-$(npm root -g 2> /dev/null || true)}"
if [ -d "$modules/playwright" ]; then NODE_PATH="$modules" node "$here/page.mjs" "$out/page" || code=1
else echo "NOT TRIED: the web page, for there is no Playwright"; fi
exit $code
