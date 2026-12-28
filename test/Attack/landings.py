#!/usr/bin/env python3
"""landings.py [--plant NAME] [--tiny] PROGRAM ARGUMENTS...: landings FILE... (every function of these modules), or another one of attack/: a build of attack/ in which landings/Landings.cs looks at each function that the core translates: whether each jump lands where an instruction begins, and whether what stands before such a place stays as it was. Then it runs the program. A fault ends it with exit code 3.
The core has nothing for it: the lines go into a copy of its source, and this stops when one of the places is another one now. --plant: with one of the faults below, to see that it finds them. --names: those of the faults. --tiny: with the parts of Tiny only, and then the program is always landings."""
import os, shutil, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__))
CORE = os.path.join(HERE, "..", "..", "src", "WasmCore")
sys.path.insert(0, os.path.join(HERE, "..", "..", "tools"))
from find_code import replace  # noqa: E402
LINES = [
    ("Compiler.cs", "            last = target = -1;\n", "            last = target = -1;\n            Landings.Begin();\n"),
    ("Compiler.cs", "l.Start = target = cn;", "l.Start = target = Landings.At(code, cn);"),
    ("Compiler.cs", "            while (again);\n", "            while (again);\n            Landings.End(code, cn);\n"),
    ("Compiler.cs", "            made.Regions = new Region[regionCount];\n", "            foreach (Region one in new System.ArraySegment<Region>(regions, 0, regionCount))\n                Landings.Region(one.From, one.To, one.Pc, cn);\n            made.Regions = new Region[regionCount];\n"),
    ("Exceptions.cs", "                    Pc = cn,\n", "                    Pc = Landings.At(code, cn),\n"),
    ("Cells.cs", "            code[cn++] = cell;\n", "            Landings.Put(cn, true);\n            code[cn++] = cell;\n"),
    ("Cells.cs", "            Put((uint)(op | d << 8 | a << 20) | (long)c << 32);\n", "            Put((uint)(op | d << 8 | a << 20) | (long)c << 32);\n            Landings.Put(cn - 1, false);\n"),
    ("Compiler.cs", "            Put((uint)(op | L + n << 8) | (long)c << 32);\n", "            Put((uint)(op | L + n << 8) | (long)c << 32);\n            Landings.Put(cn - 1, false);\n"),
    ("Cells.cs", "            to -= jump + 1;\n", "            Landings.Jump(code, cn, jump, to);\n            to -= jump + 1;\n"),
    ("Cells.cs", "            target = cn;\n", "            target = Landings.At(code, cn);\n"),
]
PLANTS = {
    "copy": ("Cells.cs", "if (copyAt == cn - 1 && target != cn && !far)", "if (copyAt == cn - 1 && !far)"),
    "call": ("Compiler.cs", "if ((!With.TailCalls || op == Op.Call) && copyAt == cn - 1 && target != cn &&", "if ((!With.TailCalls || op == Op.Call) && copyAt == cn - 1 &&"),
    "global": ("Cells.cs", "return movedAt == cn - 1 && target != cn &&", "return movedAt == cn - 1 &&"),
    "sum": ("Cells.cs", "if (op == Op.Br && sumAt == cn - 1 && target != cn && !distant)", "if (op == Op.Br && sumAt == cn - 1 && !distant)"),
    "constant": ("Compiler.cs", "constantIn >= L && target != last)", "constantIn >= L)"),
    "last": ("Cells.cs", "            last = -1;\n            target = cn;\n", "            target = cn;\n"),
    "length": ("Cells.cs", "                if ((short)to != to)\n                    distant = again = true;\n", ""),
    "else": ("Compiler.cs", "                            Patch(ref l.Else);\n                            Patch(ref l.Chain);\n", "                            Patch(ref l.Chain);\n"),
}

args = sys.argv[1:]
if args == ["--names"]:
    print(*PLANTS)
    sys.exit()
plant, tiny = None, False
while args and args[0].startswith("--"):
    if args[0] == "--tiny":
        tiny, args = True, args[1:]
    else:
        plant, args = args[1], args[2:]
cache = os.environ.get("ATTACK") or os.path.join(os.environ.get("TESTS") or os.path.expanduser("~/.cache/csharp-wasm-core-tests"), "attack")
src = os.path.join(cache, "landings-" + (plant or "core") + ("-tiny" if tiny else ""))
shutil.copytree(CORE, src, dirs_exist_ok=True, ignore=shutil.ignore_patterns("bin", "obj"))
shutil.copy(os.path.join(HERE, "landings", "Landings.cs"), src)
for file, old, new in ([PLANTS[plant]] if plant else []) + LINES:
    path = os.path.join(src, file)
    text = open(path, encoding="utf-8").read()
    open(path, "w", encoding="utf-8").write(replace(text, old.strip(), new.strip()))
if tiny:
    # The other attacks need more than Tiny has.
    symbols = subprocess.run(["python3", os.path.join(HERE, "..", "..", "unity", "parts.py"), "tiny"], capture_output=True, text=True, check=True).stdout.strip()
    with open(os.path.join(src, "tiny.csproj"), "w") as f:
        f.write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><DefineConstants>%s</DefineConstants></PropertyGroup></Project>\n' % ("LANDINGS_ALONE;" + symbols))
    subprocess.run(["dotnet", "build", os.path.join(src, "tiny.csproj"), "-c", "Release", "-v", "q", "-nologo", "-clp:ErrorsOnly;NoSummary", "-o", src + "-bin"], stdout=sys.stderr, check=True)
    program = os.path.join(src + "-bin", "tiny.dll")
else:
    out = subprocess.run([os.path.join(HERE, "build.sh")], env={**os.environ, "SRC": src, "TICKS": "LANDINGS;WASM_SIGNATURES"}, stdout=subprocess.PIPE, text=True, check=True).stdout.strip()
    program = os.path.join(out, "attack.dll")
sys.exit(subprocess.run(["dotnet", program] + args).returncode if args else 0)
