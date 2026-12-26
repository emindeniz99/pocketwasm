#!/usr/bin/env python3
"""cases.py OUT: writes each component of cases.txt as OUT/NAME.wasm, with hyphens for blanks."""
import os, subprocess, sys
out = sys.argv[1]; os.makedirs(out, exist_ok=True); bad = 0
for part in open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "cases.txt")).read().split("\n;;; ")[1:]:
    head, text = part.split("\n", 1); name = os.path.join(out, head.strip().replace(" ", "-")); open(name + ".wat", "w").write(text)
    p = subprocess.run(["wasm-tools", "parse", name + ".wat", "-o", name + ".wasm"], capture_output=True, text=True, env=dict(os.environ, WAST_STRICT_COMPONENT_INDICES="0")); bad += p.returncode != 0
    if p.returncode: print(head, p.stderr[:500])
# A value of a list of a list .., 400 deep. The standard has no limit, but wasmtime and the loader refuse more than 100.
n = 400; types = "(type $t0 (list u8)) " + " ".join("(type $t%d (list $t%d))" % (k + 1, k) for k in range(n)); name = os.path.join(out, "a-value-%d-lists-deep" % n)
open(name + ".wat", "w").write('''(component (component $B %s (core module $M (memory (export "m") 1) (global $at (mut i32) (i32.const 8)) (func (export "f") (param i32 i32) (result i32) (local i32) (loop $l (if (local.get 1) (then (local.set 2 (i32.add (local.get 2) (i32.const 1))) (local.set 1 (i32.load offset=4 (local.get 0))) (local.set 0 (i32.load (local.get 0))) (br_if $l (i32.lt_u (local.get 2) (i32.const %d)))))) (local.get 2))
  (func (export "r") (param i32 i32 i32 i32) (result i32) (global.get $at) (global.set $at (i32.add (global.get $at) (i32.const 8))))) (core instance $i (instantiate $M)) (func (export "f") (param "x" $t%d) (result u32) (canon lift (core func $i "f") (memory (core memory $i "m")) (realloc (core func $i "r"))))) (instance $b (instantiate $B))
  (core module $M (memory (export "m") 1) (data (i32.const 0) "\\00\\00\\00\\00\\01\\00\\00\\00")) (core instance $m (instantiate $M)) (core func $f (canon lower (func $b "f") (memory (core memory $m "m"))))
  (core module $A (import "" "f" (func (param i32 i32) (result i32))) (func (export "go") (result i32) (call 0 (i32.const 0) (i32.const 1)))) (core instance $a (instantiate $A (with "" (instance (export "f" (func $f)))))) (func (export "go") (result u32) (canon lift (core func $a "go"))))''' % (types, n, n))
subprocess.run(["wasm-tools", "parse", name + ".wat", "-o", name + ".wasm"], check=True)
sys.exit(1 if bad else 0)
