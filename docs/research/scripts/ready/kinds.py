#!/usr/bin/env python3
"""kinds.py FOLDER: what each module below FOLDER wants from its host, and with that how much work it is without its JavaScript. FOLDER has one folder for each package. Needs wasm-tools in the PATH. One line for each module: kind, package, file, KB, imports, first names."""
import collections
import os
import re
import subprocess
import sys

folder = sys.argv[1]
kinds, packages = collections.Counter(), collections.defaultdict(set)
for at, _, files in sorted(os.walk(folder)):
    for name in sorted(files):
        if not name.endswith(".wasm"):
            continue
        path = os.path.join(at, name)
        data = open(path, "rb").read()
        text = subprocess.run(["wasm-tools", "print", "--skeleton", path], capture_output=True, text=True, errors="replace").stdout
        imports = re.findall(r'\(import "([^"]*)" "([^"]*)" \((\w+)', text)
        names = [n for m, n, _ in imports if not m.startswith("wasi_")]
        exports = re.findall(r'\(export "([^"]*)"', text)
        if not text or "(component" in text[:200]:
            kind = "a component, or nothing that wasm-tools reads"
        elif re.search(r'\(import .*\(memory .*shared', text):
            kind = "threads"
        elif any(m.startswith("GOT.") or n == "__memory_base" for m, n, _ in imports):
            kind = "a part to be linked into another"
        elif any("__wbg" in n or "wbindgen" in n for n in names + exports):
            kind = "wasm-bindgen"
        elif any(m in ("gojs", "go") for m, _, _ in imports):
            kind = "Go for a browser"
        elif b"emscripten3val" in data or b"emscripten::" in data or any("embind" in n for n in names):
            kind = "embind"
        elif not names:
            kind = "nothing" if not imports else "WASI alone"
        elif all(len(n) < 4 for n in names):
            kind = "short names"
        else:
            kind = "named functions"
        package = os.path.relpath(path, folder).split(os.sep)[0]
        kinds[kind] += 1
        packages[kind].add(package)
        print(kind, package, name, len(data) // 1000, len(imports), " ".join(names[:6]), sep="\t")
print("\n".join("# %d modules of %d packages: %s" % (n, len(packages[k]), k) for k, n in kinds.most_common()))
