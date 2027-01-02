#!/usr/bin/env bash
# run.sh [official|random|objects|threads|stacks|damaged|module|where|programs]...: modules that tools/lower has translated, on a core that has none of the parts of 3.0. Without arguments all.
#   official: the tests of 3.0, those of our own, of exceptions as they were before, and of four proposals. known.txt says which may fail, and why. random: modules of test/Random, against V8. objects: what a game can do to the collector (Program.cs), and calls that wait. threads: a program of Rust with threads. stacks: the tests of the stack switching proposal. damaged: the tool says no and does not crash.
#   module: the tool in Node and on the smallest core makes the same file. where: a trap leads back to the module before. programs: those of test/Languages that need objects, when they were built.
# FILL=1 with objects: only makes its modules and prints their folder. COUNT: how many random modules of each kind, SEED. Planted faults: faults.py.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; "$here/../needs.sh" cargo; cache="${TESTS:-$HOME/.cache/pocketwasm-tests}"; mkdir -p "$cache/lower"; count="${COUNT:-500}"; seed="${SEED:-1}"
command -v wasm-tools > /dev/null || export PATH="$PATH:$HOME/.cache/tools/cargo/bin"
# A folder for each clone: two of them can test at the same time.
tool="$cache/lower/tool-$(cksum <<< "$here" | cut -d" " -f1)"; cargo build -q --release --locked --target-dir "$tool" --manifest-path "$here/../../tools/lower/Cargo.toml"; lower="$tool/release/lower"
out="$(mktemp -d "$cache/lower/run.XXXX")"; ticks="WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_MEMORIES"
# APPS: a folder with the programs, made in another way: test/il2cpp.sh and test/mono.sh.
play() { if [ -n "${APPS:-}" ]; then "$APPS/$1/app" "${@:2}"; else dotnet "$out/$1/${1,,}.dll" "${@:2}"; fi; }
program() { [ -z "${APPS:-}" ] || return 0; dotnet build "$here/../$1" -c Release -v q -nologo -clp:NoSummary "-p:Ticks=\"$ticks\"" -o "$out/$1" > "$out/build.txt" || { grep -m 10 error "$out/build.txt" | sort -u; exit 1; }; }
code=0
official() {
  program Spec
  for version in own old legacy threads 3.0 wide-arithmetic custom-page-sizes compact-import-section; do
    python3 "$here/../Spec/prepare.py" "$version"
    python3 "$here/prepare.py" "$lower" "$cache/tests-$version" "$out/lowered-$version" > "$out/$version.txt" || { cat "$out/$version.txt"; code=1; }
    play Spec "$out/lowered-$version" -lowered -known "$here/known.txt" || code=1
  done
}
random() {
  program Random
  local k=0
  for one in "objects.js||1" "objects.js|simd exceptions|1" "make.js||1" "make.js|simd tail exceptions memories|1" "make.js|exceptions|1" "make.js|tail|1" "make.js|simd operations|0" "make.js|atomics|1" "make.js|simd tail exceptions memories atomics|1" "make.js|atomics operations|0"; do
    IFS="|" read -r script parts many <<< "$one"; k=$((k + 1))
    node --experimental-wasm-exnref "$here/../Random/$script" $((seed * 1000 + 700 + k)) $((many ? count : 60)) "$parts" > "$out/$k.txt"
    python3 "$here/modules.py" "$lower" "$out/$k.txt" > "$out/$k-lowered.txt"; play Random "$out/$k-lowered.txt" "" -lowered || code=1
  done
}
objects() {
  program Lower; wasm-tools parse "$here/values.wat" -o "$out/values.wasm"
  wasm-tools parse "$here/objects.wat" -o "$out/objects.wasm"; "$lower" "$out/objects.wasm" "$out/objects-lowered.wasm"
  mkdir -p "$out/waits"; play Lower - waits "$out/waits" write; for one in "$out"/waits/*.wasm; do "$lower" "$one" "$one"; done
  [ -z "${FILL:-}" ] || { echo "$out"; exit $code; }
  play Lower "$out/objects-lowered.wasm" "$out/values.wasm" || code=1
  play Lower - waits "$out/waits" || code=1
  # The same on a core that has objects of its own.
  ticks= program Lower; play Lower "$out/objects-lowered.wasm" "$out/values.wasm" || code=1
  # And one that has threads and stacks of its own.
  ticks=WASM_ATOMICS program Lower; play Lower - waits "$out/waits" || code=1
}
damaged() {
  node --experimental-wasm-exnref "$here/../Random/objects.js" $((seed * 1000 + 800)) $((count * 4)) "simd exceptions damage" > "$out/damaged.txt"
  node --experimental-wasm-exnref "$here/../Random/make.js" $((seed * 1000 + 801)) $((count * 4)) "simd tail exceptions damage" > "$out/damaged2.txt"
  python3 "$here/damaged.py" "$lower" "$out/damaged.txt" "$out/damaged2.txt" || code=1
}
threads() { TICKS="$ticks" "$here/../Threads/run.sh" "$lower" || code=1; }
stacks() {
  if [ -z "${APPS:-}" ]; then LOWER=1 "$here/../Stacks/proposal.sh" 40 || code=1
  else play Stacks official "$(LOWER=1 FILL=1 "$here/../Stacks/proposal.sh" | tail -1)" 40 || code=1; fi
}
# The same tool as a module, in Node and on a core without any part.
module() {
  "$here/../../tools/lower/build.sh" "$out/tool"; wasm-tools parse "$here/objects.wat" -o "$out/objects.wasm"; "$lower" "$out/objects.wasm" "$out/objects-lowered.wasm"; "$lower" -hide -room 1 -map "$out/want.map" "$out/objects.wasm" "$out/want.wasm"
  node "$out/tool/lower.mjs" -hide -room 1 -map "$out/objects.wasm" "$out/node.wasm"; cmp "$out/want.wasm" "$out/node.wasm" || code=1; cmp "$out/want.map" "$out/node.wasm.map" || code=1
  # The program takes another order for its hash tables each time, and that may not show.
  wasm-tools parse "$here/order.wat" -o "$out/order.wasm"; for one in objects order; do for k in 1 2 3; do "$lower" "$out/$one.wasm" "$out/$one-$k.wasm"; cmp "$out/$one-1.wasm" "$out/$one-$k.wasm" || code=1; done; done
  # A large file, for which the memory of the tool grows by more than its usual step.
  python3 -c 'print("(module (memory 16) (tag $t) (func (throw $t)) (data (i32.const 0) \"" + "x" * 900000 + "\"))")' | wasm-tools parse - -o "$out/large.wasm"; "$lower" "$out/large.wasm" "$out/want.wasm"; node "$out/tool/lower.mjs" "$out/large.wasm" "$out/node.wasm"; cmp "$out/want.wasm" "$out/node.wasm" || code=1
  # A module that needs nothing stays as it is.
  echo '(module (memory (export "m") 1) (func (export "f") (result i32) (i32.load8_s (i32.const 9))))' | wasm-tools parse - -o "$out/least.wasm"; node "$out/tool/lower.mjs" -map "$out/least.wasm" "$out/same.wasm" > "$out/said.txt"; cmp "$out/least.wasm" "$out/same.wasm" && grep -q "needs nothing" "$out/said.txt" && [ ! -e "$out/same.wasm.map" ] || { echo "WRONG a module that needs nothing"; code=1; }
  refused() { wasm-tools parse - -o "$out/no.wasm"; ! "$lower" "$out/no.wasm" "$out/x.wasm" 2> "$out/said.txt" && grep -q "$1" "$out/said.txt" || { echo "WRONG not refused for $1: $(cat "$out/said.txt")"; code=1; }; }
  refused "imports a table" <<< '(module (import "a" "t" (table 1 funcref)) (type $f (func)) (type $c (cont $f)) (func $g) (elem declare func $g) (func (resume $c (cont.new $c (ref.func $g)))))'
  refused "publish.mjs" <<< '(component)'
  # -memory: the module brings the memory that it imports, with its maximum, whether it needs something else or not.
  for one in "1 4 shared" "1 4"; do wasm-tools parse - -o "$out/no.wasm" <<< "(module (import \"a\" \"m\" (memory $one)) (func (export \"f\") (result i32) (i32.load (i32.const 9))))"; "$lower" -memory "$out/no.wasm" "$out/x.wasm"; node "$out/tool/lower.mjs" -memory "$out/no.wasm" "$out/y.wasm"; cmp "$out/x.wasm" "$out/y.wasm" && [ "$(wasm-tools print "$out/x.wasm" | grep "memory")" = "  (memory (;0;) 1 4)" ] || { echo "WRONG -memory: $(wasm-tools print "$out/x.wasm")"; code=1; }; done
  # And then nobody can start a thread.
  wasm-tools parse "$here/alone.wat" -o "$out/no.wasm"; node "$out/tool/lower.mjs" -memory "$out/no.wasm" "$out/x.wasm"; node "$here/alone.mjs" "$out/x.wasm" || code=1
  # -for: what the app runs itself stays, and only that. A part that nothing replaces is refused by its name. Each line: what is in the file, "FULL" and more words or the words of an app, and what comes of it.
  local full="simd relaxed-simd exceptions tail-calls function-references gc memories lower pause stacks-1 app" small="lower pause stacks-1 app"
  one() { case $1 in
    waits) wasm-tools parse "$here/../Later/files/threads.wat" ;; switches) wasm-tools parse "$here/../Later/files/switching.wat" ;; objects) cat "$out/objects.wasm" ;;
    old) wasm-tools parse - <<< '(module (tag $t) (func (export "f") try throw $t catch $t end))' ;;
    wide) wasm-tools parse - <<< '(module (func (export "f") (param i64) (result i64 i64) (i64.mul_wide_u (local.get 0) (local.get 0))))' ;;
    bytes) wasm-tools parse - <<< '(module (memory (export "m") 9 9 (pagesize 1)))' ;;
    asks) wasm-tools parse - <<< '(module (import "app" "time" (func (param i32) (result i64))))' ;;
  esac; }
  while IFS="|" read -r file has want; do
    has="${has/FULL/$full}"; has="0.1.0 ${has/SMALL/$small}"; one "$file" > "$out/for.wasm"
    if node "$out/tool/lower.mjs" -for "$has" -map "$out/for.wasm" "$out/for2.wasm" > "$out/said.txt" 2>&1; then
      "$lower" -for "$has" "$out/for.wasm" "$out/for3.wasm"; cmp "$out/for2.wasm" "$out/for3.wasm" || code=1
      cmp -s "$out/for.wasm" "$out/for2.wasm" && got=stays || got=changes
    else got="$(sed 's/.*: this app has no //' "$out/said.txt")"; fi
    [ "$got" = "$want" ] || { echo "WRONG $file for an app with \"$has\": $got, not $want: $(cat "$out/said.txt")"; code=1; }
  done <<END
objects|FULL|stays
waits|FULL|changes
waits|FULL atomics|stays
switches|FULL|changes
switches|FULL stack-switching|stays
old|FULL|changes
wide|FULL|changes
wide|FULL compact-imports wide-arithmetic|stays
bytes|FULL|stays
asks|FULL|stays
objects|SMALL|changes
waits|SMALL|changes
switches|SMALL|changes
bytes|SMALL|changes
objects|SMALL gc function-references|changes
objects|pause app|lower
waits|pause app|lower
switches|lower pause app|stacks-1
asks|lower pause|app
END
  # In an app with objects stack switching keeps those of the module, and a map leads back from it all the same.
  one switches > "$out/for.wasm"; node "$out/tool/lower.mjs" -for "$full" -map "$out/for.wasm" "$out/for2.wasm"; wasm-tools validate --features all,-stack-switching "$out/for2.wasm" && [ "$(wasm-tools print "$out/for2.wasm" | grep -c "struct.new")" -gt 0 ] && [ -s "$out/for2.wasm.map" ] || { echo "WRONG stack switching in an app with objects"; code=1; }
  # What a file wants of an app, for the plan of samples/live-game: lines of a module, and the words.
  while IFS="|" read -r text want; do
    wasm-tools parse - -o "$out/no.wasm" <<< "(module $text)"
    got="$(node --input-type=module - "$here/../../tools/scripts/lower.mjs" "$out/tool/lower.wasm" "$out/no.wasm" <<< 'const { needs } = await import(process.argv[2]), { readFileSync: f } = await import("node:fs"); console.log(needs(f(process.argv[3]), f(process.argv[4])).join(", "))' 2>&1)"
    [ "$got" = "$want" ] || { echo "WRONG \"$text\" wants \"$got\", not \"$want\""; code=1; }
  done <<'END'
(func (export "f") (param externref))|
(import "game" "gift" (func (param i32 i64) (result f64))) (import "game" "gift" (func (param i32 i64) (result f64))) (import "game" "more" (func (param f32 funcref externref)))|game gift il:d, game more fre:
(import "game" "m" (memory 1)) (import "game" "g" (global i32)) (import "game" "f" (func (result i32)))|game m, game g, game f :i
(import "app" "log" (func)) (import "http" "x" (func)) (import "sockets" "open" (func)) (import "wasm" "join" (func)) (import "wasi" "thread-spawn" (func (param i32) (result i32))) (import "stacks-1" "a" (func)) (import "lower" "b" (func))|app, wasi_snapshot_preview1, stacks-1, lower
(import "wasi_snapshot_preview1" "fd_write" (func)) (import "a b" "c" (func)) (import "a" "b c" (func)) (import "" "a" (func))|wasi_snapshot_preview1
(type $s (struct (field i32))) (import "g" "a" (func (param (ref null $s)))) (func (drop (struct.new $s (i32.const 1))))|gc, g a
(func (param anyref) (result i31ref) (ref.i31 (i32.const 1)))|gc
(tag $t) (func (try_table (catch_all 0) (throw $t)))|exceptions
(tag $t) (func (result exnref) (block (result exnref) (try_table (catch_all_ref 0) (throw $t)) unreachable))|exceptions
(type $f (func)) (func $a (type $f)) (elem declare func $a) (func (call_ref $f (ref.func $a)))|function-references
(func $a) (func return_call $a)|tail-calls
(memory 1) (memory i64 1)|memories
(import "g" "a" (func (param v128))) (func (param v128 v128) (result v128) (i8x16.relaxed_swizzle (local.get 0) (local.get 1)))|simd, relaxed-simd, g a v:
(memory 1 2 shared) (func (result i32) (i32.atomic.load (i32.const 0)))|atomics
END
  # What only another module could use goes with -hide.
  local strange='(module (func (export "f") (param exnref)) (table (export "t") 1 anyref) (global (export "g") exnref (ref.null exn)) (func (export "h") (result i32) (i32.const 1)))'
  refused "reference to an exception" <<< "$strange"; wasm-tools parse - -o "$out/no.wasm" <<< "$strange"; "$lower" -hide "$out/no.wasm" "$out/x.wasm"; [ "$(wasm-tools print "$out/x.wasm" | grep -o 'export "[a-z]*"' | sort | tr '\n' ' ')" = 'export "h" ' ] || { echo "WRONG -hide leaves $(wasm-tools print "$out/x.wasm" | grep export)"; code=1; }
  head -c 300 "$out/objects.wasm" > "$out/half.wasm"; ! node "$out/tool/lower.mjs" "$out/half.wasm" "$out/node.wasm" 2> "$out/said.txt" || { echo "WRONG half a module: no error"; code=1; }; grep -q "half.wasm: unexpected end" "$out/said.txt" || { echo "WRONG half a module: $(cat "$out/said.txt")"; code=1; }
  ticks="$ticks;WASM_NO_WASI;WASM_NO_LOADER;WASM_NO_JOIN;WASM_NO_SERVICES;WASM_NO_TRACES;WASM_NO_SNAPSHOTS" program Lower; wasm-tools parse "$here/values.wat" -o "$out/values.wasm"; play Lower "$out/objects-lowered.wasm" "$out/values.wasm" "$out/tool/lower.wasm" "$out/objects.wasm" "$out/objects-lowered.wasm" || code=1
}
where() { node "$here/where.mjs" "$lower" || code=1; }
programs() {
  local from="$cache/languages/out"
  program Languages; play Languages hostile 30 || code=1
  # Unity's double.Parse is wrong in the last bit for some.
  node "$here/../Languages/programs/numbers.mjs" > "$out/numbers.txt"; play Languages numbers "$out/numbers.txt" $([ -z "${APPS:-}" ] || echo 60) || code=1
  for one in wasi:kotlin wasi:ocaml wasi:cpp wasi:c wasi:jz moonbit:moonbit-gc dart:dart dart:dart-later teavm:teavm; do
    kind="${one%:*}"; one="${one#*:}"
    [ -f "$from/$one.wasm" ] || { echo "NOT TRIED: $one: test/Languages/run.sh $one builds it"; continue; }
    "$lower" "$from/$one.wasm" "$out/$one.wasm"; want="$here/../Languages/programs/words.txt"; [ "$one" != dart-later ] || want="$cache/languages/work/later.txt"
    play Languages run $kind "$out/$one.wasm" "$want" || code=1
  done
  # The plugins of docs/languages.md, each called 20,001 times.
  for one in kotlin java dart ocaml moonbit; do
    [ -f "$cache/languages/plugins/$one.wasm" ] || { echo "NOT TRIED: the plugin in $one: test/Languages/run.sh plugins builds it"; continue; }
    # Translated here: an older tool asks C# for other functions.
    "$lower" "$cache/languages/plugins/$one.wasm" "$out/$one-small.wasm"; play Languages plugin "$one" "$out/$one-small.wasm" || code=1
  done
  # Two modules with exceptions and objects between them, made one before.
  local merge; merge="$(ls "$cache"/languages/tools/binaryen/*/bin/wasm-merge 2> /dev/null | tail -1)" || true
  if [ -n "$merge" ]; then
    for one in a b; do wasm-tools parse "$here/pair/$one.wat" -o "$out/$one.wasm"; done
    "$merge" -all --disable-custom-descriptors "$out/a.wasm" a "$out/b.wasm" b -o "$out/both.wasm"; "$lower" "$out/both.wasm" "$out/both-lowered.wasm"
    program Lower; play Lower "$out/both-lowered.wasm" pair && echo "two modules made one: right" || code=1
  else echo "NOT TRIED: two modules made one: test/Languages/run.sh ocaml brings Binaryen"; fi
}
[ $# -gt 0 ] || set -- official random objects threads stacks damaged module where programs
for part in "$@"; do "$part"; done
exit $code
