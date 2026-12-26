#!/usr/bin/env bash
# build.sh OUT: compiles wasi.c to the file OUT and looks whether it has anything of its own in the memory of the program. Needs clang with wasm-ld.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; o="$(mktemp)"; trap 'rm -f "$o"' EXIT
clang --target=wasm32 -Oz -ffreestanding -fno-builtin -Wall -Werror -c "$here/wasi.c" -o "$o"
# An object file names these when it uses them.
if grep -qaE '__stack_pointer|\.(ro)?data|\.bss' "$o"; then echo "wasi.c has variables, texts or a stack: it would write into the program's memory" >&2; exit 1; fi
wasm-ld --no-entry --strip-all --import-memory -z stack-size=0 "$o" -o "$1"
