#!/usr/bin/env bash
# run.sh: a month of a studio and of ten phones, against its calendar and known.txt. Twice: two phones for each player, with what they have on the server of the game; and with what the events keep there too. LONG=1: also one phone for each player. CORE: another checkout. SEED: other players. KEEP=FOLDER: where the diaries of the phones go.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; tools="$core/tools/scripts"; export NODE_NO_WARNINGS=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
[ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="${KEEP:-$(mktemp -d "$cache/month.XXXX")}"; mkdir -p "$out"
node "$here/studio.mjs" "$core" "$out"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
runs=(bag all); [ "${LONG:-}" != 1 ] || runs+=("")
code=0; for server in "${runs[@]}"; do (at="$out/phones$server"; mkdir -p "$at"; cd "$at"; SERVER="$server" dotnet "$out/bin/month.dll" "$out" "$here/known.txt" > said.txt 2>&1) & done
for server in "${runs[@]}"; do wait -n || code=1; done
for server in "${runs[@]}"; do echo "== ${server:-one phone}"; cat "$out/phones$server/said.txt"; done
cd "$out/phonesall"
echo "what the team reads:"; node "$tools/reports.mjs" reports.txt --events "$out/events" | sed 's/^/  /'
exit $code
