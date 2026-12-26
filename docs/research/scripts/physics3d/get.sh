#!/usr/bin/env bash
# get.sh FOLDER EMCC: Rapier and Jolt from npm, and Box3D of its source with Emscripten, with and without SIMD.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$1"; cd "$1"
package() { mkdir "$1"; tar xzf "$(npm pack --silent "$2")" -C "$1"; cp "$1/package/$3" "$4.wasm"; }
package a @dimforge/rapier3d@0.21.0 rapier_wasm3d_bg.wasm rapier
package b @dimforge/rapier3d-simd@0.21.0 rapier_wasm3d_bg.wasm rapier-simd
package c jolt-physics@1.1.2 dist/jolt-physics.wasm.wasm jolt
git clone -q --depth 1 --branch v0.1.0 https://github.com/erincatto/box3d
for one in plain:-DBOX3D_DISABLE_SIMD "simd:-msimd128 -msse2"; do
  # shellcheck disable=SC2086
  "$2" -O3 -DNDEBUG ${one#*:} -Ibox3d/include box3d/src/*.c "$here/box3d.c" --no-entry -sSTANDALONE_WASM -sALLOW_MEMORY_GROWTH -flto -o "box3d-${one%%:*}.wasm"
done
