#!/usr/bin/env bash
# build.sh POCKETPY WASI_SDK OUT.wasm [-Os]: pocketpy as a program that runs the script that comes as input. POCKETPY: a checkout of v2.2.1 of https://github.com/pocketpy/pocketpy.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$(realpath -m "$3")"; sdk="$(cd "$2" && pwd)"; cd "$1"; python3 prebuild.py > /dev/null; python3 amalgamate.py > /dev/null
"$sdk/bin/clang" --target=wasm32-wasip1 -std=gnu11 "${4:--O2}" -w -DNDEBUG -DPK_ENABLE_OS=0 -D_WASI_EMULATED_PROCESS_CLOCKS -I amalgamated "$here/main.c" amalgamated/pocketpy.c -lwasi-emulated-process-clocks -lm -Wl,--strip-all,-z,stack-size=1048576 -o "$out"
