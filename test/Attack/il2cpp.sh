#!/usr/bin/env bash
# il2cpp.sh ARGUMENTS: builds the program with Unity's il2cpp and runs it. Without arguments it only prints the folder of the program. What it needs and where it writes: bench/README.md. Nothing of it may be published.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../bench/common.sh"; "$bench/unity.sh" >&2
export OPT="${OPT:--O3}"
ticks="WASM_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS;WASM_WASI;WASM_LOADER"
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"
{ echo "-define:$ticks"; sources "$here"; echo "$here/../Safety/Build.cs"; } > "$dll/attack.rsp"
app="$(il2cpp attack "$dll" "@$dll/attack.rsp" Experimental)"
[ $# -gt 0 ] || { echo "$app"; exit 0; }
run "$app" "$@"
