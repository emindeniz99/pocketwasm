;; A script engine that changes all that an engine can change, each time it runs: a global, the size of a table and what is in it, the size of its memory and a byte there. A script of more than 100 bytes also drops two segments and never ends.
;; The answer has all of them as one number: the global * 100000, the table * 10000, the memory * 100, and what the function of the table gives, which adds the byte.
(module
  (type $f (func (result i32)))
  (memory (export "memory") 1 64)
  (table $t 2 60 funcref)
  (global $n (mut i32) (i32.const 0))
  (data $d "\01")
  (elem $e func $big)
  (elem (table $t) (i32.const 0) func $small $small)
  (func $small (result i32) (i32.load8_u (i32.const 4096)))
  (func $big (result i32) (i32.add (i32.const 50) (i32.load8_u (i32.const 4096))))
  (func (export "guest_start") (param i32 i32 i32) (result i32) (i32.const 1))
  (func (export "guest_room") (param i32) (result i32) (i32.const 1024))
  (func (export "guest_run") (export "guest_call") (param $at i32) (param $length i32) (result i32)
    ;; a trap when the segments are gone
    (memory.init $d (i32.const 5000) (i32.const 0) (i32.const 1))
    (table.init $t $e (i32.const 1) (i32.const 0) (i32.const 1))
    (i32.store (i32.const 512) (i32.const 6))
    (i32.store16 (i32.const 516) (i32.const 0x0300))
    (i32.store (i32.const 518) (i32.add
      (i32.add (i32.mul (global.get $n) (i32.const 100000)) (i32.mul (table.size $t) (i32.const 10000)))
      (i32.add (i32.mul (memory.size) (i32.const 100)) (call_indirect $t (type $f) (i32.const 0)))))
    (global.set $n (i32.add (global.get $n) (i32.const 1)))
    ;; before the table grows, for that gives it another place
    (if (i32.gt_u (local.get $length) (i32.const 100)) (then (table.set $t (i32.const 0) (ref.func $big))))
    (drop (table.grow $t (ref.func $big) (i32.const 1)))
    (drop (memory.grow (i32.const 4)))
    (i32.store8 (i32.const 4096) (i32.add (i32.load8_u (i32.const 4096)) (i32.const 1)))
    (if (i32.gt_u (local.get $length) (i32.const 100)) (then
      (data.drop $d) (elem.drop $e)
      (loop $on (br $on))))
    (i32.const 512))
  (func (export "guest_done") (param i32 i32 i32))
  (func (export "guest_collect"))
  (func (export "guest_forget") (result i32) (i32.const 0)))
