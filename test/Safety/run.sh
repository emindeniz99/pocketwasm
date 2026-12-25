#!/usr/bin/env bash
# run.sh [COUNT] [SEED]: the safety tests, and COUNT damaged modules for each of four processes, two of them without the validator. Needs what test/Random needs. TICKS: the parts of the core, with ";" between them.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; count=${1:-15000}; seed=${2:-1}
out="$(mktemp -d "$cache/safety.XXXX")"
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-WASM_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS;WASM_RELAXED_SIMD;WASM_FUNCTION_REFERENCES;WASM_GC}\"" -o "$out" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
code=0
for part in callbacks edges attacks; do dotnet "$out/safety.dll" $part > "$out/$part.txt" || { code=1; grep WRONG "$out/$part.txt"; }; echo "$part: $(tail -1 "$out/$part.txt")"; done
node --experimental-wasm-exnref "$here/../Random/make.js" $((seed * 77)) 3000 "simd tail exceptions" > "$out/modules.txt"
node --experimental-wasm-exnref "$here/../Random/objects.js" $((seed * 79)) 1500 "simd exceptions" | grep ^G >> "$out/modules.txt"
pids=()
for i in 1 2 3 4; do off=(); [ $((i % 2)) = 1 ] || off=(-off); DOTNET_GCHeapHardLimit=60000000 dotnet "$out/safety.dll" damage $((seed * 10 + i)) "$count" "$out/modules.txt" "${off[@]}" > "$out/damage$i.txt" 2>&1 & pids+=($!); done
for p in "${pids[@]}"; do wait "$p" || code=1; done
cut -c1-300 "$out"/damage*.txt | head -40
exit $code
