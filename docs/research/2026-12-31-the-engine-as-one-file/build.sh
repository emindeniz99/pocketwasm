#!/usr/bin/env bash
# build.sh OUT: engine.wasm by NativeAOT-LLVM, and the same as a program of .NET in OUT/net. Needs the SDK of .NET 10, clang's wasi-sdk 29 in WASI_SDK_PATH, and 250 MB of packages the first time.
# NATIVE=1: also a program for Linux by NativeAOT, OUT/native/engine. PUBLISH: more for `dotnet publish`, such as -p:OptimizationPreference=Size.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$1"; out="$(cd "$1" && pwd)"
# What Math.random begins with and the numbers of questions are others each time, and with them the steps. The same everywhere, to compare.
mkdir -p "$out/scripts"; for one in JzScript Script; do sed 's/Guid.NewGuid().GetHashCode()/7/' "$here/../../../tools/scripts/csharp/$one.cs" > "$out/scripts/$one.cs"; done
publish=(dotnet publish "$here/engine.csproj" -c Release -v q -nologo "-p:Fixed=$out/scripts")
WASM_OBJ="$out/obj-net" "${publish[@]}" -o "$out/net"
# What the library of C wants of WASI is in nothing.c, so the module has one import, game.call. WASI=1 leaves that out.
nothing=""; if [ -z "${WASI:-}" ]; then nothing="$out/nothing.o"; "$WASI_SDK_PATH/bin/clang" --target=wasm32-wasip1 -O2 -c "$here/nothing.c" -o "$nothing"; fi
WASM_OBJ="$out/obj-wasm" "${publish[@]}" -p:For=wasi "-p:Nothing=$nothing" -p:NativeDebugSymbols=false ${PUBLISH:-} -o "$out/wasm"
if [ -n "${NATIVE:-}" ]; then WASM_OBJ="$out/obj-native" "${publish[@]}" -p:For=native -r linux-x64 -o "$out/native"; fi
mv "$out/wasm/engine.wasm" "$out/engine.wasm"; ls -l "$out/engine.wasm"
