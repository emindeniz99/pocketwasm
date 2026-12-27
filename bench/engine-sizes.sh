#!/usr/bin/env bash
# engine-sizes.sh: what this core, WaaS 0.5.0 and WACS 0.18.1 add to the same program, Loads.cs, less that program without an engine. In bytes: machine code and metadata, each zipped, for ARM64 with Android's -Os. ARCH, OPTS and LEVELS as in size.sh.
# Each engine comes as its whole DLL, as a game gets it. At the level Minimal Unity takes nothing out of the DLLs of a game, at High what nobody calls. A program that uses more of an engine has more with High.
# The other engines are downloaded by hash and never go into the repository. Nothing in $BENCH may be published.
set -euo pipefail
ARCH="${ARCH:-arm64}"; export ARCH
. "$(dirname "$0")/common.sh"
"$bench/unity.sh"; [ "$ARCH" = x64 ] || "$bench/arm64.sh"
none="WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_WASI;WASM_NO_LOADER;WASM_NO_PAUSE;WASM_NO_JOIN;WASM_NO_SERVICES;WASM_NO_PIECES;WASM_NO_MEMORIES;WASM_NO_TRACES;WASM_NO_SNAPSHOTS;WASM_NO_STACKS"
unsafe="$(package system.runtime.compilerservices.unsafe 6.0.0 6c41b53e70e9eee298cff3a02ce5acdd15b04125589be0273f0566026720a762)/lib/netstandard2.0/System.Runtime.CompilerServices.Unsafe.dll"
measure() { # none, core, full, components, waas or wacs: the bytes
  local dll adaptor="$bench/programs/Ours.cs"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"
  case "$1" in
    none) adaptor="$bench/programs/NoEngine.cs" ;;
    core) library "$dll" "$none" ;;
    full) library "$dll" "" ;;
    components) library "$dll" "WASM_COMPONENTS" ;;
    waas) adaptor="$bench/programs/Waas.cs"; cp "$(package waas.core 0.5.0 b9272ab9a8ce1aa1f90cc6a7ac03bfe821167b8628570e30462cd7398b66c7ae)/lib/netstandard2.1/WaaS.Core.dll" "$unsafe" "$dll/" ;;
    wacs) adaptor="$bench/programs/Wacs.cs"; cp "$(package wacs 0.18.1 103d53527e2484a6907caa6780c4af3a3b47985bce76ad8458b0ea864bea2de5)/lib/netstandard2.1/Wacs.Core.dll" "$unsafe" "$dll/" ;;
  esac
  printf '%s\n' "$bench/programs/Loads.cs" "$adaptor" > "$dll/files.rsp"
  size_of "$(il2cpp "engine-$1" "$dll" "@$dll/files.rsp" "$level" 2> >(grep -v "/\*\.dll'" >&2))" | awk '{ print $3 + $4 }'  # the program without an engine has no DLL
}
for LEVEL in ${LEVELS:-Minimal High}; do level=$LEVEL; [ "$LEVEL" != High ] || level=Experimental
for OPT in ${OPTS:--Os}; do export OPT
  empty="$(measure none)"; echo "| $ARCH, $OPT, stripping $LEVEL | adds, zipped |"; echo "|---|---:|"
  for one in "core:this core, with the validator and no other part" "full:this core with all of WebAssembly 3.0" "components:the same with the Component Model" "waas:WaaS 0.5.0" "wacs:WACS 0.18.1"; do
    echo "| ${one#*:} | $(($(measure "${one%%:*}") - empty)) |"
  done
done; done
