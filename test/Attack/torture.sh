#!/usr/bin/env bash
# torture.sh SET [EVERY]: GCC's tests that run, in V8 and in the core. EVERY: only each so-manieth file. A program ends with 0 when the compiler and the engine did right.
#   c: the C torture tests ("execute"), with six sets of flags. more: those of gcc.dg/torture and c-c++-common/torture. cpp: C++, most of them with exceptions.
# Files that clang does not take (nested functions and so on) are left out.
set -euo pipefail
. "$(dirname "$0")/common.sh"; sdk
suite="$work/gcc-15.2.0/gcc/testsuite"; from=gcc-15.2.0/gcc/testsuite
[ -d "$suite/g++.old-deja" ] || curl -sSfL https://ftp.gnu.org/gnu/gcc/gcc-15.2.0/gcc-15.2.0.tar.xz | tar -xJ -C "$work" $from/gcc.c-torture/execute $from/gcc.dg/torture $from/c-c++-common/torture $from/g++.dg/{eh,torture,opt} $from/g++.old-deja
out="$(mktemp -d "$work/torture.XXXX")"; export out
compile() { # FILE FLAGS NAME
  local how=("$CC" -std=gnu17); [ "${1%.C}" = "$1" ] || how=("$CC++" -std=gnu++17 -fwasm-exceptions -mllvm -wasm-use-legacy-eh=false -lunwind)
  # shellcheck disable=SC2086 # several flags
  timeout 30 "${how[@]}" -w -Wno-implicit-function-declaration -Wno-int-conversion -Wno-implicit-int -Wno-register -D_WASI_EMULATED_SIGNAL $2 "$1" -lwasi-emulated-signal -lm -o "$out/$3.wasm" 2> /dev/null || rm -f "$out/$3.wasm"
}
export -f compile
case $1 in
  c) files="$(find "$suite/gcc.c-torture/execute" -name '*.c')"; sets=("-O0" "-O0 -msimd128 -mtail-call" "-O2" "-O2 -msimd128 -mtail-call -mextended-const" "-Os" "-O3 -msimd128 -ffast-math") ;;
  more) files="$(grep -rlE 'dg-do *run' "$suite/gcc.dg/torture" "$suite/c-c++-common/torture" --include=*.c)"; sets=("-O0 -msimd128" "-O2 -mtail-call" "-O3 -msimd128") ;;
  cpp) files="$(grep -rlE 'dg-do *run' "$suite/g++.dg" --include=*.C; grep -rlE '\bmain *\(' "$suite/g++.old-deja" --include=*.C)"; sets=("-O0" "-O2 -msimd128 -mtail-call") ;;
esac
i=0
while read -r file; do
  i=$((i + 1)); [ $((i % ${2:-1})) = 0 ] || continue
  name="$(echo "${file#"$suite"/}" | tr '/' '_' | sed 's/\.[cC]$//')"
  for flags in "${sets[@]}"; do printf '%s\0%s\0%s\0' "$file" "$flags" "$name$(echo "$flags" | tr -d ' ')"; done
done < <(echo "$files" | LC_ALL=C sort) | xargs -0 -P 4 -n 3 bash -c 'compile "$@"' _
find "$out" -name '*.wasm' | LC_ALL=C sort > "$out/list"
"$here/compare.sh" "$out/list"
