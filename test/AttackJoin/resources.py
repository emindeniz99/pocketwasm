#!/usr/bin/env python3
"""resources.py OUT SEED COUNT: components that pass handles of a resource to each other and lie about them. Owner has the resource, User gives commands with handles that are right or wrong, Third borrows what is not its own, and Note is what a
destructor, a function that gives memory and a post-return may call. go() gives a sum over all that anybody saw. OUT/NAME.wasm, for compare.py."""
import os, random, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
out, seed, count = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]); os.makedirs(out, exist_ok=True)

def one(k):
    r = random.Random(seed * 100003 + k)
    dtor = r.choice(["quiet"] * 4 + ["none", "note", "note", "child", "child", "trap", "new"])
    post = r.choice(["", "", "quiet", "note"]); third = r.choice(["drops"] * 5 + ["forgets", "drops twice", "sees and drops", "drops and sees"])
    see = r.choice(["rep"] * 4 + ["note", "back into the user"]) ; see = "rep" if see[0] == "b" else see
    # The program keeps each handle where it was told it, as real ones do: the numbers themselves are the business of whoever gives them, so none is in the sum. Wrong ones are numbers, or handles that are gone.
    user, owner, gone, wrong, slot = [], [], [], r.choice([0, 0, 0.03, 0.2]), [800]
    def load(x): return "(i32.load (i32.const %d))" % x
    def h(t=user): return load(r.choice(t)) if t and r.random() >= wrong else load(r.choice(gone)) if gone and r.random() < 0.5 else "(i32.const %d)" % r.choice([0, 100000, -1, 1 << 30])
    def new(t): slot[0] += 4; t.append(slot[0]); return "(i32.store (i32.const %d) " % slot[0]
    def moved(text, t=user):
        x = int(text.split()[-1].strip(")"))
        if x in t: t.remove(x); gone.append(x)
    commands = []; add = commands.append
    for _ in range(r.randint(3, 24)):
        c = r.choice(["make"] * 5 + ["see", "take", "take", "drop", "two", "own and borrow", "list", "option", "third", "third", "children", "sum"] + ["back"] * (2 if owner else 0))
        if not user and c not in ("back", "children", "sum") and wrong < 0.1: c = "make"
        if c == "make": rep = r.choice([r.randrange(1000), 500]); add(new(user) + "(call $make (i32.const %d)))" % rep)
        elif c == "see": add("(call $mix (call $see %s))" % h())
        elif c == "take": i = h(); moved(i); add(new(owner) + "(call $take %s)) (if (i32.load (i32.const %d)) (then (call $mix (i32.const 17))))" % (i, slot[0]))
        elif c == "drop": i = h(); moved(i); add("(call $drop %s) (call $mix (i32.const 7))" % i)
        elif c == "back": i = h(owner); moved(i, owner); add("(if %s (then " % i + new(user) + "(call $back %s)) (call $mix (i32.const 19))))" % i); user.pop() if r.random() < 0.5 else 0
        elif c == "two": add("(call $mix (call $two %s %s))" % (h(), h()))
        elif c == "own and borrow": i = h(); j = h() if len(user) < 2 or r.random() < wrong else r.choice([load(x) for x in user if load(x) != i] or [h()]); moved(i); add("(call $mix (call $mixed %s %s))" % (i, j))
        elif c == "list":
            n = min(r.choice([0, 1, 2, 2]), len(user)); all = [load(x) for x in r.sample(user, n)] if r.random() >= wrong else [h() for _ in range(n)]; [moved(i) for i in all]
            add("".join("(i32.store (i32.const %d) %s) " % (64 + 4 * x, i) for x, i in enumerate(all)) + "(call $mix (call $list (i32.const 64) (i32.const %d)))" % n)
        elif c == "option":
            i, is_there = h(), r.choice([0, 1, 1]); add("(call $mix (call $option (i32.const %d) %s))" % (is_there if r.random() >= wrong / 2 else 2, i))
            if is_there: moved(i)
        elif c == "third": add("(call $mix (call $look %s))" % h())
        elif c == "children": add("(call $mix (call $child))")
        else: add("(call $mix (call $sum))")
    note = lambda x: "(call $note (i32.const %d))" % x
    does = {"quiet": "", "none": "", "note": note(11), "child": "(if (i32.load (i32.const 512)) (then (call $drop-child (i32.load (i32.const 512))) (i32.store (i32.const 512) (i32.const 0))))", "trap": "(if (i32.eq (local.get 0) (i32.const 500)) (then unreachable))", "new": "(i32.store (i32.const 516) (i32.const 1))"}[dtor]
    looks = {"drops": "(call $drop (local.get 0)) (i32.const 1)", "forgets": "(i32.const 2)", "drops twice": "(call $drop (local.get 0)) (call $drop (local.get 0)) (i32.const 3)", "sees and drops": "(call $see (local.get 0)) (call $drop (local.get 0))", "drops and sees": "(call $drop (local.get 0)) (call $see (local.get 0))"}[third]
    text = f'''(component
  (component $Note
    (core module $M (memory (export "m") 1) (global $s (mut i32) (i32.const 0)) (func (export "note") (param i32) (global.set $s (i32.add (i32.mul (global.get $s) (i32.const 31)) (local.get 0)))) (func (export "sum") (result i32) (global.get $s))
      (func (export "d") (param i32) (global.set $s (i32.add (i32.mul (global.get $s) (i32.const 37)) (local.get 0)))))
    (core instance $i (instantiate $M)) (type $C' (resource (rep i32) (dtor (func $i "d")))) (export $C "c" (type $C'))
    (core func $new (canon resource.new $C')) (core module $N (import "" "new" (func (param i32) (result i32))) (func (export "child") (result i32) (call 0 (i32.const 77)))) (core instance $n (instantiate $N (with "" (instance (export "new" (func $new))))))
    (func (export "note") (param "x" u32) (canon lift (core func $i "note"))) (func (export "sum") (result u32) (canon lift (core func $i "sum"))) (func (export "child") (result (own $C)) (canon lift (core func $n "child"))))
  (instance $note (instantiate $Note)) (alias export $note "c" (type $C))
  (component $Owner
    (import "c" (type $C (sub resource))) (import "n" (instance $n (export "note" (func (param "x" u32))) (export "child" (func (result (own $C))))))
    (core func $note (canon lower (func $n "note"))) (core func $child (canon lower (func $n "child"))) (core func $drop-child (canon resource.drop $C))
    (core module $D (import "" "note" (func $note (param i32))) (import "" "drop-child" (func $drop-child (param i32))) (memory (export "m") 1) (global $at (mut i32) (i32.const 1024)) (global $seen (export "seen") (mut i32) (i32.const 0))
      (func (export "d") (param i32) (global.set $seen (i32.add (i32.mul (global.get $seen) (i32.const 41)) (local.get 0))) {does})
      (func (export "r") (param i32 i32 i32 i32) (result i32) (local i32) (local.set 4 (i32.and (i32.add (global.get $at) (i32.const 7)) (i32.const -8))) (global.set $at (i32.add (local.get 4) (local.get 3))) (local.get 4)))
    (core instance $d (instantiate $D (with "" (instance (export "note" (func $note)) (export "drop-child" (func $drop-child))))))
    (type $R' (resource (rep i32){'' if dtor == 'none' else ' (dtor (func $d "d"))'})) (export $R "r" (type $R'))
    (core func $new (canon resource.new $R')) (core func $rep (canon resource.rep $R')) (core func $drop (canon resource.drop $R'))
    (core module $M (import "" "new" (func $new (param i32) (result i32))) (import "" "rep" (func $rep (param i32) (result i32))) (import "" "drop" (func $drop (param i32))) (import "" "note" (func $note (param i32))) (import "" "child" (func $child (result i32))) (import "" "m" (memory 1)) (import "" "seen" (global $seen (mut i32)))
      (func (export "make") (param i32) (result i32) (call $new (local.get 0)))
      (func (export "see") (param i32) (result i32) {note(5) if see == "note" else ""} (local.get 0))
      (func (export "take") (param i32) (result i32) (if (result i32) (i32.and (call $rep (local.get 0)) (i32.const 1)) (then (call $drop (local.get 0)) (i32.const 0)) (else (local.get 0))))
      (func (export "back") (param i32) (result i32) (local.get 0))
      (func (export "two") (param i32 i32) (result i32) (i32.sub (local.get 0) (local.get 1)))
      (func (export "mixed") (param i32 i32) (result i32) (i32.sub (call $rep (local.get 0)) (local.get 1)))
      (func (export "list") (param i32 i32) (result i32) (local i32) (loop $l (if (local.get 1) (then (local.set 2 (i32.add (i32.mul (local.get 2) (i32.const 3)) (call $rep (i32.load (local.get 0))))) (local.set 0 (i32.add (local.get 0) (i32.const 4))) (local.set 1 (i32.sub (local.get 1) (i32.const 1))) (br $l)))) (local.get 2))
      (func (export "option") (param i32 i32) (result i32) (if (result i32) (local.get 0) (then (call $rep (local.get 1))) (else (i32.const -5))))
      (func (export "child") (result i32) (i32.store (i32.const 512) (call $child)) (i32.const 23))
      (func (export "post") (param i32) {note(13) if post == "note" else ""} (global.set $seen (i32.add (global.get $seen) (i32.const 1))))
      (func (export "sum") (result i32) (i32.add (global.get $seen) (i32.load (i32.const 516)))))
    (core instance $i (instantiate $M (with "" (instance (export "new" (func $new)) (export "rep" (func $rep)) (export "drop" (func $drop)) (export "note" (func $note)) (export "child" (func $child)) (export "m" (memory $d "m")) (export "seen" (global $d "seen"))))))
    (func (export "make") (param "x" u32) (result (own $R)) (canon lift (core func $i "make") {'(post-return (func $i "post"))' if post else ''}))
    (func (export "see") (param "h" (borrow $R)) (result u32) (canon lift (core func $i "see")))
    (func (export "take") (param "h" (own $R)) (result u32) (canon lift (core func $i "take") {'(post-return (func $i "post"))' if post else ''}))
    (func (export "back") (param "x" u32) (result (own $R)) (canon lift (core func $i "back")))
    (func (export "two") (param "a" (borrow $R)) (param "b" (borrow $R)) (result s32) (canon lift (core func $i "two")))
    (func (export "mixed") (param "a" (own $R)) (param "b" (borrow $R)) (result s32) (canon lift (core func $i "mixed")))
    (func (export "list") (param "a" (list (own $R))) (result u32) (canon lift (core func $i "list") (memory (core memory $d "m")) (realloc (func $d "r"))))
    (func (export "option") (param "a" (option (own $R))) (result u32) (canon lift (core func $i "option")))
    (func (export "child") (result u32) (canon lift (core func $i "child"))) (func (export "sum") (result u32) (canon lift (core func $i "sum"))))
  (instance $o (instantiate $Owner (with "c" (type $C)) (with "n" (instance $note)))) (alias export $o "r" (type $R))
  (component $Third
    (import "r" (type $R (sub resource))) (import "see" (func $see (param "h" (borrow $R)) (result u32)))
    (core func $see (canon lower (func $see))) (core func $drop (canon resource.drop $R))
    (core module $M (import "" "see" (func $see (param i32) (result i32))) (import "" "drop" (func $drop (param i32))) (func (export "look") (param i32) (result i32) {looks}))
    (core instance $i (instantiate $M (with "" (instance (export "see" (func $see)) (export "drop" (func $drop))))))
    (func (export "look") (param "h" (borrow $R)) (result u32) (canon lift (core func $i "look"))))
  (instance $third (instantiate $Third (with "r" (type $R)) (with "see" (func $o "see"))))
  (component $User
    (import "r" (type $R (sub resource)))
    (import "o" (instance $o (export "make" (func (param "x" u32) (result (own $R)))) (export "see" (func (param "h" (borrow $R)) (result u32))) (export "take" (func (param "h" (own $R)) (result u32))) (export "back" (func (param "x" u32) (result (own $R)))) (export "two" (func (param "a" (borrow $R)) (param "b" (borrow $R)) (result s32)))
      (export "mixed" (func (param "a" (own $R)) (param "b" (borrow $R)) (result s32))) (export "list" (func (param "a" (list (own $R))) (result u32))) (export "option" (func (param "a" (option (own $R))) (result u32))) (export "child" (func (result u32))) (export "sum" (func (result u32)))))
    (import "look" (func $look (param "h" (borrow $R)) (result u32))) (import "total" (func $total (result u32)))
    (core module $Mem (memory (export "m") 1)) (core instance $mem (instantiate $Mem))
    {" ".join('(core func $%s (canon lower (func $o "%s")))' % (n, n) for n in ["make", "see", "take", "back", "two", "mixed", "option", "child", "sum"])} (core func $list (canon lower (func $o "list") (memory (core memory $mem "m"))))
    (core func $look (canon lower (func $look))) (core func $total (canon lower (func $total))) (core func $drop (canon resource.drop $R))
    (core module $M (import "" "m" (memory 1)) {" ".join('(import "" "%s" (func $%s%s%s))' % (n, n, " (param%s)" % (" i32" * t) if t else "", " (result i32)" if g else "") for n, t, g in [("make", 1, 1), ("see", 1, 1), ("take", 1, 1), ("back", 1, 1), ("two", 2, 1), ("mixed", 2, 1), ("option", 2, 1), ("list", 2, 1), ("child", 0, 1), ("sum", 0, 1), ("look", 1, 1), ("total", 0, 1), ("drop", 1, 0)])}
      (global $s (mut i32) (i32.const 1)) (func $mix (param i32) (global.set $s (i32.add (i32.mul (global.get $s) (i32.const 31)) (local.get 0))))
      (func (export "go") (result i32) {" ".join(commands)} (call $mix (call $sum)) (call $mix (call $total)) (global.get $s)))
    (core instance $i (instantiate $M (with "" (instance (export "m" (memory $mem "m")) {" ".join('(export "%s" (func $%s))' % (n, n) for n in ["make", "see", "take", "back", "two", "mixed", "option", "list", "child", "sum", "look", "total", "drop"])}))))
    (func (export "go") (result u32) (canon lift (core func $i "go"))))
  (instance $u (instantiate $User (with "r" (type $R)) (with "o" (instance $o)) (with "look" (func $third "look")) (with "total" (func $note "sum"))))
  (export "go" (func $u "go")))'''
    name = os.path.join(out, "r%d_%05d_%s_%s_%s" % (seed, k, dtor, third.replace(" ", "-"), post or "nopost")); open(name + ".wat", "w").write(text)
    p = subprocess.run(["wasm-tools", "parse", name + ".wat", "-o", name + ".wasm"], capture_output=True, text=True, env=dict(os.environ, WAST_STRICT_COMPONENT_INDICES="0")); return p.stderr[:600] if p.returncode else ""
with ThreadPoolExecutor(4) as pool: bad = [b for b in pool.map(one, range(count)) if b]
print("%d components, %d of them no text that wasm-tools reads%s" % (count, len(bad), ": " + bad[0] if bad else "")); sys.exit(1 if bad else 0)
