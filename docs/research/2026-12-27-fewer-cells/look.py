#!/usr/bin/env python3
"""look.py FOLDER [HOW MANY]: what runs, in percent of the cells of a program, as the mean of each group: single cells; pairs in one block where the second reads what the first wrote and nobody else does; other pairs; threes of the first kind; cells whose result nobody reads."""
import collections
import sys
from cells import read, shares

most = int(sys.argv[2]) if len(sys.argv) > 2 else 40
lives = {}


def live(f):
    if id(f) not in lives:
        lives[id(f)] = f.live()
    return lives[id(f)]


def single(f):
    r = collections.Counter()
    for c in f.cells.values():
        r[c.name] += c.hits
    return r


def handed(f, x, y):
    """The register that x writes for y alone, or None."""
    if len(x.writes) != 1 or x.low is not None:
        return None
    d = next(iter(x.writes))
    return d if d in y.reads and (d in y.writes or not live(f)[y.at] >> d & 1) else None


def role(y, d):
    return "/".join(k for k, v in (("A", y.a), ("B", y.b), ("D", y.d), ("E", y.e)) if v == d and (k == "A" or k == "B" or k == "D" and d in y.reads or k == "E" and y.name == "Select"))


def pairs(f):
    r = collections.Counter()
    for b in f.blocks():
        for x, y in zip(b, b[1:]):
            d = handed(f, x, y)
            r[("fed" if d is not None else "beside", x.name + " > " + y.name + (" " + role(y, d) if d is not None else ""))] += y.hits
    return r


def threes(f):
    r = collections.Counter()
    for b in f.blocks():
        for x, y, z in zip(b, b[1:], b[2:]):
            if handed(f, y, z) is not None and (handed(f, x, y) is not None):
                r[x.name + " > " + y.name + " > " + z.name] += z.hits
    return r


def unread(f):
    r = collections.Counter()
    for c in f.cells.values():
        if c.hits and len(c.writes) and c.low is None and not c.goes and not any(live(f)[c.at] >> d & 1 for d in c.writes):
            r[c.name] += c.hits
    return r


def table(title, by, pick=lambda k: True, show=str):
    keys = collections.Counter()
    for g in by:
        for k, v in by[g].items():
            if pick(k):
                keys[k] = max(keys[k], v)
    print("\n%-52s" % title + "".join("%9s" % g for g in by))
    for k, _ in keys.most_common(most):
        print("%-52s" % show(k) + "".join("%9.2f" % by[g][k] for g in by))
    print("%-52s" % "all" + "".join("%9.2f" % sum(v for k, v in by[g].items() if pick(k)) for g in by))


if __name__ == "__main__":
    groups = read(sys.argv[1])
    table("cells", {g: shares(p, single) for g, p in groups.items()})
    two = {g: shares(p, pairs) for g, p in groups.items()}
    table("the second alone reads the first", two, lambda k: k[0] == "fed", lambda k: k[1])
    table("beside each other", two, lambda k: k[0] == "beside", lambda k: k[1])
    table("threes, each reads the one before", {g: shares(p, threes) for g, p in groups.items()})
    table("nobody reads the result", {g: shares(p, unread) for g, p in groups.items()})
