#!/usr/bin/env bash
# run.sh [COUNT] [SEED]: the counter and the glue for modules in a browser, without a browser (Program.cs): modules that do not want to end, the official ones, COUNT random ones of two kinds, and 20 times as many damaged ones. web.sh is the same in browsers. TICKS: parts to take out.
# FILL=1: only makes the modules, and prints the folder: attacks, 1.txt, 2.txt.
set -euo pipefail
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
here="$(cd "$(dirname "$0")" && pwd)"; test="$(dirname "$here")"; cache="${TESTS:-$HOME/.cache/csharp-wasm-core-tests}"; count=${1:-1000}; seed=${2:-1}; mkdir -p "$cache"
python3 "$test/Spec/prepare.py" 3.0 > /dev/null; out="$(mktemp -d "$cache/browser.XXXX")"; mkdir "$out/attacks"
for one in "$here"/attacks/*.wat; do wasm-tools parse "$one" -o "$out/attacks/$(basename "$one" .wat).wasm"; done
node --experimental-wasm-exnref "$test/Random/make.js" $((seed * 1000 + 50)) "$count" "simd tail exceptions alone" > "$out/1.txt" & node --experimental-wasm-exnref "$test/Random/make.js" $((seed * 1000 + 51)) "$count" "alone" > "$out/2.txt"; wait
[ -z "${FILL:-}" ] || { echo "$out"; exit 0; }
dotnet build "$here" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"${TICKS:-}\"" -o "$out/program" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }
pids=(); look() { local name="$1"; shift; dotnet "$out/program/browser.dll" "$@" > "$out/$name.log" & pids+=($!); }
look attacks "$out/attacks"; look official "$cache/tests-3.0"; [[ "${TICKS:-}" = *WASM_NO_SIMD* ]] || look one "$out/1.txt"; look two "$out/2.txt"; look damaged -damage "$seed" $((count * 20)) "$out/1.txt" "$out/2.txt" "$cache/tests-3.0"
code=0; for p in "${pids[@]}"; do wait "$p" || code=1; done
for name in attacks official one two damaged; do [ -f "$out/$name.log" ] || continue; grep WRONG "$out/$name.log" || true; echo "$name: $(tail -1 "$out/$name.log")"; done; echo "$out"; exit $code
