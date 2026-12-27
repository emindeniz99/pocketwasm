#!/usr/bin/env python3
"""fed.py FOLDER [HOW MANY]: operations whose operand is a constant that was put into a register only for them, by the shape of the constant: small (32 bits with sign), high (the lower half is 0), long. And addresses that a load or store alone reads, copies before a call, by the operation."""
import collections
import sys
from cells import LOADS, STORES, read, shares
from look import handed, table
from why import reader


def constants(f):
    r = collections.Counter()
    for b in f.blocks():
        for k, c in enumerate(b):
            if c.name in ("Const", "ConstHigh", "ConstLong"):
                y, alone, d = reader(f, b, k)
                if y is not None and alone and d >= f.locals and y.low is None and not y.name.startswith("Copy"):
                    where = "D" if y.op in STORES and y.d == d else "A" if y.a == d else "B"
                    r["%s %s, %s" % (y.name, where, {"Const": "small", "ConstHigh": "high"}.get(c.name, "long"))] += c.hits
    return r


def addresses(f):
    r = collections.Counter()
    for b in f.blocks():
        for x, y in zip(b, b[1:]):
            if handed(f, x, y) is not None and y.a in x.writes and (y.op in LOADS or y.op in STORES):
                r[x.name + " > " + y.name + (", offset 0" if y.c == 0 else "")] += y.hits
    return r


def between(f):
    """What a copy does with its two registers, and what follows."""
    r = collections.Counter()
    for b in f.blocks():
        for x, y in zip(b, b[1:]):
            if x.name in ("Copy", "CopyTwo", "Const", "GlobalSetAdd", "GlobalGetAdd") or y.name in ("Copy", "CopyTwo", "Return", "Call"):
                r[x.name + " > " + y.name] += y.hits
    return r


if __name__ == "__main__":
    groups = read(sys.argv[1])
    for title, count in (("constants", constants), ("addresses", addresses), ("copies, calls and returns", between)):
        table(title, {g: shares(p, count) for g, p in groups.items()})
