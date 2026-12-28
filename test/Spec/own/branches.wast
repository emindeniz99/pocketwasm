;; Branches of the core that no other test takes: test/coverage.sh finds them.
(module
  (memory 1)
  (data (i32.const 8) "\01\02\03\04\05\06\07\08\09")
  ;; A number of 64 bits is compared with 0 below a sum that goes: the instruction before the comparison made the sum, not the number.
  (func (export "below") (param i64 i64 i64 i64) (result i32)
    (i64.add (local.get 0) (local.get 1))
    (i64.and (local.get 2) (local.get 3))
    drop
    i64.eqz
    (if (result i32) (then (i32.const 1)) (else (i32.const 0))))
  ;; The same for a number of 32 bits, where a comparison goes that says something else.
  (func (export "below too") (param i32 i32 i32 i32) (result i32)
    (i32.add (local.get 0) (local.get 1))
    (i32.lt_s (local.get 2) (local.get 3))
    drop
    i32.eqz
    (if (result i32) (then (i32.const 1)) (else (i32.const 0))))
  ;; A jump that asks for common bits and takes a value that is not in its place yet: the opposite jump goes over the copy.
  (func (export "bits") (param $a i32) (param $b i32) (param $x i32) (result i32)
    (i32.add (i32.const 1000)
      (block $l (result i32)
        (drop (br_if $l (local.get $x) (i32.and (local.get $a) (local.get $b))))
        (i32.const 5))))
  (func (export "bits of a constant") (param $a i32) (param $x i32) (result i32)
    (i32.add (i32.const 1000)
      (block $l (result i32)
        (drop (br_if $l (local.get $x) (i32.and (local.get $a) (i32.const 6))))
        (i32.const 5))))
  (func (export "long bits") (param $a i64) (param $b i64) (param $x i32) (result i32)
    (i32.add (i32.const 1000)
      (block $l (result i32)
        (drop (br_if $l (local.get $x) (i64.eqz (i64.and (local.get $a) (local.get $b)))))
        (i32.const 5))))
  ;; A word of a table that begins at an odd address.
  (func (export "odd word") (param i32) (result i32) (i32.load offset=1 (i32.shl (local.get 0) (i32.const 2))))
  ;; A loop whose step does not fit into its jump.
  (func (export "steps") (param $to i32) (result i32) (local $i i32) (local $sum i32)
    (block $end
      (loop $l
        (br_if $end (i32.ge_s (local.get $i) (local.get $to)))
        (local.set $sum (i32.add (local.get $sum) (local.get $i)))
        (local.set $i (i32.add (local.get $i) (i32.const 100000)))
        (br $l)))
    (local.get $sum)))
(assert_return (invoke "below" (i64.const 5) (i64.const -5) (i64.const 7) (i64.const 7)) (i32.const 1))
(assert_return (invoke "below" (i64.const 5) (i64.const 1) (i64.const 1) (i64.const 2)) (i32.const 0))
(assert_return (invoke "below too" (i32.const 5) (i32.const -5) (i32.const 1) (i32.const 2)) (i32.const 1))
(assert_return (invoke "below too" (i32.const 5) (i32.const 1) (i32.const 2) (i32.const 1)) (i32.const 0))
(assert_return (invoke "bits" (i32.const 6) (i32.const 3) (i32.const 40)) (i32.const 1040))
(assert_return (invoke "bits" (i32.const 6) (i32.const 1) (i32.const 40)) (i32.const 1005))
(assert_return (invoke "bits of a constant" (i32.const 3) (i32.const 40)) (i32.const 1040))
(assert_return (invoke "bits of a constant" (i32.const 1) (i32.const 40)) (i32.const 1005))
(assert_return (invoke "long bits" (i64.const 0x600000000) (i64.const 0x300000000) (i32.const 40)) (i32.const 1005))
(assert_return (invoke "long bits" (i64.const 0x600000000) (i64.const 0x100000000) (i32.const 40)) (i32.const 1040))
(assert_return (invoke "odd word" (i32.const 2)) (i32.const 0x05040302))
(assert_return (invoke "odd word" (i32.const 3)) (i32.const 0x09080706))
(assert_return (invoke "odd word" (i32.const 0)) (i32.const 0))
(assert_return (invoke "steps" (i32.const 1000000)) (i32.const 4500000))
(assert_return (invoke "steps" (i32.const 100001)) (i32.const 100000))

;; The labels of a br_table take as many values, of other types.
(assert_invalid
  (module (func (param i32)
    (block (result i32)
      (block (result i64) (br_table 0 1 (i64.const 0) (local.get 0)))
      (drop) (i32.const 0))
    (drop)))
  "type mismatch")

;; An "if" without "else" gives what it takes, and this one would have to make another type of it.
(assert_invalid
  (module (func (result i64) (i32.const 1) (i32.const 1) (if (param i32) (result i64) (then (drop) (i64.const 2)))))
  "type mismatch")

;; What stands above the 32 bits of a register is nobody's business: divisions and conversions of the lower half of a number.
(module
  (func (export "div_s") (param i64 i64) (result i32) (i32.div_s (i32.wrap_i64 (local.get 0)) (i32.wrap_i64 (local.get 1))))
  (func (export "div_u") (param i64 i64) (result i32) (i32.div_u (i32.wrap_i64 (local.get 0)) (i32.wrap_i64 (local.get 1))))
  (func (export "rem_s") (param i64 i64) (result i32) (i32.rem_s (i32.wrap_i64 (local.get 0)) (i32.wrap_i64 (local.get 1))))
  (func (export "rem_u") (param i64 i64) (result i32) (i32.rem_u (i32.wrap_i64 (local.get 0)) (i32.wrap_i64 (local.get 1))))
  (func (export "to f32") (param i64) (result f32) (f32.convert_i32_s (i32.wrap_i64 (local.get 0))))
  (func (export "to f64") (param i64) (result f64) (f64.convert_i32_u (i32.wrap_i64 (local.get 0)))))
(assert_return (invoke "div_s" (i64.const 0x700000009) (i64.const 0x500000002)) (i32.const 4))
(assert_return (invoke "div_s" (i64.const 0x7fffffff7) (i64.const 0x500000002)) (i32.const -4))
(assert_return (invoke "div_u" (i64.const 0x700000009) (i64.const 0x500000002)) (i32.const 4))
(assert_return (invoke "rem_s" (i64.const 0x7fffffff7) (i64.const 0x500000004)) (i32.const -1))
(assert_return (invoke "rem_s" (i64.const 0x780000000) (i64.const 0x5ffffffff)) (i32.const 0))
(assert_return (invoke "rem_u" (i64.const 0x700000009) (i64.const 0x500000004)) (i32.const 1))
(assert_trap (invoke "div_s" (i64.const 0x780000000) (i64.const 0x5ffffffff)) "integer overflow")
(assert_trap (invoke "div_s" (i64.const 0x700000001) (i64.const 0x500000000)) "integer divide by zero")
(assert_trap (invoke "div_u" (i64.const 0x700000001) (i64.const 0x500000000)) "integer divide by zero")
(assert_trap (invoke "rem_s" (i64.const 0x700000001) (i64.const 0x500000000)) "integer divide by zero")
(assert_trap (invoke "rem_u" (i64.const 0x700000001) (i64.const 0x500000000)) "integer divide by zero")
(assert_return (invoke "to f32" (i64.const 0x7fffffffe)) (f32.const -2))
(assert_return (invoke "to f64" (i64.const 0x7fffffffe)) (f64.const 4294967294))

;; Numbers of 32 bits without a sign that are negative with one.
(assert_invalid (module binary "\00asm" "\01\00\00\00" "\08\05" "\80\80\80\80\08") "unknown function")
(assert_malformed (module binary "\00asm" "\01\00\00\00" "\0c\05" "\80\80\80\80\08") "data count and data section have inconsistent lengths")
;; An offset of more than 64 bits.
(assert_malformed
  (module binary "\00asm" "\01\00\00\00" "\01\04\01\60\00\00" "\03\02\01\00" "\05\03\01\00\01"
    "\0a\13\01\11\00" "\41\00" "\28\02\ff\ff\ff\ff\ff\ff\ff\ff\ff\02" "\1a\0b")
  "integer too large")
