#!/usr/bin/env python3
"""deep.py: writes a module with things in things: 10,000 blocks, an expression 10,000 deep, a constant of 10,000 additions, and a list of objects that holds 100,000."""
n = 10000
print('(module (memory (export "memory") 1) (type $o (struct (field (mut (ref null $o))) (field i32))) (global $list (mut (ref null $o)) (ref.null $o))')
print("(global $sum i32 " + "(i32.const 1) " * (n + 1) + "(i32.add) " * n + ")")
print('(func (export "blocks") (result i32) ' + "(block " * n + "(br %d)" % (n - 1) + ")" * n + " (i32.const 5))")
print('(func (export "sum") (param i32) (result i32) ' + "(local.get 0) " * (n + 1) + "(i32.add) " * n + ")")
print("""(func (export "list") (result i32) (local i32) (global.set $list (ref.null $o)) (local.set 0 (i32.const 100000))
  (loop $l (global.set $list (struct.new $o (global.get $list) (local.get 0))) (br_if $l (local.tee 0 (i32.sub (local.get 0) (i32.const 1))))) (i32.const 0))
 (func (export "garbage") (local i32) (local.set 0 (i32.const 3000000)) (loop $l (drop (struct.new $o (ref.null $o) (local.get 0))) (br_if $l (local.tee 0 (i32.sub (local.get 0) (i32.const 1))))))
 (func (export "constant") (result i32) (global.get $sum)))""")
