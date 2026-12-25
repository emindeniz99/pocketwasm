#!/usr/bin/env bash
# csmith.sh COUNT [SEED]: random C programs of csmith, each with four sets of flags, in V8 and in the core. A program prints a checksum of its variables. Those with an endless loop are left out (V8 runs them first, for a second).
set -euo pipefail
. "$(dirname "$0")/common.sh"; sdk; command -v csmith > /dev/null || { echo "csmith is missing (Ubuntu: apt-get install csmith libcsmith-dev)" >&2; exit 2; }
out="$(mktemp -d "$work/csmith.XXXX")"; export out here
make() { # SEED
  csmith --seed "$1" --float --builtins --max-funcs 12 > "$out/$1.c" 2> /dev/null || { rm -f "$out/$1.c"; return 0; }
  k=0
  for flags in "-O0 -msimd128" "-O2 -msimd128 -mtail-call" "-Os" "-O3 -msimd128 -funroll-loops"; do k=$((k + 1)); timeout 30 "$CC" -w -Wno-incompatible-pointer-types $flags '-D__builtin_ia32_crc32qi(a,b)=((a)*31u+(b))' -I/usr/include/csmith "$out/$1.c" -lm -o "$out/$1-$k.wasm" 2> /dev/null || rm -f "$out/$1-$k.wasm"; done
  [ -f "$out/$1-3.wasm" ] || return 0
  echo "$out/$1-3.wasm" > "$out/$1.one"
  timeout 2 node "$here/v8.mjs" "$out/$1.one" "$out/$1.first" > /dev/null 2>&1 || rm -f "$out/$1"-*.wasm
}
cd "$out" # csmith leaves a file where it runs
export -f make
seq "${2:-1}" $((${2:-1} + $1 - 1)) | xargs -P 4 -I{} bash -c 'make {}'
find "$out" -name '*.wasm' | LC_ALL=C sort > "$out/list"
"$here/compare.sh" "$out/list"
