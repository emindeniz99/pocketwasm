#!/usr/bin/env python3
"""faults.py [NAME]: plants what a new project can miss, and looks whether project.py notices. Four minutes. Each fault goes into a copy of what git has here, with what is not committed yet."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

root = Path(__file__).resolve().parents[2]
# A name, the file, what stands there, what stands there instead. Nothing: a part that a new project does not have goes into the module.
FAULTS = [
    ("the engine of the package asks WASI for the time", "plugins/guests/engines/quickjs.wasm", b"\x05guest\x04time", b"\x04wasi\x05times"),
    ("no Checkpoint without saved states", "src/PocketWasm.Guests/ScriptHost.cs", b"        public void Checkpoint()\n", b"#if WASM_NO_SNAPSHOTS\n        void Checkpoint()\n#else\n        public void Checkpoint()\n#endif\n"),
    ("a stop is for good without saved states", "src/PocketWasm.Guests/ScriptHost.cs", b"            engine.Restore(state);\n", b"            isStopped = true;\n            if (isStopped)\n                return;\n"),
    ("the page of the first script forgets its tick", "unity/first-script.md", b"tick *One class for all guests*, *Apply*", b"*Apply*"),
    ("the script in TypeScript on the first page has an enum", "unity/first-script.md", b"function buy(item: string, price: number): string {", b"enum Kind { sword }\nfunction buy(item: string, price: number): string {"),
    ("the package forgets what takes types away", "unity/stage.mjs", b'put("tools/typescript/typescript.wasm", "Tools~/typescript.wasm");', b""),
    ("the line of the sample JavaScript forgets its tick", "unity/README.md", b"Needs the tick *One class for all guests*", b"Needs *One class for all guests*"),
    ("the page of modules from a server forgets its tick", "unity/server.md", b"Needs the tick *Signed modules*", b"Needs *Signed modules*"),
    ("files for programs are not in a new project, and the page says so nowhere", "unity/Editor/WasmSettings.cs", b'''                Needs = "WASM_NO_SERVICES",
                InTiny = true,
''', b'''                Needs = "WASM_NO_SERVICES",
'''),
    ("a sample has a module with exceptions", "unity/Samples/Offer/Resources/offer.wasm", b"", b""),
]


def main():
    files = subprocess.run(["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard", "."], cwd=root, capture_output=True, check=True, text=True).stdout.split("\0")
    missed, tried = 0, 0
    with tempfile.TemporaryDirectory(dir=os.environ.get("TESTS", os.path.expanduser("~/.cache/pocketwasm-tests"))) as work:
        copy = Path(work) / "core"
        for one in files:
            if one and (root / one).is_file():
                (copy / one).parent.mkdir(parents=True, exist_ok=True)
                shutil.copy(root / one, copy / one)
        # unity/stage.mjs takes what git has.
        subprocess.run(["git", "init", "-q", copy], check=True)
        (copy / "tools/scripts/node_modules").symlink_to(root / "tools/scripts/node_modules")
        for name, file, old, new in [f for f in FAULTS if sys.argv[1:2] in ([], [f[0]])]:
            path = copy / file
            was = path.read_bytes()
            if old:
                if was.count(old) != 1:
                    sys.exit(f"MISPLACED {name}: {was.count(old)} places")
                now = was.replace(old, new)
            else:
                # A tag section, which only modules with exceptions have, behind the section of memories.
                now = with_a_tag(was)
            path.write_bytes(now)
            r = subprocess.run([sys.executable, "test/Pages/pages.py", "unity"], cwd=copy, capture_output=True, text=True)
            path.write_bytes(was)
            wrong = [x for x in r.stdout.split("\n") if x.startswith("WRONG")]
            missed += not wrong
            tried += 1
            print(("noticed  " if wrong else "MISSED   ") + name + (": " + wrong[0][6:200] if wrong else ""), flush=True)
    print(f"{tried - missed} of {tried} faults noticed")
    sys.exit(1 if missed else 0)


def with_a_tag(wasm):
    at = 8
    while at < len(wasm):
        kind, start = wasm[at], at
        at += 1
        size = shift = 0
        while True:
            byte = wasm[at]
            at += 1
            size |= (byte & 127) << shift
            shift += 7
            if byte < 128:
                break
        at += size
        if kind > 5 and kind != 13:
            return wasm[:start] + b"\x0d\x03\x01\x00\x00" + wasm[start:]
    sys.exit("no place for a tag")


if __name__ == "__main__":
    main()
