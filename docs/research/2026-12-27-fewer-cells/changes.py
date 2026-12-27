#!/usr/bin/env python3
"""changes.py FOLDER: how many cells each change would save, in percent of the cells of a program, as the mean of each group. Each change is looked at alone, on the code as it is, so two of them can want the same cell."""
import collections
import sys
from cells import LOADS, STORES, read, shares
from look import handed, live, table
from why import loops, reader

INT64 = {"i64.eq", "i64.ne", "i64.lt_s", "i64.lt_u", "i64.le_s", "i64.le_u"}
FLOAT = {"f32.eq", "f32.ne", "f32.lt", "f32.le", "f64.eq", "f64.ne", "f64.lt", "f64.le"}


def saved(f):
    r = collections.Counter()
    inside = loops(f)
    calls = f.cells[0].hits
    for b in f.blocks():
        gone = set()
        for k, c in enumerate(b):
            y = b[k + 1] if k + 1 < len(b) else None
            z = b[k + 2] if k + 2 < len(b) else None
            fed = y is not None and handed(f, c, y) is not None
            if fed and y.name in ("BrIf", "BrIfNot"):
                if c.name in INT64 or c.name == "i64.eqz":
                    r["jump: a comparison of 64 bits"] += y.hits
                if c.name in FLOAT:
                    r["jump: a comparison of floats"] += y.hits
                if c.name == "AndConst":
                    r["jump: and with a constant" + ("" if -32768 <= c.c < 32768 else ", more than 16 bits")] += y.hits
                if c.name == "and":
                    r["jump: and of two registers"] += y.hits
                if c.name == "or":
                    r["jump: or of two registers"] += y.hits
                if c.op in LOADS:
                    r["jump: a load"] += y.hits
                if c.name == "GlobalGet":
                    r["jump: a global variable"] += y.hits
            if fed and z is not None and c.name == "i64.and" and y.name == "i64.eqz" and z.name in ("BrIf", "BrIfNot") and handed(f, y, z) is not None:
                r["jump: and of 64 bits is 0, one more"] += z.hits
            if y is not None and c.name == "Copy" and y.name == "Call" and c.d >= y.low:
                r["call: takes one copy along"] += y.hits
            if y is not None and c.name == "Copy" and y.name == "CallIndirect" and c.d >= y.low:
                r["call: takes one copy along, indirect"] += y.hits
            if y is not None and c.name == "GlobalGetAdd" and y.name == "GlobalSet" and y.a == c.d and y.c == c.a:
                r["stack pointer: moved and kept in one"] += y.hits
            if y is not None and c.name == "GlobalSetAdd" and y.name == "Return":
                r["stack pointer: put back and return"] += y.hits
            if y is not None and c.name == "GlobalGet" and y.name == "GlobalGet" and k not in gone and c.c < 4096 and y.c < 4096:
                r["two global variables in one"] += y.hits
                gone.add(k + 1)
            if fed and y.a in c.writes and (y.op in LOADS or y.op in STORES and y.d not in c.writes):
                if c.name in ("AddConst", "AddShifted", "ShlConst", "add"):
                    fits = y.c == 0 if c.name != "AddConst" else 0 <= y.c < 65536 and -32768 <= c.c < 32768
                    r["address: %s%s" % (c.name, "" if fits else ", does not fit")] += y.hits
            if c.name in ("Const", "ConstHigh", "ConstLong") or c.name == "GlobalGet" and not f.globals[c.c][0]:
                to, alone, d = reader(f, b, k)
                if d >= f.locals and to is not None and to.low is None and not to.name.startswith("Copy"):
                    what = "constant: " if c.name != "GlobalGet" else "global that never changes: "
                    r[what + ("in a loop" if c.at in inside else "in each call" if c.hits >= calls else "in some calls")] += c.hits
                    if c.at not in inside:
                        r["(what it would cost to have " + ("all" if c.hits < calls else "these") + " from the start)"] += calls if c.hits else 0
            if c.name == "Copy" and c.d >= f.locals and c.a < f.locals:
                # The old value of a variable that changes before somebody reads it.
                for q in b[k + 1:]:
                    if q.low is not None and c.d >= q.low:
                        break
                    if c.a in q.writes:
                        r["old value: of x += c" if q.name == "AddConst" and q.a == c.a else "old value: of another change"] += c.hits
                        break
                    if c.d in q.reads:
                        break
    return r


if __name__ == "__main__":
    groups = read(sys.argv[1])
    table("saved", {g: shares(p, saved) for g, p in groups.items()})
