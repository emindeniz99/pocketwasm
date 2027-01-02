#!/usr/bin/env bash
# build.sh OUT.wasm [FILE.c]: makes the module of tiny.c, or of a file around it, with clang and lld. The stack comes first, so that a call that is too deep ends in a trap and not in somebody else's bytes.
set -euo pipefail
clang --target=wasm32 -O2 -mbulk-memory -nostdlib -ffreestanding -Wall -Werror -Wl,--no-entry -Wl,--export-table -Wl,--stack-first -Wl,-z,stack-size=1048576 -Wl,--strip-all -o "$1" "${2:-$(dirname "$0")/tiny.c}"
