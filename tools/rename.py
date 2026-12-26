#!/usr/bin/env python3
"""rename.py NAME PACKAGE REPOSITORY: gives the engine other names, everywhere in this project, in files and in paths. For example:

  python3 tools/rename.py Quill com.example.quill quill

NAME is the namespace, the assembly and the folder below src; PACKAGE is the id of the Unity package; REPOSITORY is the name on GitHub, which is also the folder that the README tells people to clone.
The names of today stand below, and nowhere else that a person has to edit. Run it on a checkout without changes, look at `git diff --stat`, run tools/format.sh, test/check.sh and unity/check.sh, commit.

Do it before a game uses the package: the GUID of each file in it is made from PACKAGE, and scenes refer to scripts by GUID.
"""
import os
import re
import subprocess
import sys

NAME = "WasmCore"
PACKAGE = "com.emindeniz99.csharp-wasm-core"
REPOSITORY = "csharp-wasm-core"

if len(sys.argv) != 4:
    sys.exit(__doc__)
name, package, repository = sys.argv[1:]
if not re.fullmatch(r"[A-Z][A-Za-z0-9]+", name):
    sys.exit("NAME is a C# name that starts with a capital letter")
if not re.fullmatch(r"[a-z0-9-]+(\.[a-z0-9-]+)+", package):
    sys.exit("PACKAGE is lower case with dots, as com.example.quill")
if not re.fullmatch(r"[A-Za-z0-9._-]+", repository):
    sys.exit("REPOSITORY is a name that GitHub accepts")

# The longest first: PACKAGE has REPOSITORY in it.
NEW = {PACKAGE: package, REPOSITORY: repository, NAME: name}
FIND = re.compile("|".join(re.escape(old) for old in NEW))


def renamed(text):
    return FIND.sub(lambda m: NEW[m[0]], text)


os.chdir(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
if subprocess.run(["git", "status", "--porcelain", "--", "."], check=True, capture_output=True).stdout:
    sys.exit("there are changes that are not committed")
files = subprocess.run(["git", "ls-files", "-z"], check=True, capture_output=True, text=True).stdout.split("\0")[:-1]
changed = moved = 0
for f in files:
    if os.path.islink(f):
        continue
    with open(f, "rb") as g:
        old = g.read()
    if b"\0" not in old:
        new = renamed(old.decode("utf-8", "surrogateescape")).encode("utf-8", "surrogateescape")
        if new != old:
            with open(f, "wb") as g:
                g.write(new)
            changed += 1
    if renamed(f) != f:
        os.makedirs(os.path.dirname(renamed(f)) or ".", exist_ok=True)
        subprocess.run(["git", "mv", f, renamed(f)], check=True)
        moved += 1
print("%d files changed, %d moved" % (changed, moved))
