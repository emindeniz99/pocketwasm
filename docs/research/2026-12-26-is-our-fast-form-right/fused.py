#!/usr/bin/env python3
"""fused.py CORE: on top of cells.patch, one cell for two instructions where the numbers have a place: two copies, a constant and the operation behind it that takes it on its right, and a return in the place of a jump to one."""
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "tools"))
from find_code import replace  # noqa: E402

core = Path(sys.argv[1])
# The operations that most constants go to: form.sh. None of them can trap, so the place of a trap stays right. The kind of their constant: 32 or 64 bits.
FUSED = [(0x46, "eq", 32), (0x47, "ne", 32), (0x49, "ltu", 32), (0x4F, "geu", 32), (0x51, "eq", 64), (0x52, "ne", 64), (0x54, "ltu", 64), (0x5A, "geu", 64), (0x6C, "*", 32), (0x72, "|", 32), (0x73, "^", 32), (0x83, "&", 64), (0x7C, "+", 64), (0x86, "<<", 64), (0x88, ">>u", 64)]
FIRST = 0xF1  # as many as there are up to 0xFE, and one more at 0xF0
numbers = {op: FIRST + i if FIRST + i < 0xFF else 0x44 for i, (op, _, _) in enumerate(FUSED)}

path = core / "Interpreter.cs"
text = path.read_text()
start, end = text.index("void Run(Function to, int at)"), text.index("// The operations of the parts, all behind one call")
run = text[start:end]
D, A, C = "r[(int)(i >> 8) & Cell.Most]", "r[(int)(i >> 20) & Cell.Most]", "(int)(i >> 32)"
cases = "case Cell.Copy2: %s = %s; r[(int)(i >> 32) & Cell.Most] = r[(int)(i >> 44) & Cell.Most]; break;\n" % (D, A)
for op, what, bits in FUSED:
    left, right = ("(int)" + A, C) if bits == 32 else (A, "(long)" + C)
    if what in ("eq", "ne"):
        value = "%s %s %s ? 1 : 0" % (left, "==" if what == "eq" else "!=", right)
    elif what in ("ltu", "geu"):
        kind = "uint" if bits == 32 else "ulong"
        value = "(%s)%s %s (%s)%s ? 1 : 0" % (kind, left, "<" if what == "ltu" else ">=", kind, right)
    elif what == ">>u":
        value = "(long)((ulong)%s >> %s)" % (left, C)
    elif what == "<<":
        value = "%s << %s" % (left, C)
    else:
        value = "%s %s %s" % (left, what, right)
    cases += "case 0x%02X: %s = %s; break;\n" % (numbers[op], D, value)
for used in list(numbers.values()) + [0xF0]:
    run, n = re.subn(r"case 0x%02X:\s*(?=case|default)" % used, "", run)
    assert n == 1, hex(used)
run = replace(run, "case Cell.AddConst:", cases + "case Cell.AddConst:")
path.write_text(text[:start] + run + text[end:])

path = core / "Cells.cs"
text = path.read_text()
text = replace(text, "ConstHigh = 0xEA,", "ConstHigh = 0xEA, Copy2 = 0xF0,")
text = replace(text, "void Pack() {", """// Whether a jump comes to an instruction.
        bool[] aims = new bool[256];

        void Aim()
        {
            if (aims.Length <= cn)
                aims = new bool[Math.Max(cn + 1, aims.Length * 2)];
            Array.Clear(aims, 0, cn + 1);
            for (int k = 0; k < cn; k++)
            {
                int op = code[k].Op;
                if (op == Op.Br || op == Op.BrIf || op == Op.BrIfNot || op >= Op.BrIfCompare && op < Op.AddConst)
                    aims[code[k].D] = true;
#if !WASM_NO_GC
                if (op == Op.BrOnCast || op == Op.BrOnCastFail)
                    aims[code[k].D] = true;
#endif
            }
#if !WASM_NO_EXCEPTIONS
            for (int k = 0; k < regionCount; k++)
                aims[regions[k].Pc] = aims[regions[k].From] = aims[regions[k].To] = true;
#endif
        }

        // The cell for a constant and the operation behind it, or 0.
        static int Fused(int op)
        {
            switch (op)
            {
%s
            }
            return 0;
        }

        void Pack()
        {
            Aim();""" % "\n".join("                case 0x%02X: return 0x%02X;" % (op, numbers[op]) for op, _, _ in FUSED))
text = replace(text, "case Op.Br: PutJump(op, 0, 0, 0, i.D); break;", """case Op.Br:
                            // Behind a table of jumps each cell has to be a jump.
                            if (!far && code[i.D].Op == Op.Return && (k == 0 || code[k - 1].Op != Op.Br && code[k - 1].Op != Op.BrTable))
                                Put(Op.Return, 0, code[i.D].A, 0);
                            else
                                PutJump(op, 0, 0, 0, i.D);
                            break;""")
text = replace(text, "case Op.Copy: PutTo(op, i.D, In(i.A, 0), 0); break;", """case Op.Copy:
                            if (!far && k + 1 < cn && code[k + 1].Op == Op.Copy && !aims[k + 1])
                            {
                                Put(Cell.Copy2, i.D, i.A, code[k + 1].D | code[k + 1].A << 12);
                                at[++k] = pn;
                                break;
                            }
                            PutTo(op, i.D, In(i.A, 0), 0);
                            break;""")
text = replace(text, "case Op.Const: if (i.B == i.A >> 31)", """case Op.Const:
                            if (!far && i.D >= L && k + 1 < cn && !aims[k + 1] && code[k + 1].B == i.D && code[k + 1].A != i.D)
                            {
                                int fused = Fused(code[k + 1].Op);
                                // Those of 32 bits take the lower half alone.
                                if (fused != 0 && (i.B == i.A >> 31 || code[k + 1].Op < 0x50 || code[k + 1].Op > 0x5A && code[k + 1].Op < 0x7C))
                                {
                                    Put(fused, code[k + 1].D, code[k + 1].A, i.A);
                                    at[++k] = pn;
                                    break;
                                }
                            }
                            if (i.B == i.A >> 31)""")
path.write_text(text)
