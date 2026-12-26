#!/usr/bin/env bash
# run.sh: attacks on groups 7 and 8 of the building blocks — what leaves the game (ads, reminders, share, rating, vibration) and what stands in the scene — against known.txt. CORE: another checkout.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; tools="$core/tools/scripts"; sample="$core/samples/scripts"; export NODE_NO_WARNINGS=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
[ -f "$sample/host/EventStage.cs" ] || { echo "$core has no groups 7 and 8: CORE names a checkout that has them" >&2; exit 2; }
[ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/stage.XXXX")"
node "$tools/build.mjs" "$here/hostile.ts" --game "$sample/game.d.ts" -o "$out/hostile.wasm" > "$out/script.txt" || { cat "$out/script.txt" >&2; exit 1; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
dotnet "$out/program/stage.dll" "$out" "$here/known.txt"
