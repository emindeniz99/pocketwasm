#!/usr/bin/env bash
# run.sh: makes a module of offer.ts, plays its tests, and lets Program.cs run it. Needs node 22.13 and the SDK of .NET 10.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; tools="$here/../../tools/scripts"; export NODE_NO_WARNINGS=1
[ -d "$tools/node_modules/jz" ] || npm ci --prefix "$tools" --ignore-scripts --no-audit --no-fund >&2
cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/sample.XXXX")"
node "$tools/build.mjs" "$here/offer.ts" -o "$out/offer.wasm"
node "$tools/check.mjs" "$here/offer.ts" --module "$out/offer.wasm"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet "$out/program/scripts.dll" "$out/offer.wasm"
