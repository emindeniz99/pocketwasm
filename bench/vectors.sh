#!/usr/bin/env bash
# vectors.sh: what SIMD does for loops that clang turns into vectors, as IL2CPP code for x64. OPT: -O3 or -Os. LOWER: the program of tools/lower, for a column with what it makes of the vectors.
set -euo pipefail
. "$(dirname "$0")/common.sh"; "$bench/unity.sh"; out="$(mktemp -d "$BENCH/build/dll.XXXX")"; export OPT="${OPT:--O3}"; mkdir "$out/lib"
for one in "" -msimd128; do clang --target=wasm32 -O3 $one -nostdlib -fno-builtin -Wno-parentheses -Wl,--no-entry -Wl,--strip-all "$bench/programs/vectors.c" -o "$out/vectors$one.wasm"; done
[ -z "${LOWER:-}" ] || "$LOWER" "$out/vectors-msimd128.wasm" "$out/lowered.wasm"
library "$out/lib" ""; echo "$bench/programs/Vectors.cs" > "$out/main.rsp"
run "$(il2cpp vectors "$out/lib" "@$out/main.rsp" Minimal)" "$out/vectors.wasm" "$out/vectors-msimd128.wasm" ${LOWER:+"$out/lowered.wasm"}
