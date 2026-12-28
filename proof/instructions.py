#!/usr/bin/env python3
"""instructions.py FOLDER [--jobs N] [--phone] [NAME...]: for each numeric instruction, that a function with nothing else in it gives what the standard says, for all inputs, traps included. FOLDER: what build.sh made.

The function goes through the compiler of the core, its main loop and Numerics, all as IL. Its parameters are registers of 64 bits with anything in them, also above a number of 32 bits."""
import argparse, os, sys, time, traceback
from concurrent.futures import ProcessPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import z3
from il import Ended, Program, Unsure, Wrong, every
from machine import Machine, Shape, cut
from standard import BITS, OPS, number, right, title


def prove(path, op, seconds):
    program = Program(path)
    name, takes, gives = OPS[op]
    began = time.time()

    def run(ctx):
        m = Machine(program, ctx, Shape(takes, [gives], [("get", i) for i in range(len(takes))] + [(op,)]))
        m.compile()
        ours = m.run()
        x = [cut(z3.BitVec("r%d" % i, 64), BITS[t]) for i, t in enumerate(takes)]
        try:
            theirs = number(ctx, op, *(x + [None])[:2])
        except Ended as e:
            ctx.duty(ours == ("end", e.kind, e.message), "%s is %s and not a %s: %s" % (title(op), ours, e.kind, e.message))
            return
        if ours[0] != "return":
            raise Wrong("%s ends in %s" % (title(op), ours))
        ctx.duty(right(op, theirs, ours[1][0], x), "%s gives another number than the standard" % title(op))

    try:
        ways, duties = every(run, exact=True, seconds=seconds)
        return op, "ok", "%d ways, %d duties" % (ways, duties), time.time() - began
    except Wrong as e:
        return op, "WRONG", str(e), time.time() - began
    except Unsure as e:
        return op, "open", "no answer in %d s: %s" % (seconds, e), time.time() - began


if __name__ == "__main__":
    a = argparse.ArgumentParser(); a.add_argument("folder"); a.add_argument("--jobs", type=int, default=os.cpu_count()); a.add_argument("--phone", action="store_true"); a.add_argument("--seconds", type=int, default=600); a.add_argument("names", nargs="*"); o = a.parse_args()
    ops = [op for op in OPS if not o.names or title(op) in o.names or any(title(op).startswith(n[:-1]) for n in o.names if n.endswith("*"))]
    bad = 0
    with ProcessPoolExecutor(o.jobs) as pool:
        for op, how, words, took in pool.map(prove, *zip(*[(os.path.join(o.folder, "phone.json" if o.phone else "tiny.json"), op, o.seconds) for op in ops])):
            print("%-6s %-24s %6.1f s  %s" % (how, title(op), took, words), flush=True)
            bad += how != "ok"
    print("%d instructions, %d not proven" % (len(ops), bad))
    sys.exit(bad > 0)
