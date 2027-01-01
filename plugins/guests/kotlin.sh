#!/usr/bin/env bash
# kotlin.sh OUT.wasm FILE.kt...: a plugin in Kotlin, with Binaryen behind the compiler, as a finished one should have it: half the size and twice as fast. NAMES=1: only looks whether the files compile. Needs Java, and brings the compiler and its library by test/Languages/run.sh.
# Made once for the same files. Ends with 3 without Java.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/tools.sh"; out="$1"; shift
command -v java > /dev/null || { echo "LEFT OUT Kotlin: it needs Java" >&2; exit 3; }
kept="${TESTS:-$HOME/.cache/pocketwasm-tests}/guests-kotlin"; mkdir -p "$kept"; one="$kept/$(cat "$0" "$@" | sha256sum | cut -c1-20)"
if [ ! -f "$one.wasm" ]; then
  kotlin="$tools/tools/kotlin/node_modules/kotlin-compiler/bin/kotlinc-wasm"; work="$(mktemp -d "$kept/work.XXXX")"
  # One at a time: tests that run side by side want it at the same moment.
  (flock 9; [ -x "$kotlin" ] && [ -f "$tools/tools/kotlin-library/kotlin-library" ] || "$here/../../test/Languages/run.sh" kotlin > "$work/said.txt" 2>&1 9>&- || { tail -5 "$work/said.txt" >&2; exit 1; }) 9> "$tools/dl/kotlin.sh.lock"
  # The compiler knows a library by the end of its name.
  cp "$tools/tools/kotlin-library/kotlin-library" "$work/stdlib.klib"
  compile() { "$kotlin" -Xwasm-target=wasm-wasi -libraries "$work/stdlib.klib" -ir-output-name plugin -nowarn "$@" > "$work/said.txt" 2>&1 || { grep -v "^Picked up" "$work/said.txt" >&2; exit 1; }; }
  compile -ir-output-dir "$work/library" "$@"; [ -z "${NAMES:-}" ] || exit 0
  compile -Xir-produce-js -Xinclude="$work/library/plugin.klib" -Xir-dce -ir-output-dir "$work/module"
  "$BINARYEN/wasm-opt" --enable-gc --enable-simd --enable-reference-types --enable-exception-handling --enable-bulk-memory --enable-nontrapping-float-to-int --enable-sign-ext --enable-multivalue --closed-world --inline-functions-with-loops --traps-never-happen --type-ssa -O3 -O3 --gufa -O3 --type-merging -O3 -Oz "$work/module/plugin.wasm" -o "$one.part$$"
  # Which structs it was made with, so that the game can say when they changed: the .wit beside each .kt.
  for file in "$@"; do [ ! -f "${file%.kt}.wit" ] || "$WASM_TOOLS" component embed "${file%.kt}.wit" "$one.part$$" -o "$one.part$$"; done
  mv "$one.part$$" "$one.wasm"
fi
cp "$one.wasm" "$out"
