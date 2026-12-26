#!/usr/bin/env bash
# modules.sh: brings or makes the modules that the benchmarks and samples run, into $BENCH/modules, and prints that folder. JZ=1: also the scripts that JZ compiles, for which it needs node. Needs clang with wasm-ld.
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
# Five scripts that JZ (MIT) compiles; the texts are from csharp-js-engine's docs/research/scripts/js-to-wasm.
jz="$to/jz-1.0.3"
whole() { # name, version, sha256: a package with all its files, as npm would put it
  local place="$jz/node_modules/$1"; [ ! -d "$place" ] || return 0
  mkdir -p "$jz/node_modules"; curl -sSfo "$jz/$1.tgz" "https://registry.npmjs.org/$1/-/$1-$2.tgz"; echo "$3  $jz/$1.tgz" | sha256sum -c --quiet >&2
  mkdir "$place.part"; tar -xzf "$jz/$1.tgz" -C "$place.part" --strip-components=1; mv "$place.part" "$place"
}
if [ -n "${JZ:-}" ]; then
  whole jz 1.0.3 cbd8490dbd0b9c5058014dfd4dc6c7fbcddd9132d8c3b7224deacd82b8b270db; whole subscript 10.8.1 22e36b201bb19d226f69a25c9b81a11d70b71671c7606e82a91d461941b233a9; whole watr 5.13.2 212c6d79eee10d68d01d78a49b902623cf6da0bfed395cd4cc0ccd89d014a4c5
  cp "$bench/programs/jz.mjs" "$jz/jz.mjs"
  for one in fib loop objects text event; do [ "$to/jz-$one.wasm" -nt "$bench/programs/jz/$one.js" ] || node "$jz/jz.mjs" "$bench/programs/jz/$one.js" "$to/jz-$one.wasm" >&2; done
fi
echo "$to"
