;; Each function that begins with "endless" does one thing for ever that makes C# throw something away. test/Page/Program.cs says how it has to end.
(module
  (import "h" "text" (func $text (param i32 i32)))
  (import "h" "bytes" (func $bytes (param i32 i32)))
  (import "h" "own" (func $own (param i32)))
  (import "h" "catches" (func $catches))
  (import "h" "again" (func $again))
  (import "stacks-1" "new" (func $new (param i32 i32) (result i32)))
  (import "stacks-1" "end" (func $end (param i32)))
  (import "stacks-1" "resume" (func $resume (param i32) (result i32)))
  (import "stacks-1" "suspend" (func $suspend))
  (memory (export "memory") 40 4080)
  (table $t 2 funcref) (table $big 0 100000000 funcref)
  (elem (table $t) (i32.const 0) func $nothing $down)
  (tag $x (param i32 i64))
  (func $nothing (param i32))
  (func $down (param i32) (call $suspend) (call $down (local.get 0)))
  (func (export "endless texts") (loop (call $text (i32.const 0) (i32.const 60000)) (br 0)))
  (func (export "endless short texts") (loop (call $text (i32.const 0) (i32.const 8)) (br 0)))
  (func (export "endless bytes") (loop (call $bytes (i32.const 10) (i32.const 2000000)) (br 0)))
  (func (export "endless garbage of the game") (loop (call $own (i32.const 7)) (br 0)))
  (func (export "endless growing of a table") (loop (drop (table.grow $big (ref.null func) (i32.const 1))) (br 0)))
  (func (export "endless exceptions") (loop (block (try_table (catch_all 0) (throw $x (i32.const 1) (i64.const 2)))) (br 0)))
  (func (export "endless exceptions as values") (loop (drop (block (result exnref) (try_table (catch_all_ref 0) (throw $x (i32.const 1) (i64.const 2))) (unreachable))) (br 0)))
  (func (export "endless stacks") (loop (call $end (call $new (i32.const 0) (i32.const 0))) (br 0)))
  ;; Each time it stands still it is a function deeper, and needs a larger place.
  (func (export "endless deeper stacks") (local $one i32) (local $n i32)
    (loop (local.set $one (call $new (i32.const 1) (i32.const 0)))
      (loop (drop (call $resume (local.get $one))) (br_if 0 (i32.lt_u (local.tee $n (i32.add (local.get $n) (i32.const 1))) (i32.const 5000))))
      (local.set $n (i32.const 0)) (call $end (local.get $one)) (br 0)))
  ;; Without WASM_NO_PIECES that is no garbage and it comes to its end.
  (func (export "growing of a memory") (local i32) (loop (drop (memory.grow (i32.const 1))) (br_if 0 (i32.lt_u (local.tee 0 (i32.add (local.get 0) (i32.const 1))) (i32.const 4000)))))
  ;; The module and the game both catch what they can.
  (func (export "endless catching") (loop (block (try_table (catch_all 0) (call $catches))) (br 0)))
  (func (export "inner") (loop (call $text (i32.const 0) (i32.const 60000)) (br 0)))
  ;; Writes to each page, 255 MB: they are counted, and no garbage.
  (func (export "fill") (drop (memory.grow (i32.const 4040))) (memory.fill (i32.const 0) (i32.const 1) (i32.const 267386880)) (call $own (i32.const 1)))
  (func (export "small") (call $own (i32.const 1)))
  ;; One call that asks C# for a 200 MB text in a single step: the look before it has to stop the call before the page grows.
  (func (export "one big text") (drop (memory.grow (i32.const 3160))) (call $text (i32.const 0) (i32.const 209715200)))
  ;; A paused call: the game takes much memory between its parts.
  (func (export "parts") (local i32) (loop (call $own (i32.const 1)) (br_if 0 (i32.lt_u (local.tee 0 (i32.add (local.get 0) (i32.const 1))) (i32.const 30000))))))
