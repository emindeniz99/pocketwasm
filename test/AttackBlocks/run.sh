#!/usr/bin/env bash
# run.sh: attacks on the building blocks for events, against known.txt. CORE: another checkout with samples/scripts/host/EventBlocks.cs; this one without it. SEED: other random calls for the preview; what they show is a kind of difference.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; core="$(cd "${CORE:-$here/../..}" && pwd)"; tools="$core/tools/scripts"; sample="$core/samples/scripts"; export NODE_NO_WARNINGS=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
[ -f "$sample/host/EventBlocks.cs" ] || { echo "$core has no building blocks: CORE names a checkout that has them" >&2; exit 2; }
[ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/blocks.XXXX")"
node "$tools/build.mjs" "$here/hostile.ts" --game "$sample/game.d.ts" -o "$out/hostile.wasm" > "$out/script.txt" || { cat "$out/script.txt" >&2; exit 1; }
node "$tools/build.mjs" "$sample/templates/race.ts" --game "$sample/game.d.ts" -o "$out/race.wasm" > "$out/race.txt" || { cat "$out/race.txt" >&2; exit 1; }
node -e 'const { properties } = JSON.parse(fs.readFileSync(process.argv[1], "utf8")); fs.writeFileSync(process.argv[2], JSON.stringify(Object.fromEntries(Object.entries(properties).map(([k, v]) => [k, v.default]))))' "$sample/templates/race.schema.json" "$out/race.json"
node "$here/alike.mjs" "$sample/preview.mjs" "$sample/rules.mjs" "$sample/host/EventHost.cs" "$out/alike.txt" "${SEED:-1}"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Core=$core" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u >&2; exit 1; }
mkdir "$out/run"; cd "$out/run"; dotnet "$out/program/blocks.dll" "$out" "$here/known.txt"
