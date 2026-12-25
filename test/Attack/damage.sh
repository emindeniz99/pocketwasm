#!/usr/bin/env bash
# damage.sh [COUNT] [SEED]: COUNT damaged modules for each of four processes: of wasm-smith and of clang, with the validator (its verdict against V8's) and without it. BIN, APP: see compare.sh.
set -euo pipefail
. "$(dirname "$0")/common.sh"; sdk; count="${1:-10000}"; seed="${2:-1}"; out="$(mktemp -d "$work/damage.XXXX")"
export CARGO_TARGET_DIR="$work/smith-target"; cargo build -q --release --manifest-path "$here/smith/Cargo.toml"
if [ -n "${APP:-}" ]; then core=("$APP/app"); else core=(dotnet "${BIN:-$cache/bin/attack}/attack.dll"); fi
"$CARGO_TARGET_DIR/release/smith" $((seed + 500)) 3000 > "$out/smith.txt"
# A small program that has loops, tables of jumps, vectors, calls through pointers and exceptions.
cat > "$out/a.c" <<'C'
#include <setjmp.h>
static jmp_buf b; static unsigned m[256]; typedef unsigned F(unsigned); static unsigned f1(unsigned x) { return x * 3; } static unsigned f2(unsigned x) { if (x > 90) longjmp(b, x); return x ^ 5; } F *volatile fs[] = {f1, f2};
__attribute__((export_name("f"))) unsigned f(unsigned n) { for (unsigned i = 0; i < 256; i++) m[i] = i * n; unsigned s = 0; if (setjmp(b)) return s; for (unsigned i = 0; i < 40; i++) switch ((i + n) % 7) { case 0: s += m[i]; break; case 1: s = fs[i & 1](s % 100); break; case 2: s ^= m[s & 255]; break; case 4: m[i] = s; break; case 5: s = s << 3 | s >> 29; break; default: s--; } return s; }
C
for k in 1 2 3; do "$CC" -O$k -msimd128 -mllvm -wasm-enable-sjlj -mllvm -wasm-use-legacy-eh=false -mexec-model=reactor "$out/a.c" -lsetjmp -Wl,--strip-all -o "$out/a$k.wasm"; done
one() { # NUMBER OFF FILES
  node --experimental-wasm-exnref "$here/damage.mjs" $((seed * 100 + $1)) "$count" "${@:3}" > "$out/$1.txt"
  # shellcheck disable=SC2086 # perhaps nothing
  (cd "$(dirname "${core[-1]}")" && "${core[@]}" damage "$out/$1.txt" $2) > "$out/$1.log" 2>&1
}
one 0 "" "$out/smith.txt" & pids=($!); one 1 "" "$out"/a?.wasm & pids+=($!); one 2 -off "$out/smith.txt" & pids+=($!); one 3 -off "$out"/a?.wasm & pids+=($!)
code=0; for p in "${pids[@]}"; do wait "$p" || code=1; done
cut -c1-900 "$out"/*.log; echo "$out"; exit $code
