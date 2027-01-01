#!/usr/bin/env bash
# run.sh [COUNT | time]: calls of a module that stand still and go on in any order (Stacks.cs): COUNT turns of 64 tasks in random order, whole and in slices of 1,000, 7 and 1 steps, against what C# computes, then mistakes and attacks, and stacks that live as long as an object. proposal.sh runs the tests of the stack switching proposal.
# time: how long a resume and a suspend take. FILL=1: only makes the module and prints its name. TICKS: the parts; lines that end with ";; objects", ";; exceptions" or ";; tail" go with those parts. Needs wasm-tools.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache"; out="$(mktemp -d "$cache/stacks.XXXX")"
command -v wasm-tools > /dev/null || PATH="$PATH:$HOME/.cache/tools/cargo/bin"
leave='no such line'; [[ "${TICKS:-}" != *WASM_NO_GC* ]] || leave="$leave|objects"; [[ "${TICKS:-}" != *WASM_NO_EXCEPTIONS* ]] || leave="$leave|exceptions"; [[ "${TICKS:-}" != *WASM_NO_TAIL_CALLS* ]] || leave="$leave|tail"
# Without vectors a number of 64 bits takes their place.
[[ ";${TICKS:-};" != *";WASM_NO_SIMD;"* ]] && narrow=() || narrow=(-e 's/v128/i64/g; s/i32x4\.splat/i64.extend_i32_u/g; s/i32x4\.extract_lane [0-9]/i32.wrap_i64/g; s/i32x4\.add/i64.add/g')
for f in tasks groups relay asks sleeps roots owned many thrown; do grep -vE ";; ($leave)\$" "$here/$f.wat" | sed -e "/^ .*MANY/s/MANY LESS/$(printf '(i32.const 1)%.0s' {1..3000})$(printf '(drop)%.0s' {1..3000})/" "${narrow[@]}" > "$out/$f.wat"; wasm-tools parse "$out/$f.wat" -o "$out/$f.wasm"; done
[ -z "${FILL:-}" ] || { echo "$out/tasks.wasm"; exit; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
if [ "${1:-}" = time ]; then dotnet "$out/stacks.dll" "$out/tasks.wasm" 300000 time; else dotnet "$out/stacks.dll" "$out/tasks.wasm" "${1:-100000}"; fi
