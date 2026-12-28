#!/usr/bin/env bash
# make.sh OUT: the modules that Program.cs runs: with clang and lld, some byte by byte, QuickJS from npm, and signed ones with a new key.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$1"; mkdir -p "$out"
cc() { local name="$1"; shift; clang --target=wasm32 -O2 -ffreestanding -fno-builtin -nostdlib -Wl,--no-entry -Wl,--strip-all "$@" -o "$out/$name.wasm"; }
cc test "$here/test.c"; cc newer -DNEWER "$here/test.c"; cc wasi -DWASI=1 "$here/test.c"; cc exit3 -DWASI=4 "$here/test.c"
# A program that found no file and ends with 1.
wasm-tools parse -o "$out/nofile.wasm" - <<< '(module (import "wasi_snapshot_preview1" "path_open" (func (param i32 i32 i32 i32 i32 i64 i64 i32 i32) (result i32))) (import "wasi_snapshot_preview1" "proc_exit" (func $exit (param i32))) (func (export "_start") i32.const 1 call $exit))'
echo '__attribute__((import_module("guest:shop/shop"), import_name("gold"))) int gold(void); __attribute__((export_name("twice"))) int twice(void) { return 2 * gold(); }' > "$out/guest.c"; cc guest "$out/guest.c"
echo 'typedef int V __attribute__((vector_size(16))); __attribute__((export_name("f"))) int f(int a) { V v = { a, 2, 3, 4 }; v *= v; return v[0] + v[1] + v[2] + v[3]; }' > "$out/simd.c"; cc simd -msimd128 "$out/simd.c"
echo 'int g(int n) { if (!n) return 7; __attribute__((musttail)) return g(n - 1); } __attribute__((export_name("f"))) int f(int n) { if (n < 0) return 0; __attribute__((musttail)) return g(n); }' > "$out/tail.c"; cc tail -mtail-call -O0 "$out/tail.c"
printf '\0asm\1\0\0\0\1\4\1\x60\0\0\x0d\3\1\0\0' > "$out/exceptions.wasm"
# A function that says it gives a number and gives none.
printf '\0asm\1\0\0\0\1\5\1\x60\0\1\x7f\3\2\1\0\7\5\1\1f\0\0\x0a\4\1\2\0\x0b' > "$out/invalid.wasm"
cp "$("$here/../../bench/modules.sh")/quickjs.wasm" "$out/"
# One that needs objects, exceptions and tail calls, made simple.
"$here/../../test/needs.sh" cargo; "$here/../../tools/lower/build.sh" "$out/lower"; sed 's/(import "guest" "again" (func $said))/(func $said)/' "$here/../../test/Lower/objects.wat" | wasm-tools parse - -o "$out/objects.wasm"; node "$out/lower/lower.mjs" "$out/objects.wasm" "$out/translated.wasm"
# A plugin that brings tasks: two that take turns. And a program for threads that imports its memory, takes a lock and waits, made simple.
wasm-tools parse -o "$out/tasks.wasm" - <<< '(module (import "stacks-1" "new" (func $new (param i32 i32) (result i32))) (import "stacks-1" "resume" (func $resume (param i32) (result i32))) (import "stacks-1" "suspend" (func $suspend)) (table funcref (elem $task)) (global $said (mut i32) (i32.const 0))
  (func $say (param i32) (global.set $said (i32.add (i32.mul (global.get $said) (i32.const 10)) (local.get 0)))) (func $task (param i32) (call $say (local.get 0)) (call $suspend) (call $say (i32.add (local.get 0) (i32.const 2))))
  (func (export "run") (result i32) (local $a i32) (local $b i32) (local.set $a (call $new (i32.const 0) (i32.const 1))) (local.set $b (call $new (i32.const 0) (i32.const 2))) (drop (call $resume (local.get $a))) (drop (call $resume (local.get $b))) (drop (call $resume (local.get $a))) (drop (call $resume (local.get $b))) (global.get $said)))'
wasm-tools parse -o "$out/shared.wasm" - <<< '(module (import "env" "memory" (memory 1 4 shared)) (export "memory" (memory 0)) (func (export "lock") (result i32) (i32.atomic.rmw.cmpxchg (i32.const 8) (i32.const 0) (i32.const 1))) (func (export "sleep") (result i32) (memory.atomic.wait32 (i32.const 8) (i32.const 1) (i64.const 1000000))))'
node "$out/lower/lower.mjs" -memory "$out/shared.wasm" "$out/threads.wasm"
wasm-tools parse -o "$out/component.wasm" - <<< '(component (import "log" (func $log)) (export "say" (func $log)))'
# A call of many frames, and one that waits for the game.
wasm-tools parse -o "$out/calls.wasm" - <<< '(module (import "game" "ask" (func $ask (result i32))) (global $n (mut i32) (i32.const 0)) (func (export "ask") (result i32) call $ask) (func (export "frame") global.get $n i32.const 1 i32.add global.set $n) (func (export "count") (result i32) global.get $n) (func (export "fail") unreachable) (func (export "again") (local $i i32) call $ask drop loop local.get $i i32.const 1 i32.add local.tee $i i32.const 1000000 i32.ne br_if 0 end)
  (func (export "solve") (param i32) (result i32) (local $i i32) loop local.get $i i32.const 1 i32.add local.tee $i local.get 0 i32.ne br_if 0 end local.get $i))'
# A program that asks the component for its own functions alone.
wasm-tools parse -o "$out/alone.wasm" - <<< '(module (import "app" "move" (func $move (param i32 i32 i32 i32 i64) (result i32))) (import "stacks-1" "new" (func $new (param i32 i32) (result i32))) (import "stacks-1" "resume" (func $resume (param i32) (result i32))) (import "stacks-1" "suspend" (func $suspend))
  (memory (export "memory") 1) (data (i32.const 0) "one\ntwo\n") (table 1 funcref) (elem (i32.const 0) $task) (func $say (param i32) (drop (call $move (i32.const 1) (local.get 0) (i32.const 4) (i32.const 1) (i64.const -1))))
  (func $task (param i32) (call $say (local.get 0)) (call $suspend) (call $say (i32.add (local.get 0) (i32.const 4)))) (func (export "_start") (local $s i32) (local.set $s (call $new (i32.const 0) (i32.const 0))) (loop $l (br_if $l (i32.eqz (call $resume (local.get $s)))))))'
# A program that is over at once, without _initialize, and a module with 40 long names.
wasm-tools parse -o "$out/program.wasm" - <<< '(module (func (export "_start")))'
wasm-tools parse -o "$out/names.wasm" - <<< "(module (func \$f) $(for i in {10..49}; do echo "(export \"a name of twenty $i\" (func \$f))"; done))"
# An event in six versions: 2 calls the game in each frame, 3 ends at its start, 4 and 6 in their first frame.
for one in 1:: "2::call \$seen" 3:unreachable: 4::unreachable 5:: 6::unreachable; do IFS=: read -r version start frame <<< "$one"
  wasm-tools parse -o "$out/plain.wasm" - <<< "(module (import \"game\" \"seen\" (func \$seen)) (func (export \"start\") call \$seen $start) (func (export \"frame\") $frame) (func (export \"version\") (result i32) i32.const $version))"
  node "$here/../../tools/sign.mjs" about event "$version" "$out/plain.wasm" "$out/event$version.wasm" > /dev/null; done
echo 'this is no module' > "$out/text.wasm"
node "$here/../../tools/sign.mjs" new-key "$out/key.pem" | sed -n 's/^base64: //p' | tr -d '\n' > "$out/key.txt"
node "$here/../../tools/sign.mjs" "$out/key.pem" plugin 5 "$out/test.wasm" "$out/signed.wasm"
