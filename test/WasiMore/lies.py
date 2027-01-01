#!/usr/bin/env python3
"""lies.py FOLDER: components that give the functions of plugins/components/host values of other types than the drafts say, each as FOLDER/NAME.wasm. A stranger writes the types of a component. Needs wasm-tools."""
import subprocess
import sys

LOG, CONFIG = "wasi:logging/logging@0.1.0-draft", "wasi:config/store@0.2.0-rc.1"
STORE, ATOMICS, BATCH = ("wasi:keyvalue/%s@0.2.0-draft2" % one for one in ("store", "atomics", "batch"))
# A name, the interface, the function, the types of the parameters, and how many registers they take.
lies = [("log-one", LOG, "log", ["u32"], 1), ("log-numbers", LOG, "log", ["u32"] * 3, 3), ("log-nothing", LOG, "log", ["(option u32)"] * 3, 6), ("log-level", LOG, "log", ["$level", "string", "string"], 5),
        ("config-number", CONFIG, "get", ["u32"], 1), ("config-nothing", CONFIG, "get", ["(option u32)"], 2), ("config-none", CONFIG, "get", [], 0)]
for where, what, count in ((STORE, "open", 1), (ATOMICS, "increment", 3), (ATOMICS, "swap", 2), (BATCH, "get-many", 2), (BATCH, "set-many", 2), (BATCH, "delete-many", 2)):
    lies += [(what + "-number", where, what, ["u32"] * count, count), (what + "-nothing", where, what, ["(option u32)"] * count, count * 2)]
for name, where, what, types, count in lies:
    text = """(component (import "%s" (instance $h (type $l (enum %s)) (export "level" (type $level (eq $l))) (export "%s" (func %s))))
(core module $mem (memory (export "m") 1)) (core instance $mem (instantiate $mem))
(core func $f (canon lower (func $h "%s") (memory (core memory $mem "m"))))
(core module $m (import "h" "f" (func (param %s))) (func (export "run") (call 0 (i32.const 299) %s)))
(core instance $x (instantiate $m (with "h" (instance (export "f" (func $f))))))
(func (export "run") (canon lift (core func $x "run"))))""" % (
        where, " ".join('"l%d"' % i for i in range(300)), what, " ".join('(param "p%d" %s)' % x for x in enumerate(types)), what, "i32 " * count, "(i32.const 0) " * (count - 1))
    # Each but the first parameter is 0: no text, or an option without a value. The first one of an option says so itself.
    text = text.replace("(i32.const 299) ", "" if count == 0 else "(i32.const 0) " if "(option" in "".join(types) else "(i32.const 299) ")
    subprocess.run(["wasm-tools", "parse", "-", "-o", "%s/%s.wasm" % (sys.argv[1], name)], input=text.encode(), check=True)
