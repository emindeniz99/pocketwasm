#!/usr/bin/env python3
"""faults.py: plants faults in copies of to-csharp and looks whether test/run.sh notices them, with .NET: limits, the official tests 3.0 with half of the functions compiled and with all, random modules. Ends with 1 when one gets through."""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import shutil
import signal
import subprocess
import sys
import tempfile

tool = Path(__file__).resolve().parent.parent
project = tool.parent.parent
W, C = "src/Writer.cs", "../../src/WasmCore/Compiled.cs"
FAULTS = [
    ("a set does not save the operands that read the old value", W, "if (i != except && stack[i].Reads.Contains(variable)) Settle(i);", ";"),
    ("operands wait across the start of a block", W, "if (!stack[i].Constant || i >= stack.Count - own) Settle(i);", "if (!stack[i].Constant && stack[i].Text[0] != 'a' || i >= stack.Count - own) Settle(i);"),
    ("the memory is not looked up again after a call", W, "if (w.m.Items[2].Length > 0 && (function >= 0 ? w.grows[function] : w.anyGrows))", "if (false)"),
    ("a function that calls one that makes the memory grow is not known to", W, "&& !s.Calls.Any(c => grows[c])", ""),
    ("nor one that calls through a table", W, "&& !s.Indirect &&", "&&"),
    ("the memory is not looked up again after memory.grow", W, 'Emit("m = q.M.Words;"); break;', "break;"),
    ("loops cost nothing", W, 'l.Line = lines.Count - 1; Piece(true);', 'l.Line = lines.Count - 1; Piece(false);'),
    ("calls do not count the stack", W, "if (!leaf) Line(", "if (leaf) Line("),
    ("a jump out of two blocks leaves its operand where it is", W, "if (stack[from + i].Text == slot) continue;", "if (stack[from + i].Text == slot || slots.Contains(slot) && l.Height > 0) continue;"),
    ("the last target of a table of jumps is the first", W, "Go(labels[^(1 + to[count])])", "Go(labels[^(1 + to[0])])"),
    ("a comparison without sign has one", W, 'small ? "(uint)" : "(ulong)" : ""', '"" : ""'),
    ("a tail call is compiled", W, 'Refused ??= "tail call";', ";"),
    ("a second result goes to the wrong place", W, "r[at + {i}] = {ToBits(", "r[at] = {ToBits("),
    ("a load without sign has one", W, '"(uint)N.L" + a', '"N.L" + a'),
    ("the quieting of a NaN is dropped", W, '$"N.Demote({p})"', '$"(float){p}"'),
    ("memory that is not aligned is read as if it were", C, "return (e & 3) == 0 ? m[(int)(e >> 2)] : Load(m, e);", "return m[(int)(e >> 2)];"),
    ("a store of two bytes forgets the next word", C, "if (k == 24) { StoreShort(m, e, x); return; }", ""),
    ("minus one divides without a look at overflow", C, "if (x == int.MinValue) Overflow(); return -x;", "return -x;"),
    ("no look at the type in a call through a table", C, 'if (f.TypeId != type && !TypeList.Is(f.Type, List.All[type])) Fail.Trap("indirect call type mismatch");', ""),
    ("the stack that is left is not brought back", C, "Stack[at + i] = Stack[end + i];\n\t\t\troom = was;", "Stack[at + i] = Stack[end + i];\n\t\t\troom = 0;"),
    ("the first free register is not brought back", C, "Run(f, at);\n\t\t\ttop = at;", "Run(f, at);\n\t\t\ttop = at + 1;"),
    ("a change between the kinds costs no stack", C, "const int Interpreter = 2048;", "const int Interpreter = 0;"),
    ("an exception ends at compiled functions", "../../src/WasmCore/Exceptions.cs", "throw new Passing(x);", 'throw new WasmTrap(TrapKind.Exception, "uncaught exception");'),
    ("an exception gives fuel back", "../../src/WasmCore/Exceptions.cs", "{ Fuel -= pc; throw", "{ throw"),
    ("fuel is not known to C# or the other kind", "../../src/WasmCore/Interpreter.cs", "Fuel -= pc;\n\t\t\t\t\t\t\tThrown thrown", "Fuel -= 0;\n\t\t\t\t\t\t\tThrown thrown"),
    ("small pieces are free", W, "pay += owed; owed = 0;", "owed = 0;"),
    ("a memory that others have is taken for one that nobody has", W, "bool any = m.Imported[2] > 0 || m.Exports.Any(e => e.Kind == ExternKind.Memory);", "bool any = false;"),
    ("references to objects stand where the collector does not look", W, "|| Type.Followed(t)", ""),
    ("another file is taken for the same", C, "|| Sum(module.Bytes) != sum", ""),
]
home = Path(tempfile.mkdtemp(dir=os.environ.get("TMPDIR")))


def noticed(i):
    name, file, old, new = FAULTS[i]
    copy = home / str(i) / "tools/to-csharp"
    shutil.copytree(project / "src", home / str(i) / "src", ignore=shutil.ignore_patterns("bin", "obj"))
    for shared in ("test", "bench"):
        (home / str(i) / shared).symlink_to(project / shared)
    shutil.copytree(tool, copy, ignore=shutil.ignore_patterns("bin", "obj"))
    text = (copy / file).read_text()
    if text.count(old) < 1:
        return name, "IS NOT THERE"
    (copy / file).write_text(text.replace(old, new, 1))
    for half, test in (("0", ["limits"]), ("3", ["spec", "3.0"]), ("0", ["spec", "3.0"]), ("0", ["random", "5", "400", ""]), ("6", ["random", "6", "400", "tail exceptions"]), ("0", ["objects", "7", "300", ""])):
        # A session of its own, so that a program that does not end can be stopped with all that it started.
        r = subprocess.Popen([copy / "test/run.sh", "net", *test], env=dict(os.environ, HALF=half), stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True, start_new_session=True)
        try:
            said = r.communicate(timeout=90)[0]
        except subprocess.TimeoutExpired:
            os.killpg(r.pid, signal.SIGKILL)
            r.communicate()
            return name, "noticed by %s, which does not end" % test[0]
        if r.returncode:
            if "error CS" not in said:
                return name, "noticed by " + " ".join(test)
            if "Writer.cs" in said or "Program.cs" in said or "Compiled.cs" in said:
                return name, "THE FAULT ITSELF DOES NOT COMPILE"
            return name, "noticed by the compiler of C#, in " + " ".join(test)
    return name, "NOBODY NOTICED"


with ThreadPoolExecutor(int(os.environ.get("JOBS", os.cpu_count()))) as pool:
    results = list(pool.map(noticed, range(len(FAULTS))))
for name, what in results:
    print("%s: %s" % (name, what))
bad = [r for r in results if not r[1].startswith("noticed")]
print("%d faults, %d not noticed" % (len(results), len(bad)))
shutil.rmtree(home)
sys.exit(1 if bad else 0)
