#!/usr/bin/env bash
# run.sh [COUNT] [SEED]: random modules in V8 (Node 22) and in the core: COUNT for each of four choices of parts, all operations with edge values, and damaged modules for the validator.
# And modules with objects of garbage collection, in a build that has it. How they are made: make.js, objects.js. TICKS: more defines for both builds, such as WASM_SECOND_SWITCH. AGAIN=1: each module runs twice, the second time with the code of the first.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; count=${1:-1500}; seed=${2:-1}; 
out="$(mktemp -d "$cache/random.XXXX")"
one() { # NUMBER PARTS COUNT SCRIPT FOLDER -where
	node --experimental-wasm-exnref "$here/${4:-make.js}" $((seed * 1000 + $1)) "$3" "$2" > "$out/$1.txt" && dotnet "$out/${5:-}random.dll" "$out/$1.txt" "" ${6:-} > "$out/$1.log"
}
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary '-p:Ticks="WASM_NO_GC;WASM_NO_FUNCTION_REFERENCES;WASM_NO_RELAXED_SIMD'"${TICKS:+;$TICKS}"'"' -o "$out" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary '-p:Ticks="WASM_SIGNATURES;WASM_ATOMICS'"${TICKS:+;$TICKS}"'"' -o "$out/objects" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
one 0 "simd operations" 100 & pids=($!)
one 6 "" "$count" objects.js objects/ & pids+=($!)
one 7 "simd exceptions" "$count" objects.js objects/ & pids+=($!)
one 8 "simd exceptions damage" $((count * 4)) objects.js objects/ & pids+=($!)
one 9 "simd tail exceptions" "$count" make.js objects/ & pids+=($!)
one 10 "simd tail exceptions memories" "$count" make.js objects/ & pids+=($!)
one 5 "simd tail exceptions damage" $((count * 4)) & pids+=($!)
one 1 "" "$count" & pids+=($!)
one 2 "simd tail exceptions" "$count" & pids+=($!)
one 3 "simd" "$count" & pids+=($!)
one 4 "tail exceptions" "$count" & pids+=($!)
# Functions with more registers than an instruction can name.
one 16 "simd tail exceptions many" "$count" & pids+=($!)
# Where each trap was, call by call.
one 11 "where simd tail exceptions memories" "$count" make.js objects/ -where & pids+=($!)
one 12 "where simd exceptions" "$count" objects.js objects/ -where & pids+=($!)
one 13 "where simd operations" 2 make.js objects/ -where & pids+=($!)
one 14 "where tail exceptions memories atomics" "$count" make.js objects/ -where & pids+=($!)
one 15 "where simd atomics operations" 1 make.js objects/ -where & pids+=($!)
code=0; for p in "${pids[@]}"; do wait "$p" || code=1; done
cat "$out"/*.log; echo "$out"; exit $code
