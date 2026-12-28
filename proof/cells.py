#!/usr/bin/env python3
"""cells.py FOLDER [--jobs N] [--phone] [--random N] [--seed N] [--only TEXT]: that the compiler of the core and its main loop do what the standard says with short functions, for all constants, offsets, arguments, global variables and memories.
FOLDER: what build.sh made. The functions are the list of shapes.py, and N random ones.

What a cell for several instructions does is proven with this: the compiler decides by itself which cells it makes, and does so for each constant that decides something. Both sides have to agree on the end (results, or which trap), on each call that leaves the module with
its arguments, and there and at the end on all global variables and all of the memory.
A loop is followed once: when it goes back, all variables, operands and constants that have a register have to be in it, and each number was unknown before. So the next round is the same proof.

The bytes of the memory are one thing here of which nothing is known, and a load is a function of it and of the address: memory.py proves what each cell for memory does. A calculation with floating point, and each operation of Numerics.Rare, is a function here of which nothing is known: instructions.py proves what they give."""
import argparse, multiprocessing, os, sys, time, traceback
from functools import partial
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import z3
import shapes
from il import Ended, F, Program, Unsure, V, Wrong, bv, calculate, compare, convert, every, product
from machine import BYTES, FIRST_LOAD, FIRST_STORE, GLOBAL_AT, HOST, Machine, cut, loaded, outside, some, stored
from standard import BITS, F32, F64, I32, I64, OPS, number

# What the main loop gives to Numerics.Rare.
RARE = {0x67, 0x68, 0x69, 0x6D, 0x6E, 0x6F, 0x70, 0x78, 0x79, 0x7A, 0x7B, 0x7F, 0x80, 0x81, 0x82, 0x8A, 0x8D, 0x8E, 0x8F, 0x90, 0x96, 0x97, 0x98, 0x9B, 0x9C, 0x9D, 0x9E, 0xA4, 0xA5, 0xA6, 0xA8, 0xA9, 0xAA, 0xAB, 0xAE, 0xAF, 0xB0, 0xB1, 0xB4, 0xB5, 0xB9, 0xBA} | set(range(0x100, 0x108))


def calculated(ctx, op, x, y):
    name, takes, gives = OPS[op]
    if op in RARE:
        return some(ctx, op, x, y)
    if takes[0] in (F32, F64) and name not in ("abs", "neg", "reinterpret"):
        a, b = F(x.size(), x), F(y.size(), y) if y is not None else None
        if name in ("eq", "ne", "lt", "gt", "le", "ge"):
            no, less = lambda: compare(ctx, "un", a, b), lambda p, q: compare(ctx, "lt", p, q)
            r = {"eq": lambda: compare(ctx, "eq", a, b), "ne": lambda: z3.Not(compare(ctx, "eq", a, b)), "lt": lambda: less(a, b), "gt": lambda: less(b, a), "le": lambda: z3.And(z3.Not(no()), z3.Not(less(b, a))), "ge": lambda: z3.And(z3.Not(no()), z3.Not(less(a, b)))}[name]()
            return z3.If(r, z3.BitVecVal(1, 32), z3.BitVecVal(0, 32))
        if name == "sqrt" and x.size() == 32:
            return bv(calculate(ctx, "convert", [calculate(ctx, "sqrt", [calculate(ctx, "convert", [a], 64)])], 32))
        return bv(calculate(ctx, "convert" if name in ("demote", "promote") else name, [a] if b is None else [a, b], BITS[gives]))
    if name.startswith("convert"):
        if op == 0xB3:
            return bv(convert(ctx, "r4", V(64, z3.ZeroExt(32, x))))
        return bv(convert(ctx, "r4" if gives == F32 else "r8", F(32, x, True) if name == "convert_u" else V(x.size(), x)))
    if name == "rotl":
        # As the main loop writes it, so that a product of it is the same term. instructions.py has the proof with the standard's words.
        w = x.size()
        return x << (y & w - 1) | z3.LShR(x, w - (y & w - 1) & w - 1)
    if name == "mul":
        return bv(product(ctx, V(x.size(), x), V(y.size(), y)))
    return number(ctx, op, x, y)


class Out(Exception):
    """A jump out of so many blocks, or the end of the function."""
    def __init__(self, depth):
        self.depth = depth


class Standard:
    """Runs a shape as the standard says, on the numbers that the machine began with."""
    def __init__(self, ctx, shape):
        self.ctx, self.shape = ctx, shape
        self.v = [cut(z3.BitVec("r%d" % i, 64), BITS[t]) for i, t in enumerate(shape.params)]
        self.g = [z3.BitVecVal(t[1], 64) if isinstance(t, tuple) else z3.BitVec("g%d" % GLOBAL_AT[i], 64) for i, t in enumerate(shape.globals)]
        self.g = [cut(g, BITS[t[0] if isinstance(t, tuple) else t]) for g, t in zip(self.g, shape.globals)]
        self.begin("m")
        self.s, self.events, self.calls = [], [], 0

    def begin(self, name):
        self.pieces, self.bytes = z3.BitVec(name + ".pieces", 32), z3.Const(name + ".bytes", BYTES)

    def place(self, address, offset, n):
        e = z3.ZeroExt(1, address) + z3.ZeroExt(1, offset)
        if outside(self.ctx, e, n, self.pieces):
            raise Ended("Trap", "out of bounds memory access")
        return e

    # ---- instructions

    def leave(self, kind, number, given):
        self.events.append((kind, number, given, list(self.g), self.bytes))

    def anew(self):
        self.calls += 1
        k = self.calls
        if self.events[-1][0] == "call":
            self.g = [g if isinstance(t, tuple) else cut(z3.BitVec("g%d.%d" % (GLOBAL_AT[i], k), 64), BITS[t]) for i, (g, t) in enumerate(zip(self.g, self.shape.globals))]
        self.begin("m%d" % k)
        return k

    def call(self, f):
        params, results = (self.shape.functions or [HOST])[f]
        given = [self.s.pop() for _ in params][::-1]
        self.leave("call", f, given)
        k = self.anew()
        self.s += [z3.BitVec("h%d.%d.%d" % (k, i, BITS[t]), BITS[t]) for i, t in enumerate(results)]

    def body(self, body):
        for one in body:
            self.step(*one)

    def block(self, op, gives, inner):
        takes, results = gives if isinstance(gives, tuple) else ([], [gives] if gives else [])
        height = len(self.s) - len(takes)
        try:
            self.body(inner)
            return
        except Out as e:
            if e.depth > 0:
                raise Out(e.depth - 1)
        n = len(takes) if op == "loop" else len(results)
        self.s[height:] = self.s[len(self.s) - n:] if n else []
        if op == "loop":
            raise Ended("Back")

    def step(self, op, *a):
        s, ctx = self.s, self.ctx
        if op == "const":
            s.append(a[1] if not isinstance(a[1], int) else z3.BitVecVal(a[1], BITS[a[0]]))
        elif op == "get":
            s.append(self.v[a[0]])
        elif op in ("set", "tee"):
            self.v[a[0]] = s.pop() if op == "set" else s[-1]
        elif op == "global.get":
            s.append(self.g[a[0]])
        elif op == "global.set":
            self.g[a[0]] = s.pop()
        elif op in ("block", "loop"):
            self.block(op, *a)
        elif op == "if":
            yes = ctx.branch(s.pop() != 0)
            self.block(op, a[0], a[1] if yes else a[2] if len(a) > 2 else [])
        elif op == "br":
            raise Out(a[0])
        elif op == "br_if":
            if ctx.branch(s.pop() != 0):
                raise Out(a[0])
        elif op == "br_table":
            k = s.pop()
            for i, l in enumerate(a[0][:-1]):
                if ctx.branch(k == i):
                    raise Out(l)
            raise Out(a[0][-1])
        elif op == "return":
            raise Out(1 << 20)
        elif op == "unreachable":
            raise Ended("Trap", "unreachable")
        elif op == "call":
            self.call(a[0])
        elif op == "call_indirect":
            self.leave("indirect", 0, [s.pop()])
            self.call(0)
        elif op == "drop":
            s.pop()
        elif op == "select":
            k, no, yes = s.pop(), s.pop(), s.pop()
            s.append(z3.If(k != 0, yes, no))
        elif op == "size":
            s.append(self.pieces)
        elif op == "grow":
            self.leave("grow", 0, [s.pop()])
            s.append(z3.BitVec("h%d.0.32" % self.anew(), 32))
        elif op == "nop":
            pass
        elif op in FIRST_LOAD:
            s.append(loaded(self.bytes, op, self.place(s.pop(), a[0], abs(FIRST_LOAD[op][1]))))
        elif op in FIRST_STORE:
            x = s.pop()
            self.bytes = stored(self.bytes, op, self.place(s.pop(), a[0], FIRST_STORE[op][1]), x)
        else:
            y = s.pop() if len(OPS[op][1]) == 2 else None
            s.append(calculated(ctx, op, s.pop(), y))

    def run(self):
        n = len(self.shape.results)
        try:
            self.body(self.shape.body)
        except Out as e:
            pass
        except Ended as e:
            return ("back",) if e.kind == "Back" else ("end", e.kind, e.message)
        return ("return", self.s[len(self.s) - n:] if n else [])


def same(ctx, m, t, ours, theirs):
    """The duty that both did the same."""
    words = "both do the same\n    ours: %s %s\n    standard: %s %s" % (ours, [e[:3] for e in m.events], theirs, [e[:3] for e in t.events])
    if [e[:2] for e in m.events] != [e[:2] for e in t.events] or ours[0] != theirs[0] or ours[0] == "end" and ours != theirs:
        raise Wrong(words)
    equal = []
    ends = lambda x, given: (None, None, given, x.variables() if isinstance(x, Machine) else x.g, x.bytes_ if isinstance(x, Machine) else x.bytes)
    a, b = ours[1] if ours[0] == "return" else [], theirs[1] if theirs[0] == "return" else []
    if ours[0] == "back":
        # The variables, the operands of the blocks around, each in its own register, and the constants that the function got at its start.
        s = m.store.f["Stack"]
        b = t.v + t.s
        a = [cut(bv(s.get(i if i < len(t.v) else m.L + i - len(t.v))), x.size()) for i, x in enumerate(b)]
        kept = m.function.f["Constants"]
        for i in range(kept.n if kept else 0):
            a.append(bv(s.get(m.L - 8 + i)))
            b.append(bv(kept.get(i)))
    for x, y in list(zip(m.events, t.events)) + [(ends(m, a), ends(t, b))]:
        if len(x[2]) != len(y[2]):
            raise Wrong(words)
        equal += [p == q for p, q in zip(x[2] + x[3], y[2] + y[3])]
        if not x[4].eq(y[4]):
            equal.append(x[4] == y[4])
    ctx.duty(z3.And(equal), words)


def prove(path, number_, seconds=60):
    global program
    shape = todo[number_] if number_ >= 0 else shapes.random_one(-number_)
    if program is None or program.path != path:
        program = Program(path)
        program.path = path
    cells, name = set(), (shape.name, shapes.show(shape))

    def run(ctx):
        m = Machine(program, ctx, shape, True)
        m.compile()
        ours = m.run(True)
        cells.update(m.kinds())
        t = Standard(ctx, shape)
        same(ctx, m, t, ours, t.run())

    began = time.time()
    try:
        ways, duties = every(run, seconds=seconds, most=5000)
        return name, "ok", ways, duties, cells, "", time.time() - began
    except Wrong as e:
        return name, "WRONG", 0, 0, cells, str(e), time.time() - began
    except Unsure as e:
        return name, "open", 0, 0, cells, str(e), time.time() - began
    except Exception:
        return name, "ERROR", 0, 0, cells, traceback.format_exc()[-700:], time.time() - began


program, todo = None, []


if __name__ == "__main__":
    a = argparse.ArgumentParser(); a.add_argument("folder"); a.add_argument("--jobs", type=int, default=os.cpu_count()); a.add_argument("--phone", action="store_true"); a.add_argument("--random", type=int, default=0); a.add_argument("--seed", type=int, default=1); a.add_argument("--only", default=""); a.add_argument("--stop", type=int, default=20); o = a.parse_args()
    path = os.path.join(o.folder, "phone.json" if o.phone else "tiny.json")
    # The processes begin as copies of this one, and have the list.
    todo[:] = [s for s in shapes.all() if o.only in s.name] if not o.random else []
    numbers = [-(o.seed * 1000000 + k) for k in range(o.random)] or range(len(todo))
    ways = duties = bad = 0
    cells, began = {}, time.time()
    # A process gets slower with each term that Z3 keeps, so it does not live long.
    with multiprocessing.get_context("fork").Pool(o.jobs, maxtasksperchild=20) as pool:
        for (name, shown), how, w, d, kinds, words, took in pool.imap(partial(prove, path), numbers, chunksize=16):
            ways, duties = ways + w, duties + d
            for k in kinds:
                cells[k] = cells.get(k, 0) + 1
            if how != "ok":
                bad += 1
                print("%s %s\n    %s\n    %s" % (how, name, shown, words), flush=True)
                if bad == o.stop:
                    print("and maybe more")
                    sys.exit(1)
    print("%d functions, %d ways through them, %d duties, %d not proven, %d s" % (len(numbers), ways, duties, bad, time.time() - began))
    print("cells: " + " ".join("%s:%d" % (k, cells[k]) for k in sorted(cells)))
    sys.exit(bad > 0)
