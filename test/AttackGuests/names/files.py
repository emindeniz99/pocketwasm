#!/usr/bin/env python3
"""files.py FOLDER KNOWN: what the compiler of TypeScript, Lua's language server, pyright, Rust, clang and Kotlin say of the files that names.dll wrote for each case. Environment: TSC, LUALS, PYRIGHT, WASI; CASE: a part of a case's name."""
import json, os, re, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
folder, known_file = sys.argv[1:3]
known = {l.split(" | ")[0][6:]: l for l in open(known_file) if l.startswith("files ")}
cases = sorted(c for c in os.listdir(folder) if os.path.isdir(f"{folder}/{c}") and os.environ.get("CASE", "") in c and any(f.endswith(".wit") for f in os.listdir(f"{folder}/{c}")))
run = lambda *a, **k: subprocess.run(a, capture_output=True, text=True, **k)

def of(case):
    here, said = f"{folder}/{case}", {}
    files = os.listdir(here)
    ts = [f"{here}/{f}" for f in files if f.endswith(".d.ts")]
    for name, libs in ("TypeScript", "es2022"), ("TypeScript with a browser's types", "es2022,dom"):
        config = f"{here}/{libs.replace(',', '-')}.json"
        json.dump({"compilerOptions": {"strict": True, "noEmit": True, "target": "es2022", "lib": libs.split(","), "types": []}, "files": ts}, open(config, "w"))
        r = run("node", os.environ["TSC"], "-p", config)
        lines = [re.sub(r"^.*?/([^/]*\.d\.ts)", r"\1", l) for l in r.stdout.split("\n") if "error TS" in l]
        # The second one only says what the first one did not.
        if lines and "TypeScript" not in said: said[name] = "; ".join(lines[:3])
    if "LUALS" in os.environ:
        os.makedirs(f"{here}/lua", exist_ok=True)
        for f in files:
            if f.endswith(".d.lua"): open(f"{here}/lua/{f}", "w").write(open(f"{here}/{f}").read())
        r = run(os.environ["LUALS"], f"--check={here}/lua", "--checklevel=Warning", "--check_format=json", f"--logpath={here}/lua-log")
        if "Diagnosis complete" not in r.stdout: said["Lua"] = "the language server did not end: " + r.stdout[-200:]
        elif os.path.exists(f"{here}/lua-log/check.json"):
            found = json.load(open(f"{here}/lua-log/check.json"))
            lines = [str(one["range"]["start"]["line"] + 1) + " " + one["message"].split("\n")[0] for v in (found.values() if isinstance(found, dict) else []) for one in v]
            if lines: said["Lua"] = "; ".join(lines[:3])
    if "PYRIGHT" in os.environ:
        os.makedirs(f"{here}/py", exist_ok=True)
        for f in files:
            if f.endswith(".pyi"): open(f"{here}/py/{f}", "w").write(open(f"{here}/{f}").read())
        # A script takes the root and each type by its name.
        names = [m for f in files if f.endswith(".pyi") for m in re.findall(r"^(class )?([^\W_]\w*)(?:: (typing\.TypeAlias|TypeAlias)|: _|\(|:$)", open(f"{here}/{f}").read(), re.M)]
        open(f"{here}/py/use.py", "w").write("".join(f"def f{i}(x: {n}): return x\n" if is_class or is_type else f"print({n})\n" for i, (is_class, n, is_type) in enumerate(names)))
        r = run("node", os.environ["PYRIGHT"], "-p", f"{here}/py", "--outputjson")
        lines = [os.path.basename(one["file"]) + ":" + str(one["range"]["start"]["line"] + 1) + " " + one["message"].split("\n")[0] for one in json.loads(r.stdout)["generalDiagnostics"]]
        if lines: said["Python"] = "; ".join(lines[:3])
    if os.path.exists(f"{here}/c/guest.c"):
        r = run(os.environ["WASI"] + "/bin/clang", "--target=wasm32-wasip1", "-w", "-c", "-o", f"{here}/c/guest.o", f"{here}/c/guest.c")
        lines = [l.split("error: ", 1)[1] for l in r.stderr.split("\n") if "error: " in l]
        if lines: said["C"] = "; ".join(lines[:3])
    if os.path.exists(f"{here}/rust/guest.rs"):
        os.makedirs(f"{here}/rust/src", exist_ok=True)
        r = run("rustc", "--edition", "2021", "--crate-type", "lib", "--emit", "metadata", "-A", "warnings", "--target", "wasm32-unknown-unknown", "--extern", "wit_bindgen=" + os.environ["WIT_RLIB"], *[x for f in os.environ["WIT_LIBS"].split() for x in ("-L", f)], "--out-dir", f"{here}/rust/src", f"{here}/rust/guest.rs")
        lines = [l for l in r.stderr.split("\n") if l.startswith("error") and "aborting" not in l]
        if lines: said["Rust"] = "; ".join(lines[:3])
    return case, said

def kotlin():
    """All cases at once, each with packages of its own, for the compiler takes seconds to begin."""
    to = f"{folder}.kt"; os.makedirs(to); said = {}
    for i, case in enumerate(cases):
        for f in os.listdir(f"{folder}/{case}"):
            if f.endswith(".kt"):
                text = open(f"{folder}/{case}/{f}").read()
                open(f"{to}/{f}" if f == "guest.kt" else f"{to}/{i}_{f}", "w").write(re.sub(r"^package guest\.", f"package guest.case{i}.", text, flags=re.M))
    r = run(os.path.dirname(os.path.abspath(__file__)) + "/../../../plugins/guests/kotlin.sh", "/dev/null", *sorted(f"{to}/{f}" for f in os.listdir(to)), env={**os.environ, "NAMES": "1"})
    if r.returncode == 3: print("LEFT OUT Kotlin: it needs Java"); return None
    for l in r.stderr.split("\n"):
        m = re.search(r"/(\d+)_([^/:]*\.kt:\d+).*?(error: .*)", l)
        if m: said.setdefault(cases[int(m[1])], []).append(m[2] + " " + m[3])
    if r.returncode and not said: said[cases[0]] = ["the compiler ends with " + r.stderr[-300:]]
    return {c: "; ".join(l[:3]) for c, l in said.items()}

kotlin_said = kotlin()
wrong = expected = count = 0
with ThreadPoolExecutor(4) as pool:
    for case, said in pool.map(of, cases):
        if kotlin_said is not None: said["Kotlin"] = kotlin_said.get(case)
        for tool in ("TypeScript", "TypeScript with a browser's types", "Lua", "Python", "C", "Rust", *(["Kotlin"] if kotlin_said is not None else [])):
            count += 1
            name, bad = f"{case}, {tool}", said.get(tool)
            line = known.pop(name, None)
            if bad and line: expected += 1; print("known", name + ":", bad[:250])
            elif bad: wrong += 1; print("WRONG", name + ":", bad[:300])
            elif line: wrong += 1; print("REPAIRED", name + ": take it out of known.txt")
if not os.environ.get("CASE"):
    for name in known: wrong += 1; print("NOT TRIED", name)
print(f"{count} tests, {wrong} wrong, {expected} known faults")
sys.exit(1 if wrong or not count else 0)
