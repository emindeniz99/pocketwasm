;; For Program.cs: objects that stay in a global, in variables, in a table, and with the game.
(module
  (type $node (struct (field $next (mut (ref null $node))) (field $x (mut i32)) (field $other (mut (ref null $node)))))
  (type $list (array (mut (ref null $node))))
  (type $bytes (array (mut i8)))
  (type $texts (array (mut externref)))
  (type $numbers (array (mut i64)))
  (type $leaf (func (param i32) (result i32)))
  (import "guest" "again" (func $said))
  ;; It stands before the other one, whose reference may not get the place of this number.
  (tag $number (param i32))
  (tag $t (param (ref null $node)))
  (global $kept (mut (ref null $node)) (ref.null $node))
  (global $exception (mut exnref) (ref.null exn))
  (global $wide (mut (ref null $list)) (ref.null $list))
  (global $texts (mut (ref null $texts)) (ref.null $texts))
  ;; The game sees and changes this one.
  (global $shown (export "shown") (mut externref) (ref.null extern))
  (table $table 10 (ref null $node))
  (memory (export "memory") 1)

  (func $chain (param $n i32) (result (ref null $node)) (local $l (ref null $node))
    (loop $again
      (if (local.get $n) (then
        (local.set $l (struct.new $node (local.get $l) (local.get $n) (struct.new $node (ref.null $node) (local.get $n) (ref.null $node))))
        (local.set $n (i32.sub (local.get $n) (i32.const 1)))
        (br $again))))
    (local.get $l))
  (func $sum (param $l (ref null $node)) (result i32) (local $r i32)
    (block $end
      (loop $again
        (br_if $end (ref.is_null (local.get $l)))
        (local.set $r (i32.add (local.get $r) (i32.add (struct.get $node $x (local.get $l)) (struct.get $node $x (struct.get $node $other (local.get $l))))))
        (local.set $l (struct.get $node $next (local.get $l)))
        (br $again)))
    (local.get $r))

  ;; Makes a chain that stays, and gives what sum has to be.
  (func (export "keep") (param $n i32) (result i32) (global.set $kept (call $chain (local.get $n))) (i32.mul (local.get $n) (i32.add (local.get $n) (i32.const 1))))
  (func (export "sum") (result i32) (call $sum (global.get $kept)))
  (func (export "forget") (global.set $kept (ref.null $node)) (global.set $wide (ref.null $list)) (global.set $texts (ref.null $texts)))
  ;; Garbage of many sizes.
  (func $churn (export "churn") (param $n i32) (result i32) (local $r i32)
    (loop $again
      (local.set $r (i32.add (local.get $r) (call $sum (call $chain (i32.const 10)))))
      (local.set $r (i32.add (local.get $r) (array.len (array.new_default $bytes (i32.and (i32.mul (local.get $n) (i32.const 7919)) (i32.const 0x7fff))))))
      (br_if $again (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
    (local.get $r))
  ;; So many objects in one array that the mark stack is too small.
  (func (export "wide") (param $n i32) (local $i i32)
    (global.set $wide (array.new_default $list (local.get $n)))
    (loop $again
      (array.set $list (global.get $wide) (local.get $i) (struct.new $node (struct.new $node (ref.null $node) (local.get $i) (ref.null $node)) (local.get $i) (ref.null $node)))
      (br_if $again (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (local.get $n)))))
  (func (export "wide_sum") (result i32) (local $i i32) (local $r i32)
    (loop $again
      (local.set $r (i32.add (local.get $r) (struct.get $node $x (struct.get $node $next (array.get $list (global.get $wide) (local.get $i))))))
      (br_if $again (i32.lt_u (local.tee $i (i32.add (local.get $i) (i32.const 1))) (array.len (global.get $wide)))))
    (local.get $r))
  ;; Its objects are in variables only, and in the tag of an exception.
  (func (export "variables") (param $n i32) (result i32) (local $a (ref null $node)) (local $b (ref null $node))
    (local.set $a (call $chain (local.get $n)))
    (block $caught (result (ref null $node))
      (try_table (catch $t $caught)
        (local.set $b (call $chain (local.get $n)))
        (drop (call $churn (i32.const 20)))
        (throw $t (local.get $b)))
      (unreachable))
    (call $sum) (call $churn (i32.const 20)) (drop)
    (i32.add (call $sum (local.get $a))))
  ;; An exception that stays in a global, and what it carries.
  (func (export "keep_exception") (param $n i32) (global.set $exception (block $caught (result exnref) (try_table (catch_all_ref $caught) (throw $t (call $chain (local.get $n)))) (unreachable))))
  (func (export "exception_sum") (result i32) (call $sum (block $caught (result (ref null $node)) (try_table (catch $t $caught) (throw_ref (global.get $exception))) (unreachable))))
  (func (export "in_table") (param $n i32) (result i32)
    (table.set $table (i32.const 3) (call $chain (local.get $n))) (drop (call $churn (i32.const 50))) (call $sum (table.get $table (i32.const 3))) (table.set $table (i32.const 3) (ref.null $node)))
  ;; An object in each of n functions that wait for each other.
  (func $deep (export "deep") (param $n i32) (result i32) (local $a (ref null $node))
    (local.set $a (struct.new $node (ref.null $node) (local.get $n) (ref.null $node)))
    (i32.add (if (result i32) (local.get $n) (then (call $deep (i32.sub (local.get $n) (i32.const 1)))) (else (i32.and (call $churn (i32.const 300)) (i32.const 0)))) (struct.get $node $x (local.get $a))))
  ;; Arrays that are filled in a loop, in the middle of which a call can be paused.
  (func (export "filled") (param $n i32) (result i32) (local $a (ref null $numbers)) (local $i i32) (local $r i32)
    (loop $again
      (local.set $a (array.new $numbers (i64.extend_i32_u (local.get $n)) (i32.const 200)))
      (local.set $i (i32.const 200))
      (loop $next
        (local.set $r (i32.add (local.get $r) (i32.wrap_i64 (array.get $numbers (local.get $a) (local.tee $i (i32.sub (local.get $i) (i32.const 1)))))))
        (br_if $next (local.get $i)))
      (br_if $again (local.tee $n (i32.sub (local.get $n) (i32.const 1)))))
    (local.get $r))
  ;; An array of so many references that stays.
  (func (export "nulls") (param $n i32) (global.set $wide (array.new_default $list (local.get $n))))
  ;; An array of so many references.
  (func (export "huge") (param $n i32) (result i32) (array.len (array.new_default $list (local.get $n))))
  (func $throws (export "throws") (throw $t (ref.null $node)))
  (table (export "seen") funcref (elem $throws))
  ;; An exception that nobody catches comes once more here, for its words: how long its chain is.
  (func (export "throws_chain") (param $n i32) (throw $t (call $chain (local.get $n))))
  (func (export "guest_words") (result i32)
    (i32.store (i32.const 60000) (call $sum (block $h (result (ref null $node))
      (try_table (catch $t $h) (call $said))
      (return (i32.const 0)))))
    (i32.const 60000))
  ;; For the game.
  (func (export "give") (param $n i32) (result (ref null $node)) (call $chain (local.get $n)))
  (func (export "take") (param $l (ref null $node)) (result i32) (call $sum (local.get $l)))
  (func (export "give_any") (param $n i32) (result externref) (extern.convert_any (call $chain (local.get $n))))
  (func (export "kept_any") (result externref) (extern.convert_any (global.get $kept)))
  (func (export "take_any") (param $l externref) (result i32) (call $sum (ref.cast (ref null $node) (any.convert_extern (local.get $l)))))
  ;; Values of the game, of which those with an even place are thrown away.
  (func (export "text") (param $i i32) (param $x externref)
    (if (ref.is_null (global.get $texts)) (then (global.set $texts (array.new_default $texts (i32.const 1000)))))
    (array.set $texts (global.get $texts) (i32.rem_u (local.get $i) (i32.const 1000)) (local.get $x)))
  (func (export "text_at") (param $i i32) (result externref) (array.get $texts (global.get $texts) (local.get $i)))
  (func (export "show") (param $n i32) (global.set $shown (extern.convert_any (call $chain (local.get $n)))))
  (func (export "shown_sum") (result i32) (call $sum (ref.cast (ref null $node) (any.convert_extern (global.get $shown)))))
  ;; A chain that only the arguments of tail calls in a circle have.
  (func $ping (param $n i32) (param $l (ref null $node)) (result i32)
    (if (i32.eqz (local.get $n)) (then (return (call $sum (local.get $l)))))
    (return_call $pong (i64.extend_i32_u (local.get $n)) (struct.new $node (local.get $l) (local.get $n) (struct.new $node (ref.null $node) (local.get $n) (ref.null $node)))))
  (func $pong (param $n i64) (param $l (ref null $node)) (result i32) (return_call $ping (i32.sub (i32.wrap_i64 (local.get $n)) (i32.const 1)) (local.get $l)))
  (func (export "circle") (param $n i32) (result i32) (call $ping (local.get $n) (ref.null $node)))
  (func $even (export "even") (param $n i32) (result i32) (if (result i32) (local.get $n) (then (return_call $odd (i32.sub (local.get $n) (i32.const 1)))) (else (i32.const 1))))
  (func $odd (param $n i32) (result i32) (if (result i32) (local.get $n) (then (return_call $even (i32.sub (local.get $n) (i32.const 1)))) (else (i32.const 0))))
)
