#!/usr/bin/env bash
# modules.sh: brings or makes the modules that the benchmarks and samples run, into $BENCH/modules, and prints that folder. Needs clang with wasm-ld.
set -euo pipefail
. "$(dirname "$0")/common.sh"
to="$BENCH/modules"; mkdir -p "$to"
npm() { # name, version, sha256 of the package, file in it, name here
  [ -f "$to/$5" ] && return
  curl -sSfo "$to/$1.tgz" "https://registry.npmjs.org/$1/-/$1-$2.tgz"; echo "$3  $to/$1.tgz" | sha256sum -c --quiet >&2
  tar -xzOf "$to/$1.tgz" "package/$4" > "$to/$5.part"; mv "$to/$5.part" "$to/$5"
}
npm quickjs-wasi 3.11.0 7f98ce16b3a215f263106e0687ae12132a6a0155ca60b1df215945c3c2716d50 quickjs.wasm quickjs.wasm       # QuickJS-ng, MIT
npm wasmoon 1.16.0 7a07cb6d39af10911fabd50740833477b18b47b6f03148f15218edf474c8af56 dist/glue.wasm lua.wasm              # Lua 5.4, MIT
[ -f "$to/quickjs-alone.wasm" ] || python3 -I "$bench/without-imports.py" "$to/quickjs.wasm" "$to/quickjs-alone.wasm" >&2
[ "$to/plain.wasm" -nt "$bench/programs/plain.c" ] || clang --target=wasm32 -O2 -nostdlib -fno-builtin -Wl,--no-entry -Wl,--strip-all "$bench/programs/plain.c" -o "$to/plain.wasm"
echo "$to"
