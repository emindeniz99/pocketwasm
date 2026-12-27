#!/usr/bin/env bash
# build.sh MICROPYTHON WASI_SDK BINARYEN OUT.wasm [-Os]: MicroPython 1.29.0 (a checkout of its tag, with its submodule lib/micropython-lib) as a module for WASI that runs the script of its input.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; top="$(cd "$1" && pwd)"; work="$(mktemp -d)"; cp -r "$here"/{Makefile,manifest.py,lib,mpconfigport.h,main.c} "$work/"
make -s -C "$work" "MICROPYTHON_TOP=$top" > "$work/log" 2>&1 || { tail -30 "$work/log"; exit 1; }
package="$work/micropython_embed"; for one in modre modjson modrandom modbinascii modheapq; do cp "$top/extmod/$one.c" "$package/extmod/"; done; mkdir "$package/lib"; cp -r "$top/lib/re1.5" "$package/lib/"
"$2/bin/clang" --target=wasm32-wasip1 "${5:--O2}" -DNDEBUG -mllvm -wasm-enable-sjlj -mllvm -wasm-use-legacy-eh=false "-I$work" "-I$package" "-I$package/port" "$package"/{py,extmod,shared/runtime,port}/*.c "$work/build-embed/frozen_content.c" "$work/main.c" -lsetjmp -Wl,-z,stack-size=1048576 -o "$work/one.wasm"
# Its collector looks for references on the stack, and WebAssembly keeps variables elsewhere. This writes those there that may be one.
"$3/bin/wasm-opt" -all --disable-compact-imports --spill-pointers "${5:--O2}" --strip-debug --strip-producers "$work/one.wasm" -o "$4"
