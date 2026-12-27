#!/usr/bin/env bash
# run.sh: a month of a studio and of ten phones, against its calendar and known.txt. Three times: one phone for each player; two, with what they have on the server of the game; two, with what the events keep there too. Some three minutes. CORE: another checkout. SEED: other players. KEEP=FOLDER: where the diaries of the phones go.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; tools="$core/tools/scripts"; export NODE_NO_WARNINGS=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
[ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="${KEEP:-$(mktemp -d "$cache/month.XXXX")}"; mkdir -p "$out/phones"
node "$here/studio.mjs" "$core" "$out"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" -o "$out/bin" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
code=0; for server in "" bag all; do (at="$out/phones$server"; mkdir -p "$at"; cd "$at"; SERVER="$server" dotnet "$out/bin/month.dll" "$out" "$here/known.txt" > said.txt 2>&1) & done
wait -n || code=1; wait -n || code=1; wait -n || code=1
for server in "" bag all; do echo "== ${server:-one phone}"; cat "$out/phones$server/said.txt"; done
cd "$out/phones"
echo "what the team reads:"; node "$tools/reports.mjs" reports.txt --events "$out/events" | sed 's/^/  /'
exit $code
