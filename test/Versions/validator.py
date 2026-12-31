#!/usr/bin/env python3
"""validator.py: changes a rule in each part of the validator, in a copy, and looks whether tools/forms.py writes another number into the loader. A phone has a module that it checked once, and checks it again only when that number is another one."""
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

core = Path(__file__).resolve().parent.parent.parent
sys.path.insert(0, str(core / "tools"))
wrong = tests = 0


def number(folder):
    subprocess.run([sys.executable, folder / "tools/forms.py"], check=True)
    return re.search(r"const int Validator = (\w+);", (folder / "src/PocketWasm/Loader.cs").read_text())[1]


with tempfile.TemporaryDirectory() as place:
    copy = Path(place)
    shutil.copytree(core / "tools", copy / "tools", ignore=shutil.ignore_patterns("node_modules", "__pycache__", "scripts", "lower", "started", "to-csharp"))
    shutil.copytree(core / "src/PocketWasm", copy / "src/PocketWasm", ignore=shutil.ignore_patterns("bin", "obj"))
    before = number(copy)

    def changes(file, old, new, want, after=""):
        global wrong, tests
        tests += 1
        path = copy / "src/PocketWasm" / file
        text = path.read_text(encoding="utf-8-sig")
        at = text.index(old, text.index(after))
        path.write_text(text[:at] + new + text[at + len(old):], encoding="utf-8")
        if (number(copy) != before) != want:
            print("WRONG a change in %s, %s, %s" % (file, old, "leaves the number" if want else "gives another number"))
            wrong += 1
        path.write_text(text, encoding="utf-8")

    parts = [f.name for f in sorted((core / "src/PocketWasm").glob("*.cs")) if re.search(r"partial class Validator\b", f.read_text(encoding="utf-8-sig"))]
    for part in parts:
        # The first statement of the part.
        text = (core / "src/PocketWasm" / part).read_text(encoding="utf-8-sig")
        at = text.index("partial class Validator")
        one = re.compile(r"\n( +)((?:if|return|case|Pop|Push)\b[^\n]*)").search(text, at)[2]
        changes(part, one, "work++; " + one, True, "partial class Validator")
    # What it calls: whether one type is another, the types of operations, how an instruction is read.
    changes("References.cs", "bool Fits(", "bool Fits(int more, ", True, "class TypeList")
    changes("Objects.cs", "TypeList", "TypeList ", False, "partial class TypeList")
    changes("Operations.cs", '"', '"0', True, "Plain")
    changes("Reader.cs", "return", "P++; return", True, "int U(")
    # What runs a module that was checked has no rule. A comment has none either.
    changes("Interpreter.cs", "return;", "Fuel++; return;", False)
    changes("Validator.cs", "// ", "// Not ", False)
print("validator: %d tests, %d wrong" % (tests, wrong))
sys.exit(1 if wrong or len(parts) < 7 else 0)
