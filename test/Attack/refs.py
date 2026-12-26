"""refs.py COUNT SEED FOLDER: modules that call through references of a type, also as tail calls, and that fill arrays and tables from segments of elements. The other makers hardly ever do that (see reached.py). Gives a line in base64 for each, for smith.mjs and referee/."""
import base64, os, random, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
count, seed, folder = int(sys.argv[1]), int(sys.argv[2]), sys.argv[3]
NUMBERS = ["i32", "i64", "f32", "f64", "v128"]


def module(number):
    r = random.Random(seed * 1000003 + number)
    some = lambda a, b: r.randrange(a, b + 1)
    kinds = some(2, 4)
    # The types of functions: each may be a subtype of the one before, which has the same parameters and results.
    signatures, parent = [], []
    for k in range(kinds):
        if k and r.random() < .4:
            signatures.append(signatures[k - 1]); parent.append(k - 1)
        else:
            signatures.append(([r.choice(NUMBERS + ["anyref", "funcref", "(ref null $t%d)" % r.randrange(kinds)]) for _ in range(some(0, 4))], [r.choice(NUMBERS + ["anyref", "funcref"]) for _ in range(some(0, 3))])); parent.append(None)
    functions = [k for k in range(kinds) for _ in range(some(1, 3))]
    r.shuffle(functions)
    for k in range(kinds):
        if k not in functions: functions.append(k)
    of = lambda k: [i for i, f in enumerate(functions) if is_a(f, k)]
    def is_a(f, k):
        while f is not None:
            if f == k: return True
            f = parent[f]
        return False
    wide = [r.random() < .3 for _ in range(3)]
    size = [some(1, 12) for _ in range(3)]
    typed = r.randrange(kinds)
    tables = ["funcref", "(ref null $t%d)" % typed, "anyref"]
    arrays = {"$af": "funcref", "$at": "(ref null $t%d)" % typed, "$aa": "anyref", "$ai": "i31ref"}
    out = ["(module (rec"]
    for k, (takes, gives) in enumerate(signatures):
        out.append("(type $t%d (sub %s (func (param %s) (result %s))))" % (k, "" if parent[k] is None else "$t%d" % parent[k], " ".join(takes), " ".join(gives)))
    out.append("(type $s (struct (field (mut (ref null $t%d))) (field (mut i32)))) (type $p (struct (field i32)))" % typed)
    for a, t in arrays.items(): out.append("(type %s (array (mut %s)))" % (a, t))
    out.append(") (tag $e (param i32))")
    for i, t in enumerate(tables): out.append("(table $b%d (export \"b%d\") %s %d %d %s)" % (i, i, "i64" if wide[i] else "", size[i], size[i] + 8, t))
    out.append('(global $acc (export "acc") (mut i32) (i32.const 0)) (global $left (mut i32) (i32.const 0)) (global $deep (mut i32) (i32.const 0)) (global $q (mut (ref null $t%d)) (ref.null $t%d))' % (typed, typed))
    def element(t):
        if t == "funcref": return r.choice(["(ref.null func)", "(ref.func $f%d)" % r.randrange(len(functions))])
        if t == "anyref": return r.choice(["(ref.null any)", "(ref.i31 (i32.const %d))" % some(-9, 9), "(struct.new $p (i32.const %d))" % some(0, 99)])
        if t == "i31ref": return r.choice(["(ref.null i31)", "(ref.i31 (i32.const %d))" % some(-(1 << 30), (1 << 30) - 1)])
        return "(ref.null $t%d)" % typed if r.random() < .15 else "(ref.func $f%d)" % r.choice(of(typed))
    segments = []
    for t in arrays.values():
        for _ in range(some(1, 2)):
            n = some(3, 9); segments.append((t, n))
            out.append("(elem $g%d %s %s)" % (len(segments) - 1, t, " ".join("(item %s)" % element(t) for _ in range(n))))
    for i, t in enumerate(tables):
        n = size[i] if r.random() < .7 else some(0, size[i])
        out.append("(elem (table $b%d) (%s.const %d) %s %s)" % (i, "i64" if wide[i] else "i32", some(0, size[i] - n), t, " ".join("(item %s)" % element(t) for _ in range(n))))
    # Every function may be named by ref.func.
    out.append("(elem declare func %s)" % " ".join("$f%d" % i for i in range(len(functions))))
    out.append("(func $note (param i32) (global.set $acc (i32.add (i32.mul (global.get $acc) (i32.const 31)) (local.get 0))))")
    out.append("(func $go (result i32) (global.set $left (i32.sub (global.get $left) (i32.const 1))) (i32.gt_s (global.get $left) (i32.const 0)))")

    def zero(t):
        return "(v128.const i64x2 0 0)" if t == "v128" else "(%s.const 0)" % t if t in NUMBERS else "(ref.null any)" if t == "anyref" else "(ref.null func)" if t == "funcref" else "(ref.null %s)" % t[10:-1]

    def body(gives, own):
        """The instructions of a function with these results, or those of one that shows what happened. own: its variables, by type."""
        def variable(t): return r.choice(own[t]) if own.get(t) else None
        def index(n):
            return "(i32.const %d)" % (some(0, max(n - 1, 0)) if r.random() < .997 else r.choice([n, n + 1, -1, 1 << 30]))
        def place(b): return "(i64.extend_i32_%s %s)" % (r.choice("su"), index(size[b])) if wide[b] else index(size[b])
        def array(a, d):
            if d > 0 and r.random() < .7:
                k = r.random()
                if k < .5:
                    fit = [j for j, (t, _) in enumerate(segments) if t == arrays[a]]
                    j = r.choice(fit); n = segments[j][1]; begin = some(0, n - 3)
                    return "(array.new_elem %s $g%d (i32.const %d) (i32.const %d))" % (a, j, begin, some(3, n - begin) if r.random() < .995 else n + 1)
                if k < .75: return "(array.new_fixed %s 3 %s %s %s)" % (a, *(value(arrays[a], d - 1) for _ in range(3)))
                return "(array.new %s %s (i32.const %d))" % (a, value(arrays[a], d - 1), some(3, 9))
            return "(local.get %s)" % {"$af": "$xf", "$at": "$xt", "$aa": "$xa", "$ai": "$xi"}[a]
        def call(k, d, tail, after, never):
            """Calls a function of type k in one of the ways there are, then runs after; or runs never, where the reference is null or of another type. Rarely it looks at nothing before."""
            takes = " ".join(value(t, d - 1) for t in signatures[k][0])
            ret = "return_" if tail else ""
            way = r.random()
            if way < .7: return "(local.set $c%d %s) (if (ref.is_null (local.get $c%d)) (then %s) (else (%scall_ref $t%d %s (local.get $c%d)) %s))" % (k, value("(ref null $t%d)" % k, d - 1, True), k, never, ret, k, takes, k, after) if r.random() < .99 else "(%scall_ref $t%d %s %s) %s" % (ret, k, takes, value("(ref null $t%d)" % k, d - 1), after)
            if way < .9:
                b = r.randrange(2); at = place(b)
                inner = "(%scall_indirect $b%d (type $t%d) %s %s) %s" % (ret, b, k, takes, at, after)
                return "(if (ref.test (ref $t%d) (table.get $b%d %s)) (then %s) (else %s))" % (k, b, at, inner, never) if r.random() < .99 else inner
            return "(%scall $f%d %s) %s" % (ret, r.choice(of(k)), takes, after)
        def value(t, d, full=False):
            """An expression of type t. full: rather not null."""
            x = variable(t)
            k = r.random()
            if t in NUMBERS:
                if d <= 0 or k < .4: return "(local.get %s)" % x if x and r.random() < .7 else "(v128.const i32x4 %d %d %d %d)" % tuple(some(-99, 99) for _ in range(4)) if t == "v128" else "(%s.const %d)" % (t, some(-1000, 1000))
                if t == "i32":
                    return r.choice([lambda: "(i32.add %s %s)" % (value(t, d - 1), value(t, d - 1)), lambda: "(ref.is_null %s)" % value(r.choice(["anyref", "funcref", "(ref null $t%d)" % r.randrange(kinds)]), d - 1),
                        lambda: "(ref.test (ref %s$t%d) %s)" % (r.choice(["", "null "]), r.randrange(kinds), value("funcref", d - 1)), lambda: "(array.len %s)" % array(r.choice(list(arrays)), d - 1),
                        lambda: "(i32.wrap_i64 %s)" % value("i64", d - 1), lambda: "(i32x4.extract_lane %d %s)" % (some(0, 3), value("v128", d - 1)), lambda: "(global.get $acc)"])()
                return {"i64": "(i64.extend_i32_s %s)", "f32": "(f32.convert_i32_s %s)", "f64": "(f64.convert_i32_u %s)", "v128": "(i32x4.splat %s)"}[t] % value("i32", d - 1)
            if d <= 0 or k < .3:
                if x and r.random() < .5: return "(local.get %s)" % x
                if t in ("anyref", "i31ref"): return "(ref.i31 %s)" % value("i32", 0)
                if t == "funcref": return "(ref.func $f%d)" % r.randrange(len(functions))
                return zero(t) if not full and r.random() < .3 or r.random() < .02 else "(ref.func $f%d)" % r.choice(of(int(t[12:-1])))
            if t == "anyref": return r.choice([lambda: "(array.get $aa %s %s)" % (array("$aa", d - 1), index(3)), lambda: "(table.get $b2 %s)" % place(2), lambda: "(struct.new $p %s)" % value("i32", d - 1), lambda: array(r.choice(list(arrays)), d), lambda: "(array.get $ai %s %s)" % (array("$ai", d - 1), index(3))])()
            if t == "funcref": return r.choice([lambda: "(array.get $af %s %s)" % (array("$af", d - 1), index(3)), lambda: "(table.get $b0 %s)" % place(0), lambda: value("(ref null $t%d)" % r.randrange(kinds), d - 1)])()
            if t == "i31ref": return "(ref.i31 %s)" % value("i32", d - 1) if k < .7 else "(array.get $ai %s %s)" % (array("$ai", d - 1), index(3))
            n = int(t[12:-1]); ways = [lambda: "(ref.cast (ref null $t%d) %s)" % (n, value("funcref", d - 1)) if r.random() < .02 else value(t, 0, full), lambda: "(select (result %s) %s %s %s)" % (t, value(t, d - 1, full), value(t, d - 1, full), value("i32", d - 1))]
            if is_a(typed, n): ways += [lambda: "(table.get $b1 %s)" % place(1), lambda: "(array.get $at %s %s)" % (array("$at", d - 1), index(3)), lambda: "(global.get $q)", lambda: "(struct.get $s 0 (local.get $o))"]
            return r.choice(ways)()
        def note(t, x):
            return "(call $note %s)" % {"i32": x, "i64": "(i32.wrap_i64 (i64.xor %s (i64.const 0x123400005678)))" % x, "f32": "(i32.reinterpret_f32 %s)" % x, "f64": "(i32.wrap_i64 (i64.shr_u (i64.reinterpret_f64 %s) (i64.const 32)))" % x, "v128": "(i32x4.extract_lane 1 %s)" % x}.get(t, "(ref.is_null %s)" % x)
        def take(k, d):
            """A call that comes back, with what it gives written down."""
            gives = signatures[k][1]
            inner = "(global.set $deep (i32.add (global.get $deep) (i32.const 1))) %s (global.set $deep (i32.sub (global.get $deep) (i32.const 1)))" % call(k, d, False, " ".join(note(t, "") for t in reversed(gives)), "(call $note (i32.const 77))")
            if r.random() < .25: inner = "(block $h (result i32) (try_table (catch $e $h) %s) (i32.const 5)) (call $note)" % inner
            return "(if (i32.lt_u (global.get $deep) (i32.const 12)) (then %s))" % inner
        def one(d):
            k = r.random()
            if k < .35: return take(r.randrange(kinds), d)
            if k < .45: return "(local.set %s %s)" % (lambda a: ({"$af": "$xf", "$at": "$xt", "$aa": "$xa", "$ai": "$xi"}[a], array(a, d)))(r.choice(list(arrays)))
            if k < .6:
                j = r.randrange(len(segments)); a = [x for x in arrays if arrays[x] == segments[j][0]][0]; n = segments[j][1]; begin = some(0, n)
                # Beyond the end of only one of the two: V8 looks at the segment first, the standard and the core at the array.
                to, begin, n = r.choices([(some(0, 1), begin, some(0, min(2, n - begin))), (0, n, 1), (10, 0, 0)], [98, 1, 1])[0]
                return "(array.init_elem %s $g%d %s (i32.const %d) (i32.const %d) (i32.const %d))" % (a, j, array(a, 1), to, begin, n)
            if k < .65: return "(elem.drop $g%d)" % r.randrange(len(segments)) if r.random() < .02 else "(call $note (table.size $b0))" if not wide[0] else "(call $note (i32.wrap_i64 (table.size $b0)))"
            if k < .72:
                b = r.randrange(3); return "(table.set $b%d %s %s)" % (b, place(b), value(tables[b], d - 1))
            if k < .77:
                b = r.randrange(3); fit = [j for j, (t, _) in enumerate(segments) if t == tables[b] or b == 2 and t == "i31ref" or b == 0 and t.startswith("(")]; j = r.choice(fit); n = segments[j][1]
                return "(table.init $b%d $g%d %s (i32.const 0) (i32.const %d))" % (b, j, "(i64.const 0)" if wide[b] else "(i32.const 0)", min(n, size[b]))
            if k < .81:
                b = r.randrange(3); c = "i64" if wide[b] else "i32"
                return r.choice(["(drop (table.grow $b%d %s (%s.const %d)))" % (b, value(tables[b], 1), c, some(0, 3)), "(table.fill $b%d (%s.const 0) %s (%s.const %d))" % (b, c, value(tables[b], 1), c, size[b] // 2), "(table.copy $b%d $b%d (%s.const 0) (%s.const %d) (%s.const %d))" % (b, b, c, c, size[b] // 2, c, size[b] // 2)])
            if k < .85: return "(global.set $q %s)" % value("(ref null $t%d)" % typed, d)
            if k < .89: return "(struct.set $s 0 (local.get $o) %s)" % value("(ref null $t%d)" % typed, d)
            if k < .93:
                a = r.choice(list(arrays)); return "(array.set %s %s %s %s)" % (a, array(a, d - 1), index(3), value(arrays[a], d - 1))
            if k < .96: return "(if %s (then %s) (else %s))" % (value("i32", d), one(d - 1), one(d - 1))
            if k < .963: return "(throw $e %s)" % value("i32", 1)
            t = r.choice(list(own)); return "(local.set %s %s)" % (r.choice(own[t]), value(t, d))
        text = " ".join(one(3) for _ in range(some(2, 6)))
        if gives is None: return text
        same = [k for k in range(kinds) if signatures[k][1] == gives]
        # The end: most functions leave with a tail call.
        end = "(if (i32.gt_s (global.get $left) (i32.const 0)) (then %s))" % call(r.choice(same), 2, True, "", "") if same and r.random() < .8 else ""
        return text + end + " ".join(value(t, 2) for t in gives)

    def local(own):
        return " ".join("(local $c%d (ref null $t%d))" % (k, k) for k in range(kinds)) + " ".join("(local %s %s)" % (n, t) for t, ns in own.items() for n in ns if n.startswith("$v")) + "(local $xf (ref null $af)) (local $xt (ref null $at)) (local $xa (ref null $aa)) (local $xi (ref null $ai)) (local $o (ref null $s))" \
            + "(local.set $xf (array.new $af (ref.null func) (i32.const 4))) (local.set $xt (array.new $at (ref.null $t%d) (i32.const 4))) (local.set $xa (array.new $aa (ref.null any) (i32.const 4))) (local.set $xi (array.new $ai (ref.null i31) (i32.const 4))) (local.set $o (struct.new $s (ref.func $f%d) (i32.const 7)))" % (typed, r.choice(of(typed)))
    for i, k in enumerate(functions):
        takes, gives = signatures[k]
        own = {}
        for j, t in enumerate(takes): own.setdefault(t, []).append("$p%d" % j)
        for j in range(some(0, 3)): own.setdefault(r.choice(["i32", "i64", "anyref", "funcref", "(ref null $t%d)" % r.randrange(kinds)]), []).append("$v%d" % j)
        own = own or {"i32": ["$v0"]}
        out.append("(func $f%d (type $t%d) %s %s %s %s (if (i32.eqz (call $go)) (then (return %s))) %s)" % (i, k, " ".join("(param $p%d %s)" % x for x in enumerate(takes)), " ".join("(result %s)" % t for t in gives), local(own),
            " ".join("(call $note (local.get $p%d))" % j for j, t in enumerate(takes) if t == "i32"), " ".join(zero(t) for t in gives), body(gives, own)))
    for i in range(12):
        own = {"i32": ["$p0", "$p1"], "funcref": ["$v0"], "(ref null $t%d)" % typed: ["$v1"]}
        out.append('(func (export "f%d") (param $p0 i32) (param $p1 i32) (result i32) %s (global.set $acc (i32.const 0)) (global.set $deep (i32.const 0)) (global.set $left (i32.const %d)) %s (global.get $acc))' % (i, local(own), r.choice([30, 300, 3000]), body(None, own)))
    file = os.path.join(folder, "refs%d.wasm" % number)
    p = subprocess.run(["wasm-tools", "parse", "-", "-o", file], input="\n".join(out) + ")", text=True, capture_output=True)
    if p.returncode: sys.exit(p.stderr[:600])
    return base64.b64encode(open(file, "rb").read()).decode()


with ThreadPoolExecutor(3) as pool:
    for line in pool.map(module, range(count)): print(line, "", ";".join(["ii:i"] * 12), sep="\t")
