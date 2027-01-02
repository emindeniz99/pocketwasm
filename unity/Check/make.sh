#!/usr/bin/env bash
# make.sh OUT: the modules that Program.cs runs: with clang and lld, some byte by byte, QuickJS from npm, and signed ones with a new key.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$1"; mkdir -p "$out"
cc() { local name="$1"; shift; clang --target=wasm32 -O2 -ffreestanding -fno-builtin -nostdlib -Wl,--no-entry -Wl,--strip-all "$@" -o "$out/$name.wasm"; }
cc test "$here/test.c"; cc newer -DNEWER "$here/test.c"; cc wasi -DWASI=1 "$here/test.c"; cc exit3 -DWASI=4 "$here/test.c"
# A program that found no file and ends with 1.
wasm-tools parse -o "$out/nofile.wasm" - <<< '(module (import "wasi_snapshot_preview1" "path_open" (func (param i32 i32 i32 i32 i32 i64 i64 i32 i32) (result i32))) (import "wasi_snapshot_preview1" "proc_exit" (func $exit (param i32))) (func (export "_start") i32.const 1 call $exit))'
echo '__attribute__((import_module("guest:shop/shop"), import_name("gold"))) int gold(void); __attribute__((export_name("twice"))) int twice(void) { return 2 * gold(); }' > "$out/guest.c"; cc guest "$out/guest.c"
# One that joins a part of itself, which asks the class too.
for one in 'joins:(import "env" "memory" (memory 1))' "joins-other:(memory 1)"; do
  wasm-tools parse -o "$out/plain.wasm" - <<< "(module (import \"env\" \"table\" (table 1 funcref)) (import \"guest:shop/shop\" \"gold\" (func \$gold (result i32))) ${one#*:} (elem (i32.const 0) \$f) (func \$f (result i32) (call \$gold)))"
  wasm-tools parse -o "$out/guest-${one%%:*}.wasm" - <<< "(module (import \"guest:shop/shop\" \"gold\" (func \$gold (result i32))) (import \"wasm\" \"join\" (func \$join (param i32 i32) (result i32))) (type \$f (func (result i32))) (memory (export \"memory\") 1) (table (export \"t\") 1 funcref) (data (i32.const 0) \"$(od -An -v -tx1 "$out/plain.wasm" | tr -d '\n' | sed 's/ /\\/g')\") (func (export \"both\") (result i32) (drop (call \$join (i32.const 0) (i32.const $(wc -c < "$out/plain.wasm")))) (i32.add (i32.mul (call_indirect (type \$f) (i32.const 0)) (i32.const 1000)) (call \$gold))))"; done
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
# One that keeps a byte in a file: keep leaves the file open, shut closes it, kept reads what a new look finds, fill makes it so long. And the same with the file system in its own file, as publish.mjs puts it there.
wasm-tools parse -o "$out/keeps.wasm" - <<< '(module (import "app" "open" (func $open (param i32 i32 i32 i32) (result i32))) (import "app" "move" (func $move (param i32 i32 i32 i32 i64) (result i32))) (import "app" "close" (func $close (param i32 i32) (result i32))) (memory 20) (data (i32.const 0) "save") (global $file (mut i32) (i32.const -1))
  (func $ready (result i32) (if (i32.lt_s (global.get $file) (i32.const 0)) (then (global.set $file (call $open (i32.const 3) (i32.const 0) (i32.const 4) (i32.const 49))))) (global.get $file))
  (func (export "keep") (param i32) (result i32) (i32.store8 (i32.const 100) (local.get 0)) (if (i32.lt_s (call $ready) (i32.const 0)) (then (return (global.get $file)))) (call $move (global.get $file) (i32.const 100) (i32.const 1) (i32.const 1) (i64.const 0)))
  (func (export "fill") (param i32) (result i32) (if (i32.lt_s (call $ready) (i32.const 0)) (then (return (global.get $file)))) (call $move (global.get $file) (i32.const 100) (local.get 0) (i32.const 1) (i64.const 0)))
  (func (export "shut") (result i32) (call $close (global.get $file) (i32.const -1)) (global.set $file (i32.const -1)))
  (func (export "kept") (result i32) (local $f i32) (local $r i32) (local.set $f (call $open (i32.const 3) (i32.const 0) (i32.const 4) (i32.const 16))) (if (i32.lt_s (local.get $f) (i32.const 0)) (then (return (local.get $f)))) (local.set $r (call $move (local.get $f) (i32.const 200) (i32.const 1) (i32.const 0) (i64.const 0))) (drop (call $close (local.get $f) (i32.const -1))) (if (result i32) (i32.eq (local.get $r) (i32.const 1)) (then (i32.load8_u (i32.const 200))) (else (local.get $r)))))'
cp "$here/../../plugins/files/files.wasm" "$out/"; python3 - "$out" <<'P'
import sys
def leb(n): return bytes([n]) if n < 128 else bytes([n & 127 | 128]) + leb(n >> 7)
o = sys.argv[1]; body = leb(10) + b"files.wasm" + open(o + "/files.wasm", "rb").read()
open(o + "/keeps-own.wasm", "wb").write(open(o + "/keeps.wasm", "rb").read() + b"\0" + leb(len(body)) + body)
P
# One that sleeps: when somebody asks, at its start, in each frame, and when the app goes to the background. And one that calls itself so often.
wasm-tools parse -o "$out/rests.wasm" - <<< '(module (import "app" "sleep" (func $sleep (param i64))) (global $frames (mut i32) (i32.const 0)) (global $heard (mut i32) (i32.const 0)) (func (export "nap") (param i64) (result i32) (call $sleep (local.get 0)) (i32.const 1)) (func (export "start") (call $sleep (i64.const 50000000)))
  (func $one (export "frame") (global.set $frames (i32.add (global.get $frames) (i32.const 1)))) (func (export "slow") (call $sleep (i64.const 20000000)) (call $one)) (func (export "frames") (result i32) (global.get $frames)) (func (export "heard") (result i32) (global.get $heard))
  (func (export "app_event") (param i32) (call $sleep (i64.const 3600000000000)) (global.set $heard (i32.add (global.get $heard) (local.get 0)))))'
wasm-tools parse -o "$out/deep.wasm" - <<< '(module (func $f (export "deep") (param i32) (result i32) (if (result i32) (local.get 0) (then (i32.add (call $f (i32.sub (local.get 0) (i32.const 1))) (i32.const 1))) (else (i32.const 0)))) (func (export "down") (drop (call $f (i32.const 9000)))))'
# One that hears what happens to the app, and tells the game. mode 1: it breaks then; 2: it never ends; 3: it asks the game for another module. A frame and "work" go around so many times.
wasm-tools parse -o "$out/hears.wasm" - <<< '(module (import "game" "heard" (func $heard (param i32))) (import "game" "ask" (func $ask (result i32))) (import "game" "again" (func $again)) (global $mode (mut i32) (i32.const 0)) (global $rounds (mut i32) (i32.const 1)) (global $turns (mut i32) (i32.const 0))
  (func $go (param i32) (loop $l (global.set $turns (i32.add (global.get $turns) (i32.const 1))) (br_if $l (local.tee 0 (i32.sub (local.get 0) (i32.const 1))))))
  (func (export "app_event") (param i32) (if (i32.eq (global.get $mode) (i32.const 1)) (then unreachable)) (if (i32.eq (global.get $mode) (i32.const 2)) (then (global.set $turns (i32.const 0)) (call $go (i32.const 0)))) (call $heard (local.get 0)))
  (func (export "frame") (call $go (global.get $rounds)) (call $heard (i32.const 100))) (func (export "work") (param i32) (call $go (local.get 0)) (call $heard (i32.const 200))) (func (export "ask") (call $heard (call $ask))) (func (export "leave") (call $again)) (func (export "breaks") unreachable)
  (func (export "mode") (param i32 i32) (global.set $mode (local.get 0)) (global.set $rounds (local.get 1))) (func (export "turns") (result i32) (global.get $turns)))'
# The name as a component has it, and the name with another type.
wasm-tools parse -o "$out/hears-2.wasm" - <<< '(module (import "game" "heard" (func $heard (param i32))) (func (export "app-event") (param i32) (call $heard (local.get 0))))'
wasm-tools parse -o "$out/hears-3.wasm" - <<< '(module (import "game" "heard" (func $heard (param i32))) (func (export "app_event") (param i32 i32) (call $heard (local.get 0))))'
# A start of some million steps, in _initialize and in start, which asks the game in the middle.
wasm-tools parse -o "$out/slow.wasm" - <<< '(module (import "game" "ask" (func $ask (result i32))) (memory (export "memory") 1) (global $n (mut i32) (i32.const 0)) (func $work (local $i i32) (loop $l (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 1000000)))))
  (func $add (param i32) (global.set $n (i32.add (global.get $n) (local.get 0)))) (func (export "_initialize") (call $work) (call $add (i32.const 100))) (func (export "start") (call $work) (call $add (call $ask)) (call $work) (call $add (i32.const 1000))) (func (export "breaks") (call $work) unreachable) (func (export "frame") (call $add (i32.const 1))) (func (export "count") (result i32) (global.get $n)))'
# One that makes code while it runs. What it joins puts a function at place 3, which adds 5 with a function of the game, or at place 4, which asks the game and adds 1 to the answer. "frame" joins, calls and lets go. Version 2 does that too and ends then.
plus='(module (import "env" "table" (table 1 funcref)) (import "game" "add" (func $add (param i32 i32) (result i32))) (memory 1) (global $n (mut i32) (i32.const 5)) (elem (i32.const 3) $f) (func $f (param i32) (result i32) (call $add (local.get 0) (global.get $n))))'
asks='(module (import "env" "table" (table 1 funcref)) (import "game" "ask" (func $ask (result i32))) (elem (i32.const 4) $f) (func $f (param i32) (result i32) (i32.add (call $ask) (i32.const 1))))'
wasm-tools parse -o "$out/joins-plus.wasm" - <<< "$plus"; wasm-tools parse -o "$out/joins-asks.wasm" - <<< "$asks"
bytes() { od -An -v -tx1 "$out/$1.wasm" | tr -d '\n' | sed 's/ /\\/g'; }
for one in 1: 2:unreachable; do
  wasm-tools parse -o "$out/plain.wasm" - <<< "(module (import \"wasm\" \"join\" (func \$join (param i32 i32) (result i32))) (import \"wasm\" \"leave\" (func \$leave (param i32) (result i32))) (import \"wasm\" \"HAS-join\" (func \$has (result i32))) (type \$f (func (param i32) (result i32)))
  (memory (export \"memory\") 1) (table (export \"table\") 8 funcref) (data (i32.const 1000) \"$(bytes joins-plus)\") (data (i32.const 2000) \"$(bytes joins-asks)\") (global \$sum (mut i32) (i32.const 0))
  (func (export \"has\") (result i32) (call \$has)) (func \$plus (export \"plus\") (result i32) (call \$join (i32.const 1000) (i32.const $(wc -c < "$out/joins-plus.wasm")))) (func (export \"asks\") (result i32) (call \$join (i32.const 2000) (i32.const $(wc -c < "$out/joins-asks.wasm"))))
  (func (export \"leave\") (param i32) (result i32) (call \$leave (local.get 0))) (func (export \"call\") (param i32 i32) (result i32) (call_indirect (type \$f) (local.get 1) (local.get 0))) (func (export \"sum\") (result i32) (global.get \$sum)) (func (export \"prepare\") (drop (call \$plus)))
  (func (export \"frame\") (local \$id i32) (local.set \$id (call \$plus)) (global.set \$sum (call_indirect (type \$f) (global.get \$sum) (i32.const 3))) (drop (call \$leave (local.get \$id))) ${one#*:}))"
  node "$here/../../tools/sign.mjs" about joins "${one%:*}" "$out/plain.wasm" "$out/joins${one%:*}.wasm" > /dev/null; done
# A language that translates its programs on the device: test/Later.
"$here/../../samples/joins/build.sh" "$out/language.wasm" "$here/../../test/Later/files/language.c"
# A program that asks the component for its own functions alone.
wasm-tools parse -o "$out/alone.wasm" - <<< '(module (import "app" "move" (func $move (param i32 i32 i32 i32 i64) (result i32))) (import "stacks-1" "new" (func $new (param i32 i32) (result i32))) (import "stacks-1" "resume" (func $resume (param i32) (result i32))) (import "stacks-1" "suspend" (func $suspend))
  (memory (export "memory") 1) (data (i32.const 0) "one\ntwo\n") (table 1 funcref) (elem (i32.const 0) $task) (func $say (param i32) (drop (call $move (i32.const 1) (local.get 0) (i32.const 4) (i32.const 1) (i64.const -1))))
  (func $task (param i32) (call $say (local.get 0)) (call $suspend) (call $say (i32.add (local.get 0) (i32.const 4)))) (func (export "_start") (local $s i32) (local.set $s (call $new (i32.const 0) (i32.const 0))) (loop $l (br_if $l (i32.eqz (call $resume (local.get $s)))))))'
# What a plugin in Rust or Go asks at its start.
wasm-tools parse -o "$out/chance.wasm" - <<< '(module (import "app" "random" (func $random (param i32 i32))) (import "app" "time" (func $time (param i32) (result i64))) (memory (export "memory") 1)
  (func (export "random") (result i64) (call $random (i32.const 9) (i32.const 8)) (i64.load (i32.const 9))) (func (export "all") (call $random (i32.const 0) (i32.const -1))) (func (export "beyond") (call $random (i32.const 65530) (i32.const 8))) (func (export "time") (param i32) (result i64) (call $time (local.get 0))))'
# Programs that alone.mjs made, in words: without the end of a line, one that wants a file, and one of many lines.
wasm-tools parse -o "$out/ends.wasm" - <<< '(module (import "app" "move" (func $move (param i32 i32 i32 i32 i64) (result i32))) (import "app" "open" (func $open (param i32 i32 i32 i32) (result i32))) (import "app" "exit" (func $exit (param i32)))
  (memory (export "memory") 1) (data (i32.const 0) "one\ntwo\nthree") (func $say (param i32 i32 i32) (drop (call $move (local.get 0) (local.get 1) (local.get 2) (i32.const 1) (i64.const -1))))
  (func (export "_start") (call $say (i32.const 1) (i32.const 0) (i32.const 13))) (func (export "file") (call $say (i32.const 2) (i32.const 4) (i32.const 9)) (if (i32.lt_s (call $open (i32.const 3) (i32.const 0) (i32.const 3) (i32.const 0)) (i32.const 0)) (then (call $exit (i32.const 1)))))
  (func (export "long") (memory.fill (i32.const 100) (i32.const 0x61) (i32.const 10001)) (call $say (i32.const 1) (i32.const 100) (i32.const 10001))) (func (export "breaks") unreachable))'
wasm-tools parse -o "$out/leaves.wasm" - <<< '(module (import "app" "exit" (func $exit (param i32))) (func (export "_start") (call $exit (i32.const 2))))'
# One that asks a server by itself, as the plugins for wasi:http do: the status, and what came is printed.
wasm-tools parse -o "$out/asks.wasm" - <<< '(module (import "app" "move" (func $move (param i32 i32 i32 i32 i64) (result i32))) (import "http" "open" (func $open (result i32))) (import "http" "send" (func $send (param i32 i32 i32 i64 i32) (result i32))) (import "http" "answer" (func $answer (param i32))) (import "http" "state" (func $state (param i32) (result i32))) (import "http" "read" (func $read (param i32 i32 i32 i32 i32) (result i32))) (import "http" "close" (func $close (param i32)))
  (memory (export "memory") 1) (data (i32.const 0) "GET\nhttps\napi.example.com\n/gold\nx-a\nb\n") (func (export "gold") (result i32) (local $r i32) (local $n i32) (local.set $r (call $open)) (if (i32.lt_s (local.get $r) (i32.const 0)) (then (return (local.get $r))))
    (local.set $n (call $send (local.get $r) (i32.const 0) (i32.const 38) (i64.const 5000000000) (i32.const 0))) (if (i32.lt_s (local.get $n) (i32.const 0)) (then (call $close (local.get $r)) (return (local.get $n)))) (call $answer (local.get $r))
    (local.set $n (call $read (local.get $r) (i32.const 1) (i32.const 0) (i32.const 100) (i32.const 100))) (drop (call $move (i32.const 1) (i32.const 100) (local.get $n) (i32.const 1) (i64.const -1))) (local.set $n (call $state (local.get $r))) (call $close (local.get $r)) (local.get $n)))'
# One with a connection of its own, to a port of this machine: how many bytes came back. It closes nothing.
wasm-tools parse -o "$out/connects.wasm" - <<< '(module (import "sockets" "open" (func $open (param i32 i32) (result i32))) (import "sockets" "connect" (func $connect (param i32 i32 i32) (result i32))) (import "sockets" "ready" (func $ready (param i32 i32 i64) (result i32))) (import "sockets" "send" (func $send (param i32 i32 i32 i32 i32) (result i32))) (import "sockets" "receive" (func $receive (param i32 i32 i32 i32 i32) (result i32)))
  (memory (export "memory") 1) (data (i32.const 2) "\7f\00\00\01") (func (export "talk") (param $port i32) (result i32) (local $s i32) (local $r i32) (i32.store8 (i32.const 0) (i32.shr_u (local.get $port) (i32.const 8))) (i32.store8 (i32.const 1) (local.get $port)) (local.set $s (call $open (i32.const 1) (i32.const 4))) (if (i32.lt_s (local.get $s) (i32.const 0)) (then (return (local.get $s))))
    (local.set $r (call $connect (local.get $s) (i32.const 0) (i32.const 6))) (if (i32.lt_s (local.get $r) (i32.const -1)) (then (return (local.get $r)))) (local.set $r (call $ready (local.get $s) (i32.const 2) (i64.const 10000000000))) (if (i32.le_s (local.get $r) (i32.const 0)) (then (return (local.get $r))))
    (drop (call $send (local.get $s) (i32.const 2) (i32.const 4) (i32.const 0) (i32.const 0))) (drop (call $ready (local.get $s) (i32.const 1) (i64.const 10000000000))) (call $receive (local.get $s) (i32.const 100) (i32.const 10) (i32.const 0) (i32.const 0))))'
# A program that is over at once, without _initialize, and a module with 40 long names.
wasm-tools parse -o "$out/program.wasm" - <<< '(module (func (export "_start")))'
wasm-tools parse -o "$out/names.wasm" - <<< "(module (func \$f) $(for i in {10..49}; do echo "(export \"a name of twenty $i\" (func \$f))"; done))"
# An event in seven versions: 2 calls the game in each frame, 3 ends at its start, 4 and 6 in their first frame, 7 too, after a million rounds.
for one in 1:: "2::call \$seen" 3:unreachable: 4::unreachable 5:: 6::unreachable '7::(local $i i32) (loop $l (br_if $l (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (i32.const 1000000)))) unreachable'; do IFS=: read -r version start frame <<< "$one"
  wasm-tools parse -o "$out/plain.wasm" - <<< "(module (import \"game\" \"seen\" (func \$seen)) (func (export \"start\") call \$seen $start) (func (export \"frame\") $frame) (func (export \"version\") (result i32) i32.const $version) (global \$told (mut i32) (i32.const 0)) (func (export \"app_event\") (param i32) (global.set \$told (local.get 0))) (func (export \"told\") (result i32) (global.get \$told)))"
  node "$here/../../tools/sign.mjs" about event "$version" "$out/plain.wasm" "$out/event$version.wasm" > /dev/null; done
echo 'this is no module' > "$out/text.wasm"
node "$here/../../tools/sign.mjs" new-key "$out/key.pem" | sed -n 's/^base64: //p' | tr -d '\n' > "$out/key.txt"
node "$here/../../tools/sign.mjs" "$out/key.pem" plugin 5 "$out/test.wasm" "$out/signed.wasm"
