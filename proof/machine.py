"""A module with one function, for the IL of the core: bytes, the objects around the compiler and the main loop, and what they do. Constants and offsets in the bytes can be unknown."""
from functools import partial
import z3
from il import Arr, Ctx, Ended, F, Obj, Piece, V, Words, Wrong, bv, signed, unknown
from standard import BITS, F32, F64, I32, I64, OPS

TYPE = {I32: 0x7F, I64: 0x7E, F32: 0x7D, F64: 0x7C, "funcref": 0x70}
FIRST_LOAD = {0x28: (I32, 4), 0x29: (I64, 8), 0x2A: (F32, 4), 0x2B: (F64, 8), 0x2C: (I32, -1), 0x2D: (I32, 1), 0x2E: (I32, -2), 0x2F: (I32, 2), 0x30: (I64, -1), 0x31: (I64, 1), 0x32: (I64, -2), 0x33: (I64, 2), 0x34: (I64, -4), 0x35: (I64, 4)}
FIRST_STORE = {0x36: (I32, 4), 0x37: (I64, 8), 0x38: (F32, 4), 0x39: (F64, 8), 0x3A: (I32, 1), 0x3B: (I32, 2), 0x3C: (I64, 1), 0x3D: (I64, 2), 0x3E: (I64, 4)}
CONST = {I32: 0x41, I64: 0x42, F32: 0x43, F64: 0x44}


def u(n):
    r = []
    while True:
        r.append(n & 127 | (128 if n > 127 else 0))
        n >>= 7
        if not n:
            return r


CELLS = {0x05: "BrIfNot", 0x0D: "BrIf", 0x0C: "Br", 0x0E: "BrTable", 0x0F: "Return", 0x20: "Copy", 0x21: "CopyRange", 0x22: "CopyTwo", 0x41: "Const", 0x42: "ConstHigh", 0x43: "ConstLong", 0xD1: "AddBr", 0xD2: "AddConst", 0xD3: "ShlConst", 0xD4: "ShrSConst", 0xD5: "ShrUConst", 0xD6: "AndConst",
         0x06: "GlobalGetAdd", 0x07: "GlobalSetAdd", 0x09: "AddShifted", 0xE0: "Rare", 0xE1: "CopyIn", 0xFF: "CopyOut", 0xF6: "BrIfAnd", 0xF7: "BrIfAnd+1", 0xF8: "BrIfAndLong", 0xF9: "BrIfAndLong+1", 0xFA: "BrIfAndConst", 0xFB: "BrIfAndConst+1", 0xFC: "BrIfLong", 0xFD: "BrIfLong+1",
         0xD7: "CallCopy", 0xD8: "GlobalMove", 0xD9: "GlobalSetReturn", 0xDA: "LoadSum", 0xDB: "LoadSumLong", 0xDC: "LoadSumByte", 0xDD: "LoadShifted", 0xDE: "LoadShiftedLong", 0xDF: "LoadShiftedShort", 0xE2: "LoadWord", 0x1B: "Select", 0x10: "Call", 0x11: "CallIndirect"}
CELLS.update({k + n: "%s+%d" % (name, n) for k, name in ((0xC5, "BrIfCompare"), (0xCB, "BrIfCompareConst"), (0xF0, "BrIfCompareLong")) for n in range(6)})


# What the cells for memory do, as memory.py proves it of the main loop: how they make the address, and which instruction of the standard they are then.
PLAIN = lambda a, b, c, e: z3.ZeroExt(1, a) + z3.ZeroExt(1, c)
SUM = lambda a, b, c, e: z3.ZeroExt(1, a + c)
SHIFTED = lambda a, b, c, e: z3.ZeroExt(1, a + (b << e))
WORD = lambda a, b, c, e: z3.ZeroExt(1, a << 2) + z3.ZeroExt(1, c)
MEMORY = {op: (PLAIN, op) for op in {**FIRST_LOAD, **FIRST_STORE}}
# The two that load less than a word do so for both types, so they are the one of 64 bits.
MEMORY.update({0xDA: (SUM, 0x28), 0xDB: (SUM, 0x29), 0xDC: (SUM, 0x31), 0xDD: (SHIFTED, 0x28), 0xDE: (SHIFTED, 0x29), 0xDF: (SHIFTED, 0x33), 0xE2: (WORD, 0x28)})


def reached(cell, register):
    """The address of a cell for memory, in 33 bits. register: a function that gives the lower half of one."""
    part = lambda at, n: z3.simplify(z3.Extract(at + n - 1, at, cell))
    how, op = MEMORY[part(0, 8).as_long()]
    a = register(part(20, 12))
    if how in (PLAIN, SUM, WORD):
        return how(a, None, part(32, 32), None), op
    return how(a, register(part(32, 12)), None, z3.ZeroExt(27, part(44, 5))), op


BYTES = z3.DeclareSort("Memory")


def outside(ctx, e, n, pieces):
    """Whether one of n bytes from address e on is not there."""
    return ctx.branch(z3.UGT(z3.ZeroExt(1, e) + n, z3.ZeroExt(2, pieces) << 16))


def loaded(memory, op, e):
    t, n = FIRST_LOAD[op]
    v = z3.Function("load%d" % abs(n), BYTES, z3.BitVecSort(33), z3.BitVecSort(8 * abs(n)))(memory, e)
    more = BITS[t] - v.size()
    return v if not more else z3.SignExt(more, v) if n < 0 else z3.ZeroExt(more, v)


def stored(memory, op, e, x):
    n = FIRST_STORE[op][1]
    return z3.Function("store%d" % n, BYTES, z3.BitVecSort(33), z3.BitVecSort(8 * n), BYTES)(memory, e, z3.Extract(8 * n - 1, 0, x))


class Bytes:
    """The body of a function. unknown: what a number in the file is that stands at a place, in the place of one byte there."""
    def __init__(self, shape):
        # Variables that nobody names, so that the function has more registers than a cell can name.
        self.b, self.unknown = [1] + u(shape.more) + [0x7F] if shape.more else [0], {}
        self.shape = shape
        self.put(shape.body)
        self.b.append(0x0B)

    def number(self, x):
        self.unknown[len(self.b)] = x
        self.b.append(0x80)  # the first byte of a long number: a short one the core reads on the spot

    def put(self, body):
        b, shape = self.b, self.shape
        for one in body:
            op, *rest = one
            if op == "const":
                b.append(CONST[rest[0]])
                self.number(rest[1])
            elif op in ("block", "loop", "if"):
                gives = rest[0]
                b += [{"block": 2, "loop": 3, "if": 4}[op], shape.types.index(gives) if isinstance(gives, tuple) else TYPE[gives] if gives else 0x40]
                self.put(rest[1])
                if op == "if" and len(rest) > 2:
                    b.append(5)
                    self.put(rest[2])
                b.append(0x0B)
            elif op == "br_table":
                b += [0x0E] + u(len(rest[0]) - 1)
                for l in rest[0]:
                    b += u(l)
            elif op == "call_indirect":
                b += [0x11] + u(len(shape.types)) + [0]  # the type of the first function of C#
            elif isinstance(op, str):
                b += [{"get": 0x20, "set": 0x21, "tee": 0x22, "global.get": 0x23, "global.set": 0x24, "br": 0x0C, "br_if": 0x0D, "return": 0x0F, "call": 0x10, "drop": 0x1A, "select": 0x1B, "unreachable": 0, "nop": 1, "size": 0x3F, "grow": 0x40}[op]]
                for r in rest:
                    b += u(r)
                if op in ("size", "grow"):
                    b.append(0)
            elif op in FIRST_LOAD or op in FIRST_STORE:
                b += [op, 0]
                self.number(rest[0])
            elif op >= 0x100:
                b += [0xFC, op - 0x100]
            else:
                b.append(op)


class Shape:
    """A function: the types of its parameters and results, and its instructions. globals: their types; those that never change have a value of their own, (type, value)."""
    def __init__(self, params, results, body, globals=(I32, I64, I32), functions=(), types=(), more=0, distant=False, name=""):
        """types: of blocks that take or give several, ([..], [..]). more: so many variables more. distant: as if a jump were longer than 16 bits."""
        self.types, self.more, self.distant = list(types), more, distant
        self.params, self.results, self.body, self.globals, self.functions, self.name = list(params), list(results), body, list(globals), list(functions), name


# The places of the store's lists that this function's things have: other ones than in the module, so that a mix-up shows. The global variable 2 is behind the window that a cell can name.
GLOBAL_AT = [3, 9, 5000, 4]
FUNCTION_AT = 7
HOST = ([I32, I32], [I32])  # What functions of C# take and give when a shape does not say it.


class Machine:
    def __init__(self, program, ctx, shape, abstract=False):
        """abstract: the cells for memory are what MEMORY says of them."""
        self.p, self.ctx, self.shape, self.abstract = program, ctx, shape, abstract
        self.calls = 0
        self.events = []
        p = program
        p.statics["PocketWasm.NoWords::List"] = Arr(0)
        given = Arr(1 << 16, lambda i: V(64, z3.BitVec("r%d" % i, 64)))
        self.globals = Arr(8192, lambda i: V(64, z3.BitVec("g%d" % i, 64)))
        limits = Obj("PocketWasm.Limits", Registers=V(32, 60000), Depth=V(32, 200), Bytes=V(64, 1 << 40), Fuel=V(64, 1 << 40))
        self.store = store = Obj("PocketWasm.Store", limits=limits, Stack=given, Globals=self.globals, Fuel=V(64, 1 << 40), unclean=V(32, 4096), depth=V(32, 0), deep=V(32, 100), frames=Arr(303, V(32, 0)), level=V(32, 0), nesting=V(32, 1), taken=V(64, 0))
        self.functions = Arr(64, None)
        store.f["Functions"] = self.functions
        self.main = Obj("PocketWasm.Memory", Store=store)
        self.begin("m")
        self.module = Obj("PocketWasm.Module")
        kind = lambda params, results: Obj("PocketWasm.FuncType", Params=self.types(params), Results=self.types(results), Id=V(32, 1))
        self.home = home = Obj("PocketWasm.Instance", Module=self.module, Main=self.main, Store=store)
        items = []
        for k, (params, results) in enumerate(shape.functions or [HOST]):
            f = Obj("PocketWasm.Function", Type=kind(params, results), Address=V(32, FUNCTION_AT + k), Host=Obj("PocketWasm.HostFunction"), Home=None, Store=store, Frame=V(32, 1 << 30), kinds=(params, results), number=k)
            self.functions.d[FUNCTION_AT + k] = f
            items.append(f)
        fixed = []
        for k, t in enumerate(shape.globals):
            t, value = t if isinstance(t, tuple) else (t, None)
            if value is not None:
                self.globals.d[GLOBAL_AT[k]] = V(64, value)
            fixed.append(Obj("PocketWasm.Global", Address=V(32, GLOBAL_AT[k]), Mutable=V(32, int(value is None)), Type=V(32, TYPE[t])))
        home.f["Items"] = Arr(5, None, {0: self.array(items), 1: Arr(0), 2: self.array([self.main]), 3: self.array(fixed), 4: Arr(0)})
        self.module.f["Types"] = home.f["Types"] = self.array([kind(*t) for t in shape.types + (shape.functions or [HOST])[:1]])
        self.bytes = Bytes(shape)
        self.module.f["Bytes"] = self.array([V(32, x) for x in self.bytes.b])
        self.function = f = Obj("PocketWasm.Function", Type=kind(shape.params, shape.results), Address=V(32, 2), Home=home, Store=store, Start=V(32, 0), End=V(32, len(self.bytes.b)), Frame=V(32, 1 << 30), Host=None)
        self.functions.d[2] = f
        self.back = None
        p.own = {
            **{n: partial(self.number, n + "(", extend) for n, extend in (("PocketWasm.Reader::S", z3.SignExt), ("PocketWasm.Reader::Large", z3.ZeroExt), ("PocketWasm.Reader::Fixed", z3.ZeroExt))},
            "PocketWasm.Fail::Trap": self.fail("Trap"), "PocketWasm.Fail::Limit": self.fail("Limit"), "PocketWasm.Fail::Invalid": self.fail("Invalid"), "PocketWasm.Fail::Malformed": self.fail("Malformed"), "PocketWasm.Fail::Memory": self.fail("Limit"),
            "PocketWasm.Store::Trap": lambda ctx, a: self.end("Trap", a[3]), "PocketWasm.Store::At(PocketWasm.Function,System.Int32)": lambda ctx, a: None, "PocketWasm.Store::Dead": lambda ctx, a: "unreachable",
            "PocketWasm.Store::Indirect": self.indirect, "PocketWasm.Store::Target": lambda ctx, a: V(32, 77), "PocketWasm.Instance::Table": lambda ctx, a: None,
            "PocketWasm.Compiler::Aim": self.aim, "PocketWasm.Store::CallHost": self.host, "PocketWasm.Cell::At": self.cell, "PocketWasm.Store::Grow": self.grow,
        }
        if not ctx.exact:
            p.own["PocketWasm.Numerics::Rare"] = self.rare

    def types(self, l):
        return self.array([V(32, TYPE[t]) for t in l])

    def array(self, l):
        return Arr(len(l), None, dict(enumerate(l)))

    # ---- in the place of methods

    def fail(self, kind):
        return lambda ctx, a: self.end(kind, a[0])

    def end(self, kind, message):
        raise Ended(kind, message)

    def original(self, ctx, start, a):
        name = self.p.name(start)
        return self.p.run(ctx, self.p.methods[name], list(a), name)

    def number(self, name, extend, ctx, a):
        reader = a[0]
        at = self.p.field(reader, "P").v
        if at in self.bytes.unknown:
            reader.f["P"] = V(32, at + 1)
            x = self.bytes.unknown[at]
            return V(64, x if x.size() == 64 else extend(32, x))
        return self.original(ctx, name, a)

    def cell(self, ctx, a):
        code, pc = a = list(a)
        if type(pc.v) is not int:
            pc = a[1] = ctx.one(pc)
        if self.back is not None and pc.v <= self.last:
            raise Ended("Back", pc.v)
        self.last = pc.v
        self.ran.append(pc.v)
        if self.abstract:
            i = bv(code.get(pc.v))
            if z3.is_bv_value(op := z3.simplify(z3.Extract(7, 0, i))) and op.as_long() in MEMORY:
                return self.touch(i)
        return self.p.run(ctx, self.p.methods[self.p.name("PocketWasm.Cell::At(")], a, "PocketWasm.Cell::At(System.Int64[],System.Int32)")

    def touch(self, i):
        """A cell for memory. Then the main loop gets one that copies a register to itself."""
        s = self.store.f["Stack"]
        e, op = reached(i, lambda k: cut(bv(s.get(k.as_long())), 32))
        t, n = {**FIRST_LOAD, **FIRST_STORE}[op]
        if outside(self.ctx, e, abs(n), self.pieces):
            self.end("Trap", "out of bounds memory access")
        d = z3.simplify(z3.Extract(19, 8, i)).as_long()
        if op in FIRST_LOAD:
            s.d[d] = wide(self.ctx, loaded(self.bytes_, op, e))
        else:
            self.bytes_ = stored(self.bytes_, op, e, bv(s.get(d)))
        return V(64, 0x20 | d << 8 | d << 20)

    def begin(self, name):
        """Another memory."""
        self.memory = Words(self.ctx, name)
        self.pieces, self.bytes_ = self.memory.n, z3.Const(name + ".bytes", BYTES)
        self.main.f.update(Words=self.memory, size=V(64, z3.ZeroExt(32, self.pieces) << 16))

    def aim(self, ctx, a):
        if self.shape.distant and self.first:
            a[0].f["distant"] = a[0].f["again"] = V(32, 1)
            self.first = False
        return self.original(ctx, "PocketWasm.Compiler::Aim(", a)

    first = True

    def indirect(self, ctx, a):
        self.events.append(("indirect", 0, [cut(bv(a[2]), 32)], self.variables(), self.bytes_))
        return self.functions.get(FUNCTION_AT)

    def rare(self, ctx, a):
        """instructions.py proves that Numerics.Rare is what the standard says, whatever stands above the bits of a type. Here it is a function of which nothing else is known."""
        cell, x, y = a
        op = cell.v & 0xFF if type(cell.v) is int else z3.simplify(z3.Extract(7, 0, cell.v)).as_long()
        op = op - 0xE8 + 0x100 if op >= 0xE8 else op
        return wide(ctx, some(ctx, op, *[cut(v, BITS[t]) for v, t in zip((bv(x), bv(y)), OPS[op][1])]))

    def host(self, ctx, a):
        """A function of C#: it gets its arguments, gives anything, and may have changed the global variables and the memory."""
        _, f, at, _ = a
        s = self.store.f["Stack"]
        params, results = f.f["kinds"]
        self.events.append(("call", f.f["number"], [cut(bv(s.get(at.v + i)), BITS[t]) for i, t in enumerate(params)], self.variables(), self.bytes_))
        self.calls += 1
        k = self.calls
        for i, t in enumerate(results):
            v = z3.BitVec("h%d.%d.%d" % (k, i, BITS[t]), BITS[t])
            s.d[at.v + i] = V(64, wide(ctx, v).v)
        for i, t in enumerate(self.shape.globals):
            if not isinstance(t, tuple):
                self.globals.d[GLOBAL_AT[i]] = V(64, z3.BitVec("g%d.%d" % (GLOBAL_AT[i], k), 64))
        self.begin("m%d" % k)
        return None

    def grow(self, ctx, a):
        by = cut(bv(a[3]), 32)
        self.events.append(("grow", 0, [by], self.variables(), self.bytes_))
        self.calls += 1
        self.begin("m%d" % self.calls)
        return wide(ctx, z3.BitVec("h%d.0.32" % self.calls, 32))

    def variables(self):
        return [cut(bv(self.globals.get(GLOBAL_AT[i])), BITS[t[0] if isinstance(t, tuple) else t]) for i, t in enumerate(self.shape.globals)]

    def kinds(self):
        """The names of the cells that ran, for those that only the register code has."""
        r = set()
        for pc in self.ran:
            op = cut(bv(self.code[pc]), 8)
            r.add(CELLS.get(op.as_long()) if z3.is_bv_value(op) else None)
        return r - {None}

    # ---- the two

    def compile(self):
        ctx, p = self.ctx, self.p
        c = Obj("PocketWasm.Compiler")
        p.call(ctx, p.name("PocketWasm.Compiler::.ctor("), [c, self.store])
        self.compiler = c
        p.call(ctx, p.name("PocketWasm.Compiler::Compile("), [c, self.function])
        f = self.function.f
        self.code = [f["Code"].get(i) for i in range(f["Code"].n)]
        self.L = f["Locals"].v
        self.max = c.f["max"].v

    def run(self, back=False):
        """What the main loop did: how it ended, with the results, and everything that others see."""
        self.ran, self.last = [], -1
        self.back = True if back else None
        try:
            self.p.call(self.ctx, self.p.name("PocketWasm.Store::Run("), [self.store, self.function, V(32, 0)])
            s = self.store.f["Stack"]
            end = ("return", [cut(bv(s.get(i)), BITS[t]) for i, t in enumerate(self.shape.results)])
        except Ended as e:
            if e.kind == "Back":
                end = ("back", e.message)
            else:
                # Store.Converted: the checks of arrays are the checks of the memory.
                kind, message = ("Trap", "out of bounds memory access") if e.kind == "IndexOutOfRangeException" else (e.kind, e.message)
                end = ("end", kind, message)
        return end


def cut(x, w):
    return z3.simplify(z3.Extract(w - 1, 0, x)) if x.size() > w else x


def wide(ctx, x):
    """A register with this number. What stands above 32 bits can be anything."""
    return V(64, x if x.size() == 64 else z3.Concat(ctx.new("above", 32), x))


def some(ctx, op, x, y=None):
    """An operation of Numerics.Rare as a function of which nothing is known but where it ends in a trap."""
    name, takes, gives = OPS[op]
    w = BITS[takes[0]]
    if name.startswith(("div", "rem")):
        if ctx.branch(y == 0):
            raise Ended("Trap", "integer divide by zero")
        if name == "div_s" and ctx.branch(z3.And(x == 1 << w - 1, y == -1)):
            raise Ended("Trap", "integer overflow")
    if name in ("trunc_s", "trunc_u"):
        if ctx.branch(unknown("no number", [V(w, x)], 1)):
            raise Ended("Trap", "invalid conversion to integer")
        if ctx.branch(unknown("too large for " + gives + name, [V(w, x)], 1)):
            raise Ended("Trap", "integer overflow")
    return unknown("op%x" % op, [V(w, v) for v in (x, y) if v is not None], BITS[gives])
