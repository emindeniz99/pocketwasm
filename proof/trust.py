#!/usr/bin/env python3
"""trust.py FOLDER [--count N] [--seed N]: whether il.py runs the IL of the core as .NET does. FOLDER: what build.sh made; it needs dotnet.

N random functions, and each instruction with numbers that are known for trouble, with known constants and arguments: once here, once on .NET with the same DLL. The cells that the compiler makes have to be the same, one by one, and the results too. For a NaN that .NET gives, what the proofs assume has to allow it."""
import argparse, itertools, os, random, subprocess, sys
from concurrent.futures import ProcessPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import z3
import il, machine, shapes
from il import Ctx, Program, V, Words, bv
from machine import FIRST_LOAD, Machine, TYPE, cut, u
from standard import BITS, F32, F64, I32, I64, OPS

HARD = {
    I32: [0, 1, 2, 3, 7, 31, 32, 33, 255, 128, 0x7FFFFFFF, 0x80000000, 0x80000001, 0xFFFFFFFF, 0xFFFFFFFE, 0x8000, 65535, 0x12345678],
    I64: [0, 1, 2, 63, 64, 65, 0x7FFFFFFF, 0x80000000, 0xFFFFFFFF, 0x7FFFFFFFFFFFFFFF, 0x8000000000000000, 0xFFFFFFFFFFFFFFFF, 0x8000000000000001, 0x20000000000001, 0xFFFFFFFFFFFFF800, 0x0010000000000001],
    F32: [0, 0x80000000, 1, 0x80000001, 0x3F000000, 0xBF000000, 0x3EFFFFFF, 0x3FC00000, 0x40200000, 0x3F800000, 0xBF800000, 0x4B000000, 0x4B7FFFFF, 0x4EFFFFFF, 0x4F000000, 0xCF000000, 0xCF000001, 0x4F7FFFFF, 0x4F800000, 0x5EFFFFFF, 0x5F000000, 0xDF000000, 0x5F800000, 0x7F7FFFFF, 0x7F800000, 0xFF800000, 0x7FC00000, 0xFFC00000, 0x7F800001, 0xFFA00001],
    F64: [0, 1 << 63, 1, 0x3FE0000000000000, 0xBFE0000000000000, 0x3FDFFFFFFFFFFFFF, 0x3FF8000000000000, 0x4004000000000000, 0x3FF0000000000000, 0xBFF0000000000000, 0x4330000000000000, 0x4330000000000001, 0x432FFFFFFFFFFFFF, 0x41DFFFFFFFC00000, 0x41DFFFFFFFFFFFFF, 0x41E0000000000000, 0xC1E0000000000000, 0xC1E0000000200000, 0xC1E0000000100000, 0x41EFFFFFFFE00000, 0x41EFFFFFFFFFFFFF, 0x41F0000000000000,
          0x43DFFFFFFFFFFFFF, 0x43E0000000000000, 0xC3E0000000000000, 0x43EFFFFFFFFFFFFF, 0x43F0000000000000, 0x7FEFFFFFFFFFFFFF, 0x7FF0000000000000, 0xFFF0000000000000, 0x7FF8000000000000, 0xFFF8000000000000, 0x7FF0000000000001, 0xFFF4000000000001, 0x36A0000000000000, 0x47EFFFFFF0000000],
}


def signed_leb(n, w):
    n = n - (1 << w) if n >> w - 1 else n
    r = []
    while True:
        b = n & 127
        n >>= 7
        if n == 0 and not b & 64 or n == -1 and b & 64:
            return r + [b]
        r.append(b | 128)


def constant(x, values):
    """The number of a constant: known, or one that the seed gives to it."""
    x = z3.simplify(z3.substitute(x, *values)) if values else z3.simplify(x)
    return x.as_long()


def file(shape, values):
    """The whole module as bytes, with its constants as they stand in a file."""
    body = machine.Bytes(shape)
    out = []
    for i, b in enumerate(body.b):
        x = body.unknown.get(i)
        if x is None:
            out.append(b)
            continue
        n, op = constant(x, values), body.b[i - 1]
        out += signed_leb(n, 32) if op == 0x41 else signed_leb(n, 64) if op == 0x42 else list(n.to_bytes(4 if op == 0x43 else 8, "little")) if op in (0x43, 0x44) else u(n)
    vec = lambda l: u(len(l)) + [b for one in l for b in one]
    section = lambda k, l: [k] + u(len(l)) + l
    kind = lambda p, r: [0x60] + vec([[TYPE[t]] for t in p]) + vec([[TYPE[t]] for t in r])
    first = {I32: 0x41, I64: 0x42}
    fixed = [[TYPE[t[0] if isinstance(t, tuple) else t], int(not isinstance(t, tuple)), first[t[0] if isinstance(t, tuple) else t]] + (signed_leb(t[1], 32) if isinstance(t, tuple) else [0]) + [0x0B] for t in shape.globals]
    return bytes([0, 97, 115, 109, 1, 0, 0, 0] + section(1, vec([kind(*t) for t in shape.types] + [kind(shape.params, shape.results)])) + section(3, vec([u(len(shape.types))])) + section(5, vec([[0, 1]])) + section(6, vec(fixed)) + section(7, vec([[1, 102, 0, 0]])) + section(10, vec([u(len(out)) + out])))


def leaves(body):
    return any(one[0] in ("call", "grow", "call_indirect") or any(isinstance(b, list) and leaves(b) for b in one[1:] if isinstance(b, list) and b and isinstance(b[0], tuple)) for one in body)


def terms(x, r):
    if z3.is_const(x) and x.decl().kind() == z3.Z3_OP_UNINTERPRETED:
        r[x.decl().name()] = x
    for c in x.children():
        terms(c, r)
    return r


def case(k):
    """A function, the numbers of its constants, and its arguments."""
    ops = [(op, i) for op in OPS for i in range(24)]
    r = random.Random(k)
    hard = lambda t: r.choice(HARD[t]) if r.random() < 0.8 else r.getrandbits(BITS[t])
    if k < len(ops):
        op, _ = ops[k]
        takes = OPS[op][1]
        shape = machine.Shape(takes, [OPS[op][2]], [("get", i) for i in range(len(takes))] + [(op,)], shapes.GLOBALS)
    else:
        while True:
            shape = shapes.random_one(r.getrandbits(40))
            if not leaves(shape.body) and not shape.distant:
                break
    unknown = {}
    for x in machine.Bytes(shape).unknown.values():
        terms(x, unknown)
    values = [(x, z3.BitVecVal(hard({"i": I32, "l": I64, "f": F32, "d": F64}[n[0]]) if n[0] != "i" or r.random() < 0.5 else r.choice([0, 1, 4, 8, 100, 65532, 65535, 65536]), x.size())) for n, x in unknown.items()]
    return shape, values, [hard(t) if t != I32 or r.random() < 0.6 else r.randrange(70000) for t in shape.params]


def here(k):
    global program
    program = program or Program(PATH)
    shape, values, arguments = case(k)
    machine.GLOBAL_AT[:] = [0, 1, 2, 3]
    ctx = Ctx([], True, 60)
    il.ALL_KNOWN = True
    m = Machine(program, ctx, shape)
    m.bytes.unknown = {i: z3.BitVecVal(constant(x, values), x.size()) for i, x in m.bytes.unknown.items()}
    m.memory.n = z3.BitVecVal(1, 32)
    m.memory.word, m.memory.missing = z3.K(z3.BitVecSort(30), z3.BitVecVal(0, 32)), z3.K(z3.BitVecSort(32), z3.BoolVal(True))
    m.main.f["size"] = V(64, 65536)
    s = m.store.f["Stack"]
    for i, (x, t) in enumerate(zip(arguments, shape.params)):
        s.d[i] = V(64, x)
    for i in range(3):
        m.globals.d[i] = V(64, 0)
    m.store.f["Fuel"] = V(64, 100000)
    m.compile()
    # An endless loop ends soon.
    m.store.f["Fuel"] = V(64, 2000)
    ours = m.run()
    return "%s;%s" % (",".join("%016x" % c.v for c in m.code), ours[0]), ctx, ours, ctx.open


def compare_one(given):
    k, line = given
    shape, values, arguments = case(k)
    cells, _, said = line.strip().partition(";")
    try:
        text, ctx, ours, open_ = here(k)
    except Exception as e:
        return "%s: %r\n    .NET: %s" % (shapes.show(shape), e, said[:200])
    what = "%s\n    constants %s, arguments %s\n    here: %s\n    .NET: %s" % (shapes.show(shape), [str(v[1]) for v in values], ["%x" % a for a in arguments], (text.split(";")[0], str(ours)[:300]), (cells, said))
    if text.split(";")[0] != cells:
        return "other cells: " + what
    many = silent = False
    if open_:
        return "more than one way with known numbers: " + what
    if ours[0] == "end":
        ok = said.startswith("%s %s" % (ours[1], ours[2].split(":")[0]))
    else:
        got = said.split(" ")[1:]
        ok = said.startswith("return") and len(got) >= len(ours[1])
        for x, g in zip(ours[1], got) if ok else ():
            ctx.solver.push()
            ctx.solver.add(x == int(g, 16) & (1 << x.size()) - 1)
            can = ctx.solver.check()
            ok, silent = ok and can != z3.unsat, silent or can == z3.unknown
            ctx.solver.pop()
            # Another number must be impossible, but where a NaN was read: its bits are open.
            ctx.solver.push()
            ctx.solver.add(x != int(g, 16) & (1 << x.size()) - 1)
            many |= ctx.solver.check() != z3.unsat
            ctx.solver.pop()
    return ("silent" if silent else "open" if many else None) if ok else "another result: " + what


program = None

if __name__ == "__main__":
    a = argparse.ArgumentParser(); a.add_argument("folder"); a.add_argument("--count", type=int, default=2000); a.add_argument("--seed", type=int, default=1); a.add_argument("--jobs", type=int, default=os.cpu_count()); o = a.parse_args()
    PATH = os.path.join(o.folder, "tiny.json")
    here_ = os.path.dirname(os.path.abspath(__file__))
    out = os.path.join(o.folder, "trust")
    subprocess.run(["dotnet", "build", here_ + "/trust", "-c", "Release", "-v", "q", "-nologo", "-clp:ErrorsOnly;NoSummary", "-p:Core=" + os.path.abspath(o.folder) + "/tiny/PocketWasm.dll", "-o", out], check=True)
    first = len(OPS) * 24
    numbers = list(range(first)) + [first + o.seed * 10000000 + k for k in range(o.count)]
    lines = []
    for k in numbers:
        shape, values, arguments = case(k)
        lines.append(" ".join([file(shape, values).hex(), str(len(shape.results))] + ["%x" % (x | (0xFFFFFFFF00000000 if BITS[t] == 32 and x >> 31 else 0)) for x, t in zip(arguments, shape.params)]))
    answers = subprocess.run(["dotnet", out + "/trust.dll"], input="\n".join(lines) + "\n", capture_output=True, text=True, check=True).stdout.splitlines()
    assert len(answers) == len(numbers)
    bad = several = silent = 0
    with ProcessPoolExecutor(o.jobs) as pool:
        for r in pool.map(compare_one, zip(numbers, answers), chunksize=16):
            several, silent = several + (r == "open"), silent + (r == "silent")
            if r and r not in ("open", "silent"):
                bad += 1
                if bad < 12:
                    print(r, flush=True)
    refused = sum("refused" in x for x in answers)
    print("%d functions with known numbers, %d refused by .NET, %d with another end or other cells; %d with the bits of a NaN in the result, which can be several; %d where Z3 gave no answer" % (len(numbers), refused, bad, several, silent))
    sys.exit(bad > 0)
