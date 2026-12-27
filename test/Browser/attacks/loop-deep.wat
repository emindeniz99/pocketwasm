;; loops in loops, each with one round
(module
  (func (export "attack") (local i32) (loop $a (loop $b (loop $c (loop $d (br_if $d (i32.eqz (local.tee 0 (i32.xor (local.get 0) (i32.const 1)))))) (br_if $c (i32.const 0))) (br_if $b (i32.const 0))) (br $a))))
