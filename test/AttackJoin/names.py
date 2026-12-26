#!/usr/bin/env python3
"""names.py BUILT OUT: interfaces with names that are right in WIT and awkward in C#. Each goes through tools/join-component -cs and the C# compiler, one project each. Prints what the compiler says, or which class two types share."""
import os, re, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
built, out = map(os.path.abspath, sys.argv[1:3]); os.makedirs(out, exist_ok=True)
# NAME: the parts of a world behind "world w {". i(..) is an interface of its own.
CASES = {
    "two records with one name in two interfaces": ("interface a { record item { price: u32 } get: func() -> item; } interface b { record item { name: string, price: u64 } find: func() -> item; }", "export a; export b;"),
    "two enums with one name in two interfaces": ("interface a { enum kind { red, green } get: func() -> kind; } interface b { enum kind { small, large, huge } find: func() -> kind; }", "export a; export b;"),
    "a record and an enum with one name": ("interface a { record item { price: u32 } get: func() -> item; } interface b { enum item { x, y } find: func() -> item; }", "export a; export b;"),
    "a field with the name of its record": ("interface a { record point { point: u32, x: u32 } get: func() -> point; }", "export a;"),
    "a case with the name case": ("interface a { variant v { %case(u32), other } get: func() -> v; }", "export a;"),
    "a case with the name cases": ("interface a { variant v { cases(u32), other } get: func() -> v; }", "export a;"),
    "names that differ in hyphens and capitals": ("interface a { enum e { a-b, AB } get: func() -> e; }", "export a;"),
    "fields that differ in hyphens and capitals": ("interface a { record r { get-ID: u32, get-id: u32 } get: func() -> r; }", None),
    "functions that differ in hyphens and capitals": ("interface a { a-b: func(); AB: func(); }", "export a;"),
    "a function with the name instance": ("interface a { instance: func() -> u32; }", "export a;"),
    "a function with the name memory": ("interface a { memory: func() -> string; }", "export a;"),
    "a function with the name text": ("interface a { text: func(a: u32, b: u32) -> string; }", "export a;"),
    "a function with the name take": ("interface a { take: func(a: s32, b: s32); get: func() -> string; }", "export a;"),
    "a function with the name get-type": ("interface a { get-type: func() -> u32; }", "export a;"),
    "a function with the name to-string": ("interface a { to-string: func() -> string; }", "export a;"),
    "a function with the name finalize": ("interface a { finalize: func(); }", "export a;"),
    "a type with the name memory": ("interface a { record memory { x: u32 } get: func() -> memory; }", "export a;"),
    "a type with the name instance": ("interface a { record %instance { x: u32 } get: func() -> %instance; }", "export a;"),
    "a type with the name math": ("interface a { record math { x: u32 } } interface h { use a.{math}; f: func(m: math); }", "import h; export run: func();"),
    "a type with the name encoding": ("interface a { record encoding { x: string } get: func(e: encoding) -> encoding; }", "export a;"),
    "a type with the name wasm-trap": ("interface a { record wasm-trap { x: string } get: func(e: wasm-trap) -> wasm-trap; }", "export a;"),
    "a type with the name of the class": ("interface a { record game { x: u32 } get: func() -> game; }", "export a;"),
    "a type with the name i-host": ("interface a { record i-host { x: u32 } } interface host { use a.{i-host}; f: func(m: i-host); }", "import host; export run: func();"),
    "two interfaces with one last name": ("", "import one:x/host; import two:y/host; export run: func();"),
    "two interfaces with one last name and one function": ("", "import one:x/hosts; import two:y/hosts; export run: func();"),
    "a record in itself through an option of a tuple": ("interface a { get: func(x: tuple<u32, tuple<u8, string>>) -> tuple<u8, tuple<u32, string>>; }", "export a;"),
    "tuples whose names join": ("interface a { record b { x: u32 } get: func() -> tuple<tuple<u8, u8>, u8>; find: func() -> tuple<u8, tuple<u8, u8>>; two: func() -> tuple<tuple<u8>, u8, u8>; }", "export a;"),
    "a type with the name of a tuple": ("interface a { record tuple-of-byte-and-byte { x: string } get: func() -> tuple<u8, u8>; find: func() -> tuple-of-byte-and-byte; }", "export a;"),
    "a type with the name of a list": ("interface a { record byte-list { x: string } get: func() -> list<u8>; find: func() -> byte-list; all: func() -> list<byte-list>; }", "export a;"),
    "options of options of names": ("interface a { record r { x: option<list<option<string>>> } get: func(r: r) -> r; }", "export a;"),
    "parameters with the names of our variables": ("interface a { get: func(field: u32, result: string, r: string, to: list<u16>, n0: string, count: u32, text: string, one: string, imports: u32) -> string; }", "export a;"),
    "parameters with the names of types": ("interface a { get: func(bits: f32, encoding: string, math: u32, memory: list<f64>, realloc: string) -> string; }", "export a;"),
    "parameters that differ in hyphens": ("interface a { get: func(a-b: u32, aB: u32); }", None),
    "a function of the game with the name of an object": ("interface host { equals: func(a: string) -> bool; get-hash-code: func() -> s32; }", "import host; export run: func();"),
    "33 cases and words of C#": ("interface a { variant v { %for(u8), class(u8), base(u8), new(string), %static(u8), %string, object, %void, null } get: func(v: v) -> v; }", "export a;"),
    "flags 32": ("interface a { flags f { %s } get: func(f: f) -> f; }" % ", ".join("f%d" % i for i in range(32)), "export a;"),
    "seventeen parameters": ("interface a { get: func(%s) -> string; }" % ", ".join("p%d: string" % i for i in range(17)), "export a;"),
    "a list of enums and chars": ("interface a { enum e { a, b } get: func(x: list<e>, y: list<char>, z: list<bool>, w: list<f32>) -> list<list<e>>; }", "export a;"),
    "results of nothing": ("interface a { get: func() -> result; find: func() -> result<_, string>; all: func() -> result<list<string>>; }", "export a;"),
    "a type of the game and a word": ("interface a { record services { x: u32 } record imports { x: u32 } record module { x: u32 } get: func() -> tuple<services, imports, module>; }", "export a;"),
    "a function with the name realloc": ("interface a { realloc: func(s: string) -> string; allocate: func(a: s32, b: s32) -> s32; }", "export a;"),
}
DEPS = {"one": "package one:x; interface host { log: func(s: string); } interface hosts { log: func(s: string); }", "two": "package two:y; interface host { say: func(s: string); } interface hosts { log: func(s: string); }"}
run = lambda *a, **k: subprocess.run(a, capture_output=True, text=True, **k)
def one(item):
    k, (name, (interfaces, world)) = item; d = os.path.join(out, "n%d" % k); os.makedirs(os.path.join(d, "wit/deps"), exist_ok=True)
    if world is None: world = "export a;"
    for x, t in DEPS.items(): open(os.path.join(d, "wit/deps/%s.wit" % x), "w").write(t)
    open(os.path.join(d, "wit/w.wit"), "w").write("package t:t; %s world w { %s }" % (interfaces, world))
    p = run("wasm-tools", "component", "embed", "--dummy", "wit", "-o", "core.wasm", cwd=d)
    if p.returncode: return name, "NOT TRIED: no WIT: " + " ".join(p.stderr.split())[:160], ""
    p = run("wasm-tools", "component", "new", "core.wasm", "-o", "c.wasm", cwd=d)
    if p.returncode: return name, "NOT TRIED: no component: " + " ".join(p.stderr.split())[:160], ""
    p = run(os.path.join(built, "tool/release/join-component"), "-cs", "Game.cs", "c.wasm", "out.wasm", cwd=d)
    if p.returncode: return name, ("refused: " if p.stderr.startswith("join-component") else "WRONG panic: ") + " ".join(p.stderr.split())[:200], ""
    return name, "", os.path.join(d, "Game.cs")
with ThreadPoolExecutor(4) as pool: made = list(pool.map(one, enumerate(CASES.items())))
def compile(x):
    name, end, cs = x
    if end: return end
    d = os.path.dirname(cs)
    open(os.path.join(d, "n.csproj"), "w").write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>0649;0169</NoWarn></PropertyGroup><ItemGroup><Compile Include="Game.cs" /><Reference Include="%s" /></ItemGroup></Project>' % os.path.join(built, "convert/bin/convert.dll"))
    p = run("dotnet", "build", "-v", "q", "-nologo", "-clp:NoSummary", cwd=d); e = sorted(set(re.sub(r".*?(error|warning) (CS\d+): (.*?) \[.*", r"\1 \2 \3", l) for l in p.stdout.split("\n") if ": error" in l or ": warning CS" in l)); text = open(cs).read()
    words = "; ".join(e)[:330] or ("compiles" if p.returncode == 0 else p.stdout[:300]); return words
with ThreadPoolExecutor(3) as pool: ends = list(pool.map(compile, made))
for (name, _, cs), end in zip(made, ends): print("%-60s %s" % (name, end))
