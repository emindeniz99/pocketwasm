#!/usr/bin/env python3
"""last.py FOLDER: changes the core in FOLDER, a copy of this project: the main loop keeps the last result in a variable too, and 14 cells have a second form that reads it there. Each cell still writes its register. Trial 1 of ../2026-12-28-two-trials-in-the-loop.md."""
import re
import subprocess
import sys
from pathlib import Path

to = Path(sys.argv[1]).resolve()
loop, compiler = to / "src/PocketWasm/Interpreter.cs", to / "src/PocketWasm/Compiler.cs"
t = loop.read_text()
a = t.index("        void Run(Function to, int at)\n")
b = t.index("\n        }\n#endif\n", a)
run = t[a:b]
A, B, D = "r[Cell.A(i)]", "r[Cell.B(i)]", "r[Cell.D(i)]"
FORMS = [("Op.AddConst", A), ("Op.AndConst", A), ("Op.BrIf", A), ("Op.BrIfNot", A), ("0x28", A), ("0x2D", A), ("0x29", A), ("0x2F", A), ("Op.LoadWord", A), ("0x36", D), ("Op.Return", A), ("Op.BrTable", A), ("Op.BrIfAndConst + 1", A), ("0x6A", B)]
NUMBERS = [0x01, 0x02, 0x03, 0x04, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1C, 0x1D, 0x1E, 0x1F, 0x27]
ops = dict(re.findall(r"^\s+(\w+) = (0x[0-9A-F]+),", (to / "src/PocketWasm/Operations.cs").read_text(), re.M))
made, table = "", []
for (name, operand), number in zip(FORMS, NUMBERS):
    # From the case to the end of its body; other labels of the same body are left out.
    i = run.index("                    case %s:\n" % name)
    lines = run[i:].split("\n")
    n = 1
    while re.match(r" {20}case ", lines[n]):
        n += 1
    k = n
    while lines[k] not in ("                        break;", "                        goto Taken;"):
        k += 1
    body = "\n".join(lines[n : k + 1])
    if name == "Op.Return":
        body = "                        r[0] = last;\n                        goto Return;"
    assert operand in body or name == "Op.Return", name
    made += "                    case 0x%02X:\n%s\n" % (number, body.replace(operand, "last"))
    table.append((name, operand, number))
# Who writes D writes the variable, but for cells after which the loop can stop.
plain = re.compile(r"r\[Cell\.D\(i\)\] = (?!s\[)")
run = plain.sub("r[Cell.D(i)] = last = ", run)
i = run.index("                    case Op.Copy:\n")
run = run[:i] + plain.sub("r[Cell.D(i)] = last = ", made) + run[i:]
run = run.replace("            long place;\n", "            long place;\n            long last = 0;\n", 1)
loop.write_text(t[:a] + run + t[b:])
# The forms are put in when all of a function is there, so nothing that joins cells sees them.
t = compiler.read_text()
at = "            store.Room(bytes);\n"
assert t.count(at) == 1
t = t.replace(at, at + "            Lasts();\n")
number = lambda name: "Op." + name[3:] if name.startswith("Op.") else name
cases = "".join("                    case %s:\n                        if (%s == wrote) form = 0x%02X;\n                        break;\n" % (n, "Cell.A(x)" if o == A else "Cell.B(x)" if o == B else "Cell.D(x)", k) for n, o, k in table)
t = t.replace("        void Translate(Function f)\n", '''        void Lasts()
        {
            // Their jumps go through Rare.
            if (far || distant)
                return;
            var jumped = new bool[cn + 1];
            for (int i = 0; i < cn; i += Size(code[i]))
            {
                int by = Length(code[i], out bool isJump);
                if (isJump && (uint)(i + 1 + by) <= (uint)cn)
                    jumped[i + 1 + by] = true;
            }
            int wrote = -1;
            for (int i = 0; i < cn; i += Size(code[i]))
            {
                long x = code[i];
                if (jumped[i])
                    wrote = -1;
                int form = -1;
                switch ((byte)x)
                {
''' + cases + '''                }
                wrote = Writes((byte)x) ? Cell.D(x) : Keeps((byte)x) ? wrote : -1;
                if (form >= 0)
                    code[i] = x & ~255L | (long)form;
            }
        }

        static int Size(long x)
        {
            int op = (byte)x;
            return op == Op.CallIndirect || op == Op.ReturnCallIndirect || op == Op.ConstLong || op == Op.Rare ? 2 : 1;
        }

        static int Length(long x, out bool isJump)
        {
            int op = (byte)x;
            isJump = true;
            if (op == Op.AddBr || op >= Op.BrIfCompareConst && op < Op.BrIfCompareConst + 6 || op == Op.BrIfAndConst || op == Op.BrIfAndConst + 1)
                return (int)(x >> 48);
            isJump = op == Op.Br || op == Op.BrIf || op == Op.BrIfNot || op >= Op.BrIfCompare && op < Op.BrIfCompare + 6 || op >= 0xF0 && op <= 0xFD;
            return (int)(x >> 32);
        }

        static bool Writes(int op)
        {
            return op >= 0x28 && op < 0x36 || op >= 0x45 && op <= 0xC4 && op != 0x44 || op == Op.AddConst || op == Op.AndConst || op == Op.ShlConst || op == Op.ShrSConst || op == Op.ShrUConst || op == Op.AddShifted || op == Op.Copy || op == Op.Const || op == Op.ConstHigh || op == Op.GlobalGet || op == Op.GlobalGetAdd || op == Op.Select
                || op >= Op.LoadSum && op <= Op.LoadShiftedShort || op == Op.LoadWord;
        }

        static bool Keeps(int op)
        {
            return op >= 0x36 && op < 0x3F || op == Op.GlobalSet || op == Op.BrIf || op == Op.BrIfNot || op >= Op.BrIfCompare && op < Op.BrIfCompare + 6 || op >= Op.BrIfCompareConst && op < Op.BrIfCompareConst + 6 || op >= 0xF0 && op <= 0xFD;
        }

        void Translate(Function f)
''', 1)
compiler.write_text(t)
# The two most common ones have the second switch behind them, as their plain forms have.
twice = to / "tools/twice.py"
t = twice.read_text()
assert '"0x2D"]' in t
twice.write_text(t.replace('"0x2D"]', '"0x2D", "0x01", "0x16"]'))
print("\n".join("%s %s -> 0x%02X" % x for x in table))
