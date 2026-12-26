#!/usr/bin/env python3
"""registers.py: a test in WebAssembly's text form of functions with 5,000 variables and with 5,000 operands, on both sides of the edge of the window of registers. Prints it."""
places = [0, 1, 4087, 4088, 4089, 4091, 4092, 4095, 4096, 4097, 4999]
sets = "\n    ".join("(local.set %d (i32.add (local.get $n) (i32.const %d)))" % (k + 1, k * 3) for k in places)
total = "(i32.const 0)"
for k in places:
    total = "(i32.add %s (local.get %d))" % (total, k + 1)
print("""(module
  (memory 2)
  (func $add (param i32 i32) (result i32) (i32.sub (local.get 0) (local.get 1)))
  (table funcref (elem $add))
  (type $t (func (param i32 i32) (result i32)))
  (func (export "variables") (param $n i32) (result i32) (local %s)
    %s
    (block (br_if 0 (i32.lt_s (local.get 4097) (local.get 4090))) (local.set 1 (i32.const 7)))
    (i32.store offset=70000 (local.get 4097) (local.get 5000))
    (local.set 4999 (i32.load offset=70000 (local.get 4097)))
    (local.set 4998 (call $add (local.get 4999) (local.get 4097)))
    (local.set 4997 (call_indirect (type $t) (local.get 4998) (local.get 4096) (i32.const 0)))
    (local.set 4996 (select (local.get 4997) (local.get 1) (local.get 4998)))
    (local.set 4995 (i32.wrap_i64 (i64.shr_u (i64.const 0x1234567812345678) (i64.extend_i32_u (i32.const 32)))))
    (i32.add (i32.add (local.get 4996) (local.get 4995)) %s))""" % (" ".join(["i32"] * 5000), sets, total))
# 5,000 values on the stack of operands, added from the top.
print("""  (func (export "operands") (param i32) (result i32) %s %s)
)""" % (" ".join("(i32.add (local.get 0) (i32.const %d))" % k for k in range(5000)), " ".join(["i32.add"] * 4999)))


def want(n):
    v = {k + 1: n + k * 3 for k in places}
    v[0] = n
    if not v[4097] < v[4090]:
        v[1] = 7
    v[4999] = v[5000]
    v[4998] = v[4999] - v[4097]
    v[4997] = v[4998] - v[4096]
    v[4996] = v[4997] if v[4998] else v[1]
    v[4995] = 0x12345678
    return v[4996] + v[4995] + sum(v[k + 1] for k in places)


for n in (0, 5, 1000):
    print('(assert_return (invoke "variables" (i32.const %d)) (i32.const %d))' % (n, want(n)))
    print('(assert_return (invoke "operands" (i32.const %d)) (i32.const %d))' % (n, 5000 * n + sum(range(5000))))
