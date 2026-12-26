"""relink.py NAME OBJECT...: links what il2cpp compiled, with our objects in place of baselib.a."""
import json, os, random, re, subprocess, sys
o = "out/" + sys.argv[1]; d = json.load(open(o + "/cache/buildstate/bee.dag.json")); x = [n["Action"] for n in d["Nodes"] if "baselib.a" in n.get("Action", "") and "-o " in n["Action"]][-1]
x = re.sub(r'"[^"]*baselib\.a"', " ".join('"%s"' % f for f in sys.argv[2:]), x); x = re.sub(r'-o "[^"]*"', '-o "%s/app"' % o, x, count=1)
if os.environ.get("ORDER"):
    # The same objects in another order, so that the functions lie elsewhere.
    parts = re.findall(r'"[^"]*\.o"', x); parts = [p for p in parts if "/app" not in p]; mixed = parts[:]; random.Random(int(os.environ["ORDER"])).shuffle(mixed); it = iter(mixed); keep = set(parts); x = re.sub(r'"[^"]*\.o"', lambda m: next(it) if m[0] in keep else m[0], x)
    x = x.replace('-o "%s/app"' % o, '-o "%s/app"' % (o + "-o" + os.environ["ORDER"]))
r = subprocess.run(x, shell=True, capture_output=True, text=True); print(r.returncode); print("\n".join(sorted(set(re.findall(r'^  "?_?_?([^"\n]+)", referenced', r.stderr, re.M)))) or r.stderr[:1500])
