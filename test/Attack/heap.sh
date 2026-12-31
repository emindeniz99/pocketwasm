#!/usr/bin/env bash
# heap.sh: plugins/guests/heap.h in a program that takes, changes and frees 30,000 blocks and gives the free memory back between them, in V8 and in the core, with three sets of flags. "broken": with memory.grow beside malloc.
set -euo pipefail
. "$(dirname "$0")/common.sh"; sdk
out="$(mktemp -d "$work/heap.XXXX")"; k=0
for flags in -O0 "-O2 -msimd128 -mtail-call" -Os; do
  # shellcheck disable=SC2086 # several flags
  "$CC" --no-wasm-opt -Wall $flags "$here/programs/heap.c" -o "$out/heap-$k.wasm"
  for more in 1 2 $'3\tbroken'; do printf '%s\t%s\n' "$out/heap-$k.wasm" "$more"; done; k=$((k + 1))
done > "$out/list"
"$here/compare.sh" "$out/list"
node --no-warnings - "$out/heap-1.wasm" <<'JS'
const { WASI } = require("node:wasi"), w = new WASI({ version: "preview1", args: ["heap", "1"] });
const i = new WebAssembly.Instance(new WebAssembly.Module(require("fs").readFileSync(process.argv[2])), w.getImportObject()); process.exit(w.start(i));
JS
