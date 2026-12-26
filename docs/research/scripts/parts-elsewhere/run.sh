#!/usr/bin/env bash
# run.sh: what parts of the core are worth against a converter or a plugin that does the same, as IL2CPP code for x64. OPT: -O3 or -Os. Needs clang, wasm-tools and WASM_OPT, Binaryen's wasm-opt (134 on 2026-12-26). bench/vectors.sh has the same for SIMD.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; root="$here/../../../.."; . "$root/bench/common.sh"; "$bench/unity.sh"
out="$(mktemp -d "$BENCH/build/dll.XXXX")"; mkdir "$out/lib"; export OPT="${OPT:--O3}"
wasm-tools parse "$here/parts.wat" -o "$out/parts.wasm"; wasm-tools parse "$here/prints.wat" -o "$out/prints.wasm"; "$root/plugins/wasi/build.sh" "$out/wasi.wasm" > /dev/null
features="--enable-multimemory --enable-bulk-memory --enable-reference-types --enable-mutable-globals"
"${WASM_OPT:-wasm-opt}" $features --multi-memory-lowering "$out/parts.wasm" -o "$out/lowered.wasm"
# Not --multi-memory-lowering-with-bounds-checks: 134 compares the address in bytes with the size in pages, so a program traps from byte 2 on.
library "$out/lib" ""; echo "$here/Parts.cs" > "$out/main.rsp"
run "$(il2cpp parts "$out/lib" "@$out/main.rsp" Minimal)" "$out/parts.wasm" "$out/lowered.wasm" "$out/prints.wasm" "$out/wasi.wasm"
