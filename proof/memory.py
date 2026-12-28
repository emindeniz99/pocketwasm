#!/usr/bin/env python3
"""memory.py FOLDER [--jobs N] [--phone]: that each cell for memory does what the standard says of its instruction, for all addresses, offsets, values and memories: 14 loads, 9 stores, and the 7 loads that make their address themselves. FOLDER: what build.sh made.

The memory is as the core has it: up to 65,536 pieces, any of which may not be there yet. The standard sees bytes. A trap comes for each byte that is not there, and then nothing has changed.
Each check that il2cpp leaves out is a duty: Memory.In has no bounds and Cell.At neither."""
import argparse, os, sys, time, traceback
from concurrent.futures import ProcessPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import z3
from il import Arr, Ended, Program, Unsure, V, Wrong, bv, every
from machine import FIRST_LOAD, FIRST_STORE, MEMORY, Machine, Shape, cut, reached
from standard import BITS, I32

D, A, B = 5, 6, 7  # registers


def byte(ctx, m, word, e, k):
    """The byte k behind address e, with the word that it is in."""
    at = z3.simplify(z3.Extract(31, 2, e))
    low = ctx.one(V(32, z3.ZeroExt(30, z3.Extract(1, 0, e)))).v + k
    w = z3.simplify(at + (low >> 2))
    ctx.assume(m.memory.known(w))
    return w, (low & 3) * 8


def prove(path, op, seconds):
    program = Program(path)
    began = time.time()
    how, plain = MEMORY[op]
    t, n = {**FIRST_LOAD, **FIRST_STORE}[plain]

    def run(ctx):
        m = Machine(program, ctx, Shape([I32], [], []))
        cell = z3.simplify(z3.Concat(z3.BitVec("c", 32), z3.BitVecVal(A, 12), z3.BitVecVal(D, 12), z3.BitVecVal(op, 8)))
        if op in (0xDD, 0xDE, 0xDF):
            cell = z3.simplify(z3.Concat(z3.BitVec("e", 20), z3.BitVecVal(B, 12), z3.Extract(31, 0, cell)))
        f = m.function.f
        f.update(Code=Arr(3, None, {0: V(64, cell), 1: V(64, 0x0F), 2: V(64, 0)}), Frame=V(32, 100), Locals=V(32, 8), Given=V(32, 8), Cost=V(32, 1), Main=m.main)
        ours = m.run()
        x = z3.BitVec("r%d" % D, 64)
        e, _ = reached(cell, lambda k: z3.Extract(31, 0, z3.BitVec("r%d" % k.as_long(), 64)))
        out = ctx.branch(z3.UGT(z3.ZeroExt(1, e) + abs(n), z3.ZeroExt(2, m.memory.n) << 16))
        if out != (ours == ("end", "Trap", "out of bounds memory access")) or not out and ours[0] != "return":
            raise Wrong("ends in %s, and one of the bytes is %sthere" % (ours, "not " if out else ""))
        word = m.memory.first
        if not out and plain in FIRST_STORE:
            for k in range(n):
                w, by = byte(ctx, m, word, e, k)
                word = z3.Store(word, w, z3.simplify(z3.Select(word, w) & ~(255 << by) & 0xFFFFFFFF | z3.ZeroExt(24, z3.Extract(k * 8 + 7, k * 8, x)) << by))
        if not out and plain in FIRST_LOAD:
            v = []
            for k in range(abs(n)):
                w, by = byte(ctx, m, word, e, k)
                v.insert(0, z3.Extract(by + 7, by, z3.Select(word, w)))
            v = z3.Concat(v) if len(v) > 1 else v[0]
            more = BITS[t] - v.size()
            ctx.duty(cut(bv(m.store.f["Stack"].get(D)), BITS[t]) == (v if not more else z3.SignExt(more, v) if n < 0 else z3.ZeroExt(more, v)), "the loaded number")
        # No other byte has changed, and no other register.
        at = z3.BitVec("at", 30)
        ctx.duty(z3.Select(m.memory.word, at) == z3.Select(word, at), "the memory afterwards")
        for k, v in m.store.f["Stack"].d.items():
            if k not in (0, D):
                ctx.duty(bv(v) == z3.BitVec("r%d" % k, 64), "register %d" % k)
        ctx.duty(z3.Implies(z3.Select(m.memory.missing, z3.ZeroExt(16, z3.Extract(29, 14, at))), z3.Select(m.memory.missing0, z3.ZeroExt(16, z3.Extract(29, 14, at)))), "a piece that was there is there")

    try:
        ways, duties = every(run, seconds=seconds)
        return op, "ok", "%d ways, %d duties" % (ways, duties), time.time() - began
    except Wrong as e:
        return op, "WRONG", str(e), time.time() - began
    except Unsure as e:
        return op, "open", "no answer in %d s: %s" % (seconds, e), time.time() - began
    except Exception:
        return op, "ERROR", traceback.format_exc(), time.time() - began


if __name__ == "__main__":
    a = argparse.ArgumentParser(); a.add_argument("folder"); a.add_argument("--jobs", type=int, default=os.cpu_count()); a.add_argument("--phone", action="store_true"); a.add_argument("--seconds", type=int, default=300); a.add_argument("--only", default=""); o = a.parse_args()
    ops = [op for op in MEMORY if o.only in "%x" % op]
    bad = 0
    with ProcessPoolExecutor(o.jobs) as pool:
        for op, how, words, took in pool.map(prove, *zip(*[(os.path.join(o.folder, "phone.json" if o.phone else "tiny.json"), op, o.seconds) for op in ops])):
            print("%-6s %x%s %6.1f s  %s" % (how, op, "" if MEMORY[op][1] == op else ", %x with its own address" % MEMORY[op][1], took, words), flush=True)
            bad += how != "ok"
    print("%d cells for memory, %d not proven" % (len(ops), bad))
    sys.exit(bad > 0)
