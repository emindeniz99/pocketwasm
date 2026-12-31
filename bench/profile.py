#!/usr/bin/env python3
"""profile.py PLAIN.wasm QUICKJS.wasm GAMES.js [ONLY]: which instructions of the register code run most, alone and in pairs, for the choice of joined instructions. Counts in a copy of the core, with .NET."""
import re
import subprocess
import sys
import tempfile
from pathlib import Path

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here.parent / "tools"))
from find_code import replace  # noqa: E402
folder = Path(tempfile.mkdtemp(prefix="profile."))
for f in (here.parent / "src/PocketWasm").glob("*.cs"):
    text = f.read_text()
    if f.name == "Interpreter.cs":
        # The rare ones have their number in the bits behind Op.Rare.
        text = replace(text, "long i = Cell.At(c, pc++);", "long i = Cell.At(c, pc++); int op = (byte)i == Op.Rare ? (int)(i >> 8) & 0x7FF : (byte)i; Count[op]++; Pairs[(before & 1023) * 1024 + (op & 1023)]++; before = op;")
        text = replace(text, "void Run(Function to, int at)", "public static long[] Count = new long[2048], Pairs = new long[1 << 20]; static int before;\n		void Run(Function to, int at)")
    (folder / f.name).write_text(text)
# Those of the register code come last and count.
names = {int(v, 0): k for line in (folder / "Operations.cs").read_text().split("\n") for k, v in re.findall(r"(\w+) = (0x[0-9A-F]+)", line)}
main = replace((here / "programs/Loads.cs").read_text(), "return 0; } }", """		for (int i = 0; i < 2048; i++) if (PocketWasm.Store.Count[i] > 0) Console.WriteLine("ONE\\t" + i + "\\t" + PocketWasm.Store.Count[i]);
		for (int i = 0; i < 1 << 20; i++) if (PocketWasm.Store.Pairs[i] > 0) Console.WriteLine("TWO\\t" + i + "\\t" + PocketWasm.Store.Pairs[i]);
		return 0;
	}
}""")
(folder / "Loads.cs").write_text(main)
(folder / "Ours.cs").write_text((here / "programs/Ours.cs").read_text())
(folder / "p.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion></PropertyGroup></Project>')
out = subprocess.run(["dotnet", "run", "-c", "Release", "--project", folder, "--", *sys.argv[1:]], check=True, capture_output=True, text=True).stdout
wat = {0x20: "copy", 0x21: "copy range", 0x41: "const", 0x28: "i32.load", 0x29: "i64.load", 0x2A: "f32.load", 0x2B: "f64.load", 0x2C: "i32.load8_s", 0x2D: "i32.load8_u", 0x2E: "i32.load16_s", 0x2F: "i32.load16_u", 0x36: "i32.store",
       0x37: "i64.store", 0x38: "f32.store", 0x39: "f64.store", 0x3A: "i32.store8", 0x3B: "i32.store16", 0x45: "i32.eqz", 0x50: "i64.eqz", 0x6A: "i32.add", 0x6B: "i32.sub", 0x6C: "i32.mul", 0x71: "i32.and", 0x72: "i32.or", 0x73: "i32.xor",
       0x74: "i32.shl", 0x75: "i32.shr_s", 0x76: "i32.shr_u", 0x7C: "i64.add", 0x7D: "i64.sub", 0x83: "i64.and", 0x84: "i64.or", 0x86: "i64.shl", 0x87: "i64.shr_s", 0x88: "i64.shr_u", 0xA0: "f64.add", 0xA2: "f64.mul", 0xAC: "i64.extend_s", 0xAD: "i64.extend_u"}
compare = ["eq", "ne", "lt_s", "lt_u", "gt_s", "gt_u", "le_s", "le_u", "ge_s", "ge_u"]
wat.update({0x46 + i: "i32." + c for i, c in enumerate(compare)})
wat.update({0x51 + i: "i64." + c for i, c in enumerate(compare)})
first = {k: v for v, k in names.items()}
wat.update({first["BrIfCompare"] + i: "br_if " + c for i, c in enumerate(["eq", "ne", "lt_s", "lt_u", "le_s", "le_u"])})
wat.update({first["BrIfCompareConst"] + i: "br_if " + c + " const" for i, c in enumerate(["eq", "ne", "lt_s", "lt_u", "ge_s", "ge_u"])})
wat.update({first["BrIfCompareLong"] + i: "br_if i64." + c for i, c in enumerate(["eq", "ne", "lt_s", "lt_u", "le_s", "le_u"])})
wat.update({first["BrIfAnd"] + i: c for i, c in enumerate(["br_if and", "br_if not and", "br_if i64.and", "br_if not i64.and", "br_if and const", "br_if not and const", "br_if i64", "br_if i64.eqz"])})


def name(op):
    return wat.get(op) or names.get(op) or hex(op)


rows = [x.split("\t") for x in out.split("\n") if x[:4] in ("ONE\t", "TWO\t")]
one = sorted(((int(n), int(op)) for kind, op, n in rows if kind == "ONE"), reverse=True)
two = sorted(((int(n), int(op)) for kind, op, n in rows if kind == "TWO"), reverse=True)
total = sum(n for n, _ in one)
print("%d million instructions" % (total / 1e6))
print("  ".join("%s %.1f%%" % (name(op), 100 * n / total) for n, op in one[:45]))
print("\n".join("%5.1f%%  %s, %s" % (100 * n / total, name(op >> 10), name(op & 1023)) for n, op in two[:55]))
