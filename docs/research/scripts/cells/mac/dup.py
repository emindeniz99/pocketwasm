"""dup.py NAME TAG FLAGS...: compiles PocketWasm.cpp of NAME once more with FLAGS and links out/NAME-TAG/app with it."""
import json, os, re, subprocess, sys, shutil
n, tag, flags = sys.argv[1], sys.argv[2], sys.argv[3:]; o = "out/" + n; t = f"{o}-{tag}"; os.makedirs(t, exist_ok=True)
c = open(f"out/{n}{os.environ.get('CC', '')}-cc.txt").read(); obj = re.search(r'-o "([^"]*\.o)"', c)[1]; new = os.path.abspath(t + "/PocketWasm.o"); c = c.replace(obj, new)
c = re.sub(r"(\s-c\s)", " " + " ".join(flags) + r"\1", c, count=1); r = subprocess.run(c, shell=True, capture_output=True, text=True); print("compile", r.returncode, r.stderr[-300:])
x = [a["Action"] for a in json.load(open(o + "/cache/buildstate/bee.dag.json"))["Nodes"] if "baselib.a" in a.get("Action", "") and "-o " in a["Action"]][-1]
x = re.sub(r'"[^"]*baselib\.a"', '"out/counted.o" "out/Baselib.o"', x); x = re.sub(r'-o "[^"]*"', f'-o "{t}/app"', x, count=1); assert obj in x; x = x.replace(obj, new)
r = subprocess.run(x, shell=True, capture_output=True, text=True); print("link", r.returncode, r.stderr[-200:] if r.returncode else "")
if not os.path.exists(t + "/Data"): shutil.copytree(o + "/Data", t + "/Data")
s = subprocess.run(f"nm {t}/app | grep ' _Store_Run_m' | cut -d' ' -f3 | head -1", shell=True, capture_output=True, text=True).stdout.strip(); d = subprocess.run(["xcrun", "llvm-objdump", "--disassemble-symbols=" + s, "--no-show-raw-insn", t + "/app"], capture_output=True, text=True).stdout; print(t, "lines", d.count("\n"), "indirect jumps", len(re.findall(r"\sbr\s+x", d)), "app", os.path.getsize(t + "/app"))
