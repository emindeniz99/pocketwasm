#!/usr/bin/env python3
"""checks.py FOLDER: loads and stores whose register was already the address of another one in the same block and did not change since, in percent of the cells: their check of the bounds could go when the first one checked the largest offset. No cell goes with it."""
import collections
import sys
from cells import LOADS, STORES, read, shares
from look import table


def twice(f):
    r = collections.Counter()
    for b in f.blocks():
        seen = set()
        for c in b:
            if c.op in LOADS or c.op in STORES:
                r["loads and stores"] += c.hits
                if c.a in seen:
                    r["from a register that was checked in this block"] += c.hits
                seen.add(c.a)
            seen -= c.writes
            if c.low is not None:
                seen = {x for x in seen if x < c.low}
    return r


if __name__ == "__main__":
    table("bounds", {g: shares(p, twice) for g, p in read(sys.argv[1]).items()})
