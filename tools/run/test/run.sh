#!/usr/bin/env bash
# run.sh: what tools/run says of a plugin, a program and scripts, against said.txt. WRITE=1 writes said.txt anew. Needs the SDK of .NET 10 and wasm-tools.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$(mktemp -d)"; trap 'rm -rf "$out"' EXIT; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet build "$here/.." -c Release -v q -nologo -clp:NoSummary -o "$out/run" > "$out/log" || { cat "$out/log"; exit 1; }
wasm-tools parse "$here/plugin.wat" -o "$out/plugin.wasm"; wasm-tools parse "$here/asks.wat" -o "$out/asks.wasm"; cp "$here"/shop.* "$here/enum.ts" "$here/../../../unity/Samples/Wasi/Resources/greeting.wasm" "$out/"
cd "$out" || exit 1
while IFS= read -r line; do
  read -ra words <<< "$line"; echo "\$ run $line"; dotnet run/run.dll "${words[@]}"; echo "($?)"
done > said.txt 2>&1 <<'X'
plugin.wasm
plugin.wasm add 2 3
plugin.wasm half 5
plugin.wasm div 1 0
plugin.wasm forever -steps 2
plugin.wasm add 2
plugin.wasm add 2 x
plugin.wasm nope
asks.wasm play
greeting.wasm _start
shop.js price 7
shop.js breaks Ada
shop.js offers
shop.js forever -steps 5
shop.ts price 7
shop.ts breaks Ada
enum.ts
shop.lua price 7
shop.lua breaks
none.wasm
X
# Steps and bytes change with the engine, and the clock of the program with the day.
sed -Ei 's/^(cost: )[0-9]+ steps, [0-9]+ KB/\1N steps, N KB/; s/^(steps|bytes): [0-9]+/\1: N/; s/the year 20[0-9]{2}/the year YEAR/' said.txt
if [ -n "${WRITE:-}" ]; then cp said.txt "$here/said.txt"; fi
diff "$here/said.txt" said.txt && echo "run: $(grep -c '^\$' said.txt) questions, 0 wrong"
