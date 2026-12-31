"""Runs the IL of the core with unknown numbers, for the proofs beside it. What il2cpp gets is what runs here: build.sh.

A number is known (a Python int) or unknown (a term of Z3). Where a branch asks for something unknown, the program runs once for each answer that can be: every() begins it anew with other decisions, so nothing has to be copied.
What C# or the standard of .NET leaves open is a duty, which duty() gives to Z3 at once: a shift by more than the bits, a conversion of a number that has no place in the type, an array read where the core told il2cpp to leave the check out.

This file is what one has to believe, with Z3, the description of WebAssembly in standard.py and the few functions of .NET below; trust.py compares it with .NET on known numbers."""
import json
import z3

M32, M64 = (1 << 32) - 1, (1 << 64) - 1


class V:
    """A whole number of 32 or 64 bits. b: the question whose answer it is, if it is one."""
    __slots__ = ("w", "v", "b")

    def __init__(self, w, v, b=None):
        if type(v) is int:
            v &= (1 << w) - 1
        else:
            v = z3.simplify(v)
            if z3.is_bv_value(v):
                v = v.as_long()
        self.w, self.v, self.b = w, v, b

    def __repr__(self):
        return "V%d(%s)" % (self.w, self.v)


class F:
    """A floating point number of 32 or 64 bits, as its bits. A whole number without a sign that is on its way to one (conv.r.un): whole."""
    __slots__ = ("w", "v", "whole")

    def __init__(self, w, v, whole=False):
        self.w, self.v, self.whole = w, V(w, v).v, whole


class Obj:
    def __init__(self, type, **f):
        self.type, self.f = type, f


class St(Obj):
    """A struct: copied when it is read."""
    def copy(self):
        r = St(self.type)
        r.f = {k: v.copy() if isinstance(v, St) else v for k, v in self.f.items()}
        return r


class Arr:
    """An array of n elements. first: what an element is that nobody wrote yet."""
    def __init__(self, n, first=None, d=None):
        self.n, self.first, self.d, self.piece = n, first, d if d is not None else {}, None

    def get(self, i):
        if i not in self.d:
            self.d[i] = self.first(i) if callable(self.first) else self.first
        return self.d[i]


class Words:
    """The memory of a module as the core has it: a list of pieces, of which some are not there. n: how many (a term of 32 bits). word: what stands in each word, also what the core says of a piece that is not there: 0. missing: which pieces are not there."""
    def __init__(self, ctx, name="m"):
        self.n = z3.BitVec(name + ".pieces", 32)
        ctx.assume(z3.ULE(self.n, 65536))
        self.word = z3.Array(name + ".word", z3.BitVecSort(30), z3.BitVecSort(32))
        self.missing = self.missing0 = z3.Array(name + ".missing", z3.BitVecSort(32), z3.BoolSort())
        self.first = self.word

    def known(self, at):
        """What is true of the word at a place before anything ran: a piece that is not there holds 0."""
        return z3.Implies(z3.Select(self.missing0, z3.ZeroExt(16, z3.Extract(29, 14, at))), z3.Select(self.first, at) == 0)


class Piece:
    def __init__(self, of, k):
        self.of, self.k = of, k


class Ended(Exception):
    """A trap, or any other end. kind: Trap, Limit, Invalid, Malformed, or the name of an exception of .NET."""
    def __init__(self, kind, message=""):
        super().__init__(kind, message)
        self.kind, self.message = kind, message


class Wrong(Exception):
    """A duty that does not hold, with the numbers for which it does not."""


class Never(Exception):
    """This way cannot be, which only a later question showed."""


class Unsure(Exception):
    """Z3 gave no answer in time."""


class Ctx:
    """One run. exact: floating point as IEEE 754 has it. Otherwise each operation is a function of its operands of which nothing is known, which is enough where the same operation has to come out of two programs."""
    def __init__(self, decisions=(), exact=False, seconds=60):
        self.decisions, self.at, self.open = list(decisions), 0, []
        self.exact, self.facts, self.count, self.duties, self.seconds = exact, [], 0, 0, seconds
        self.unsure = False
        self.solver = z3.Solver()
        self.solver.set("timeout", seconds * 1000)

    def new(self, name, bits):
        self.count += 1
        return z3.BitVec("%s!%d" % (name, self.count), bits)

    def assume(self, fact):
        self.facts.append(fact)
        self.solver.add(fact)

    def can(self, what):
        """Whether it can be, as far as Z3 knows in time."""
        self.solver.push()
        self.solver.add(what)
        r = self.solver.check()
        self.solver.pop()
        self.unsure |= r == z3.unknown
        return r != z3.unsat

    def branch(self, what):
        if type(what) is bool:
            return what
        what = z3.simplify(what)
        if z3.is_true(what):
            return True
        if z3.is_false(what):
            return False
        if self.at < len(self.decisions):
            r, asked = self.decisions[self.at]
            # Z3 may write the same question in another order.
            if not asked.eq(what) and self.can(asked != what):
                raise Wrong("another question than the first time: %s" % what)
        elif not self.can(what):
            r = False
        elif not self.can(z3.Not(what)):
            r = True
        else:
            r = True
            self.open.append(self.decisions[:self.at] + [(False, what)])
        if self.at == len(self.decisions):
            self.decisions.append((r, what))
        self.at += 1
        self.assume(what if r else z3.Not(what))
        return r

    def one(self, x, most=300):
        """An unknown number that can only be a few, such as a place in a table of jumps: each of them in a way of its own."""
        for _ in range(most):
            # The number is a part of the way. Z3 may name another one when it is asked again, and then one of them would be left out.
            if self.at == len(self.decisions):
                self.decisions.append(self.some(x))
            v = z3.BitVecVal(self.decisions[self.at], x.w)
            self.at += 1
            if self.branch(bv(x) == v):
                return V(x.w, v)
        raise Wrong("a number that can be too many: %s" % x.v)

    def some(self, x):
        """One of the numbers that it can be."""
        solver, r = self.solver, self.solver.check()
        if r == z3.unknown:
            # The other way, as in duty.
            solver = z3.Tactic("qffpbv" if self.exact else "smt").solver()
            solver.set("timeout", self.seconds * 1000)
            solver.add(self.solver.assertions())
            r = solver.check()
        if r == z3.unsat:
            raise Never()
        if r == z3.unknown:
            raise Unsure("which numbers %s can be" % x.v)
        return solver.model().eval(bv(x), model_completion=True).as_long()

    def duty(self, what, words):
        """This has to be true on this way, for all numbers."""
        self.duties += 1
        if type(what) is bool:
            if not what:
                raise Wrong(words)
            return
        what = z3.simplify(what)
        if z3.is_true(what):
            return
        self.solver.push()
        self.solver.add(z3.Not(what))
        self.solver.set("timeout", min(3000, self.seconds * 1000))
        r = self.solver.check()
        model = self.solver.model() if r == z3.sat else None
        if r == z3.unknown:
            # The other way: everything as single bits.
            bits = z3.Tactic("qffpbv" if self.exact else "smt").solver()
            bits.set("timeout", self.seconds * 1000)
            bits.add(self.solver.assertions())
            r = bits.check()
            model = bits.model() if r == z3.sat else None
        self.solver.pop()
        self.solver.set("timeout", self.seconds * 1000)
        if r == z3.sat:
            raise Wrong("%s\n    for %s" % (words, ", ".join(sorted("%s = %s" % (d.name(), short(model[d])) for d in model.decls() if d.arity() == 0))))
        if r != z3.unsat:
            raise Unsure(words)


def short(x):
    return hex(x.as_long()) if z3.is_bv_value(x) else str(x).replace("\n", " ")[:120]


def every(run, exact=False, seconds=60, most=100000):
    """Calls run(ctx) once for each way through it. Gives how many ways and how many duties there were."""
    todo, ways, duties = [[]], 0, 0
    while todo:
        ctx = Ctx(todo.pop(), exact, seconds)
        try:
            run(ctx)
        except Never:
            if not ctx.unsure:
                raise Wrong("what is assumed of this way contradicts itself")
        except Wrong as e:
            # Where Z3 did not know in time whether this way can be at all, it was gone all the same: what is wrong on it says something only with numbers that lead there.
            r = ctx.solver.check() if ctx.unsure else z3.sat
            if r == z3.unknown:
                raise Unsure("whether this way can be, on which: %s" % e)
            if r == z3.sat:
                raise
        # A way that cannot be proves nothing. It is one only where Z3 did not know in time that it cannot.
        ctx.duties += 1
        if ctx.solver.check() == z3.unsat and not ctx.unsure:
            raise Wrong("what is assumed of this way contradicts itself")
        todo += ctx.open
        ways += 1
        duties += ctx.duties
        if ways > most:
            raise Wrong("more than %d ways" % most)
    return ways, duties


# ---- terms

def bv(x, w=None):
    """A V, or a known number, as a term."""
    if isinstance(x, (V, F)):
        return z3.BitVecVal(x.v, x.w) if type(x.v) is int else x.v
    return z3.BitVecVal(x, w) if type(x) is int else x


def signed(v, w):
    return v - (1 << w) if v >> w - 1 else v


SORT = {32: z3.Float32(), 64: z3.Float64()}
RNE, RTZ, RTP, RTN = z3.RNE(), z3.RTZ(), z3.RTP(), z3.RTN()


def fp(x):
    return z3.fpBVToFP(bv(x), SORT[x.w])


def quiet(b, w):
    """Whether these bits are a quiet NaN."""
    e = 8 if w == 32 else 11
    return z3.Extract(w - 2, w - 2 - e, b) == (1 << e + 1) - 1


def plain(b, w):
    """Whether these bits are the NaN that the standard calls canonical, with any sign."""
    return z3.Extract(w - 2, 0, b) == ((1 << (9 if w == 32 else 12)) - 1 << (22 if w == 32 else 51))


def is_nan(b, w):
    e = 8 if w == 32 else 11
    return z3.And(z3.Extract(w - 2, w - 1 - e, b) == (1 << e) - 1, z3.Extract(w - 2 - e, 0, b) != 0)


def rounded(ctx, value, w, given):
    """The bits of a result of the processor. When it is a NaN, nothing is known but what IEEE 754 and the processors of today promise: it is a quiet one, and the canonical one when each NaN that went in was."""
    r = ctx.new("nan", w)
    ctx.assume(z3.If(z3.fpIsNaN(value), z3.And(quiet(r, w), z3.Implies(z3.And([z3.Or(z3.Not(is_nan(bv(g), g.w)), plain(bv(g), g.w)) for g in given]), plain(r, w))), z3.fpBVToFP(r, SORT[w]) == value))
    return F(w, r)


UF = {}


def unknown(name, given, w):
    """A function of which nothing is known but that it is one."""
    key = (name, tuple(g.w for g in given), w)
    if key not in UF:
        UF[key] = z3.Function("%s.%d" % (name, len(UF)), *[z3.BitVecSort(g.w) for g in given], z3.BoolSort() if w == 1 else z3.BitVecSort(w))
    return UF[key](*[bv(g) for g in given])


def compare(ctx, how, a, b):
    """how: eq, lt or un (one of the two is no number)."""
    if ctx.exact:
        x, y = fp(a), fp(b)
        return {"eq": z3.fpEQ, "lt": z3.fpLT, "un": lambda x, y: z3.Or(z3.fpIsNaN(x), z3.fpIsNaN(y))}[how](x, y)
    return unknown(how, [a, b], 1) if how == "lt" else either(how, a, b, 1)


def either(name, a, b, w):
    """A function that does not care which of the two is the first."""
    return z3.If(z3.ULE(bv(a), bv(b)), unknown(name, [a, b], w), unknown(name, [b, a], w))


def product(ctx, a, b):
    """Of two whole numbers in the main loop. One of 64 bits is hard for Z3, so where nothing is asked of it but that it is the same, it is a function that nothing is known of."""
    return V(a.w, a.v * b.v if ctx.exact or a.w == 32 else either("product", a, b, a.w))


def calculate(ctx, name, given, w=None):
    """add sub mul div sqrt floor ceil trunc nearest convert: the result in w bits."""
    w = w or given[0].w
    if not ctx.exact:
        return F(w, unknown(name, given, w))
    x = [fp(g) for g in given]
    value = {
        "add": lambda: z3.fpAdd(RNE, *x), "sub": lambda: z3.fpSub(RNE, *x), "mul": lambda: z3.fpMul(RNE, *x), "div": lambda: z3.fpDiv(RNE, *x), "sqrt": lambda: z3.fpSqrt(RNE, *x),
        "floor": lambda: z3.fpRoundToIntegral(RTN, *x), "ceil": lambda: z3.fpRoundToIntegral(RTP, *x), "trunc": lambda: z3.fpRoundToIntegral(RTZ, *x), "nearest": lambda: z3.fpRoundToIntegral(RNE, *x),
        "convert": lambda: z3.fpFPToFP(RNE, x[0], SORT[w]) if given[0].w != w else x[0],
    }[name]()
    return rounded(ctx, value, w, given)


# ---- IL

class Program:
    """A DLL. own: functions of Python in the place of methods, name: f(ctx, arguments)."""
    def __init__(self, path):
        d = json.load(open(path, encoding="utf-8"))
        self.methods, self.fields, self.own = d["methods"], d["fields"], {}
        self.by = {}
        for name in self.methods:
            self.by.setdefault(name.split("(")[0], []).append(name)
        self.used, self.statics = set(), {}

    def name(self, start):
        """The one method whose name begins so."""
        found = [m for m in self.methods if m.startswith(start)]
        if len(found) != 1:
            raise KeyError("%s: %d methods" % (start, len(found)))
        return found[0]

    def empty(self, type):
        """What a field or an array of a type holds before anybody writes."""
        if type in ("System.Int64", "System.UInt64"):
            return V(64, 0)
        if type in ("System.Int32", "System.UInt32", "System.Byte", "System.Boolean", "System.Int16", "System.UInt16", "System.Char", "System.SByte"):
            return V(32, 0)
        if type in ("System.Single", "System.Double"):
            return F(32 if type == "System.Single" else 64, 0)
        if type == "PocketWasm.Ins" or type.startswith(("System.Span`1", "System.ReadOnlySpan`1")):
            return St(type)
        return None

    def field(self, o, name):
        if o is None:
            raise Ended("NullReferenceException", name)
        if name not in o.f:
            t = self.fields.get("%s::%s" % (o.type, name)) or next((f for n, f in self.fields.items() if n.endswith("::" + name)), None)
            o.f[name] = self.empty(t["type"] if t else "System.Int32")
        return o.f[name]

    def new(self, type, **f):
        return Obj(type, **f)

    # ---- places

    def load(self, ctx, r):
        kind = r[0]
        if kind == "l":
            x = r[1][r[2]]
        elif kind == "f":
            x = self.field(r[1], r[2])
        elif kind == "e":
            x = r[1].get(r[2])
        else:  # a word of the memory
            return V(32, z3.Select(r[1].word, r[2]))
        return x

    def store(self, ctx, r, x):
        kind = r[0]
        if kind == "l":
            r[1][r[2]] = x
        elif kind == "f":
            r[1].f[r[2]] = x
        elif kind == "e":
            r[1].d[r[2]] = x
        else:
            r[1].word = z3.Store(r[1].word, r[2], bv(x))

    def index(self, ctx, a, i, unchecked=False):
        """The element i of an array: a place. What .NET checks is an end; what il2cpp leaves out is a duty."""
        if a is None:
            if unchecked:
                raise Wrong("an array that is not there, without a check")
            raise Ended("NullReferenceException")
        if isinstance(a, Words):
            inside = z3.ULT(bv(i), a.n)
            if unchecked:
                ctx.duty(inside, "a place in the list of pieces, without a check")
            elif not ctx.branch(inside):
                raise Ended("IndexOutOfRangeException")
            return ("p", a, bv(i))
        if isinstance(a, Arr) and a.piece is not None:
            a = a.piece
        if isinstance(a, Piece):
            inside = z3.ULT(bv(i), 1 << 14)
            if unchecked:
                ctx.duty(inside, "a word of a piece, without a check")
                ctx.duty(z3.Not(z3.Select(a.of.missing, a.k)), "a piece that is not there, without a check")
            elif not ctx.branch(inside):
                raise Ended("IndexOutOfRangeException")
            return ("w", a.of, z3.simplify(z3.Concat(z3.Extract(15, 0, a.k), z3.Extract(13, 0, bv(i)))))
        if type(i.v) is not int:
            if a.n > 300:
                raise Wrong("an unknown place in an array: %s" % i.v)
            i = ctx.one(i)
        k = signed(i.v, i.w)
        if not 0 <= k < a.n:
            if unchecked:
                raise Wrong("place %d of an array of %d, without a check" % (k, a.n))
            raise Ended("IndexOutOfRangeException")
        return ("e", a, k)

    # ---- running

    def call(self, ctx, name, args):
        own = self.own.get(name) or self.own.get(name.split("(")[0])
        if own:
            return own(ctx, args)
        m = self.methods.get(name)
        if m is None:
            return dotnet(self, ctx, name, args)
        self.used.add(name)
        return self.run(ctx, m, list(args), name)

    def run(self, ctx, m, args, name, pc=0, locals=None):
        code = m["code"]
        if locals is None:
            locals = [self.empty(t) for t in m["locals"]]
        s = []
        push, pop = s.append, s.pop
        without = m["without"]
        while True:
            op, x = code[pc]
            pc += 1
            head, _, tail = op.partition(".")
            if head == "ldloc":
                v = locals[x if tail in ("s", "") else int(tail)]
                push(v.copy() if isinstance(v, St) else v)
            elif head == "ldarg":
                v = args[x if tail in ("s", "") else int(tail)]
                push(v.copy() if isinstance(v, St) else v)
            elif op == "ldc.i8":
                push(V(64, int(x)))
            elif op in ("ldc.r8", "ldc.r4"):
                push(F(64 if op == "ldc.r8" else 32, int(x)))
            elif head == "ldc":
                push(V(32, x if x is not None else -1 if tail == "i4.m1" else int(tail[3:])))
            elif head == "stloc":
                locals[x if tail in ("s", "") else int(tail)] = pop()
            elif head == "starg":
                args[x] = pop()
            elif head == "ldloca":
                push(("l", locals, x))
            elif head == "ldarga":
                push(("l", args, x))
            elif op == "dup":
                push(s[-1])
            elif op == "pop":
                pop()
            elif op == "nop" or op in ("readonly.", "castclass", "volatile.", "constrained."):
                pass
            elif op == "ldnull":
                push(None)
            elif op == "ldstr":
                push(x[1:])
            elif op == "ret":
                return pop() if m["returns"] != "System.Void" else None
            elif op in ("br", "br.s"):
                pc = x
                if self.jumped:
                    self.jumped(name, pc, locals)
            elif op in ("brtrue", "brtrue.s", "brfalse", "brfalse.s"):
                if self.truth(ctx, pop()) == op.startswith("brt"):
                    pc = x
            elif head in BRANCHES:
                b, a = pop(), pop()
                if ctx.branch(question(ctx, BRANCHES[head], a, b, ".un" in op)):
                    pc = x
            elif op == "switch":
                k = pop()
                if type(k.v) is not int:
                    raise Wrong("a switch over an unknown number: %s" % k.v)
                if k.v < len(x):
                    pc = x[k.v]
            elif op in ("ceq", "cgt", "clt", "cgt.un", "clt.un"):
                b, a = pop(), pop()
                push(answer(question(ctx, op[1:3], a, b, op.endswith(".un"))))
            elif op in ARITHMETIC:
                b, a = pop(), pop()
                push(product(ctx, a, b) if op == "mul" and a.__class__ is V and name.startswith("PocketWasm.Store::Run(") else arithmetic(ctx, op, a, b))
            elif op == "neg":
                a = pop()
                push(F(a.w, bv(a) ^ (1 << a.w - 1)) if isinstance(a, F) else V(a.w, -a.v))
            elif op == "not":
                a = pop()
                push(V(a.w, ~a.v))
            elif head == "conv":
                push(convert(ctx, tail, pop()))
            elif op == "ldfld":
                o = pop()
                if isinstance(o, tuple):
                    o = self.load(ctx, o)
                v = self.field(o, x["field"].split("::")[1])
                push(v.copy() if isinstance(v, St) else v)
            elif op == "ldflda":
                o = pop()
                if isinstance(o, tuple):
                    o = self.load(ctx, o)
                n = x["field"].split("::")[1]
                self.field(o, n)
                push(("f", o, n))
            elif op == "stfld":
                v, o = pop(), pop()
                if isinstance(o, tuple):
                    o = self.load(ctx, o)
                if o is None:
                    raise Ended("NullReferenceException")
                o.f[x["field"].split("::")[1]] = narrow(x["type"], v)
            elif op == "ldsfld":
                push(self.statics[x["field"]])
            elif op == "initobj":
                self.store(ctx, pop(), self.empty(x) if self.empty(x) is not None else St(x))
            elif op == "ldlen":
                a = pop()
                if a is None:
                    if 1 in without:
                        raise Wrong("the length of an array that is not there, without a check")
                    raise Ended("NullReferenceException")
                push(V(64, z3.ZeroExt(32, a.n)) if isinstance(a, Words) else V(64, (1 << 14) if isinstance(a, Piece) else a.n))
            elif op == "ldelema":
                i, a = pop(), pop()
                push(self.index(ctx, a, i, 2 in without))
            elif head == "ldelem":
                i, a = pop(), pop()
                p = self.index(ctx, a, i, 2 in without)
                push(Piece(p[1], p[2]) if p[0] == "p" else self.load(ctx, p))
            elif head == "stelem":
                v, i, a = pop(), pop(), pop()
                p = self.index(ctx, a, i, 2 in without)
                if p[0] == "p":
                    # A new piece holds 0 everywhere, which is what the one that was not there held: see Words. It must not have been there.
                    ctx.duty(isinstance(v, Arr) and v.n == 1 << 14 and not v.d, "what comes into the list is a new piece")
                    ctx.duty(z3.Select(p[1].missing, p[2]), "a new piece in the place of one that was there")
                    p[1].missing = z3.Store(p[1].missing, p[2], False)
                    v.piece = Piece(p[1], p[2])
                else:
                    self.store(ctx, p, narrow({"i1": "System.Byte", "i2": "System.UInt16"}.get(tail), v))
            elif head == "ldind" or op == "ldobj":
                v = self.load(ctx, pop())
                push(v.copy() if isinstance(v, St) else v)
            elif head == "stind" or op == "stobj":
                v, r = pop(), pop()
                self.store(ctx, r, v)
            elif op == "newarr":
                n = pop()
                if type(n.v) is not int:
                    raise Wrong("an array of an unknown length")
                push(Arr(n.v, self.empty(x)))
            elif op == "newobj":
                given = [pop() for _ in range(x["count"])][::-1]
                type_ = x["method"].split("::")[0]
                if type_.startswith("System.Span"):
                    o = St(type_)
                    dotnet(self, ctx, x["method"], [("l", [o], 0)] + given)
                else:
                    o = Obj(type_)
                    if x["method"] in self.methods or x["method"].split("(")[0] in self.own:
                        self.call(ctx, x["method"], [o] + given)
                push(o)
            elif op in ("call", "callvirt"):
                k = x["count"] + (0 if x["isStatic"] else 1)
                given = s[len(s) - k:] if k else []
                del s[len(s) - k:]
                r = self.call(ctx, x["method"], given)
                if x["returns"] != "System.Void":
                    push(r)
            elif op == "leave" or op == "leave.s":
                s.clear()
                pc = x
            else:
                raise NotImplementedError(op + " in " + name)

    # Called at each jump without a question; cells.py watches the way back of a loop.
    jumped = None

    def truth(self, ctx, a):
        if isinstance(a, V):
            if type(a.v) is int:
                return a.v != 0
            return ctx.branch(a.b if a.b is not None else a.v != 0)
        if isinstance(a, Piece):
            return ctx.branch(z3.Not(z3.Select(a.of.missing, a.k)))
        return a is not None


BRANCHES = {"beq": "eq", "bne": "ne", "blt": "lt", "bgt": "gt", "ble": "le", "bge": "ge"}
ARITHMETIC = {"add", "sub", "mul", "and", "or", "xor", "shl", "shr", "shr.un", "div", "div.un", "rem", "rem.un"}


def narrow(type, v):
    if type in ("System.Byte", "System.Boolean"):
        return V(32, v.v & 0xFF)
    if type == "System.UInt16":
        return V(32, v.v & 0xFFFF)
    return v


def answer(b):
    if type(b) is bool:
        return V(32, int(b))
    return V(32, z3.If(b, z3.BitVecVal(1, 32), z3.BitVecVal(0, 32)), b)


def question(ctx, how, a, b, un):
    if isinstance(a, F):
        lt = lambda x, y: compare(ctx, "lt", x, y)
        no = compare(ctx, "un", a, b)
        if how == "eq":
            return compare(ctx, "eq", a, b)
        if how == "ne":  # bne.un, the only one there is
            return z3.Not(compare(ctx, "eq", a, b))
        r = {"lt": lambda: lt(a, b), "gt": lambda: lt(b, a), "le": lambda: z3.And(z3.Not(no), z3.Not(lt(b, a))), "ge": lambda: z3.And(z3.Not(no), z3.Not(lt(a, b)))}[how]()
        return z3.Or(r, no) if un else r
    if isinstance(a, Piece) or isinstance(b, Piece):
        one = a if isinstance(a, Piece) else b
        gone = z3.Select(one.of.missing, one.k)
        return gone if how == "eq" else z3.Not(gone)
    if not isinstance(a, V) or not isinstance(b, V):
        # References: eq, ne, and cgt.un with null, which asks whether it is there.
        return (a is b) == (how == "eq")
    if a.w != b.w:
        a, b = V(64, a.v if a.w == 64 else signed(a.v, 32) if type(a.v) is int else z3.SignExt(32, a.v)), V(64, b.v if b.w == 64 else signed(b.v, 32) if type(b.v) is int else z3.SignExt(32, b.v))
    if type(a.v) is int and type(b.v) is int:
        x, y = (a.v, b.v) if un else (signed(a.v, a.w), signed(b.v, b.w))
        return {"eq": x == y, "ne": x != y, "lt": x < y, "gt": x > y, "le": x <= y, "ge": x >= y}[how]
    x, y = bv(a), bv(b)
    if how in ("eq", "ne"):
        return x == y if how == "eq" else x != y
    if un:
        return {"lt": z3.ULT, "gt": z3.UGT, "le": z3.ULE, "ge": z3.UGE}[how](x, y)
    return {"lt": x < y, "gt": x > y, "le": x <= y, "ge": x >= y}[how]


ALL_KNOWN = False  # trust.py: then it calculates.


def divide(x, y, which, isSigned):
    """SMT-LIB says what a division is: of two numbers with a sign the one of their distances from 0, a quotient with the sign of both, a rest with that of x. The division of two natural numbers does not care about their bits, so here it is one function for 32 and for 64, of which only the division by 1 is known."""
    w = x.size()
    natural = lambda v: z3.ZeroExt(64 - w, v) if w < 64 else v
    away = lambda v: z3.If(v < 0, -v, v) if isSigned else v
    a, b = natural(away(x)), natural(away(y))
    if ALL_KNOWN:
        r = z3.UDiv(a, b) if which == "div" else z3.URem(a, b)
    else:
        r = z3.If(b == 1, a if which == "div" else z3.BitVecVal(0, 64), unknown("quotient" if which == "div" else "rest", [V(64, a), V(64, b)], 64))
    r = z3.Extract(w - 1, 0, r) if w < 64 else r
    if not isSigned:
        return r
    return z3.If((x < 0) != (y < 0) if which == "div" else x < 0, -r, r)


def arithmetic(ctx, op, a, b):
    if isinstance(a, F):
        assert a.w == b.w and op in ("add", "sub", "mul", "div"), op
        return calculate(ctx, op, [a, b])
    if op in ("shl", "shr", "shr.un"):
        ctx.duty(b.v < a.w if type(b.v) is int else z3.ULT(bv(b), a.w), "a shift by as many bits as there are")
        # By whole bytes: the place of an address in its word. Each is a way of its own, for the memory is a hard question otherwise.
        if type(b.v) is not int and not ctx.exact and z3.is_bv_value(low := z3.simplify(z3.Extract(2, 0, b.v))) and low.as_long() == 0:
            b = ctx.one(b)
        if type(a.v) is int and type(b.v) is int:
            return V(a.w, a.v << b.v if op == "shl" else a.v >> b.v if op == "shr.un" else signed(a.v, a.w) >> b.v)
        y = bv(b)
        y = z3.ZeroExt(32, y) if a.w > b.w else y if a.w == b.w else z3.Extract(a.w - 1, 0, y)
        return V(a.w, bv(a) << y if op == "shl" else z3.LShR(bv(a), y) if op == "shr.un" else bv(a) >> y)
    if a.w != b.w:
        raise Wrong("%s with %d and %d bits" % (op, a.w, b.w))
    if op.startswith(("div", "rem")):
        if ctx.branch(b.v == 0):
            raise Ended("DivideByZeroException")
        if op in ("div", "rem") and ctx.branch(z3.And(bv(b) == -1, bv(a) == 1 << a.w - 1)):
            raise Ended("OverflowException")
        x, y = bv(a), bv(b)
        return V(a.w, divide(x, y, op[:3], ".un" not in op))
    x, y = a.v, b.v
    if op == "and":
        return V(a.w, x & y)
    if op == "or":
        return V(a.w, x | y)
    if op == "xor":
        return V(a.w, x ^ y)
    return V(a.w, x * y if op == "mul" else x + y if op == "add" else x - y)


def convert(ctx, to, a):
    if to in ("r4", "r8"):
        w = 32 if to == "r4" else 64
        if isinstance(a, F) and not a.whole:
            return a if a.w == w else calculate(ctx, "convert", [a], w)
        if not ctx.exact:
            return F(w, unknown("whole%d" % isinstance(a, F), [a], w))
        # A whole number of 64 bits without a sign goes over another type in C#: two roundings.
        ctx.duty(not (isinstance(a, F) and a.w == 64), "conv.r.un of 64 bits")
        return rounded(ctx, (z3.fpUnsignedToFP if isinstance(a, F) else z3.fpSignedToFP)(RNE, bv(a), SORT[w]), w, [])
    if to == "r.un":
        return F(a.w, a.v, True)
    if to in ("u", "i"):
        to = "u8" if to == "u" else "i8"
    bits, isSigned = int(to[1]) * 8, to[0] == "i"
    w = 64 if bits == 64 else 32
    if isinstance(a, F):
        # Only numbers that have a place there: what others give depends on the processor.
        assert ctx.exact and bits >= 32, to
        whole = z3.fpRoundToIntegral(RTZ, fp(a))
        most, least = (1 << bits - isSigned), -(1 << bits - 1) if isSigned else 0
        ctx.duty(z3.And(z3.fpGEQ(whole, z3.FPVal(least, SORT[a.w])), z3.fpLT(whole, z3.FPVal(most, SORT[a.w]))), "a conversion to a whole number that has no place there")
        return V(w, (z3.fpToSBV if isSigned else z3.fpToUBV)(RTZ, fp(a), z3.BitVecSort(bits)))
    if type(a.v) is int:
        v = a.v & (1 << bits) - 1 if bits < a.w else a.v if not isSigned or a.w == 64 else signed(a.v, a.w)
        return V(w, signed(v, bits) if isSigned and bits <= a.w else v)
    if bits > a.w:
        return V(64, (z3.SignExt if isSigned else z3.ZeroExt)(32, a.v))
    v = z3.Extract(bits - 1, 0, a.v)
    return V(w, (z3.SignExt if isSigned else z3.ZeroExt)(w - bits, v) if w > bits else v)


# ---- what the core takes from .NET

def dotnet(program, ctx, name, args):
    owner, _, rest = name.partition("::")
    what = rest.split("(")[0]
    if owner.startswith("System.Span`1"):
        this = program.load(ctx, args[0])
        if what == ".ctor":
            a = args[1]
            at, n = (args[2].v, args[3].v) if len(args) > 2 else (0, a.n)
            if not (0 <= signed(at, 32) and 0 <= signed(n, 32) and at + n <= a.n):
                raise Ended("ArgumentOutOfRangeException")
            this.f.update(a=a, at=at, n=n)
            return None
        if what == "get_Item":
            i = args[1]
            if type(i.v) is not int:
                raise Wrong("an unknown register: %s" % i.v)
            if i.v >= this.f["n"]:
                raise Ended("IndexOutOfRangeException")
            return ("e", this.f["a"], this.f["at"] + i.v)
    if owner == "System.BitConverter":
        a = args[0]
        if what in ("SingleToInt32Bits", "DoubleToInt64Bits"):
            return V(a.w, a.v)
        if what in ("Int32BitsToSingle", "Int64BitsToDouble"):
            return F(a.w, a.v)
    if owner == "System.Double" and what == "IsNaN":
        return answer(compare(ctx, "un", args[0], args[0]))
    if owner == "System.Math":
        if what == "Abs":
            return F(args[0].w, args[0].v & (1 << args[0].w - 1) - 1)
        known = {"Sqrt": "sqrt", "Floor": "floor", "Ceiling": "ceil", "Truncate": "trunc"}
        if what in known:
            return calculate(ctx, known[what], args)
    if owner == "System.Array":
        if what == "Resize":
            old, n = program.load(ctx, args[0]), args[1].v
            program.store(ctx, args[0], Arr(n, old.first, dict(old.d)))
            return None
        if what == "Copy" and len(args) == 3:
            args = [args[0], V(32, 0), args[1], V(32, 0), args[2]]
        if what == "Copy":
            a, i, b, k, n = args[0], args[1].v, args[2], args[3].v, args[4].v
            if i + n > a.n or k + n > b.n:
                raise Ended("ArgumentException")
            for j, v in enumerate([a.get(i + j) for j in range(n)]):
                b.d[k + j] = v
            return None
        if what == "Clear":
            a, i, n = args[0], args[1].v, args[2].v
            if i + n > a.n:
                raise Ended("IndexOutOfRangeException")
            for j in range(n):
                a.d[i + j] = V(64, 0)
            return None
    if owner == "System.Object":
        return None
    if name == "System.String::get_Chars(System.Int32)":
        return V(32, ord(args[0][args[1].v]))
    raise NotImplementedError(name)
