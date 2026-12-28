"""The functions of cells.py. Each constant in them is unknown, and so is each offset.

all(): each instruction with each kind of operand; each instruction that a cell can hold, before each one that can take it, in each place where the compiler looks at the one before; chains of questions; jumps of all kinds.
random_one(): functions of some instructions with blocks, loops and calls, by a number."""
import random
import z3
from machine import FIRST_LOAD, FIRST_STORE, Shape
from standard import BITS, F32, F64, I32, I64, OPS

# The variables of every function here.
PARAMS = [I32, I32, I64, I64, F32, F64]
FIRST = {I32: 0, I64: 2, F32: 4, F64: 5}
GLOBALS = [I32, I64, I32, (I32, 0x12345678)]
HOSTS = [([I32, I32], [I32]), ([I64], []), ([], [I32])]
I = 0x45, 0x6A  # eqz, add


class Names:
    def __init__(self):
        self.n = 0

    def __call__(self, t):
        self.n += 1
        return z3.BitVec("%s%d" % ({I32: "i", I64: "l", F32: "f", F64: "d"}[t], self.n), BITS[t])


def show(shape):
    def one(x):
        op, *a = x
        if op == "const":
            return "%s" % a[1]
        if op in ("block", "loop", "if"):
            return "%s%s{ %s }" % (op, a[0] or "", " } else { ".join(" ".join(map(one, b)) for b in a[1:]))
        if isinstance(op, str):
            return op + "".join(" %s" % b for b in a)
        return (OPS[op][0] + "." + OPS[op][1][0] if op in OPS else "%s%s+%s" % ("load" if op in FIRST_LOAD else "store", {**FIRST_LOAD, **FIRST_STORE}[op], a[0]))
    return "%s%s%s" % (" ".join(map(one, shape.body)), " far" if shape.more else "", " distant" if shape.distant else "")


def shape(results, body, name, **more):
    return Shape(PARAMS, results, body, GLOBALS, HOSTS, name=name, **more)


def makers(c):
    """What the compiler can take into the next instruction, and what looks like it: (name, type of the result, instructions)."""
    x, y, p, q = ("get", 0), ("get", 1), ("get", 2), ("get", 3)
    r = [("get", I32, [x]), ("const", I32, [("const", I32, c(I32))]), ("global", I32, [("global.get", 0)]), ("far global", I32, [("global.get", 2)]), ("fixed global", I32, [("global.get", 3)]), ("load", I32, [x, (0x28, c(I32))]), ("call", I32, [("call", 2)]), ("tee", I32, [x, ("const", I32, c(I32)), (0x6A,), ("tee", 1)])]
    for op in (0x6A, 0x6B, 0x74, 0x75, 0x76, 0x71, 0x72, 0x6C):
        r.append((OPS[op][0] + " const", I32, [x, ("const", I32, c(I32)), (op,)]))
    r.append(("and", I32, [x, y, (0x71,)]))
    r.append(("shifted", I32, [x, y, ("const", I32, c(I32)), (0x74,), (0x6A,)]))
    r.append(("shifted left", I32, [x, ("const", I32, c(I32)), (0x74,), y, (0x6A,)]))
    r.append(("shifted twice", I32, [x, ("const", I32, c(I32)), (0x74,), y, ("const", I32, c(I32)), (0x74,), (0x6A,)]))
    for g in (0, 2):
        r.append(("global %d + const" % g, I32, [("global.get", g), ("const", I32, c(I32)), (0x6A,)]))
    r += [("eqz", I32, [x, (0x45,)]), ("eqz eqz", I32, [x, (0x45,), (0x45,)]), ("i64.eqz", I32, [p, (0x50,)]), ("i64.eqz eqz", I32, [p, (0x50,), (0x45,)]), ("i64.and eqz", I32, [p, q, (0x83,), (0x50,)]), ("i64.and eqz eqz", I32, [p, q, (0x83,), (0x50,), (0x45,)]), ("and eqz", I32, [x, y, (0x71,), (0x45,)]), ("and const eqz", I32, [x, ("const", I32, c(I32)), (0x71,), (0x45,)])]
    for op in range(0x46, 0x50):
        r.append((OPS[op][0], I32, [x, y, (op,)]))
        r.append((OPS[op][0] + " const", I32, [x, ("const", I32, c(I32)), (op,)]))
        r.append(("const " + OPS[op][0], I32, [("const", I32, c(I32)), x, (op,)]))
        r.append((OPS[op][0] + " const eqz", I32, [x, ("const", I32, c(I32)), (op,), (0x45,)]))
    for op in range(0x51, 0x5B):
        r.append(("i64." + OPS[op][0], I32, [p, q, (op,)]))
        r.append(("i64." + OPS[op][0] + " const eqz", I32, [p, ("const", I64, c(I64)), (op,), (0x45,)]))
    # The number of a constant is a cell too, and may look like an instruction.
    long = lambda: [("const", I64, c(I64)), ("set", 2)]
    r += [("and, a constant, eqz", I32, [x, y, (0x71,)] + long() + [(0x45,)]), ("i64.eqz, a constant, eqz", I32, [q, (0x50,)] + long() + [(0x45,)]), ("lt_s, a constant", I32, [x, y, (0x48,)] + long()), ("add const, a constant", I32, [x, ("const", I32, c(I32)), (0x6A,)] + long())]
    r += [("f32.lt", I32, [("get", 4), ("const", F32, c(F32)), (0x5D,)]), ("f64.ge eqz", I32, [("get", 5), ("const", F64, c(F64)), (0x66,), (0x45,)])]
    r += [("i64.get", I64, [p]), ("i64.const", I64, [("const", I64, c(I64))]), ("i64.and", I64, [p, q, (0x83,)]), ("i64.shl const", I64, [p, ("const", I64, c(I64)), (0x86,)]), ("i64.add const", I64, [p, ("const", I64, c(I64)), (0x7C,)]), ("i64.global", I64, [("global.get", 1)]), ("extend", I64, [x, ("const", I32, c(I32)), (0x6A,), (0xAD,)])]
    return r


def takers(c, t):
    """What can take the operand on the stack, with the results of the function."""
    x, y, p, q = ("get", 0), ("get", 1), ("get", 2), ("get", 3)
    k = lambda: ("const", I32, c(I32))
    r = []
    if t == I64:
        r += [("return", [I64], []), ("set", [I64], [("set", 2), p]), ("global.set", [I32], [("global.set", 1), x]), ("eqz", [I32], [(0x50,)]), ("drop", [I32], [("drop",), x]), ("store", [I32], [("set", 3), x, q, (0x37, c(I32)), x]), ("call", [I32], [("call", 1), x]), ("and", [I64], [q, (0x83,)]), ("left of and", [I64], [("set", 3), p, q, (0x83,)]),
              ("eqz if", [I32], [(0x50,), ("if", I32, [x], [y])]), ("wrap", [I32], [(0xA7,), k(), (0x6A,)]), ("add const", [I64], [("const", I64, c(I64)), (0x7C,)])]
        return r
    r += [("return", [I32], []), ("return below", [I32], [("return",)]), ("two results", [I32, I32], [y]), ("two results left", [I32, I32], [("set", 1), x, y]), ("drop", [I32], [("drop",), x])]
    r += [("set same", [I32, I32], [("set", 0), x, y]), ("set other", [I32, I32], [("set", 1), x, y]), ("tee", [I32, I32], [("tee", 1), y]), ("set under a copy", [I32, I32], [("set", 1), x, y, ("get", 0), ("set", 1), ("drop",), y])]
    for g in (0, 2):
        r += [("global.set %d" % g, [I32], [("global.set", g), x]), ("global.set %d and get" % g, [I32], [("global.set", g), ("global.get", g)]), ("global.set %d and end" % g, [], [("global.set", g)]), ("tee, global.set %d" % g, [I32], [("tee", 1), ("global.set", g), y])]
    r += [("eqz", [I32], [(0x45,)]), ("eqz eqz", [I32], [(0x45,), (0x45,)]), ("extend_s", [I64], [(0xAC,)]), ("extend_u", [I64], [(0xAD,)]), ("reinterpret", [F32], [(0xBE,)])]
    for op in list(range(0x46, 0x50)) + [0x6A, 0x6B, 0x6C, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76, 0x77, 0x6D]:
        n = OPS[op][0]
        r += [("%s y" % n, [I32], [y, (op,)]), ("%s const" % n, [I32], [k(), (op,)]), ("y %s" % n, [I32], [("tee", 1), y, (op,)])]
    for op in FIRST_LOAD:
        t2 = FIRST_LOAD[op][0]
        r += [("load %x" % op, [t2], [(op, z3.BitVecVal(0, 32))]), ("load %x + offset" % op, [t2], [(op, c(I32))])]
    for op in FIRST_STORE:
        r += [("store at %x" % op, [], [("get", FIRST[FIRST_STORE[op][0]]), (op, c(I32))])]
        if FIRST_STORE[op][0] == I32:
            r += [("store it %x" % op, [], [("set", 1), x, y, (op, c(I32))])]
    r += [("br_if", [I32], [("set", 1), ("block", None, [y, ("br_if", 0), x, ("return",)]), y]), ("if", [I32], [("if", I32, [x], [y])]), ("if without else", [I32], [("if", None, [y, ("set", 0)]), x]), ("select", [I32], [("set", 1), x, k(), y, ("select",)]), ("select no", [I32], [("set", 1), x, y, k(), ("select",)])]
    r += [("br_if with a value", [I32], [("set", 1), ("block", I32, [x, y, ("br_if", 0), ("drop",), k()])]), ("br_table", [I32], [("set", 1), ("block", None, [("block", None, [y, ("br_table", [0, 1, 0])]), x, ("return",)]), y]), ("br_table with a value", [I32], [("set", 1), ("block", I32, [("block", I32, [k(), y, ("br_table", [0, 1, 1])]), k(), (0x6A,)])])]
    r += [("call last", [I32], [("set", 1), x, y, ("call", 0)]), ("call first", [I32], [y, ("call", 0)]), ("call with a copy", [I32], [("set", 1), x, x, y, ("drop",), y, ("call", 0)]), ("grow", [I32], [("grow",)]), ("size", [I32, I32], [("size",)])]
    return r


def direct(c):
    """The same operand right before a jump, without a variable between them."""
    x, y = ("get", 0), ("get", 1)
    return [("br_if directly", lambda m: [("block", None, m + [("br_if", 0), x, ("return",)]), y]), ("br_if, a value moves", lambda m: [y, ("block", I32, [x] + m + [("br_if", 0), ("drop",), y]), (0x6A,)]), ("br_if, one is in the way", lambda m: [("block", I32, [y, x] + m + [("br_if", 0), (0x6A,)])]), ("select directly", lambda m: [x, y] + m + [("select",)]),
            ("br_table directly", lambda m: [("block", None, [("block", None, m + [("br_table", [0, 1])]), x, ("return",)]), y]), ("loop back", lambda m: [("loop", None, m + [("br_if", 0)]), x]), ("if in a loop", lambda m: [("loop", None, m + [("if", None, [("get", 0), ("const", I32, c(I32)), (0x6A,), ("set", 0), ("br", 1)])]), x]), ("call last directly", lambda m: [y] + m + [("call", 0)]),
            ("store directly", lambda m: [x] + m + [(0x36, c(I32)), y]), ("store byte directly", lambda m: [x] + m + [(0x3A, c(I32)), y]), ("indirect", lambda m: [x, y] + m + [("call_indirect", 0)]), ("global directly", lambda m: [("global.get", 0)] + m + [(0x6A,), ("global.set", 0), ("global.get", 0)])]


def all():
    r = []

    def add(name, results, body, **more):
        r.append(shape(results, body, name, **more))

    # Each instruction with each kind of operand.
    c = Names()
    for op, (n, takes, gives) in OPS.items():
        a = ("get", FIRST[takes[0]])
        k = ("const", takes[0], c(takes[0]))
        if len(takes) == 1:
            forms = [[a], [k]]
        else:
            b = ("get", FIRST[takes[0]] + 1) if takes[0] in (I32, I64) else k
            forms = [[a, b], [a, a], [a, k], [k, a], [k, ("const", takes[0], c(takes[0]))]]
        for i, f in enumerate(forms):
            add("%s.%s %d" % (takes[0], n, i), [gives], f + [(op,)])
            add("%s.%s %d in a loop" % (takes[0], n, i), [gives], [("loop", gives, f + [(op,)])])
    for op, (t, n) in FIRST_LOAD.items():
        for at in ([("get", 0)], [("const", I32, c(I32))]):
            add("load %x" % op, [t], at + [(op, c(I32))])
    for op, (t, n) in FIRST_STORE.items():
        for v in ("get", FIRST[t]), ("const", t, c(t)):
            add("store %x" % op, [], [("get", 0), v, (op, c(I32))])
            add("store %x and load" % op, [I64], [("get", 0), v, (op, c(I32)), ("get", 1), (0x29, c(I32))])
    # Two that can become one, straight on, with a jump's target between them, in a loop, with far registers, and as if jumps were long.
    c = Names()
    for name, t, m in makers(c):
        for name2, results, k in takers(c, t):
            add("%s: %s" % (name, name2), results, m + k)
            if len(m) > 1:
                add("%s: %s, in a loop" % (name, name2), results, [("loop", None, m + ([("set", 1)] if t == I32 else [("set", 3)]) + [("get", 0), ("br_if", 0)]), ("get", 1 if t == I32 else 3)] + k)
                add("%s: %s, behind a target" % (name, name2), results, [("block", t, m + [("get", 1), ("br_if", 0)])] + k)
        if t == I32:
            for name2, f in direct(c):
                results = [I32]
                body = f(m)
                add("%s: %s" % (name, name2), results, body)
                add("%s: %s, in a loop" % (name, name2), results, [("loop", I32, body)])
                add("%s: %s, distant" % (name, name2), results, [("loop", I32, body)], distant=True)
                add("%s: %s, behind a target" % (name, name2), results, f([("block", I32, m + [("get", 1), ("br_if", 0)])]))
    for name, t, m in makers(c)[::4]:
        for name2, results, k in takers(c, t)[::9]:
            add("%s: %s, far" % (name, name2), results, m + k, more=4100)
        if t == I32:
            for name2, f in direct(c)[::3]:
                add("%s: %s, far" % (name, name2), [I32], f(m), more=4100)
    # Several values at a jump.
    two = ([], [I32, I32])
    loop = ([I32, I32], [I32])
    x, y = ("get", 0), ("get", 1)
    k = lambda: ("const", I32, c(I32))
    for i, body in enumerate([
        [("block", two, [x, y, k(), k(), ("get", 1), ("br_if", 0), ("drop",), ("drop",)]), (0x6B,)],
        [k(), ("block", two, [x, y, y, ("br_if", 0), ("drop",), k()]), (0x6B,), (0x6A,)],
        [x, k(), ("loop", loop, [(0x6A,), ("tee", 0), y, y, ("br_if", 0), (0x6B,)])],
        [("block", two, [("block", two, [k(), x, y, ("br_table", [0, 1, 0])]), (0x6B,), k()]), (0x6B,)],
        [("block", two, [y, ("if", two, [x, k(), ("br", 1)], [k(), y])]), (0x6B,)],
        [x, y, ("if", None, [k(), ("set", 0)]), x, (0x6B,)],
        [x, k(), ("set", 0), x, (0x6B,)],
        [x, y, ("set", 0), x, (0x6B,)],
        [x, x, y, x, ("set", 1), ("set", 0), (0x6B,), x, (0x6B,), y, (0x73,)],
        [y, x, x, k(), (0x6A,), ("set", 0), x, (0x6B,), (0x73,)],
        [x, x, x, k(), (0x6A,), ("tee", 0), (0x6A,), (0x6B,), x, (0x73,)],
    ]):
        add("several %d" % i, [I32], body, types=[two, loop])
    return r


class Random:
    """A function by a number: its instructions are of the types that they need, everything else is free."""
    def __init__(self, seed):
        self.r, self.c = random.Random(seed), Names()
        self.left = self.r.choice([6, 10, 16])
        self.constants = 0

    def const(self, t):
        # Too many unknown ones make too many ways: some are numbers.
        self.constants += 1
        if self.constants > 3 or self.r.random() < 0.3:
            v = self.r.choice([0, 1, 2, 3, 4, 8, 31, 255, 32767, -32768, -1, -8, 65536, 1 << 31, 32768])
            return ("const", t, z3.BitVecVal(v, BITS[t]))
        return ("const", t, self.c(t))

    def variable(self, t):
        return FIRST[t] + (self.r.randrange(2) if t in (I32, I64) else 0)

    def value(self, t, depth, labels):
        r = self.r
        self.left -= 1
        if depth <= 0 or self.left < 0:
            return [r.choice([("get", self.variable(t)), ("get", self.variable(t)), self.const(t)])]
        k = r.random()
        sub = lambda t2: self.value(t2, depth - 1, labels)
        if k < 0.16:
            return [("get", self.variable(t))]
        if k < 0.26:
            return [self.const(t)]
        if k < 0.34 and t in (I32, I64):
            return [("global.get", 1 if t == I64 else r.choice([0, 0, 2, 3]))]
        if k < 0.42:
            return sub(t) + [("tee", self.variable(t))]
        if k < 0.50:
            op = r.choice([o for o, (t2, n) in FIRST_LOAD.items() if t2 == t])
            return sub(I32) + [(op, r.choice([z3.BitVecVal(0, 32), z3.BitVecVal(0, 32), self.c(I32)]))]
        if k < 0.54:
            return sub(t) + sub(t) + sub(I32) + [("select",)]
        if k < 0.58 and t == I32:
            return sub(I32) + sub(I32) + [("call", 0)]
        if k < 0.64:
            return [("block", t, self.statements(depth - 1, labels + [t]) + self.value(t, depth - 1, labels + [t]))]
        if k < 0.68:
            return sub(I32) + [("if", t, self.value(t, depth - 1, labels + [t]), self.value(t, depth - 1, labels + [t]))]
        if t == I32 and k < 0.92:
            op = r.choice([0x6A] * 6 + [0x6B, 0x6B, 0x74, 0x74, 0x74, 0x75, 0x76, 0x71, 0x71, 0x72, 0x73, 0x6C, 0x45, 0x45, 0x45, 0x50, 0x50, 0x46, 0x47, 0x48, 0x49, 0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x4F])
        else:
            op = r.choice([o for o, (n, takes, gives) in OPS.items() if gives == t])
        return [one for t2 in OPS[op][1] for one in sub(t2)] + [(op,)]

    def statements(self, depth, labels):
        r = self.r
        out = []
        for _ in range(r.choice([0, 1, 1, 2, 3])):
            if self.left < 0:
                break
            k = r.random()
            t = r.choice([I32, I32, I32, I64, F32, F64])
            one = lambda t2, d=2: self.value(t2, min(d, depth), labels)
            if k < 0.32:
                out += one(t, 3) + [("set", self.variable(t))]
            elif k < 0.46:
                g = r.choice([0, 0, 0, 2, 1])
                out += (one(I64) if g == 1 else r.choice([lambda: [("global.get", g), self.const(I32), (0x6A,)], lambda: one(I32)])()) + [("global.set", g)]
            elif k < 0.56:
                op = r.choice(list(FIRST_STORE))
                out += one(I32) + one(FIRST_STORE[op][0]) + [(op, self.c(I32))]
            elif k < 0.70:
                l = r.randrange(len(labels))
                given = labels[len(labels) - 1 - l]
                out += (one(given) if given else []) + one(I32, 3) + [("br_if", l)] + ([("drop",)] if given else [])
            elif k < 0.78 and depth > 0:
                out += [("block", None, self.statements(depth - 1, labels + [None]))]
            elif k < 0.86 and depth > 0:
                out += [("loop", None, self.statements(depth - 1, labels + [None]) + one(I32) + [("br_if", 0)])]
            elif k < 0.94 and depth > 0:
                out += one(I32) + [("if", None, self.statements(depth - 1, labels + [None]), self.statements(depth - 1, labels + [None]))]
            elif k < 0.97:
                out += one(I64) + [("call", 1)]
            else:
                out += [("call", 2), ("drop",)]
        return out


def random_one(seed):
    a = Random(seed)
    t = a.r.choice([I32, I32, I32, I64])
    body = a.statements(3, [t]) + a.value(t, 3, [t])
    return shape([t], body, "random %d" % seed, more=4100 if a.r.random() < 0.02 else 0, distant=a.r.random() < 0.1)
