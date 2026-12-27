#!/usr/bin/env bash
# run.sh: what several threads may do at the same time, on .NET, which only shows wrong results. ../run.sh thread together looks for the races themselves.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/together.XXXX")"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary -o "$out" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
node --experimental-wasm-exnref "$here/../../Random/make.js" 71 300 "simd tail exceptions memories" | grep ^M > "$out/modules.txt"; node --experimental-wasm-exnref "$here/../../Random/objects.js" 72 300 "simd exceptions" | grep ^G >> "$out/modules.txt"
dotnet "$out/together.dll" "$out/modules.txt"
