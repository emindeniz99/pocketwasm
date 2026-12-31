"""checks.py PROJECT: PROJECT is the copy that run.sh made. Takes each check of the main loop with pointers away and looks whether the official tests 2.0, the own ones or checks.wat notice it, on .NET."""
import os
import re
import shutil
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
U, I = Path(sys.argv[1]).resolve(), "src/PocketWasm/Interpreter.cs"
here = Path(__file__).resolve().parent
t = (U/I).read_text()
faults = [("no fault", "using System;", "using System; ")]
for m in re.finditer(r"\t(case 0x[^{]*)\{ long e = [^;]*; if \(e \+ \d > end\) Outside\(\);", t):
    faults.append(("bounds of " + m[1].strip(), m[0], m[0].replace(re.search(r"if \(e.*", m[0])[0], "")))
faults += [("offset and address as 32 bits, "+c, m, m.replace("(uint)s[i->A] + (long)(uint)i->"+f, "(uint)((uint)s[i->A] + (uint)i->"+f+")")) for c,m,f in
   [("load", re.search(r"case 0x28:[^\n]*", t)[0], "B"), ("store", re.search(r"case 0x36:[^\n]*", t)[0], "D")]]
faults += [("the pointer after memory.grow", re.search(r"case Op.MemoryGrow:[^\n]*", t)[0], re.sub(r" one = f.*?end = one.Size;", "", re.search(r"case Op.MemoryGrow:[^\n]*", t)[0])),
  ("the pointer after a call to C# or another module", "globals = Globals; one = f.Home.Main; m = one.Bytes; end = one.Size;", "globals = Globals;"),
  ("room for the registers", 'if (fp + f.Frame > Stack.Length) Fail.Limit("call stack exhausted");', ""),
  ("depth of calls", 'if (depth == limits.Depth) Fail.Limit("call stack exhausted");', "")]
home = Path(tempfile.mkdtemp())
PROJECT = '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><AllowUnsafeBlocks>true</AllowUnsafeBlocks><DefineConstants>$(DefineConstants);WASM_NO_PIECES</DefineConstants></PropertyGroup><ItemGroup><Compile Include="../src/PocketWasm/*.cs"/></ItemGroup></Project>'
subprocess.run(["wasm-tools", "parse", str(here / "checks.wat"), "-o", str(home / "checks.wasm")], check=True)
def run(k):
    name, a, b = faults[k]
    if t.count(a) != 1 or a == b: return name + ": NOT PLANTED %d" % t.count(a)
    c = home/str(k); (c/"src/PocketWasm").mkdir(parents=True); 
    for f in (U/"src/PocketWasm").glob("*.cs*"): shutil.copy(f, c/"src/PocketWasm")
    (c/I).write_text(t.replace(a, b)); shutil.copytree(U/"test", c/"test", ignore=shutil.ignore_patterns("obj","bin"))
    p = subprocess.run(["dotnet","build",str(c/"test/Spec"),"-c","Release","-v","q","-nologo",'-p:Ticks="WASM_NO_PIECES;WASM_UNSAFE"',"-o",str(c/"out")],capture_output=True,text=True)
    if p.returncode: return name+": DOES NOT COMPILE "+p.stdout[:300]
    said=""
    for v in ("tests-2.0","tests-own"):
        try: r = subprocess.run(["dotnet",str(c/"out/spec.dll"),os.path.expanduser("~/.cache/pocketwasm-tests/")+v,"-known",str(c/"test/Spec/known.txt")],capture_output=True,text=True,timeout=120)
        except subprocess.TimeoutExpired: return name+": noticed, does not end"
        if r.returncode: 
            f=re.findall(r"^(\S+:\d+)", r.stdout, re.M); return name+": noticed by "+v+(" "+", ".join(f[:2]) if f else ", the process dies: "+r.stderr.strip()[:60])
    (c/"few").mkdir(); shutil.copy(here / "Checks.cs", c/"few"); (c/"few/few.csproj").write_text(PROJECT)
    r = subprocess.run(["dotnet", "run", "-c", "Release", "--project", str(c/"few"), "--", str(home / "checks.wasm")], capture_output=True, text=True)
    return name + (": noticed by checks.wat " + r.stdout.strip() if r.returncode else ": NOBODY NOTICED")
with ThreadPoolExecutor(4) as pool: print("\n".join(pool.map(run, range(len(faults)))))
shutil.rmtree(home)
