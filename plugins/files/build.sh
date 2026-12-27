#!/usr/bin/env bash
# build.sh OUT.wasm: makes the file system with clang and lld, and looks that it has no stack in its memory. FLAGS: more for clang. SOURCE: another file than files.c. files.wasm beside this file is from clang 18; another one can make another module of the same source.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; source="${SOURCE:-$here/files.c}"; flags=(--target=wasm32 -Os -nostdlib -ffreestanding -mbulk-memory -Wall -Wextra -Werror -Wno-sign-compare)
clang "${flags[@]}" ${FLAGS:-} -Wl,--no-entry -Wl,-z,stack-size=0 -Wl,--strip-all -o "$1" "$source"
! clang "${flags[@]}" ${FLAGS:-} -S -o - "$source" | grep -m1 "__stack_pointer" || { echo "the file system has a stack, which a call that ends in the middle would not give back" >&2; exit 1; }
