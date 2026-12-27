#!/usr/bin/env python3
"""why.py FOLDER: what the cells are there for that only bring something, in percent of the cells of a program, as the mean of each group: constants, global variables, copies, and comparisons before a jump."""
import collections
import sys
from cells import LOADS, STORES, read, shares
from look import handed, live, table

COMPARES = {"i64.eqz", "i64.eq", "i64.ne", "i64.lt_s", "i64.lt_u", "i64.le_s", "i64.le_u", "f32.eq", "f32.ne", "f32.lt", "f32.le", "f64.eq", "f64.ne", "f64.lt", "f64.le"}


def kind(op, name):
    return "a load" if op in LOADS else "a store" if op in STORES else name


def loops(f):
    """The places inside of a loop: between the target of a jump back and the jump."""
    r = set()
    for c in f.cells.values():
        for q in c.goes:
            if q <= c.at:
                r.update(range(q, c.at + 1))
    return r


def reader(f, b, k):
    """The next cell in the block that reads what cell k wrote, whether it alone does, and the way it does."""
    d = next(iter(b[k].writes))
    for y in b[k + 1:]:
        if d in y.reads:
            alone = d in y.writes or not live(f)[y.at] >> d & 1
            return y, alone, d
        if y.low is not None and d >= y.low:
            return y, True, d
        if d in y.writes:
            break
    return None, False, d


def constants(f):
    r, inside = collections.Counter(), loops(f)
    for b in f.blocks():
        for k, c in enumerate(b):
            if c.name in ("Const", "ConstHigh", "ConstLong"):
                y, alone, d = reader(f, b, k)
                where = "in a loop, " if c.at in inside else "elsewhere, "
                what = "for a variable" if d < f.locals else "for a call" if y is not None and y.low is not None else "over a jump" if y is None else "an operand of " + kind(y.op, y.name)
                r[where + what] += c.hits
    return r


def globals_(f):
    r = collections.Counter()
    for b in f.blocks():
        known = {}
        for k, c in enumerate(b):
            if c.low is not None:
                known = {}
            if c.name in ("GlobalGet", "GlobalGetAdd"):
                g = c.c if c.name == "GlobalGet" else c.a
                changes = f.globals[g][0]
                y, alone, d = reader(f, b, k)
                r[("one that changes" if changes else "one that never changes")
                  + (", for a variable" if d < f.locals else ", " + ("over a jump or a call" if y is None or y.low is not None else "for " + kind(y.op, y.name)))] += c.hits
                r["again in the same block" if g in known else "for the first time in its block"] += c.hits
                known[g] = 1
            if c.name in ("GlobalSet", "GlobalSetAdd"):
                known.pop(c.c if c.name == "GlobalSet" else c.d, None)
    return r


def copies(f):
    r = collections.Counter()
    L = f.locals
    for b in f.blocks():
        for k, c in enumerate(b):
            for to, a in {"Copy": [(c.d, c.a)], "CopyTwo": [(c.d, c.a), (c.e, c.b)]}.get(c.name, []):
                y = next((y for y in b[k + 1:] if y.low is not None and to >= y.low), None)
                what = "variable to variable" if to < L and a < L else "result to variable" if to < L else "an argument, from a variable" if y is not None and a < L else "an argument, from a result" if y is not None else "variable to an operand" if a < L else "operand to operand"
                r[what] += c.hits
    return r


def compared(f):
    r = collections.Counter()
    for b in f.blocks():
        for x, y in zip(b, b[1:]):
            if y.name in ("BrIf", "BrIfNot") and handed(f, x, y) is not None:
                r["64 bits or float" if x.name in COMPARES else "and with a constant" if x.name == "AndConst" else "and" if x.name in ("and", "i64.and") else "a load" if x.op in LOADS else x.name] += y.hits
            if y.name == "Select" and x.writes == {y.e}:
                r["Select after " + ("a comparison" if x.name in COMPARES or 0x45 <= x.op <= 0x4F else x.name)] += y.hits
    return r


if __name__ == "__main__":
    groups = read(sys.argv[1])
    for title, count in (("constants", constants), ("global variables", globals_), ("copies, each of CopyTwo for itself", copies), ("a jump right behind what it asks", compared)):
        table(title, {g: shares(p, count) for g, p in groups.items()})
