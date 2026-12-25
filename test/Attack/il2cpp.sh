#!/usr/bin/env bash
# il2cpp.sh ARGUMENTS: builds the program with Unity's il2cpp and runs it. Without arguments it only prints the folder of the program. What it needs and where it writes: bench/README.md. Nothing of it may be published. ARCH=arm64: for ARM64, which qemu runs; the folder has a program that calls qemu.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; . "$here/../../bench/common.sh"; "$bench/unity.sh" >&2; [ "${ARCH:-x64}" = x64 ] || "$bench/arm64.sh" >&2
export OPT="${OPT:--O3}"
ticks="WASM_SIMD;WASM_EXCEPTIONS;WASM_TAIL_CALLS;WASM_WASI;WASM_LOADER;WASM_SIGNATURES"
dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$ticks"
{ echo "-define:$ticks"; sources "$here"; echo "$here/../Safety/Build.cs"; } > "$dll/attack.rsp"
app="$(il2cpp attack "$dll" "@$dll/attack.rsp" Experimental)"
if [ "${ARCH:-x64}" = arm64 ]; then
  mkdir -p "$app/run"; [ -e "$app/run/Data" ] || ln -s "$app/Data" "$app/run/Data"
  printf '#!/bin/sh\nexec %s/arm64/usr/bin/qemu-aarch64 -L %s/arm64/usr/aarch64-linux-gnu %s/app "$@"\n' "$BENCH" "$BENCH" "$app" > "$app/run/app"; chmod +x "$app/run/app"
  [ $# -gt 0 ] || { echo "$app/run"; exit 0; }
fi
[ $# -gt 0 ] || { echo "$app"; exit 0; }
run "$app" "$@"
