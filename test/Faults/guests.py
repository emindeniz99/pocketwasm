#!/usr/bin/env python3
"""guests.py [-name TEXT]: plants the faults of faults-guests.txt in copies of src/PocketWasm.Guests and plugins/guests and looks whether test/Guests, test/AttackGuests or test/AttackGuests2 notices them on .NET. Ends with 1 when one gets through.

About half an hour, three at a time. plant.py does the same for the core.
"""
from concurrent.futures import ThreadPoolExecutor
import filecmp
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

if sys.argv[1:2] in (["-h"], ["-help"], ["--help"]):
    sys.exit(__doc__)

project = Path(__file__).resolve().parent.parent.parent
sys.path.insert(0, str(project / "tools"))
from find_code import find  # noqa: E402
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/pocketwasm-tests"))
cache.mkdir(parents=True, exist_ok=True)
said = subprocess.run(["bash", "-c", '. "$0"; echo "$WASM_TOOLS"; echo "$WIT_BINDGEN"', project / "plugins/guests/tools.sh"], capture_output=True, text=True, check=True).stdout.split("\n")
TOOLS = {"WASM_TOOLS": said[0], "WIT_BINDGEN": said[1]}
TINY = subprocess.run([sys.executable, project / "unity/parts.py", "tiny"], capture_output=True, text=True, check=True).stdout.strip()


def faults():
    for block in (project / "test/Faults/faults-guests.txt").read_text(encoding="utf-8").split("\n\n")[1:]:
        name, file, old, new = block.strip("\n").split("\n")
        yield name, file, old[2:], new[2:]


def places(code, file, old):
    """Where a fault goes. Exactly one place is right."""
    if file.endswith(".cs"):
        return list(find(code, old))
    at = code.find(old)
    return [(at, at + len(old))] * code.count(old)


def notice(fault, folder, filled):
    """None when the tests see nothing wrong, else what they said."""
    name, file, old, new = fault
    copy = Path(tempfile.mkdtemp(dir=folder))
    for one in ["src", "plugins/guests", "tools/started", "tools/lower", "test/Guests", "test/AttackGuests", "test/AttackGuests2"]:
        shutil.copytree(project / one, copy / one, ignore=shutil.ignore_patterns("obj", "bin", "target"))
    (copy / "test/AttackAround").mkdir()
    for one in ["Tests.cs", "Cost.cs"]:
        shutil.copy(project / "test/AttackAround" / one, copy / "test/AttackAround")
    if old:
        path = copy / file
        code = path.read_text(encoding="utf-8")
        (a, b), = places(code, file, old)
        path.write_text(code[:a] + new + code[b:], encoding="utf-8")
    modules = copy / "modules"
    shutil.copytree(filled, modules)
    # A fault in what stands in the repository for Kotlin: only what the plugin does then can tell.
    is_kotlin = file.endswith(".kt")
    if is_kotlin:
        made = subprocess.run([project / "plugins/guests/kotlin.sh", modules / "kotlin.wasm", *sorted((copy / "test/Guests/expected").glob("*.kt")), *sorted((copy / "test/Guests/kotlin").glob("*.kt"))], capture_output=True, text=True)
        if made.returncode:
            return "MISPLACED: does not compile: " + (made.stdout + made.stderr)[-300:]
    engines = {"quickjs.c": ["quickjs"], "quickjs-settings.h": ["quickjs"], "quickjs.patch": ["quickjs-fast"], "lua.c": ["lua"], "lua.patch": ["lua"], "lua-settings.h": ["lua"], "python.c": ["python"], "guest.h": ["quickjs", "lua"], "heap.h": ["quickjs", "lua"]}.get(Path(file).name, [])
    for engine in engines:
        made = subprocess.run([copy / "plugins/guests/build.sh", engine, modules / (engine.replace("-fast", "") + ".wasm")], capture_output=True, text=True)
        if made.returncode:
            return "MISPLACED: does not compile: " + (made.stdout + made.stderr)[-300:]
    program = copy / "program"
    made = subprocess.run(["dotnet", "build", copy / "test/Guests", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", *([f'-p:Ticks="{TINY}"'] if name.startswith("tiny ") else []), "-o", program], capture_output=True, text=True)
    if made.returncode:
        wrong = [line for line in made.stdout.split("\n") if "error" in line]
        # The generated code can be wrong, which is as good as a test.
        return "the build" + wrong[0].split("error")[1][:150] if "Generator" in file and ("Guests.g.cs" in made.stdout or "GUEST" in wrong[0]) else "MISPLACED: does not compile: " + wrong[0][-300:]
    if name.startswith("tiny "):
        for part in ["changes", "JavaScript", "Lua"]:
            try:
                run = subprocess.run(["dotnet", program / "guests.dll", modules, part], capture_output=True, text=True, timeout=240)
            except subprocess.TimeoutExpired:
                return "it does not end"
            if run.returncode:
                lines = (run.stdout + run.stderr).split("\n")
                return next((line for line in lines if line.startswith("WRONG") or "Unhandled" in line), lines[0])[:160]
        return None
    files = copy / "files"
    files.mkdir()
    subprocess.run(["dotnet", program / "guests.dll", "files", files], check=True)
    _, other, missing = filecmp.cmpfiles(files, copy / "test/Guests/expected", os.listdir(files), shallow=False)
    if (other or missing) and not is_kotlin:
        return "the files for guests: " + ", ".join(other + missing)
    try:
        run = subprocess.run(["dotnet", program / "guests.dll", modules], capture_output=True, text=True, timeout=240)
    except subprocess.TimeoutExpired:
        return "it does not end"
    if run.returncode == 0:
        if is_kotlin:
            return None
        try:
            return attack(copy, modules, program, file)
        except subprocess.TimeoutExpired as e:
            return "it does not end: " + Path(e.cmd[1]).name
    lines = (run.stdout + run.stderr).split("\n")
    return next((line for line in lines if line.startswith("WRONG") or "Unhandled" in line), lines[0])[:160]


def attack(copy, modules, program, file):
    """The same for test/AttackGuests, whose known faults are no news."""
    for part in ["run", "names", "checked"]:
        made = subprocess.run(["dotnet", "build", copy / "test/AttackGuests" / ("names" if part == "names" else "run"), "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", *(["-p:Checked=true"] if part == "checked" else []), "-o", copy / part], capture_output=True, text=True)
        if made.returncode:
            return "the build of the attack: " + next(line for line in made.stdout.split("\n") if "error" in line)[-200:]
    known, cases = copy / "test/AttackGuests/known.txt", copy / "test/AttackGuests/names/cases.txt"
    for command in [["names/names.dll", cases, copy / "cases", known]] + [["run/attack.dll", modules, known, part] for part in ["plug", "js", "lua", *(["python"] if (modules / "python.wasm").exists() else [])]] + [["checked/attack.dll", modules, known, "checked"]]:
        run = subprocess.run(["dotnet", copy / command[0], *command[1:]], capture_output=True, text=True, timeout=400, env={**os.environ, **TOOLS})
        said = [line for line in (run.stdout + run.stderr).split("\n") if line.startswith("WRONG") or "Unhandled" in line]
        if said or run.returncode:
            return (said or [run.stdout[-160:]])[0][:160]
    return attack2(copy, modules, file)


def attack2(copy, modules, file):
    """The second attack, which names no known fault. Its way of telling is that of the first."""
    here = copy / "test/AttackGuests2"
    # Nobody needs the plugins of the others any more.
    shutil.copytree(modules / "attack2", modules, dirs_exist_ok=True)
    made = subprocess.run(["dotnet", "build", here / "run", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-o", copy / "run2"], capture_output=True, text=True)
    if made.returncode:
        return "the build of the second attack: " + next(line for line in made.stdout.split("\n") if "error" in line)[-200:]
    more = []
    if "Generator" in file:
        two = copy / "two"
        two.mkdir()
        for project_, to in [("two/game", copy / "two.bin"), ("many", copy / "many")]:
            made = subprocess.run(["dotnet", "build", here / project_, "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-o", to], capture_output=True, text=True)
            if made.returncode:
                return "the build of the second attack: " + next(line for line in made.stdout.split("\n") if "error" in line)[-200:]
            if project_ != "many":
                (two / "build.txt").write_text(made.stdout)
        (two / "tools.txt").write_text("")
        more = [["two.bin/two.dll", modules, here / "known.txt", two], ["many/many.dll", here / "known.txt"]]
    for command in more + [["names/names.dll", here / "names/cases.txt", copy / "cases2", here / "known.txt"]] + [["run2/attack2.dll", modules, here / "known.txt", part] for part in ["plug", "js", "lua", *(["python"] if (modules / "python.wasm").exists() else [])]]:
        run = subprocess.run(["dotnet", copy / command[0], *command[1:]], capture_output=True, text=True, timeout=400, env={**os.environ, **TOOLS})
        said = [line for line in (run.stdout + run.stderr).split("\n") if line.startswith("WRONG") or "Unhandled" in line]
        if said or run.returncode:
            return (said or [run.stdout[-160:]])[0][:160]
    return None


def main():
    only = sys.argv[2] if len(sys.argv) > 2 else ""
    gone = [name for name, file, old, _ in faults() if len(places((project / file).read_text(encoding="utf-8"), file, old)) != 1]
    if gone:
        sys.exit("the code has changed, and these faults have no place any more: " + "; ".join(gone))
    filled = subprocess.run([project / "test/Guests/run.sh"], env={**os.environ, "FILL": "1"}, capture_output=True, text=True, check=True).stdout.strip().split("\n")[-1]
    subprocess.run([TOOLS["WASM_TOOLS"], "parse", project / "test/AttackGuests/run/plug.wat", "-o", Path(filled) / "plug.wasm"], check=True)
    subprocess.run([project / "test/AttackGuests2/run.sh"], env={**os.environ, "ONLY": "plug"}, capture_output=True, check=True)
    # A folder of its own: test/Guests has another rust.wasm.
    (Path(filled) / "attack2").mkdir()
    for one in ["plugin.wasm", "rust.wasm"]:
        shutil.copy(cache / "attack-guests2/modules" / one, Path(filled) / "attack2")
    with tempfile.TemporaryDirectory(dir=cache) as folder:
        if not only and (said := notice(("", "", "", ""), folder, filled)):
            sys.exit("without a fault the tests say: " + said)
        chosen = [f for f in faults() if only in f[0]]
        if not (Path(filled) / "python.wasm").exists():
            # test/Guests/python.sh says how it comes.
            print("LEFT OUT the faults in python.c: WITH_PYTHON=1 builds Python")
            chosen = [f for f in chosen if not f[1].endswith("python.c")]
        missed = 0
        with ThreadPoolExecutor(3) as pool:
            for (name, *_), said in zip(chosen, pool.map(lambda f: notice(f, folder, filled), chosen)):
                bad = said is None or said.startswith("MISPLACED")
                missed += bad
                print("%s %s: %s" % ("MISSED " if bad else "noticed", name, said or "the tests see nothing"), flush=True)
    print("%d faults, %d missed" % (len(chosen), missed))
    sys.exit(1 if missed else 0)


main()
