#!/usr/bin/env bash
# size.sh: what a WebGL build grows by, .js, .wasm and metadata, each with Brotli 11 as Unity compresses them: the core as it is, and with the browser's engine beside it. Less the same program with empty classes (bench/programs/Empty.cs). OPT: -O3 without it, or -Oz.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; . "$here/../../../bench/common.sh"; "$bench/web.sh" >&2; export WEB="${WEB:-js}" CHECKS=off OPT="${OPT:--O3}"
ticks="WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_WASI;WASM_NO_LOADER;WASM_NO_PAUSE;WASM_NO_JOIN;WASM_NO_SERVICES;WASM_NO_PIECES;WASM_NO_MEMORIES;WASM_NO_TRACES;WASM_NO_SNAPSHOTS;WASM_NO_STACKS"
weigh() { node -e 'const z = require("zlib"), f = require("fs"); console.log(process.argv.slice(1).reduce((n, x) => n + z.brotliCompressSync(f.readFileSync(x)).length, 0), f.statSync(process.argv[2]).size)' "$1/app.js" "$1/app.wasm" "$(find "$1/Data" -name global-metadata.dat)"; }
work="$(mktemp -d "$BENCH/build/size.XXXX")"; mkdir "$work/none" "$work/core"
sed 's|^#if !WASM_NO_WASI|if (!Browser.Use(module, out string why)) Console.WriteLine(why);\n&|' "$bench/programs/Size.cs" > "$work/Size.cs"
app() { { echo "-define:NONE;$ticks"; echo "$bench/programs/Size.cs"; } > "$1/main.rsp"; il2cpp websize "$1" "@$1/main.rsp" Experimental | head -1; }
csc "$work/none" -target:library "-out:$work/none/WasmCore.dll" "$bench/programs/Empty.cs" >&2; library "$work/core" "$ticks" >&2
read -r base code0 <<< "$(weigh "$(app "$work/none")")"
for one in "the core with the interpreter=$(app "$work/core")" "and the browser's engine=$(TICKS="$ticks" "$here/build.sh" "$work/Size.cs" 2> "$work/log" | tail -1)"; do [ -n "${one##*=}" ] || { tail -3 "$work/log" >&2; exit 1; }; read -r all code <<< "$(weigh "${one##*=}")"; echo "$OPT, ${one%=*}: $((all - base)) bytes with Brotli, $((code - code0)) bytes of .wasm"; done
