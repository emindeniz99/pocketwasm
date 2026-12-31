#!/usr/bin/env python3
"""rules.py FOLDER [--plant] [--file FILE]: for each instruction of Tiny and each rule of the standard about it, a module that breaks this rule and nothing else. The same module without the fault is right, and is asked too. FOLDER: what build.sh made; it needs dotnet and node.

V8 has to agree with each verdict, and the validator of Tiny too, with the reason that belongs to the rule. --plant takes each check out of Validator.cs, by itself, and names those that no module misses: a rule without a module. A module that is still refused, but for another reason, counts, for then .NET stopped it and not the validator. --file only writes the modules: name, 1 for a right one, the reason, base64.
Written from "Validation" of the standard, sections 3.1 to 3.4 of 2.0; what the parts left out of Tiny need is not here."""
import argparse, base64, collections, os, re, shutil, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "tools"))
from find_code import replace, tokens  # noqa: E402
from standard import F32, F64, I32, I64, OPS

FUNC, EXTERN = "funcref", "externref"
TYPES = [I32, I64, F32, F64, FUNC, EXTERN]
BYTE = {I32: 0x7F, I64: 0x7E, F32: 0x7D, F64: 0x7C, FUNC: 0x70, EXTERN: 0x6F}
VALUE = {I32: [0x41, 1], I64: [0x42, 1], F32: [0x43, 0, 0, 0x80, 0x3F], F64: [0x44, 0, 0, 0, 0, 0, 0, 0xF0, 0x3F], FUNC: [0xD0, 0x70], EXTERN: [0xD0, 0x6F]}
MISMATCH = "type mismatch"


def u(n):
    return [n] if n < 128 else [n & 127 | 128] + u(n >> 7)


def vec(l):
    return u(len(l)) + [b for x in l for b in x]


def flat(l):
    return [b for x in l for b in x]


def push(ts):
    return flat(VALUE[t] for t in ts)


class Module:
    """One with something of everything. Each test changes one thing of it."""
    def __init__(self):
        self.types = []
        self.functions = [([], []), ([I32, I64], [F32, F64]), ([], [])]  # the one that is tested stands first, behind them
        self.kinds = None
        self.bodies = [[0x0B], push([F32, F64]) + [0x0B], [0x0B]]
        self.locals = [[], [], []]
        self.tables = [(FUNC, 10, 20), (EXTERN, 10, None), (FUNC, 10, None)]
        self.memories = [(1, 2)]
        self.globals = [(t, 1, VALUE[t]) for t in TYPES] + [(t, 0, VALUE[t]) for t in TYPES]
        self.imports = []
        self.exports = [("f", 0, 0)]
        self.start = None
        self.elements = [u(5) + [0x70] + vec([[0xD2, 1, 0x0B]]), u(5) + [0x6F] + vec([[0xD0, 0x6F, 0x0B]]), [3, 0] + vec([[2]])]
        self.data = [[1, 1, 7]]
        self.count = True

    def type(self, takes, gives):
        t = (tuple(takes), tuple(gives))
        if t not in self.types:
            self.types.append(t)
        return self.types.index(t)

    def function(self, takes, gives, body, variables=()):
        self.functions.append((takes, gives))
        self.bodies.append(body + [0x0B])
        self.locals.append(list(variables))
        return self

    def bytes(self):
        numbers = [f if isinstance(f, int) else self.type(*f) for f in self.functions]
        limits = lambda a, b: [0] + u(a) if b is None else [1] + u(a) + u(b)
        part = lambda k, b, there=True: [k] + u(len(b)) + b if there else []
        code = [u(len(c)) + c for c in ([vec([u(n) + [BYTE[t]] for n, t in l]) + b for l, b in zip(self.locals, self.bodies)])]
        return bytes([0, 97, 115, 109, 1, 0, 0, 0]
                     + part(1, vec([[0x60] + vec([[BYTE[t]] for t in a]) + vec([[BYTE[t]] for t in b]) for a, b in self.types]))
                     + part(2, vec([vec([[ord(c)] for c in "m"]) + vec([[ord(c)] for c in n]) + d for n, d in self.imports]), bool(self.imports))
                     + part(3, vec([u(n) for n in numbers]))
                     + part(4, vec([[BYTE[t]] + limits(a, b) for t, a, b in self.tables]), bool(self.tables))
                     + part(5, vec([limits(a, b) for a, b in self.memories]), bool(self.memories))
                     + part(6, vec([[BYTE[t], m] + init + [0x0B] for t, m, init in self.globals]), bool(self.globals))
                     + part(7, vec([vec([[ord(c)] for c in n]) + [k] + u(i) for n, k, i in self.exports]))
                     + part(8, u(self.start or 0), self.start is not None)
                     + part(9, vec(self.elements), bool(self.elements))
                     + part(12, u(len(self.data)), self.count)
                     + part(10, vec(code)) + part(11, vec(self.data), bool(self.data)))


class Rules:
    def __init__(self):
        self.all = []
        self.names = set()

    def add(self, name, good, why, module):
        assert name not in self.names, name
        self.names.add(name)
        self.all.append((name, good, why, base64.b64encode(module.bytes()).decode()))

    def good(self, name, module):
        self.add(name, True, "", module)

    def bad(self, name, why, module):
        self.add(name, False, why, module)

    def body(self, name, takes, gives, body, why=None, variables=(), change=None):
        m = Module()
        if change:
            change(m)
        m.function(takes, gives, body, variables)
        self.add(name, why is None, why or "", m)

    def instruction(self, name, code, takes, gives, change=None):
        """All that the type of an instruction says: [takes] -> [gives]."""
        def one(what, before, results, why=None):
            self.body(name + ": " + what, [], results, before + code, why, change=change)
        one("right", push(takes), gives)
        for i, t in enumerate(takes):
            for w in TYPES:
                if w != t:
                    one("operand %d is %s" % (i, w), push(takes[:i] + [w] + takes[i + 1:]), gives, MISMATCH)
                    # The same where the operands below are of any type.
                    one("operand %d is %s in dead code" % (i, w), [0x00] + push([w] + takes[i + 1:]), gives, MISMATCH)
            one("%d operands" % i, push(takes[len(takes) - i:]), gives, MISMATCH)
            one("%d operands in dead code" % i, [0x00] + push(takes[len(takes) - i:]), gives)
            # Those of a block outside are not there.
            self.body("%s: %d operands in a block and the others outside" % (name, i), [], gives, push(takes[:len(takes) - i]) + [0x02, 0x40] + push(takes[len(takes) - i:]) + code + [0x1A] * len(gives) + [0x0B] + [0x1A] * (len(takes) - i) + push(gives), MISMATCH, change=change)
        for i, t in enumerate(gives):
            for w in TYPES:
                if w != t:
                    one("result %d is taken for %s" % (i, w), push(takes), gives[:i] + [w] + gives[i + 1:], MISMATCH)
        one("one result more is wanted", push(takes), [I32] + gives, MISMATCH)
        one("one result less is wanted", push(takes), gives[1:], MISMATCH) if gives else one("a value is left", push([I32] + takes), [], MISMATCH)

    @staticmethod
    def block(takes, gives):
        """The type of a block. Module.type numbers them in the order in which they come, so only forms without a number."""
        assert not takes and len(gives) < 2 or (takes, gives) in SHAPES, (takes, gives)
        return [0x40] if not takes and not gives else [BYTE[gives[0]]] if not takes and len(gives) == 1 else u(SHAPES.index((takes, gives)))


SHAPES = [([I32], [I32]), ([I32], [I64]), ([I32, F64], [I64, F32]), ([], [I32, I64]), ([I64], []), ([F32], [F32])]


def shaped(m):
    m.types = [(tuple(a), tuple(b)) for a, b in SHAPES]


def rules():
    r = Rules()
    b = r.body
    block = r.block
    # ---- numbers
    for op, (n, takes, gives) in OPS.items():
        code = [op] if op < 0x100 else [0xFC, op - 0x100]
        r.instruction("%s.%s %x" % (gives, n, op), code, list(takes), [gives])
    for t in (I32, I64, F32, F64):
        r.instruction(t + ".const", VALUE[t], [], [t])
    # ---- memory
    natural = {}
    for op, t, k in [(0x28, I32, 2), (0x29, I64, 3), (0x2A, F32, 2), (0x2B, F64, 3), (0x2C, I32, 0), (0x2D, I32, 0), (0x2E, I32, 1), (0x2F, I32, 1), (0x30, I64, 0), (0x31, I64, 0), (0x32, I64, 1), (0x33, I64, 1), (0x34, I64, 2), (0x35, I64, 2), (0x36, I32, 2), (0x37, I64, 3), (0x38, F32, 2), (0x39, F64, 3), (0x3A, I32, 0), (0x3B, I32, 1), (0x3C, I64, 0), (0x3D, I64, 1), (0x3E, I64, 2)]:
        natural[op] = k
        takes, gives = ([I32], [t]) if op < 0x36 else ([I32, t], [])
        n = "memory %x" % op
        r.instruction(n, [op, k, 0], takes, gives)
        for a in range(k):
            b("%s: alignment %d" % (n, a), [], gives, push(takes) + [op, a, 0])
        for a in range(k + 1, 5):
            b("%s: alignment %d" % (n, a), [], gives, push(takes) + [op, a, 0], "alignment")
        b(n + ": the largest offset", [], gives, push(takes) + [op, k] + u(0xFFFFFFFF))
        b(n + ": an offset of 33 bits", [], gives, push(takes) + [op, k] + u(1 << 32), "offset")
        b(n + ": no memory", [], gives, push(takes) + [op, k, 0], "unknown memory", change=lambda m: m.memories.clear())
    no = lambda m: m.memories.clear()
    for n, code, takes, gives in [("memory.size", [0x3F, 0], [], [I32]), ("memory.grow", [0x40, 0], [I32], [I32]), ("memory.init", [0xFC, 8, 0, 0], [I32] * 3, []), ("memory.copy", [0xFC, 10, 0, 0], [I32] * 3, []), ("memory.fill", [0xFC, 11, 0], [I32] * 3, [])]:
        r.instruction(n, code, takes, gives)
        b(n + ": no memory", [], gives, push(takes) + code, "unknown memory", change=no)
    r.instruction("data.drop", [0xFC, 9, 0], [], [])
    for n, code, takes in [("memory.init", [0xFC, 8, 1, 0], [I32] * 3), ("data.drop", [0xFC, 9, 1], [])]:
        b(n + ": no such segment", [], [], push(takes) + code, "unknown data segment")
        b(n + ": no count of the segments", [], [], push(takes) + code[:2] + [0] + code[3:], "data count", change=lambda m: setattr(m, "count", False))
    # ---- variables
    for i, t in enumerate(TYPES):
        for kind, groups in [("parameter", None), ("variable", [(1, t)]), ("second group", [(3, I32 if t != I32 else F32), (2, t)])]:
            takes, at = ([I64, t], 1) if groups is None else ([I64], 1 if len(groups) == 1 else 4)
            n = "%s of %s" % (kind, t)
            v = groups or []
            last = len(takes) + sum(k for k, _ in v)
            b("local.get: " + n, takes, [t], [0x20, at], variables=v)
            b("local.set: " + n, takes, [], push([t]) + [0x21, at], variables=v)
            b("local.tee: " + n, takes, [t], push([t]) + [0x22, at], variables=v)
            for w in TYPES:
                if w != t:
                    b("local.get: %s taken for %s" % (n, w), takes, [w], [0x20, at], MISMATCH, v)
                    b("local.set: %s gets %s" % (n, w), takes, [], push([w]) + [0x21, at], MISMATCH, v)
                    b("local.tee: %s gets %s" % (n, w), takes, [t], push([w]) + [0x22, at], MISMATCH, v)
                    b("local.tee: %s gives %s" % (n, w), takes, [w], push([t]) + [0x22, at], MISMATCH, v)
            b("local.set: %s gets nothing" % n, takes, [], [0x21, at], MISMATCH, v)
            b("local.tee: %s gets nothing" % n, takes, [t], [0x22, at], MISMATCH, v)
            for k, op in enumerate((0x20, 0x21, 0x22)):
                b("local %x: one behind the last, %s" % (op, n), takes, [t] if op != 0x21 else [], (push([t]) if op != 0x20 else []) + [op, last], "unknown local", v)
        r.instruction("global.get %s" % t, [0x23, i], [], [t])
        r.instruction("global.set %s" % t, [0x24, i], [t], [])
        r.instruction("global.get fixed %s" % t, [0x23, 6 + i], [], [t])
        b("global.set %s: not mutable" % t, [], [], push([t]) + [0x24, 6 + i], "immutable")
    b("global.get: no such one", [], [I32], [0x23, 12], "unknown global")
    b("global.set: no such one", [], [], push([I32]) + [0x24, 12], "unknown global")
    b("more variables than 32 bits can count", [], [], [], "too many locals", variables=[(0xFFFFFFFF, I32), (1, I32)])
    b("more parameters and variables than 32 bits can count", [I32], [], [], "too many locals", variables=[(0xFFFFFFFF, I32)])
    # ---- tables
    for i, t in [(0, FUNC), (1, EXTERN)]:
        for n, code, takes, gives in [("table.get", [0x25, i], [I32], [t]), ("table.set", [0x26, i], [I32, t], []), ("table.size", [0xFC, 16, i], [], [I32]), ("table.grow", [0xFC, 15, i], [t, I32], [I32]), ("table.fill", [0xFC, 17, i], [I32, t, I32], []), ("table.init", [0xFC, 12, i, i], [I32] * 3, []), ("table.copy", [0xFC, 14, i, i], [I32] * 3, [])]:
            r.instruction("%s %s" % (n, t), code, takes, gives)
            if i == 0:
                at = 2 if code[0] != 0xFC else 3
                b(n + ": no such table", [], gives, push(takes) + (code[:-1] + [3]), "unknown table")
    b("table.copy: no such source", [], [], push([I32] * 3) + [0xFC, 14, 0, 3], "unknown table")
    b("table.copy: no such target", [], [], push([I32] * 3) + [0xFC, 14, 3, 0], "unknown table")
    b("table.copy: of another type", [], [], push([I32] * 3) + [0xFC, 14, 0, 1], MISMATCH)
    b("table.copy: of another type, the other way", [], [], push([I32] * 3) + [0xFC, 14, 1, 0], MISMATCH)
    b("table.init: no such segment", [], [], push([I32] * 3) + [0xFC, 12, 3, 0], "unknown elem")
    b("table.init: of another type", [], [], push([I32] * 3) + [0xFC, 12, 1, 0], MISMATCH)
    b("table.init: of another type, the other way", [], [], push([I32] * 3) + [0xFC, 12, 0, 1], MISMATCH)
    r.instruction("elem.drop", [0xFC, 13, 0], [], [])
    b("elem.drop: no such segment", [], [], [0xFC, 13, 3], "unknown elem")
    # ---- references
    for t in (FUNC, EXTERN):
        r.instruction("ref.null %s" % t, VALUE[t], [], [t])
        b("ref.is_null %s" % t, [], [I32], push([t]) + [0xD1])
    for t in (I32, I64, F32, F64):
        b("ref.is_null: a number %s" % t, [], [I32], push([t]) + [0xD1], MISMATCH)
    b("ref.is_null: nothing", [], [I32], [0xD1], MISMATCH)
    b("ref.is_null: the result is a number", [], [FUNC], push([FUNC]) + [0xD1], MISMATCH)
    b("ref.is_null: in dead code", [], [I32], [0x00, 0xD1])
    r.instruction("ref.func", [0xD2, 1], [], [FUNC])
    b("ref.func: nobody declares it", [], [FUNC], [0xD2, 3], "undeclared")
    b("ref.func: no such function", [], [FUNC], [0xD2, 4], "unknown function")
    # ---- what takes operands of any type
    r.instruction("nop", [0x01], [], [])
    for t in TYPES:
        b("drop %s" % t, [], [], push([t]) + [0x1A])
        numbers = t not in (FUNC, EXTERN)
        b("select %s" % t, [], [t], push([t, t, I32]) + [0x1B], None if numbers else MISMATCH)
        b("select: a reference below %s in dead code" % t, [], [], [0x00] + push([t, I32]) + [0x1B, 0x1A], None if numbers else MISMATCH)
        r.instruction("select of %s" % t, [0x1C, 1, BYTE[t]], [t, t, I32], [t])
        for w in TYPES:
            if w != t and numbers:
                b("select: %s and %s" % (t, w), [], [], push([t, w, I32]) + [0x1B, 0x1A], MISMATCH)
                b("select: %s for %s" % (t, w), [], [w], push([t, t, I32]) + [0x1B], MISMATCH)
                b("select: only the first is known, %s for %s" % (t, w), [], [w], [0x00] + push([t, I32]) + [0x1B], MISMATCH)
            if w != I32:
                b("select: the condition is %s, of %s" % (w, t), [], [], push([t, t, w]) + [0x1B, 0x1A], MISMATCH)
    b("drop: nothing", [], [], [0x1A], MISMATCH)
    b("drop: outside the block", [], [], push([I32]) + [0x02, 0x40, 0x1A, 0x0B], MISMATCH)
    b("drop: in dead code", [], [], [0x00, 0x1A])
    b("select: two operands", [], [I32], push([I32, I32]) + [0x1B], MISMATCH)
    b("select: one operand", [], [I32], push([I32]) + [0x1B], MISMATCH)
    b("select: in dead code", [], [F32], [0x00, 0x1B])
    b("select: no type", [], [], push([I32, I32, I32]) + [0x1C, 0, 0x1A], "arity")
    b("select: two types", [], [], push([I32, I32, I32]) + [0x1C, 2, 0x7F, 0x7F, 0x1A], "arity")
    # ---- blocks
    for op, n in [(0x02, "block"), (0x03, "loop"), (0x04, "if")]:
        c = [I32] if op == 4 else []
        same = lambda inside: inside if op != 4 else inside + [0x05] + inside
        for takes, gives in SHAPES + [([], []), ([], [I32]), ([], [F64]), ([], [FUNC]), ([], [EXTERN])]:
            shape = "%s %s -> %s" % (n, takes, gives)
            inside = [0x1A] * len(takes) + push(gives)
            head = [op] + block(takes, gives)
            def one(what, results, before, code, why=None):
                b("%s: %s" % (shape, what), [], results, before + head + code, why, change=shaped)
            one("right", gives, push(takes + c), same(inside) + [0x0B])
            one("a value is left inside", gives, push(takes + c), same([0x1A] * len(takes) + push([I32] + gives)) + [0x0B], MISMATCH)
            one("a value is left inside at the end only", gives, push(takes + c), (inside + [0x05] if op == 4 else []) + [0x1A] * len(takes) + push([I32] + gives) + [0x0B], MISMATCH)
            one("the results outside are more", [F64] + gives, push(takes + c), same(inside) + [0x0B], MISMATCH)
            for i, t in enumerate(takes):
                w = F32 if t != F32 else I64
                one("parameter %d is wrong" % i, gives, push(takes[:i] + [w] + takes[i + 1:] + c), same(inside) + [0x0B], MISMATCH)
                one("parameter %d is not there" % i, gives, push(takes[len(takes) - i:] + c), same(inside) + [0x0B], MISMATCH)
            for i, t in enumerate(gives):
                w = F32 if t != F32 else I64
                wrong = [0x1A] * len(takes) + push(gives[:i] + [w] + gives[i + 1:])
                few = [0x1A] * len(takes) + push(gives[len(gives) - i:])
                one("result %d is wrong inside" % i, gives, push(takes + c), (inside + [0x05] if op == 4 else []) + wrong + [0x0B], MISMATCH)
                one("result %d is not there" % i, gives, push(takes + c), (inside + [0x05] if op == 4 else []) + few + [0x0B], MISMATCH)
                if op == 4:
                    one("result %d is wrong before else" % i, gives, push(takes + c), wrong + [0x05] + inside + [0x0B], MISMATCH)
                    one("result %d is not there before else" % i, gives, push(takes + c), few + [0x05] + inside + [0x0B], MISMATCH)
                one("result %d outside is wrong" % i, gives[:i] + [w] + gives[i + 1:], push(takes + c), same(inside) + [0x0B], MISMATCH)
            # What a jump to it takes: a loop its parameters, the others their results.
            label = takes if op == 3 else gives
            for i, t in enumerate(label):
                w = F32 if t != F32 else I64
                for j, m in [(0x0C, "br"), (0x0D, "br_if")]:
                    q = [I32] if j == 0x0D else []
                    rest = [0x00] if j == 0x0C else [0x1A] * len(label) + push(gives)
                    one("%s with label operand %d wrong" % (m, i), gives, push(takes + c), same([0x1A] * len(takes) + push(label[:i] + [w] + label[i + 1:] + q) + [j, 0] + rest) + [0x0B], MISMATCH)
                    one("%s with label operand %d not there" % (m, i), gives, push(takes + c), same([0x1A] * len(takes) + push(label[len(label) - i:] + q) + [j, 0] + rest) + [0x0B], MISMATCH)
            one("br with what the label takes", gives, push(takes + c), same([0x1A] * len(takes) + push(label) + [0x0C, 0]) + [0x0B])
            one("br_if leaves what the label takes", gives, push(takes + c), same([0x1A] * len(takes) + push(label + [I32]) + [0x0D, 0] + [0x1A] * len(label) + push(gives)) + [0x0B])
            if op == 4:
                # Without else the parameters go through.
                one("without else", gives, push(takes + c), inside + [0x0B], None if takes == gives else MISMATCH)
        b(n + ": no such type", [], [], push(c) + [op] + u(40) + [0x0B], "unknown type")
        b(n + ": operands of its outside", [], [I32], push([I32, I32] + c) + [op, 0x7F] + ([0x6A] if op != 4 else [0x6A, 0x05, 0x6A]) + [0x0B], MISMATCH)
    for w in TYPES[1:]:
        b("if: the condition is %s" % w, [], [], push([w]) + [0x04, 0x40, 0x0B], MISMATCH)
        for n, code in [("br_if", [0x0D, 0]), ("br_table", [0x0E, 0, 0])]:
            b("%s: the condition is %s" % (n, w), [], [], push([w]) + code, MISMATCH)
    b("if: no condition", [], [], [0x04, 0x40, 0x0B], MISMATCH)
    b("if: with a condition in dead code", [], [], [0x00, 0x04, 0x40, 0x0B])
    b("br_if: no condition", [], [], [0x0D, 0], MISMATCH)
    b("br_table: no condition", [], [], [0x0E, 0, 0], MISMATCH)
    b("else without if", [], [], [0x02, 0x40, 0x05, 0x0B], "else")
    b("else in a loop", [], [], [0x03, 0x40, 0x05, 0x0B], "else")
    b("else twice", [], [], push([I32]) + [0x04, 0x40, 0x05, 0x05, 0x0B], "else")
    b("else in the function", [], [], [0x05], "else")
    b("something behind the end", [], [], [0x0B, 0x01], "after the end")
    # ---- jumps
    b("br 0", [], [], [0x0C, 0])
    b("br 1 in a block", [], [], [0x02, 0x40, 0x0C, 1, 0x0B])
    for n, op, c in [("br", 0x0C, []), ("br_if", 0x0D, [I32]), ("br_table", 0x0E, [I32])]:
        b(n + ": no such label", [], [], push(c) + [op] + ([0, 1] if op == 0x0E else [1]), "unknown label")
        b(n + ": no such label in a block", [], [], [0x02, 0x40] + push(c) + [op] + ([0, 2] if op == 0x0E else [2]) + [0x0B], "unknown label")
    b("br_table: no such label in the list", [], [], push([I32]) + [0x0E, 2, 0, 1, 0], "unknown label")
    b("br_table", [], [I32], [0x02, 0x7F] + push([I32, I32]) + [0x0E, 2, 0, 1, 0, 0x0B])
    b("br_table: with other lengths", [], [I32], [0x02, 0x40] + push([I32, I32]) + [0x0E, 1, 0, 1, 0x0B] + push([I32]), MISMATCH)
    b("br_table: with other lengths, the last one", [], [I32], [0x02, 0x40] + push([I32, I32]) + [0x0E, 1, 1, 0, 0x0B] + push([I32]), MISMATCH)
    b("br_table: with other lengths in dead code", [], [I32], [0x02, 0x40, 0x00, 0x0E, 1, 0, 1, 0x0B] + push([I32]), MISMATCH)
    b("br_table: with other types", [], [I32], [0x02, 0x7D] + push([I32, I32]) + [0x0E, 1, 0, 1, 0x0B, 0x1A] + push([I32]), MISMATCH)
    b("br_table: with other types, the last one", [], [I32], [0x02, 0x7D] + push([I32, I32]) + [0x0E, 1, 1, 0, 0x0B, 0x1A] + push([I32]), MISMATCH)
    b("br_table: the operand is not there", [], [I32], push([I32]) + [0x0E, 0, 0], MISMATCH)
    b("br_table: the operand is outside", [], [I32], push([I32]) + [0x02, 0x40] + push([I32]) + [0x0E, 0, 1, 0x0B], MISMATCH)
    b("br_table: one of two operands", [], [I32, I64], push([I64, I32]) + [0x0E, 0, 0], MISMATCH)
    b("br_table: the first of two operands is wrong", [], [I32, I64], push([F32, I64, I32]) + [0x0E, 0, 0], MISMATCH)
    b("br_table: operands of any type", [], [I32], [0x02, 0x7D, 0x00] + push([I32]) + [0x0E, 1, 0, 1, 0x0B, 0x1A] + push([I32]))
    for t in TYPES:
        for w in TYPES:
            why = None if t == w else MISMATCH
            b("return %s for %s" % (w, t), [], [t], push([w]) + [0x0F], why)
            b("br %s for %s" % (w, t), [], [t], push([w]) + [0x0C, 0], why)
            b("br_if %s for %s" % (w, t), [], [t], push([w, I32]) + [0x0D, 0], why)
            b("br_table %s for %s" % (w, t), [], [t], push([w, I32]) + [0x0E, 0, 0], why)
            b("end %s for %s" % (w, t), [], [t], push([w]), why)
            b("end %s for %s in dead code" % (w, t), [], [t], [0x00] + push([w]), why)
        b("return: nothing for %s" % t, [], [t], [0x0F], MISMATCH)
        b("return: with more below it, %s" % t, [], [t], push([F64, t]) + [0x0F])
        b("br_if: nothing for %s" % t, [], [t], push([I32]) + [0x0D, 0], MISMATCH)
        b("end: nothing for %s" % t, [], [t], [], MISMATCH)
        b("end: %s left" % t, [], [], push([t]), MISMATCH)
    for n, code in [("unreachable", [0x00]), ("br", [0x0C, 0]), ("return", [0x0F]), ("br_table", push([I32]) + [0x0E, 0, 0])]:
        b("behind %s: anything" % n, [], [], code + [0x6A, 0x1A, 0x45, 0x1A])
        b("behind %s: a wrong type" % n, [], [], code + push([F32]) + [0x45, 0x1A], MISMATCH)
        b("behind %s: a value is left" % n, [], [], code + push([I32]), MISMATCH)
        b("behind %s in a block: only there" % n, [], [], [0x02, 0x40] + code + [0x0B, 0x6A, 0x1A], MISMATCH)
        b("behind %s: what stood before is gone" % n, [], [], push([I64]) + code)
    b("behind br_if nothing is dead", [], [], push([I32]) + [0x0D, 0, 0x45, 0x1A], MISMATCH)
    # ---- calls
    r.instruction("call", [0x10, 1], [I32, I64], [F32, F64])
    r.instruction("call without anything", [0x10, 0], [], [])
    b("call: no such function", [], [], [0x10, 4], "unknown function")
    first = lambda m: m.type([I32, I64], [F32, F64])
    r.instruction("call_indirect", [0x11, 0, 0], [I32, I64, I32], [F32, F64], first)
    r.instruction("call_indirect of another table", [0x11, 0, 2], [I32, I64, I32], [F32, F64], first)
    b("call_indirect: no such type", [], [], push([I32]) + [0x11, 40, 0], "unknown type")
    b("call_indirect: no such table", [], [F32, F64], push([I32, I64, I32]) + [0x11, 0, 3], "unknown table", change=first)
    b("call_indirect: a table of other references", [], [F32, F64], push([I32, I64, I32]) + [0x11, 0, 1], MISMATCH, change=first)
    b("call_indirect: no table at all", [], [], push([I32]) + [0x11, 0, 0], "unknown table", change=lambda m: (m.tables.clear()))

    # ---- the parts of a module
    def part(name, change, why=None):
        m = Module()
        change(m)
        r.add("module: " + name, why is None, why or "", m)
    part("right", lambda m: None)
    part("a function of no type", lambda m: m.functions.__setitem__(2, 40), "unknown type")
    part("an imported function of no type", lambda m: m.imports.append(("f", [0, 40])), "unknown type")
    for n, table in [("equal", (FUNC, 3, 3)), ("largest", (FUNC, 0, 0xFFFFFFFF))]:
        part("a table with limits, " + n, lambda m: m.tables.append(table))
    part("a table whose least is more than its most", lambda m: m.tables.append((FUNC, 4, 3)), "minimum")
    part("an imported table whose least is more than its most", lambda m: m.imports.append(("t", [1, 0x70, 1, 4, 3])), "minimum")
    for n, memory, why in [("0 and 0", (0, 0), None), ("65536 pages", (0, 65536), None), ("least 65537", (65537, None), "65536"), ("most 65537", (0, 65537), "65536"), ("least more than most", (4, 3), "minimum")]:
        part("a memory of " + n, lambda m: m.memories.__setitem__(0, memory), why)
        part("an imported memory of " + n, lambda m: (m.memories.clear(), m.imports.append(("m", [2] + ([0] + u(memory[0]) if memory[1] is None else [1] + u(memory[0]) + u(memory[1]))))), why)
    part("two memories", lambda m: m.memories.append((1, 2)), "WASM_NO_MEMORIES")
    for t in TYPES:
        for w in TYPES:
            part("a global of %s with %s" % (t, w), lambda m: m.globals.append((t, 0, VALUE[w])), None if t == w else MISMATCH)
        part("a global of %s with nothing" % t, lambda m: m.globals.append((t, 0, [])), MISMATCH)
        part("a global of %s with two" % t, lambda m: m.globals.append((t, 0, push([t, t]))), MISMATCH)
        part("a global of %s from another one" % t, lambda m: m.globals.append((t, 0, [0x23, 6 + TYPES.index(t)])))
        part("a global of %s from a mutable one" % t, lambda m: m.globals.append((t, 0, [0x23, TYPES.index(t)])), "constant expression")
        part("a global of %s from itself" % t, lambda m: m.globals.append((t, 0, [0x23, 12])), "unknown global")
        part("a global of %s from one that is not there" % t, lambda m: m.globals.append((t, 0, [0x23, 13])), "unknown global")
        part("a global of %s from one of another type" % t, lambda m: m.globals.append((t, 0, [0x23, 6 + (TYPES.index(t) + 1) % 6])), MISMATCH)
    for op, ok in [(0x6A, True), (0x6B, True), (0x6C, True), (0x71, False), (0x6D, False)]:
        part("a global with instruction %x" % op, lambda m: m.globals.append((I32, 0, push([I32, I32]) + [op])), None if ok else "constant expression")
        part("a global with instruction %x and one operand" % op, lambda m: m.globals.append((I32, 0, push([I32]) + [op])), MISMATCH if ok else "constant expression")
        part("a global with instruction %x and a wrong operand" % op, lambda m: m.globals.append((I32, 0, push([I32, F32]) + [op])), MISMATCH if ok else "constant expression")
    for op in (0x7C, 0x7D, 0x7E):
        part("a global with instruction %x" % op, lambda m: m.globals.append((I64, 0, push([I64, I64]) + [op])))
        part("a global with instruction %x and wrong operands" % op, lambda m: m.globals.append((I64, 0, push([I32, I64]) + [op])), MISMATCH)
    for n, code in [("nop", [0x01] + push([I32])), ("a call", [0x10, 0] + push([I32])), ("a load", push([I32]) + [0x28, 2, 0]), ("a block", [0x02, 0x7F] + push([I32]) + [0x0B]), ("eqz", push([I32]) + [0x45]), ("a variable", [0x20, 0]), ("unreachable", [0x00])]:
        part("a global with %s" % n, lambda m: m.globals.append((I32, 0, code)), "constant expression")
        part("an offset of data with %s" % n, lambda m: m.data.append([0] + code + [0x0B, 0]), "constant expression")
        part("an offset of elements with %s" % n, lambda m: m.elements.append([0] + code + [0x0B, 0]), "constant expression")
    part("a global with ref.func", lambda m: m.globals.append((FUNC, 0, [0xD2, 1])))
    part("a global with ref.func of nothing", lambda m: m.globals.append((FUNC, 0, [0xD2, 40])), "unknown function")
    for t in TYPES:
        why = None if t == I32 else MISMATCH
        part("data at %s" % t, lambda m: m.data.append([0] + VALUE[t] + [0x0B, 0]), why)
        part("elements at %s" % t, lambda m: m.elements.append([0] + VALUE[t] + [0x0B, 0]), why)
        part("elements that are %s" % t, lambda m: m.elements.append([5, 0x70, 1] + VALUE[t] + [0x0B]), None if t == FUNC else MISMATCH)
        part("other elements that are %s" % t, lambda m: m.elements.append([5, 0x6F, 1] + VALUE[t] + [0x0B]), None if t == EXTERN else MISMATCH)
    part("data in the only memory", lambda m: m.data.append([2, 0, 0x41, 0, 0x0B, 0]))
    part("data in no memory", lambda m: (m.memories.clear(), m.data.append([0, 0x41, 0, 0x0B, 0])), "unknown memory")
    part("data in a second memory", lambda m: m.data.append([2, 1, 0x41, 0, 0x0B, 0]), "memory")
    part("data that waits, without a memory", lambda m: m.memories.clear())
    part("elements in no table", lambda m: (m.tables.clear(), m.elements.append([0, 0x41, 0, 0x0B, 0])), "unknown table")
    part("elements in a third table", lambda m: m.elements.append([2, 2, 0x41, 0, 0x0B, 0, 0]))
    part("elements in a fourth table", lambda m: m.elements.append([2, 3, 0x41, 0, 0x0B, 0, 0]), "unknown table")
    part("functions in a table of other references", lambda m: m.elements.append([2, 1, 0x41, 0, 0x0B, 0, 0]), MISMATCH)
    part("other references in a table of functions", lambda m: m.elements.append([6, 0, 0x41, 0, 0x0B, 0x6F, 0]), MISMATCH)
    part("other references in their table", lambda m: m.elements.append([6, 1, 0x41, 0, 0x0B, 0x6F, 0]))
    part("elements with a function that is not there", lambda m: m.elements.append([1, 0, 1, 3]), "unknown function")
    part("elements with ref.func of nothing", lambda m: m.elements.append([5, 0x70, 1, 0xD2, 3, 0x0B]), "unknown function")
    part("a start", lambda m: setattr(m, "start", 0))
    part("a start that is not there", lambda m: setattr(m, "start", 3), "unknown function")
    part("a start with a number of 32 bits", lambda m: setattr(m, "start", 0x80000000), "unknown function")
    part("a start that takes something and gives something", lambda m: setattr(m, "start", 1), "start")
    part("a start that takes something", lambda m: (m.functions.__setitem__(2, ([I32], [])), setattr(m, "start", 2)), "start")
    part("a start that gives something", lambda m: (m.functions.__setitem__(2, ([], [I32])), m.bodies.__setitem__(2, push([I32]) + [0x0B]), setattr(m, "start", 2)), "start")
    for kind, last in [(0, 2), (1, 2), (2, 0), (3, 11)]:
        part("an export of kind %d, the last" % kind, lambda m: m.exports.append(("g", kind, last)))
        part("an export of kind %d, one behind the last" % kind, lambda m: m.exports.append(("g", kind, last + 1)), "unknown")
    part("two exports with one name", lambda m: m.exports.append(("f", 0, 1)), "duplicate")
    part("two exports with one name, of other kinds", lambda m: m.exports.append(("f", 2, 0)), "duplicate")
    part("two exports of one thing", lambda m: m.exports.append(("g", 0, 0)))
    return r.all


def judge(folder, dll, file):
    """What the validator of a build says to each module: a list of (accepted, message)."""
    out = os.path.join(folder, "rules-bin")
    if not os.path.exists(out + "/rules.dll"):
        subprocess.run(["dotnet", "build", HERE + "/rules", "-c", "Release", "-v", "q", "-nologo", "-clp:ErrorsOnly;NoSummary", "-p:Core=" + os.path.abspath(dll), "-o", out], check=True, stdout=sys.stderr)
    shutil.copy(dll, out + "/PocketWasm.dll")
    lines = subprocess.run(["dotnet", out + "/rules.dll", file], capture_output=True, text=True, check=True).stdout.splitlines()
    return [(l[0] == "1", l[2:]) for l in lines]


def active(words, symbols):
    """Which words of a C# file are compiled with these symbols."""
    r, stack = [], []
    value = lambda e: bool(eval(re.sub(r"\w+", lambda w: str(w[0] in symbols), e.split("//")[0]).replace("&&", " and ").replace("||", " or ").replace("!", " not ").strip()))
    for w in words:
        if w.startswith("#if"):
            v = value(w[3:]); stack.append([v, v])
        elif w.startswith("#elif"):
            v = not stack[-1][1] and value(w[5:]); stack[-1] = [v, stack[-1][1] or v]
        elif w.startswith("#else"):
            stack[-1][0] = not stack[-1][1]
        elif w.startswith("#endif"):
            stack.pop()
        r.append(all(s[0] for s in stack) and not w.startswith("#"))
    return r


def closing(words, i):
    """The place of the bracket that closes the one at i."""
    deep = 0
    while True:
        deep += {"(": 1, ")": -1}.get(words[i], 0)
        if deep == 0:
            return i
        i += 1


def plants(symbols):
    """Each check of the validator that Tiny has, and what stands there without it: (file, line, from, to, new, what stands there)."""
    r = []
    for file in ("Validator.cs", "Reader.cs", "Module.cs"):
        text = open(os.path.join(HERE, "..", "src", "PocketWasm", file), encoding="utf-8").read()
        words, places = tokens(text)
        on = active(words, symbols)

        def add(i, k, new):
            a, b = places[i][0], places[k][1]
            r.append((file, text.count("\n", 0, a) + 1, a, b, new(text[a:b]), " ".join(text[a:b].split())))
        for i, w in enumerate(words):
            if not on[i]:
                continue
            own = file == "Validator.cs"
            begins = words[i - 1] in (";", "{", "}", ")", "else", ":") or words[i - 1].startswith("#")
            if w == "Fail" and begins and (words[i + 2] == "Invalid" or own and words[i + 2] == "Malformed"):
                add(i, closing(words, i + 3) + 1, lambda t: "{ }")
            elif w in ("Mismatch", "Dead", "Finish") and own and begins and words[i + 1:i + 4] == ["(", ")", ";"]:
                add(i, i + 3, lambda t: "{ }")
            elif w == "Pop" and own and begins and words[i + 2] != ")" and words[closing(words, i + 1) + 1] == ";":
                add(i, i, lambda t: "Drop")
            elif w == "At" and own and words[i + 1] == "(" and words[closing(words, i + 1) - 1].startswith('"unknown'):
                # Without the check the list ends the module by an exception of .NET, which is no verdict.
                add(i, i, lambda t: "Near")
    return r


# Takes the operands whatever their types are, and an item whatever its number is.
LOOSE = """
        void Drop(ValType t)
        {
            Pop();
        }

        void Drop(ValType[] ts)
        {
            foreach (ValType t in ts)
                Pop();
        }

        static Item Near(Item[] items, int i, string message)
        {
            return items.Length == 0 ? new Item { Type = Type.Func, Function = new FuncType(new ValType[0], new ValType[0]) } : items[(int)((uint)i % (uint)items.Length)];
        }
"""


def main():
    a = argparse.ArgumentParser(); a.add_argument("folder"); a.add_argument("--plant", action="store_true"); a.add_argument("--file"); a.add_argument("--jobs", type=int, default=os.cpu_count()); o = a.parse_args()
    all_ = rules()
    file = o.file or os.path.join(o.folder, "rules.txt")
    with open(file, "w") as f:
        for name, good, why, code in all_:
            f.write("%s\t%d\t%s\t%s\n" % (name, good, why, code))
    if o.file:
        return 0
    v8 = subprocess.run(["node", "-e", "for (const l of require('fs').readFileSync(process.argv[1], 'utf8').split('\\n')) if (l) console.log(+WebAssembly.validate(Buffer.from(l.split('\\t')[3], 'base64')))", file], capture_output=True, text=True, check=True).stdout.split()
    ours = judge(o.folder, os.path.join(o.folder, "tiny", "PocketWasm.dll"), file)
    bad = 0
    for (name, good, why, code), v, (yes, said) in zip(all_, v8, ours):
        if bool(int(v)) != good and why != "WASM_NO_MEMORIES":
            print("V8 says %s: %s" % (v, name)); bad += 1
        if yes != good or why not in said:
            print("the core says %s: %s (%s)" % ("right" if yes else said, name, why or "right")); bad += 1
    print("%d modules, %d of them right; %d wrong verdicts or reasons" % (len(all_), sum(x[1] for x in all_), bad))
    if not o.plant:
        return bad > 0
    symbols = set(subprocess.run(["python3", os.path.join(HERE, "..", "unity", "parts.py"), "tiny"], capture_output=True, text=True, check=True).stdout.strip().split(";"))
    work = os.path.join(o.folder, "rules-plants")

    def plant(given):
        k, (path, line, a, b, new, what) = given
        d = os.path.join(work, str(k))
        shutil.copytree(os.path.join(HERE, "..", "src", "PocketWasm"), d + "/src", dirs_exist_ok=True, ignore=shutil.ignore_patterns("bin", "obj"))
        text = open(d + "/src/" + path, encoding="utf-8").read()
        open(d + "/src/" + path, "w", encoding="utf-8").write(text[:a] + new + text[b:])
        v = open(d + "/src/Validator.cs", encoding="utf-8").read()
        mark = "[MethodImpl(MethodImplOptions.NoInlining)] void Work("
        open(d + "/src/Validator.cs", "w", encoding="utf-8").write(replace(v, mark, LOOSE + "\n" + mark))
        with open(d + "/core.csproj", "w") as f:
            f.write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><AssemblyName>PocketWasm</AssemblyName><DefineConstants>%s</DefineConstants></PropertyGroup></Project>\n' % ";".join(symbols))
        b = subprocess.run(["dotnet", "build", d + "/core.csproj", "-c", "Release", "-v", "q", "-nologo", "-clp:ErrorsOnly;NoSummary", "-o", d + "/bin"], capture_output=True, text=True)
        if b.returncode:
            return given, None, b.stdout[:300]
        shutil.copytree(os.path.join(o.folder, "rules-bin"), d + "/run", dirs_exist_ok=True)
        shutil.copy(d + "/bin/PocketWasm.dll", d + "/run/PocketWasm.dll")
        lines = subprocess.run(["dotnet", d + "/run/rules.dll", file], capture_output=True, text=True).stdout.splitlines()
        return given, [n for (n, good, why, _), l in zip(all_, lines) if good != (l[0] == "1") or why not in l] + ["(no answer)"] * (len(lines) != len(all_)), ""
    todo = plants(symbols)
    missed = 0
    with ThreadPoolExecutor(o.jobs) as pool:
        for (k, (path, line, a, b, new, what)), found, said in pool.map(plant, enumerate(todo)):
            if found is None:
                print("NO BUILD   %s:%d %s: %s" % (path, line, what, said)); missed += 1
            elif not found:
                print("NO MODULE  %s:%d %s" % (path, line, what)); missed += 1
            else:
                print("%-4d modules see that %s:%d %s is gone, such as: %s" % (len(found), path, line, what, found[0]))
    print("%d checks taken out, %d of them without a module that sees it" % (len(todo), missed))
    return bad > 0


if __name__ == "__main__":
    sys.exit(main())
