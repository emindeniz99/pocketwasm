#!/usr/bin/env python3
"""hostile.py FOLDER [WASM-TOOLS]: makes the components of Hostile.cs, each as FOLDER/NAME.wasm. Small files that ask for much beside what they pay for: the findings of the review of 2027-01-01, and their brothers. prepare.py calls it."""
import subprocess
import sys

# Lifts and lowers through one function without parameters.
LINK = """(core module $i (import "h" "l" (func)) (func (export "f") call 0))"""


def lines(count, text):
    return "\n".join(text % {"i": i, "last": i - 1} for i in range(count))


def tower(name, deep, one):
    """A type with the type below it twice in it, and so on."""
    return "\n".join(["(type $%s0 %s)" % (name, one("u8"))] + ["(type $%s%d %s)" % (name, i, one("$%s%d" % (name, i - 1))) for i in range(1, deep)])


def tuple_(of):
    return "(tuple %s %s)" % (of, of)


def record(of):
    return '(record (field "%s" %s) (field "%s" %s))' % ("a" * 2000, of, "b" * 2000, of)


def drops(one, deep):
    """Makes streams of one type, and drops them as streams of a type that looks the same."""
    return """(component
%s
%s
(type $s (stream $a%d)) (type $t (stream $b%d))
(core func $new (canon stream.new $s)) (core func $r (canon stream.drop-readable $t)) (core func $w (canon stream.drop-writable $t))
(core module $m (import "h" "new" (func $new (result i64))) (import "h" "r" (func $r (param i32))) (import "h" "w" (func $w (param i32)))
  (func (export "run") (local i64) (loop (local.set 0 (call $new)) (call $r (i32.wrap_i64 (local.get 0))) (call $w (i32.wrap_i64 (i64.shr_u (local.get 0) (i64.const 32)))) (br 0))))
(core instance $x (instantiate $m (with "h" (instance (export "new" (func $new)) (export "r" (func $r)) (export "w" (func $w))))))
(func (export "run") (canon lift (core func $x "run"))))""" % (tower("a", deep, one), tower("b", deep, one), deep - 1, deep - 1)


LONG = "x" * 99000  # wasm-tools takes no longer ones
files = {
    # A synchronous call into the instance that it came from, which waits for the game.
    "itself": """(component
(import "later" (func $later))
(core func $l (canon lower (func $later)))
%s
(core instance $a (instantiate $i (with "h" (instance (export "l" (func $l))))))
(func $f (canon lift (core func $a "f")))
(core func $lf (canon lower (func $f)))
(core instance $b (instantiate $i (with "h" (instance (export "l" (func $lf))))))
(func (export "run") (canon lift (core func $b "f"))))""" % LINK,
    # A chain of 40 components, none of which calls itself. The host sends two calls down.
    "chain": """(component
(import "later" (func $f0))
(component $c (import "f" (func $f)) (core func $l (canon lower (func $f))) %s
  (core instance $a (instantiate $i (with "h" (instance (export "l" (func $l)))))) (func (export "f") (canon lift (core func $a "f"))))
%s
(export "run" (func $f40)))""" % (LINK, "\n".join('(instance $i%d (instantiate $c (with "f" (func $f%d)))) (alias export $i%d "f" (func $f%d))' % (i, i - 1, i, i) for i in range(1, 41))),
    "tuples": drops(tuple_, 18),
    "records": drops(record, 17),
    # The same for the result of an async function, which names its type once more.
    "results": """(component
%s
%s
(type $s (list $a15)) (type $t (list $b15))
(core module $n (memory (export "m") 1))
(core instance $n (instantiate $n))
(alias core export $n "m" (core memory $m))
(core func $ret (canon task.return (result $t) (memory $m)))
(core module $g (import "h" "ret" (func $ret (param i32 i32))) (func (export "g") (call $ret (i32.const 0) (i32.const 0))))
(core instance $g (instantiate $g (with "h" (instance (export "ret" (func $ret))))))
(func $g (export "run") async (result $s) (canon lift (core func $g "g") (memory $m) async)))""" % (tower("a", 16, tuple_), tower("b", 16, tuple_)),
    # One handle 250,000 times in a list, lent to a callee that waits for nothing.
    "borrowed": """(component
(component $callee (type $own (resource (rep i32))) (export $r "r" (type $own))
  (core module $mem (memory (export "m") 64) (func (export "a") (param i32 i32 i32 i32) (result i32) (i32.const 0)))
  (core instance $mem (instantiate $mem))
  (core func $new (canon waitable-set.new)) (core func $make (canon resource.new $own))
  (core module $w (import "h" "new" (func $new (result i32))) (func (export "f") (param i32 i32) (result i32) (i32.or (i32.const 2) (i32.shl (call $new) (i32.const 4)))) (func (export "cb") (param i32 i32 i32) (result i32) unreachable) (func (export "g") (param i32 i32)))
  (core instance $w (instantiate $w (with "h" (instance (export "new" (func $new))))))
  (func (export "make") (param "n" u32) (result (own $r)) (canon lift (core func $make)))
  (func (export "f") async (param "x" (list (borrow $r))) (canon lift (core func $w "f") async (callback (core func $w "cb")) (memory (core memory $mem "m")) (realloc (core func $mem "a"))))
  (func (export "g") (param "x" (list (borrow $r))) (canon lift (core func $w "g") (memory (core memory $mem "m")) (realloc (core func $mem "a")))))
(instance $c (instantiate $callee))
(core module $mem (memory (export "m") 16))
(core instance $mem (instantiate $mem))
(core func $make (canon lower (func $c "make")))
(core func $f (canon lower (func $c "f") async (memory (core memory $mem "m"))))
(core func $g (canon lower (func $c "g") (memory (core memory $mem "m"))))
(core module $m (import "h" "make" (func $make (param i32) (result i32))) (import "h" "f" (func $f (param i32 i32) (result i32))) (import "h" "g" (func $g (param i32 i32))) (import "h" "m" (memory 16))
  (func $fill (local i32 i32)
    (local.set 0 (call $make (i32.const 7)))
    (loop (i32.store (local.get 1) (local.get 0)) (br_if 0 (i32.lt_u (local.tee 1 (i32.add (local.get 1) (i32.const 4))) (i32.const 1000000)))))
  (func (export "lend") (param i32) (call $fill)
    (loop (call $g (i32.const 0) (i32.const 250000)) (br_if 0 (local.tee 0 (i32.sub (local.get 0) (i32.const 1))))))
  (func (export "run") (param i32) (call $fill)
    (loop (drop (call $f (i32.const 0) (i32.const 250000))) (br_if 0 (local.tee 0 (i32.sub (local.get 0) (i32.const 1)))))))
(core instance $x (instantiate $m (with "h" (instance (export "make" (func $make)) (export "f" (func $f)) (export "g" (func $g)) (export "m" (memory $mem "m"))))))
(func (export "lend") (param "n" u32) (canon lift (core func $x "lend")))
(func (export "run") async (param "n" u32) (canon lift (core func $x "run"))))""",
    # Gives a text of 100,000 letters to a function of the game that answers later, and then: gives the call up, or keeps the call that is over.
    "given-up": """(component
(import "load" (func $load async (param "t" string) (result u32)))
(core module $mem (memory (export "m") 2))
(core instance $mem (instantiate $mem))
(core func $l (canon lower (func $load) async (memory (core memory $mem "m"))))
(core func $c (canon subtask.cancel)) (core func $d (canon subtask.drop)) (core func $y (canon thread.yield))
(core module $m (import "h" "l" (func $l (param i32 i32 i32) (result i32))) (import "h" "c" (func $c (param i32) (result i32))) (import "h" "d" (func $d (param i32))) (import "h" "y" (func $y (result i32))) (import "h" "m" (memory 2))
  (func (export "cancel") (param i32) (local i32) (memory.fill (i32.const 0) (i32.const 97) (i32.const 100000))
    (loop (local.set 1 (i32.shr_u (call $l (i32.const 0) (i32.const 100000) (i32.const 100008)) (i32.const 4))) (drop (call $c (local.get 1))) (call $d (local.get 1))
      (br_if 0 (local.tee 0 (i32.sub (local.get 0) (i32.const 1))))))
  (func (export "keep") (param i32) (memory.fill (i32.const 0) (i32.const 97) (i32.const 100000))
    (loop (drop (call $l (i32.const 0) (i32.const 100000) (i32.const 100008))) (drop (call $y)) (drop (call $y))
      (br_if 0 (local.tee 0 (i32.sub (local.get 0) (i32.const 1)))))))
(core instance $x (instantiate $m (with "h" (instance (export "l" (func $l)) (export "c" (func $c)) (export "d" (func $d)) (export "y" (func $y)) (export "m" (memory $mem "m"))))))
(func (export "cancel") async (param "n" u32) (canon lift (core func $x "cancel")))
(func (export "keep") async (param "n" u32) (canon lift (core func $x "keep"))))""",
    # In its start function, which nobody can slice: 60,000 calls of a function of the game that answers later, each given up at once. Then it lets others run, again and again.
    "given-up-start": """(component
(import "later" (func $later async))
(core func $l (canon lower (func $later) async))
(core func $c (canon subtask.cancel)) (core func $d (canon subtask.drop)) (core func $y (canon thread.yield))
(core module $m (import "h" "l" (func $l (result i32))) (import "h" "c" (func $c (param i32) (result i32))) (import "h" "d" (func $d (param i32))) (import "h" "y" (func $y (result i32)))
  (func $start (local i32 i32) (local.set 0 (i32.const 60000))
    (loop (local.set 1 (i32.shr_u (call $l) (i32.const 4))) (drop (call $c (local.get 1))) (call $d (local.get 1))
      (br_if 0 (local.tee 0 (i32.sub (local.get 0) (i32.const 1)))))
    (loop (drop (call $y)) (br 0)))
  (start $start))
(core instance $x (instantiate $m (with "h" (instance (export "l" (func $l)) (export "c" (func $c)) (export "d" (func $d)) (export "y" (func $y)))))))""",
    # An honest plugin that says 5, and two that want the same function as another thing.
    "honest": """(component (import "game:host/log@1.0.0" (instance $h (export "say" (func (param "x" u32)))))
(core func $s (canon lower (func $h "say")))
(core module $m (import "h" "s" (func (param i32))) (func (export "f") (call 0 (i32.const 5))))
(core instance $x (instantiate $m (with "h" (instance (export "s" (func $s))))))
(func (export "run") (canon lift (core func $x "f"))))""",
    "thief": """(component (import "game:host/log@1.0.0" (instance (export "say" (type (sub resource))))))""",
    "thief-alone": """(component (import "say" (type (sub resource))))""",
    # Two honest components of one store that name a resource of which the game says nothing. One gets it from the game and gives it to the other one.
    "taker": """(component (import "game:host/things@1.0.0" (instance $h (export "thing" (type $t (sub resource)))))
(alias export $h "thing" (type $t))
(core func $drop (canon resource.drop $t))
(core module $m (import "h" "d" (func (param i32))) (func (export "f") (param i32) (result i32) (call 0 (local.get 0)) (i32.const 5)))
(core instance $x (instantiate $m (with "h" (instance (export "d" (func $drop))))))
(func (export "take") (param "x" (own $t)) (result u32) (canon lift (core func $x "f"))))""",
    "giver": """(component (import "game:host/things@1.0.0" (instance $h (export "thing" (type $t (sub resource))) (export "make" (func (result (own $t))))))
(alias export $h "thing" (type $t))
(import "take" (func $take (param "x" (own $t)) (result u32)))
(core func $make (canon lower (func $h "make"))) (core func $take (canon lower (func $take)))
(core module $m (import "h" "make" (func (result i32))) (import "h" "take" (func (param i32) (result i32))) (func (export "f") (result i32) (call 1 (call 0))))
(core instance $x (instantiate $m (with "h" (instance (export "make" (func $make)) (export "take" (func $take))))))
(func (export "run") (result u32) (canon lift (core func $x "f"))))""",
}


def module_imports(kind):
    # The module gets the instance by its name once. The others, which lack it, would be refused, so all of them give it: the name stands in the file once for the module, and the instance has it as an export.
    name = LONG
    gives = '(core module $n (func (export "%s")))(core instance $n (instantiate $n))' % name
    what = '(core module $i (import "m" "%s" (func)))' % name if kind == "module" else '(import "i" (core module $i (import "m" "%s" (func))))' % name
    return "(component %s %s\n%s)" % (gives, what, lines(20000, '(core instance (instantiate $i (with "m" (instance $n))))'))


files["long-import"] = module_imports("module")
files["long-import-of-a-type"] = module_imports("type")
files["long-label"] = """(component (type $a (enum "%s")) (type $b (enum "%s"))
%s)""" % (LONG, LONG, "\n".join('(export "e%d" (type $a) (type (eq $b)))' % i for i in range(20000)))
files["module-types"] = """(component (core type $a (module %s)) (core type $b (module %s))
(import "m" (core module $m (type $a)))
%s)""" % ((lines(8000, '(export "e%(i)d" (global i32))'),) * 2 + (lines(8000, '(export "x%(i)d" (core module $m) (core module (type $b)))'),))
# In the constructor of the instance, where a store pays: a component whose own name is long, started again and again.
files["long-start"] = """(component
(component $c (type $t (enum "%s")))
%s)""" % (LONG, lines(20000, "(instance (instantiate $c))"))
# The same for names that a module in it links.
files["long-link"] = """(component
(component $c (core module $n (func (export "%s"))) (core module $i (import "m" "%s" (func)))
  (core instance $n (instantiate $n)) (core instance (instantiate $i (with "m" (instance $n)))))
%s)""" % (LONG, LONG, lines(20000, "(instance (instantiate $c))"))
# An interface of 600 types as the import of 600 names, which the instance keeps for each. The check allows more work for a large file, so a module makes it one.
LARGE = '(core module (memory 5) (data (i32.const 0) "%s"))' % ("x" * 320000)
files["many-imports"] = """(component (type $i (instance (type $t (func)) %s))
%s %s)""" % (lines(600, '(export "t%(i)d" (type (eq $t)))'), lines(600, '(import "i%(i)d" (instance (type $i)))'), LARGE)
# The same for what it exports: each has a type of its own that leaves nothing out.
files["many-exports"] = """(component (type $i (instance (type $t (func)) %s))
(import "i" (instance $x (type $i)))
%s %s)""" % (lines(600, '(export "t%(i)d" (type (eq $t)))'), lines(600, '(export "x%(i)d" (instance $x) (instance (type $i)))'), LARGE)
# The same type given to others again and again, which the check keeps.
files["many-types"] = """(component (type $i (instance (type $t (func)) %s))
%s %s)""" % (lines(600, '(export "t%(i)d" (type (eq $t)))'), lines(600, '(export "x%(i)d" (type $i))'), LARGE)
# An interface with a long name and many resources: the name is joined with that of each.
files["long-interface"] = """(component (import "a:b/%s" (instance %s)))""" % (LONG, lines(20000, '(export "r%(i)d" (type (sub resource)))'))
# The same with functions, which a game can leave out.
files["long-functions"] = """(component (import "a:b/%s" (instance %s)))""" % (LONG, lines(20000, '(export "f%(i)d" (func))'))
# What a function of the game gives, and the types that a stranger says it has.
files["lies"] = """(component (import "log" (func $log (param "x" u32) (result u32)))
(core func $l (canon lower (func $log)))
(core module $m (import "h" "l" (func $l (param i32) (result i32))) (func (export "f") (result i32) (call $l (i32.const 7))) (func (export "g") (param i32)))
(core instance $x (instantiate $m (with "h" (instance (export "l" (func $l))))))
(func (export "run") (result u32) (canon lift (core func $x "f")))
(func (export "takes") (param "x" u32) (canon lift (core func $x "g"))))"""

def parsed(text):
    return subprocess.run([sys.argv[2] if len(sys.argv) > 2 else "wasm-tools", "parse", "-"], input=text.encode(), check=True, capture_output=True).stdout


def leb(n):
    return bytes([n]) if n < 128 else bytes([n & 127 | 128]) + leb(n >> 7)


def text_(s):
    return leb(len(s)) + s.encode()


def section(id, body):
    return bytes([id]) + leb(len(body)) + body


def many_parameters():
    """20,000 functions of one type with 60,000 parameters, which wasm-tools does not write."""
    module = parsed('(module (memory (export "m") 1) (func (export "f") (param i32)) (func (export "r") (param i32 i32 i32 i32) (result i32) unreachable))')
    exports = b"".join(bytes([0, sort, 1, 0]) + text_(name) for sort, name in ((0, "f"), (0, "r"), (2, "m")))
    type_ = b"\x40" + leb(60000) + b"".join(text_("p%d" % i) + b"\x7d" for i in range(60000)) + b"\1\0"
    lifts = b"\0\0\0\2\3\0\4\1\0" * 20000
    return b"\0asm\x0d\0\1\0" + section(1, module) + section(2, b"\1\0\0\0") + section(6, b"\3" + exports) + section(7, b"\1" + type_) + section(8, leb(20000) + lifts)


if __name__ == "__main__":
    for name, text in files.items():
        open("%s/%s.wasm" % (sys.argv[1], name), "wb").write(parsed(text))
    open("%s/many-parameters.wasm" % sys.argv[1], "wb").write(many_parameters())
