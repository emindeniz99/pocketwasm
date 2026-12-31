#!/usr/bin/env python3
"""plant.py [NAME...]: whether the proofs can fail. Each fault below goes into a copy of the core, by itself, and the proof that is named has to refuse it. About ten seconds each.

Several of them were in the core once, or are what somebody would do who wants to make a line shorter."""
import os, shutil, subprocess, sys, tempfile, time
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "tools"))
from find_code import replace  # noqa: E402
CORE = os.path.join(HERE, "..", "src", "PocketWasm")

# name, file, what stands there, what comes in its place, the proof, and which of its functions or instructions
FAULTS = [
    ("a sum of an address with 33 bits", "Interpreter.cs", "place = (uint)((int)r[Cell.A(i)] + (int)(i >> 32));", "place = (uint)r[Cell.A(i)] + (long)(int)(i >> 32);", "memory", "da"),
    ("a load that looks at its first byte only", "Memory.cs", "if (bits > 32)\n                r |= (long)At(m, e + 4) << 32;", "if (bits > 40)\n                r |= (long)At(m, e + 4) << 32;", "memory", "28"),
    ("a store that writes before it knows its last byte", "Memory.cs", "if (At(m, e + bytes - 1) == 0) { }", "", "memory", "36"),
    ("a word of a piece without its mask", "Memory.cs", "return ref piece[(int)e >> 2 & InWords];", "return ref piece[(int)(e & 0x1FFFF) >> 2];", "memory", "28"),
    ("a byte with the wrong sign", "Interpreter.cs", "r[Cell.D(i)] = (sbyte)(Memory.At(m, e) >> ((int)e << 3));", "r[Cell.D(i)] = (byte)(Memory.At(m, e) >> ((int)e << 3));", "memory", "2c"),
    ("the largest number without a sign in c < x", "Compiler.cs", "if (++value == 0 && op == 3)\n                        return;", "++value;", "cells", "const lt_u: br_if directly"),
    ("the opposite of a < b without a change of places", "Compiler.cs", "if (op > 1 && first != Op.BrIfCompareConst)", "if (op > 3 && first != Op.BrIfCompareConst)", "cells", "lt_s: br_if, one is in the way"),
    ("a constant that does not fit into the cell", "Compiler.cs", "if (c << 32 - bits >> 32 - bits != c)\n                return Pop();", "", "cells", "add const: br_table directly"),
    ("a global and a return with 32 bits in 16", "Compiler.cs", "if ((short)plus == plus)\n                                    movedAt = cn - 1;", "movedAt = cn - 1;", "cells", "add const: global.set 0"),
    ("an offset that the sum forgets", "Compiler.cs", "else if (X != 0)\n                    joined = 0;\n                else if ((byte)sum == Op.AddConst)", "else if ((byte)sum == Op.AddConst)", "cells", "add const: load 28 + offset"),
    ("the cell before may be the number of a constant", "Compiler.cs", "while (op == Op.I32Eqz && row > 0 && ", "while (op == Op.I32Eqz && last > 0 && ", "cells", "a constant, eqz: br_if directly"),
    ("a call takes a copy that a jump comes behind", "Compiler.cs", "if ((!With.TailCalls || op == Op.Call) && copyAt == cn - 1 && target != cn &&", "if ((!With.TailCalls || op == Op.Call) && copyAt == cn - 1 &&", "cells", "call last directly, behind a target"),
    ("two copies in one behind a jump", "Cells.cs", "if (copyAt == cn - 1 && target != cn && !far)", "if (copyAt == cn - 1 && !far)", "cells", "two results, behind a target"),
    ("operands that are copies of the old value", "Compiler.cs", "Copy(L + k, x);\n                v[k] = L + k;", "", "cells", "several"),
    ("a jump that adds more than 16 bits", "Cells.cs", "if ((short)c == c)\n                {\n                    op = Op.AddBr;", "if (c == c)\n                {\n                    op = Op.AddBr;", "cells", "if in a loop"),
    ("a joined shift by the wrong operand", "Compiler.cs", "of == n ? second : first", "of == n ? first : second", "cells", "shifted: return"),
    ("-0 that is lost", "Numerics.cs", "return Bits.Of(x) < 0 ? -most : most;", "return x < 0 ? -most : most;", "instructions", "f64.nearest"),
    ("the smallest number is out of range", "Numerics.cs", "kind == 0 ? -2147483649.0", "kind == 0 ? -2147483648.0", "instructions", "i32.trunc_s_f64"),
    ("the smallest number % -1", "Numerics.cs", "if (op == 2)\n                    return 0;", "if (op == 2)\n                    return x % y;", "instructions", "i64.rem_s"),
    ("a float of 64 bits that is rounded twice", "Numerics.cs", "(float)(x >> 1 & long.MaxValue | x & 1) * 2f", "(float)(x >> 1 & long.MaxValue) * 2f", "instructions", "f32.convert_u_i64"),
    ("the smaller one of two zeros", "Numerics.cs", ": x == y ? (Bits.Of(x) < 0 ? x : y)", ": x == y ? x", "instructions", "f32.min"),
    ("a rotation with a sign", "Interpreter.cs", "r[Cell.D(i)] = (int)(x << k | x >> (32 - k & 31));", "r[Cell.D(i)] = (int)(x << k | (uint)((int)x >> (32 - k & 31)));", "instructions", "i32.rotl"),
]


def main():
    bench = subprocess.run(["bash", "-c", '. "$1/../bench/common.sh"; echo "$BENCH"', "x", HERE], capture_output=True, text=True, check=True).stdout.strip()
    bad = 0
    for name, file, old, new, proof, only in FAULTS:
        if len(sys.argv) > 1 and not any(a in name for a in sys.argv[1:]):
            continue
        began = time.time()
        work = tempfile.mkdtemp(prefix="plant.", dir=bench)
        shutil.copytree(CORE, work + "/src/PocketWasm", ignore=shutil.ignore_patterns("bin", "obj"))
        path = work + "/src/PocketWasm/" + file
        text = open(path, encoding="utf-8").read()
        open(path, "w", encoding="utf-8").write(replace(text, old, new, once=False))
        r = subprocess.run([HERE + "/build.sh", work], env={**os.environ, "FROM": work, "ONLY": "tiny"}, capture_output=True, text=True)
        if r.returncode:
            print("NO BUILD  %s\n%s" % (name, (r.stdout + r.stderr)[-600:]))
            bad += 1
            continue
        what = [only] if proof == "instructions" else ["--only", only] + (["--stop", "1"] if proof == "cells" else [])
        r = subprocess.run([sys.executable, "%s/%s.py" % (HERE, proof), work] + what, capture_output=True, text=True)
        said = [l for l in r.stdout.splitlines() if l.startswith("WRONG")]
        found = r.returncode != 0 and said
        bad += not found
        print("%-9s %-52s %s %s, %d s: %s" % ("found" if found else "NOT FOUND", name, proof, only, time.time() - began, said[0][6:100] if said else r.stdout[-200:] + r.stderr[-300:]), flush=True)
    print("%d faults not found" % bad)
    sys.exit(bad > 0)


main()
