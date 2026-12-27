;; Reads texts out of a stream while another function of it asks for memory. The allocator is slow between looking where memory is free and taking it, so whoever comes in there gets the same place a second time.
(component
  (type $s (stream string))
  (core module $Memory (memory (export "m") 8) (global $at (mut i32) (i32.const 1024))
    (func (export "r") (param i32 i32 i32 i32) (result i32) (global.set $at (i32.and (i32.add (global.get $at) (i32.const 7)) (i32.const -8))) (if (i32.gt_u (global.get $at) (i32.const 500000)) (then (global.set $at (i32.const 1024)))) (local.set 0 (global.get $at)) (local.set 1 (i32.const 9)) (loop $l (br_if $l (local.tee 1 (i32.sub (local.get 1) (i32.const 1))))) (global.set $at (i32.add (local.get 0) (local.get 3))) (local.get 0)))
  (core instance $mem (instantiate $Memory)) (alias core export $mem "m" (core memory $m)) (alias core export $mem "r" (core func $r))
  (core func $read (canon stream.read $s (memory $m) (realloc $r))) (core func $drop (canon stream.drop-readable $s)) (core func $ret (canon task.return (result u32)))
  (core module $M (import "" "m" (memory 1)) (import "" "r" (func $r (param i32 i32 i32 i32) (result i32))) (import "" "read" (func $read (param i32 i32 i32) (result i32))) (import "" "drop" (func $drop (param i32))) (import "" "ret" (func $ret (param i32)))
    ;; whether n bytes from p on are all x
    (func $all (param $p i32) (param $n i32) (param $x i32) (loop $l (if (local.get $n) (then (local.set $n (i32.sub (local.get $n) (i32.const 1))) (if (i32.ne (i32.load8_u (i32.add (local.get $p) (local.get $n))) (local.get $x)) (then (unreachable))) (br $l)))))
    ;; a text is one letter many times, and what work writes is no letter. Gives how many came.
    (func (export "texts") (param $in i32) (local $count i32) (local $how i32) (local $p i32)
      (loop $l (local.set $how (call $read (local.get $in) (i32.const 64) (i32.const 1)))
        (if (i32.shr_u (local.get $how) (i32.const 4)) (then (local.set $p (i32.load (i32.const 64))) (if (i32.lt_u (i32.load8_u (local.get $p)) (i32.const 97)) (then (unreachable))) (call $all (local.get $p) (i32.load (i32.const 68)) (i32.load8_u (local.get $p))) (local.set $count (i32.add (local.get $count) (i32.const 1)))))
        (br_if $l (i32.eqz (i32.and (local.get $how) (i32.const 15)))))
      (call $drop (local.get $in)) (call $ret (local.get $count)))
    ;; asks for memory n times, and looks whether it is still its own after the next time
    (func (export "work") (param $n i32) (result i32) (local $p i32) (local $k i32)
      (loop $l (local.set $p (call $r (i32.const 0) (i32.const 0) (i32.const 8) (i32.const 32))) (memory.fill (local.get $p) (i32.const 1) (i32.const 32)) (local.set $k (i32.const 20)) (loop $w (br_if $w (local.tee $k (i32.sub (local.get $k) (i32.const 1))))) (call $all (local.get $p) (i32.const 32) (i32.const 1)) (br_if $l (local.tee $n (i32.sub (local.get $n) (i32.const 1))))) (i32.const 7)))
  (core instance $i (instantiate $M (with "" (instance (export "m" (memory $m)) (export "r" (func $r)) (export "read" (func $read)) (export "drop" (func $drop)) (export "ret" (func $ret))))))
  (func (export "texts") async (param "s" $s) (result u32) (canon lift (core func $i "texts") async (memory $m) (realloc $r)))
  (func (export "work") (param "n" u32) (result u32) (canon lift (core func $i "work"))))
