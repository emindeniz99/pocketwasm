#!/usr/bin/env python3
"""reached.py build | names | FILE...: what random modules really reach in the core.

build: makes two programs from a copy of the core that counts, attack (for smith.sh and casts.sh) and random (for test/Random), and prints their folder. A marker stands before each operation in the register code, so an operation counts when it ran, not when it is in the file.
  Each program adds its counts to the file that REACHED names.
FILE: such files. Prints the operations by how often they ran, those that never did, and the types, kinds of memories and ends that came up.
"""
from collections import Counter
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

here = Path(__file__).resolve().parent
project = here.parent.parent
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/csharp-wasm-core-tests")) / "attack"

COUNTER = """
namespace WasmCore
{
    static class Counts
    {
        public static readonly long[] Ran = new long[0x2000];
        static readonly System.Collections.Generic.Dictionary<string, long> said = new System.Collections.Generic.Dictionary<string, long>();

        static Counts()
        {
            System.AppDomain.CurrentDomain.ProcessExit += (a, b) =>
            {
                var r = new System.Text.StringBuilder();
                for (int i = 0; i < Ran.Length; i++)
                    if (Ran[i] > 0)
                        r.Append("op ").Append(i).Append(' ').Append(Ran[i]).Append('\\n');
                foreach (var one in said)
                    r.Append(one.Key.Replace('\\n', ' ')).Append(' ').Append(one.Value).Append('\\n');
                System.IO.File.AppendAllText(System.Environment.GetEnvironmentVariable("REACHED") ?? "/dev/null", r.ToString());
            };
        }

        public static void Say(string what)
        {
            // Behind these the name of an import stands, which can be anything.
            foreach (string cut in new[] { "import type:", "unknown import:", "gives the function" })
                if (what.IndexOf(cut) > 0)
                    what = what.Substring(0, what.IndexOf(cut) + cut.Length - 1);
            lock (said)
            {
                said.TryGetValue(what, out long n);
                said[what] = n + 1;
            }
        }

        static string Name(int t, FuncType[] all)
        {
            int kind = t & 0xFF;
            string s = kind == 0x7F ? "i32" : kind == 0x7E ? "i64" : kind == 0x7D ? "f32" : kind == 0x7C ? "f64" : kind == 0x7B ? "v128" : kind == 0x78 ? "i8" : kind == 0x77 ? "i16"
                : (t >> 9 > 0 ? "typed " : "") + (kind == 0x70 ? "func" : kind == 0x6F ? "extern" : kind == 0x6E ? "any" : kind == 0x6D ? "eq" : kind == 0x6C ? "i31" : kind == 0x6B ? "struct" : kind == 0x6A ? "array" : kind == 0x69 ? "exn" : kind == 0x71 ? "none" : kind == 0x72 ? "noextern" : kind == 0x73 ? "nofunc" : kind == 0x74 ? "noexn" : "?" + kind);
            return s + ((t & 0x100) != 0 ? " not-null" : "");
        }

        public static void Compiled(Function f, System.Collections.Generic.List<int> variables)
        {
            foreach (int t in f.Type.Params)
                Say("type parameter " + Name(t, null));
            foreach (int t in f.Type.Results)
                Say("type result " + Name(t, null));
            foreach (int t in variables)
                Say("type variable " + Name(t, null));
            Say("shape results " + System.Math.Min(f.Type.Results.Length, 3));
        }

        public static void Made(Module m)
        {
            foreach (Item one in m.Items[3])
                Say("type global " + (one.Mutable ? "mutable " : "") + Name(one.Type, null));
            foreach (Item one in m.Items[1])
                Say("type table " + (one.Wide ? "64 bits " : "") + Name(one.Type, null));
            foreach (Item one in m.Items[2])
                Say("shape memory " + (one.Wide ? "64 bits" : "32 bits") + (one.PageLog != 16 ? " pages of " + (1 << one.PageLog) : ""));
            Say("shape memories " + m.Items[2].Length);
            foreach (Item one in m.Items[4])
                Say("shape tag with " + System.Math.Min(one.Function.Params.Length, 3));
            foreach (FuncType t in m.Types)
                if (t.Form == Type.Struct || t.Form == Type.Array)
                    foreach (int p in t.Params)
                        Say("type " + (t.Form == Type.Struct ? "field " : "element ") + Name(p, null));
            foreach (FuncType t in m.Types)
                Say("shape type " + (t.Final ? "final" : "open") + (t.Super >= 0 ? " with a super type" : "") + (t.Group > 1 ? " in a group" : ""));
            foreach (Segment one in m.Elements)
                Say("shape elements " + (one.Active ? "active" : one.Declared ? "declared" : "passive") + (one.Constants ? " constants" : "") + (one.Target != 0 ? " other table" : ""));
            foreach (Segment one in m.Data)
                Say("shape data " + (one.Active ? "active" : "passive") + (one.Target != 0 ? " other memory" : ""));
            foreach (Item one in m.Imports)
                Say("shape import " + one.Kind);
            if (m.Start >= 0)
                Say("shape start function");
        }
    }
}
"""


def replace(file, old, new):
    subprocess.run([sys.executable, project / "tools/find_code.py", file, old, new], check=True)


def build():
    home = cache / "reached"
    src = home / "src"
    if src.exists():
        shutil.rmtree(src)
    src.mkdir(parents=True)
    for f in (project / "src/WasmCore").glob("*.cs"):
        shutil.copy(f, src)
    (src / "Counts.cs").write_text(COUNTER)
    replace(src / "Simd.cs", "int op = U();\n#if !WASM_NO_RELAXED_SIMD", "int op = Raw = U();\n#if !WASM_NO_RELAXED_SIMD")
    replace(src / "Reader.cs", "public int X, Y;", "public int Raw; public int X, Y;")
    replace(src / "Compiler.cs", "int op = Next(module);", """int op = Next(module);
        if (!skip) { Emit(Op.Nop, 1 + (op >= Op.FirstSimd ? 0x1000 + Raw : op), 0, 0);
            if (op >= Op.FirstLoad && op <= Op.LastStore) { var on = (Memory)home.Items[2][M]; Counts.Say("shape access" + (on.Wide ? " 64 bits" : "") + (on.PageLog != 16 ? " small pages" : "") + (M != 0 ? " other memory" : ""));
                Counts.Say("shape access offset " + (X == 0 ? "0" : (uint)X < 65536 ? "small" : (uint)X < 0x80000000 ? "large" : "2^31 and more")); }
            if (op == Op.Block || op == Op.Loop || op == Op.If || op == Op.TryTable) Counts.Say("shape block " + op + " takes " + Math.Min(2, Block.Params.Length) + " gives " + Math.Min(2, Block.Results.Length)); }""")
    replace(src / "Compiler.cs", "long all = f.Type.Params.Length;", "long all = f.Type.Params.Length; var variables = new System.Collections.Generic.List<int>();")
    replace(src / "Compiler.cs", "ValType t = ValueType();", "ValType t = ValueType(); variables.Add(t);")
    replace(src / "Compiler.cs", "f.Code = made;", "f.Code = made; Counts.Compiled(f, variables);")
    replace(src / "Interpreter.cs", "case Op.Nop: break;", "case Op.Nop: if (i.D > 0) Counts.Ran[i.D - 1]++; break;")
    for kind in "Malformed Invalid Unlinkable Trap Limit".split():
        replace(src / "WasmTrap.cs", "throw new WasmTrap(TrapKind.%s, message);" % kind, 'Counts.Say("end %s " + message); throw new WasmTrap(TrapKind.%s, message);' % (kind, kind))
    replace(src / "Store.cs", "internal static WasmTrap Converted(Exception e, bool runs = false) {", 'internal static WasmTrap Converted(Exception e, bool runs = false) { Counts.Say("end .NET " + e.GetType().Name);')
    replace(src / "Instance.cs", "Module = module ?? throw new ArgumentNullException(nameof(module));", "Module = module ?? throw new ArgumentNullException(nameof(module)); Counts.Made(module);")
    env = dict(os.environ, SRC=str(src), ATTACK=str(home), TICKS="WASM_SIGNATURES;WASM_PROPOSALS;WASM_ATOMICS")
    attack = subprocess.run([here / "build.sh"], env=env, check=True, stdout=subprocess.PIPE, text=True).stdout.strip()
    (home / "random.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><AssemblyName>random</AssemblyName><InvariantGlobalization>true</InvariantGlobalization>
<EnableDefaultCompileItems>false</EnableDefaultCompileItems><DefineConstants>$(DefineConstants);WASM_SIGNATURES;WASM_ATOMICS</DefineConstants></PropertyGroup><ItemGroup><Compile Include="src/*.cs;%s/test/Random/Program.cs;%s/test/Slices.cs" /></ItemGroup></Project>""" % (project, project))
    r = subprocess.run(["dotnet", "build", home / "random.csproj", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-o", home / "random"], capture_output=True, text=True)
    if r.returncode:
        sys.exit(r.stdout[:2000])
    print(attack)
    print(home / "random")


def names():
    """The number that the core has for each operation, and its name as wasm-tools has it."""
    def leb(n):
        r = b""
        while True:
            r += bytes([n & 127 | (128 if n > 127 else 0)])
            n >>= 7
            if not n:
                return r
    codes = {}
    for op in [x for x in [*range(0x00, 0xC5), *range(0xD0, 0xD7)] if x not in (6, 9)]:
        codes[op] = bytes([op])
    for op in range(0, 23):
        codes[0x100 + op] = b"\xfc" + leb(op)
    for op in range(0, 31):
        codes[0x140 + op] = b"\xfb" + leb(op)
    for op in [*range(0, 4), *range(0x10, 0x4F)]:
        codes[0x180 + op] = b"\xfe" + leb(op)
    for op in range(0, 0x114):
        codes[0x1000 + op] = b"\xfd" + leb(op)
    file = cache / "names.wasm"
    result = {}
    for number, code in codes.items():
        # 0x40 where the type of a block stands. 6 and 9 are of the old exceptions.
        body = b"\0" + code + (b"\x40" if number in (2, 3, 4, 0x1F) else b"\x01\x7f" if number == 0x1C else b"\x70" if number == 0xD0 else b"") + b"\0" * 20 + b"\x0b"
        function = leb(len(body)) + body
        section = b"\x01" + function
        file.write_bytes(b"\0asm\1\0\0\0\x01\x04\x01\x60\0\0\x03\x02\x01\0\x0a" + leb(len(section)) + section)
        said = subprocess.run(["wasm-tools", "dump", file], capture_output=True, text=True).stdout
        m = re.search(r"0 local blocks\n[^|]*\|[^|]*\| (\w+)", said)
        if m:
            result[number] = m[1]
    return result


def show(files):
    ran, said = Counter(), Counter()
    for f in files:
        for line in Path(f).read_text().split("\n")[:-1]:
            what, _, n = line.rpartition(" ")
            if what.startswith("op "):
                ran[int(what[3:])] += int(n)
            else:
                said[what] += int(n)
    known = names()
    missed = [n for k, n in sorted(known.items()) if not ran[k]]
    print("%d of %d operations ran, %d times in all" % (len(known) - len(missed), len(known), sum(ran.values())))
    print("never: " + " ".join(missed))
    print("rarely: " + ", ".join("%s %d" % (known.get(k, k), n) for k, n in sorted(ran.items(), key=lambda x: x[1]) if n < 1000 and k in known))
    for kind in ("type", "shape", "end"):
        print(kind + "s: " + ", ".join("%s %d" % (k[len(kind) + 1:], n) for k, n in sorted(said.items()) if k.startswith(kind + " ")))


if sys.argv[1:] == ["build"]:
    build()
elif sys.argv[1:] == ["names"]:
    print("\n".join("%x %s" % x for x in sorted(names().items())))
else:
    show(sys.argv[1:])
