#!/usr/bin/env python3
"""faults.py [TEXT]: plants faults in copies of to-csharp and looks whether test/run.sh notices them, with .NET: limits, hand-made attacks, the official tests 3.0 with half of the functions compiled and with all, random modules. Ends with 1 when one gets through. TEXT: only those with it in their names."""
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
sys.path.insert(0, str(project / "tools"))
from find_code import find, replace  # noqa: E402
W, C = "tools/to-csharp/src/Writer.cs", "src/WasmCore/Compiled.cs"
FAULTS = [
    ("a set does not save the operands that read the old value", W, "if (i != except && stack[i].Reads.Contains(variable)) Settle(i);", ";"),
    ("operands wait across the start of a block", W, "if (!stack[i].Constant || i >= stack.Count - own) Settle(i);", "if (!stack[i].Constant && stack[i].Text[0] != 'a' || i >= stack.Count - own) Settle(i);"),
    ("the memory is not looked up again after a call", W, "if (w.m.Items[2].Length > 0 && (function >= 0 ? w.grows[function] : w.anyGrows))", "if (false)"),
    ("a function that calls one that makes the memory grow is not known to", W, "&& !s.Calls.Any(c => grows[c])", ""),
    ("nor one that calls through a table", W, "&& !s.Indirect &&", "&&"),
    ("the memory is not looked up again after memory.grow", W, 'Emit("m = Now();"); break;', "break;"),
    ("loops cost nothing", W, 'l.Line = lines.Count - 1; Piece(true);', 'l.Line = lines.Count - 1; Piece(false);'),
    ("calls do not count the stack", W, "if (!leaf) Line(", "if (leaf) Line("),
    ("a jump out of two blocks leaves its operand where it is", W, "if (stack[from + i].Text == slot) continue;", "if (stack[from + i].Text == slot || slots.Contains(slot) && l.Height > 0) continue;"),
    ("the last target of a table of jumps is the first", W, "Go(labels[^(1 + to[count])])", "Go(labels[^(1 + to[0])])"),
    ("a comparison without sign has one", W, 'small ? "(uint)" : "(ulong)" : ""', '"" : ""'),
    ("a tail call is compiled", W, 'Refused ??= "tail call";', ";"),
    ("a second result goes to the wrong place", W, "r[at + {i}] = {ToBits(", "r[at] = {ToBits("),
    ("a load without sign has one", W, '"(uint)N.L" + a', '"N.L" + a'),
    ("the quieting of a NaN is dropped", W, '$"N.Demote({p})"', '$"(float){p}"'),
    ("memory that is not aligned is read as if it were", C, "return (e & 3) == 0 ? Memory.At(m.A, e) : (int)Memory.Get(m.A, e, 4);", "return Memory.At(m.A, e);"),
    ("a store of two bytes forgets the next word", C, "if (k == 24) { Memory.Set(m.A, e, 2, x); return; }", ""),
    ("minus one divides without a look at overflow", C, "if (x == int.MinValue) Overflow(); return -x;", "return -x;"),
    ("no look at the type in a call through a table", C, 'if (f.TypeId != type && !TypeList.Is(f.Type, List.All[type])) Fail.Trap("indirect call type mismatch");', ""),
    ("the stack that is left is not brought back", C, "compiled--; room = was;", "compiled--;"),
    ("the first free register is not brought back", C, "Run(f, at);\n\t\t\ttop = at;", "Run(f, at);\n\t\t\ttop = at + 1;"),
    ("a change between the kinds costs no stack", C, "const int Change = 1024;", "const int Change = 0;"),
    ("a call from compiled code can pause", C, "top = end; compiled++;", "top = end;"),
    ("compiled code keeps the fuel of a whole call", C, "if (inside && Fuel > 0) Keep(slice, all);", ""),
    ("a function with an object is compiled", W, "t == Type.V128 || Type.Followed(t)", "t == Type.V128"),
    ("another memory is taken for the first", W, "bool Other(int i) => i != 0 ||", "bool Other(int i) => false && i != 0 ||"),
    ("typed references are compiled", W, 'Refused ??= "typed references and objects";', ";"),
    ("compiled functions that only interpreted ones call stay interpreted", W, "outside[i] |= functions[i].Named;", "outside[i] = functions[i].Named;"),
    ("small pieces are free", W, "starts[payer.Paid] += pay; payer.Small += pay;", "payer.Small += pay;"),
    ("all small pieces are paid for at the start, whether they run or not", W, "&& payer.Small + pay <= Together)", ")"),
    ("an exception gives steps back", C, "if (!ended) Fuel -= Longest;", ""),
    ("a constant NaN goes through a variable of .NET", W, "(char.IsDigit(x[4]) || x[4] == '-')", "false"),
    ("a reference from outside cannot make the memory grow", W, "|| shared && (s.Indirect || s.Refused != null)", ""),
    ("variables cost nothing", W, "starts[0] += locals.Count >> 3;", ";"),
    ("another file is taken for the same", C, "|| Sum(module.Bytes) != sum", ""),
]
if len(sys.argv) > 1:
    FAULTS = [x for x in FAULTS if sys.argv[1] in x[0]]
home = Path(tempfile.mkdtemp(dir=os.environ.get("TMPDIR")))


TESTS = (("0", ["limits"]), ("0", ["attack"]), ("3", ["spec", "3.0"]), ("0", ["spec", "3.0"]), ("0", ["random", "5", "400", ""]), ("6", ["random", "6", "400", "tail exceptions memories"]))


def environment(half, folder):
    # The attack leaves its programs in the folder for tests, so it gets one that goes away.
    return dict(os.environ, HALF=half, CLEAN="1", ATTACK=str(folder / "cache"))


def command(project, test):
    return [project / "test/Attack/compiled.sh"] if test[0] == "attack" else [project / "tools/to-csharp/test/run.sh", "net", *test]


def noticed(i):
    name, file, old, new = FAULTS[i]
    copy = home / str(i)
    shutil.copytree(tool, copy / "tools/to-csharp", ignore=shutil.ignore_patterns("bin", "obj"))
    shutil.copytree(project / "src", copy / "src", ignore=shutil.ignore_patterns("bin", "obj"))
    for shared in ("test", "bench", "tools/find_code.py"):
        (copy / shared).symlink_to(project / shared)
    text = (copy / file).read_text()
    if not find(text, old):
        return name, "IS NOT THERE"
    (copy / file).write_text(replace(text, old, new, once=False))
    for half, test in TESTS:
        # A session of its own, so that a program that does not end can be stopped with all that it started.
        r = subprocess.Popen(command(copy, test), env=environment(half, copy), stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True, start_new_session=True)
        try:
            said = r.communicate(timeout=240)[0]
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


# A test that fails without a fault would notice everything.
for half, test in TESTS:
    if subprocess.run(command(project, test), env=environment(half, home) if test[0] == "attack" else dict(os.environ, HALF=half), stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode:
        sys.exit("fails without a fault: %s, HALF=%s" % (" ".join(test), half))
with ThreadPoolExecutor(int(os.environ.get("JOBS", os.cpu_count()))) as pool:
    results = list(pool.map(noticed, range(len(FAULTS))))
for name, what in results:
    print("%s: %s" % (name, what))
bad = [r for r in results if not r[1].startswith("noticed")]
print("%d faults, %d not noticed" % (len(results), len(bad)))
shutil.rmtree(home)
sys.exit(1 if bad else 0)
