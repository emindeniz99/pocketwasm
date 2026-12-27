# engine.py PROGRAMS ADAPTOR NAME TO: bench/programs/Loads.cs and one adaptor in a namespace of their own, so that several engines fit into one player. The programs, the rounds and the calls stay as they are.
import re, sys

programs, adaptor, name, to = sys.argv[1:]
usings, bodies = set(), []
for file in ("Loads.cs", adaptor):
    text = open(programs + "/" + file).read()
    usings.update(re.findall(r"^using [^;(]+;", text, re.M))
    bodies.append(re.sub(r"^using [^;(]+;\n", "", text, flags=re.M))
body = "\n".join(bodies)
changes = [("static int Main(", "internal static int Main("), ("Console.WriteLine(", "Bench.Line(")]
if name == "compiled":
    changes.append(("new Module(b)", "Bench.AsCSharp(new Module(b))"))
for old, new in changes:
    assert body.count(old) == 1, old
    body = body.replace(old, new)
symbol = {"ours": "BENCH_OURS", "waas": "BENCH_WAAS"}.get(name, "BENCH_COMPILED")  # Builds.Prepare sets it, so before that the file has to compile without
open(to, "w").write("#if " + symbol + "\n" + "\n".join(sorted(usings)) + "\n\nnamespace Engine_" + name + "\n{\n" + body + "\n}\n#endif\n")
