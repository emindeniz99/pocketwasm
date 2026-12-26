#!/usr/bin/env python3
"""rename.py NAME FOLDER: gives the core other names, everywhere in this project, in files and in paths. For example: python3 tools/rename.py Pebble csharp-pebble

NAME is the namespace, the assembly and the folder below src; FOLDER is the folder of the project and the scope of its commits.
Run it on a checkout without changes, look at `git diff --stat`, run the tests, commit. The row in the README of the repository is yours to change.
"""
import os
import re
import subprocess
import sys

NAME = "WasmCore"
FOLDER = "csharp-wasm-core"

if len(sys.argv) != 3 or not re.fullmatch(r"[A-Z][A-Za-z0-9]+", sys.argv[1]) or not re.fullmatch(r"[a-z0-9-]+", sys.argv[2]):
    sys.exit(__doc__)
new = {FOLDER: sys.argv[2], NAME: sys.argv[1]}
find = re.compile("|".join(map(re.escape, new)))


def renamed(text):
    return find.sub(lambda m: new[m[0]], text)


here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
os.chdir(here)
if subprocess.run(["git", "status", "--porcelain", "--", "."], check=True, capture_output=True).stdout:
    sys.exit("there are changes that are not committed")
for f in subprocess.run(["git", "ls-files", "-z"], check=True, capture_output=True, text=True).stdout.split("\0")[:-1]:
    try:
        with open(f, encoding="utf-8") as g:
            old = g.read()
    except UnicodeDecodeError:
        old = ""  # a picture or a module: only its name can change
    if renamed(old) != old:
        with open(f, "w", encoding="utf-8") as g:
            g.write(renamed(old))
    if renamed(f) != f:
        os.makedirs(os.path.dirname(renamed(f)) or ".", exist_ok=True)
        subprocess.run(["git", "mv", f, renamed(f)], check=True)
os.chdir("..")
if os.path.basename(here) == FOLDER != sys.argv[2]:
    subprocess.run(["git", "mv", FOLDER, sys.argv[2]], check=True)
