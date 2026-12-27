#!/usr/bin/env python3
"""versions.py FOLDER [NAME...]: makes next versions of the core out of copies, with changes that are likely to come, and lets each take what this one left on a phone, and this one what each of them left. NAME: only those.

What a version takes has to be right, or known as foreign. WRONG: it was taken for something that it is not. run.sh makes the FOLDER.
"""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import shutil
import subprocess
import sys

here = Path(__file__).resolve().parent
core = here.parent.parent
sys.path.insert(0, str(core / "tools"))
from find_code import find  # noqa: E402

SMALLEST = "WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_PAUSE;WASM_NO_JOIN;WASM_NO_PIECES;WASM_NO_MEMORIES;WASM_NO_TRACES"
# The name, the ticks, and what changes: file, old, new.
VERSIONS = {
    "operations with other numbers": ("", [("src/WasmCore/Operations.cs", "AddConst = 0xD2,", "AddConst = 0xD3,"), ("src/WasmCore/Operations.cs", "ShlConst = 0xD3,", "ShlConst = 0xD2,")]),
    "another layout of the registers": ("", [("src/WasmCore/Cells.cs", "Far = Window - 8,", "Far = Window - 16,")]),
    "a field more in Limits": ("", [("src/WasmCore/Limits.cs", "public int Registers = 1 << 17;", "public int Registers = 1 << 17; public int Another = 5;")]),
    "without SIMD": ("WASM_NO_SIMD;WASM_NO_RELAXED_SIMD", []),
    "without the core's own objects": ("WASM_NO_GC", []),
    "without the validator": ("WASM_NO_VALIDATOR", []),
    "translated modules": ("WASM_LOWERED;WASM_NO_GC", []),
    "the smallest": (SMALLEST, []),
    "a game with one member more": ("", [("test/Versions/App.cs", "public int Heal(int by) => Hp += by;", "public int Mana() => 5; public int Heal(int by) => Hp += by;")]),
    "another build of the engines": ("", []),
    "a file system with another form of its lists": ("", [("plugins/files/files.c", "#define SIGN 0x31534657", "#define SIGN 0x32534657")]),
    "a validator that learnt to refuse one more": ("", [("src/WasmCore/Validator.cs", "Item[] functions = m.Items[0],", "if (m.Items[0].Length == 6) Fail.Invalid(\"learnt\"); Item[] functions = m.Items[0],")]),
    "a bridge with one kind of value more": ("", [
        ("src/WasmCore.Guests/Packed.cs", "Bytes_ = 7,", "Bytes_ = 8,"), ("src/WasmCore.Guests/Packed.cs", "List_ = 8,", "List_ = 9,"), ("src/WasmCore.Guests/Packed.cs", "Record_ = 9,", "Record_ = 10,"),
        ("src/WasmCore.Guests/Packed.cs", "Shape = 10,", "Shape = 11,"), ("src/WasmCore.Guests/Packed.cs", "Object_ = 11;", "Object_ = 12;"), ("src/WasmCore.Guests/Packed.cs", "a text,bytes,", "a text,a new one,bytes,"),
        ("plugins/guests/guest.h", "G_TEXT, G_BYTES,", "G_TEXT, G_NEW, G_BYTES,"),
        # What tools/forms.py asks for.
        ("plugins/guests/guest.h", 'import_module("guest")', 'import_module("guest-2")'), ("plugins/guests/lua-settings.h", 'import_module("guest")', 'import_module("guest-2")'), ("src/WasmCore.Guests/ScriptHost.cs", 'const string Bridge = "guest";', 'const string Bridge = "guest-2";')]),
}


def run(*command, **more):
    return subprocess.run([str(c) for c in command], capture_output=True, text=True, **more)


def make(out, name, ticks, changes):
    """A folder with the program and the modules of this version."""
    to = out / name.replace(" ", "-").replace("'", "")
    copy = to / "core"
    for one in ["src", "plugins/guests", "plugins/files", "bench", "tools"]:
        shutil.copytree(core / one, copy / one, ignore=shutil.ignore_patterns("obj", "bin", "node_modules", "target", "to-csharp", "scripts", "lower"))
    (copy / "test/Versions").mkdir(parents=True)
    shutil.copytree(core / "tools/scripts/csharp", copy / "tools/scripts/csharp")
    for one in ["App.cs", "versions.csproj"]:
        shutil.copy(here / one, copy / "test/Versions")
    for file, old, new in changes:
        path = copy / file
        text = path.read_text(encoding="utf-8")
        places = find(text, old) if file.endswith(".cs") else [(text.find(old), text.find(old) + len(old))] * text.count(old)
        places = list(places)
        if len(places) != 1:
            sys.exit("%s: %s stands %d times in %s" % (name, old, len(places), file))
        path.write_text(text[:places[0][0]] + new + text[places[0][1]:], encoding="utf-8")
    # As who changes the core does.
    run("python3", copy / "tools/forms.py")
    shutil.copytree(out / "modules", to / "modules")
    if name == "another build of the engines":
        for one in ["lua.wasm", "quickjs.wasm", "files.wasm"]:
            with open(to / "modules" / one, "ab") as f:
                f.write(b"\0\2\1x")  # a section of its own, which means nothing
    changed = {file for file, _, _ in changes}
    made = []
    if "plugins/guests/guest.h" in changed:
        made += [run(copy / "plugins/guests/build.sh", "quickjs", os.environ["QUICKJS"], to / "modules/quickjs.wasm"), run(copy / "plugins/guests/build.sh", "lua", to / "modules/lua.wasm")]
    if "plugins/files/files.c" in changed:
        made += [run(copy / "plugins/files/build.sh", to / "modules/files.wasm")]
    made += [run("dotnet", "build", copy / "test/Versions", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-p:Ticks=\"" + ticks + "\"", "-o", to / "bin")]
    for one in made:
        if one.returncode:
            sys.exit(name + ": " + next((x for x in one.stdout.split("\n") if "error" in x), one.stdout[-300:] + one.stderr[-300:]))
    (to / "left").mkdir()
    (to / "says").write_text(app(to, "write", to / "left", to / "modules"))
    return to


def app(version, *arguments):
    r = run("dotnet", version / "bin/versions.dll", *arguments)
    return r.stdout + "".join("WRONG the program ends: " + x + "\n" for x in r.stderr.split("\n")[:1] if x)


def meet(out, new, left, engines):
    """What a version says of the files of another one. It writes there, so it gets a copy."""
    files = out / "met" / (new.name + "-of-" + left.name)
    shutil.copytree(left / "left", files)
    return app(new, "read", files, new / "modules", engines / "modules")


def before(out, version):
    """What players have since before/N: the last one has to be right, for its forms are those of today. An older one may be known as foreign."""
    count = wrong = 0
    all_ = sorted((here / "before").iterdir(), key=lambda f: int(f.name))
    for one in all_:
        files, modules = out / "before" / one.name / "left", out / "before" / one.name / "modules"
        shutil.copytree(one / "left", files)
        shutil.copytree(one / "modules", modules)
        for file in ["files.wasm", "lua.wasm", "quickjs.wasm"]:
            shutil.copy(out / "modules" / file, modules)
        lines = [x for x in app(version, "read", files, modules).split("\n") if x and ": anew, by itself" not in x]
        bad = [x for x in lines if x.startswith("WRONG") or one == all_[-1] and not x.endswith(": right")]
        print("== what was left by before/%s, with %s" % (one.name, version.name))
        print("\n".join("WRONG " + x.replace("WRONG ", "").strip()[:200] for x in bad) + "\n  A form changed and kept its name: docs/versions.md" if bad else "  all right")
        count += len(lines)
        wrong += len(bad)
    return count, wrong


def main():
    out, only = Path(sys.argv[1]), sys.argv[2:]
    with ThreadPoolExecutor(3) as pool:
        first = make(out, "this one", "", [])
        chosen = {name: one for name, one in VERSIONS.items() if not only or name in only}
        lowered = make(out, "this one with translated modules", "WASM_LOWERED;WASM_NO_GC", [])
        others = dict(zip(chosen, pool.map(lambda x: make(out, x[0], *x[1]), chosen.items())))
        count, wrong = before(out, lowered)
        pairs = [("this one", first, first, "itself")] + [p for name, one in others.items() for p in [(name, one, first, "this one"), ("this one", first, one, name)]]
        for (who, _, _, whose), said in zip(pairs, pool.map(lambda p: meet(out, p[1], p[2], p[2]), pairs)):
            print("== %s, with what was left by: %s" % (who, whose))
            print("\n".join(line[:220] for line in said.split("\n") if line and (os.environ.get("TALK") or not line.endswith(": right"))) or "  all right")
            count += len([line for line in said.split("\n") if line])
            wrong += said.count("WRONG")
    print("%d tests, %d wrong, 0 known faults" % (count, wrong))
    return wrong > 0


sys.exit(main())
