#!/usr/bin/env bash
# build.sh OUT.wasm: makes the plugin with clang and lld, and looks that it takes nothing of the program's memory.
set -euo pipefail
here="$(dirname "$0")"
clang --target=wasm32 -Os -nostdlib -ffreestanding -fno-builtin -Wall -Werror -Wl,--no-entry -Wl,--import-memory -Wl,-z,stack-size=0 -Wl,--strip-all -o "$1" "$here/wasi.c"
! clang --target=wasm32 -Os -ffreestanding -fno-builtin -S -o - "$here/wasi.c" | grep -E "__stack_pointer|\.data|\.rodata|\.bss" || { echo "the plugin has a stack or data, which would lie in the memory of the program" >&2; exit 1; }
# The linker asks for one page of memory, a newer one for none. A program may have none.
python3 -I - "$1" <<'P'
import sys
name = sys.argv[1]; b = open(name, "rb").read(); old = b"\x03env\x06memory\x02\x00"
at = b.index(old) + len(old)
if b[at] > 1: sys.exit("the import of the memory looks different")
open(name, "wb").write(b[:at] + b"\0" + b[at + 1:])
P
