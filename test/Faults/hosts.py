#!/usr/bin/env python3
"""hosts.py [-name TEXT]: plants the faults of faults-hosts.txt in copies of plugins/languages, plugins/extism, plugins/signatures, of http and sockets in plugins/components and of the component in unity/Components and looks whether their tests on .NET notice them. Ends with 1 when one gets through.

Needs what test/Languages/run.sh, its parts hostile and libraries, test/Extism/run.sh, test/Signatures/run.sh, test/WasiHttp/run.sh, test/Sockets/run.sh, test/ComponentPrograms/run.sh and test/WasiMore/run.sh have built: run test/check.sh and test/Extism/run.sh first, and not at the same time, because they write these files anew. Half a minute. plant.py does the same for the core.
"""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

project = Path(__file__).resolve().parent.parent.parent
sys.path.insert(0, str(project / "tools"))
from find_code import find  # noqa: E402
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/pocketwasm-tests"))
cache.mkdir(parents=True, exist_ok=True)
built, work, words = cache / "languages/out", cache / "languages/work", project / "test/Languages/programs"


def faults():
    for block in (project / "test/Faults/faults-hosts.txt").read_text(encoding="utf-8").split("\n\n")[1:]:
        name, file, old, new = block.strip("\n").split("\n")
        yield name, file, old[2:], new[2:]


def commands(kind, program, copy):
    """The runs that may notice a fault in this kind of file."""
    if kind == "extism":
        return [[program, *extism]]
    if kind == "signatures":
        return [[program, *signed]]
    if kind == "more":
        return [[program, *more]]
    if kind == "sockets":
        # Where the machine has no IPv6, version 4 stands for it. The second one has the system of a phone below it. The official tests come last, for they take longest.
        return [[project / "test/Sockets/six.sh", "dotnet", program, "door", sockets / "door.wasm"],
                [project / "test/Sockets/phone.sh", project / "test/Sockets/six.sh", "dotnet", program, "door", sockets / "door.wasm", "1", "1"],
                [project / "test/Sockets/six.sh", "dotnet", program, "run", project / "test/Sockets/programs/talks.txt", sockets / "talks.wasm", sockets / "wasi2.wasm", sockets / "wasi3.wasm", copy / "sockets3.wasm"],
                ["dotnet", program, "any", "1", "300", sockets / "any.wasm", sockets / "wasi2.wasm", sockets / "wasi3.wasm", copy / "sockets3.wasm"],
                [project / "test/Sockets/six.sh", "dotnet", copy / "official/programs.dll", programs[0], programs[1], copy / "wasi3.wasm", programs[3], copy / "files", "3-sockets-"]]
    if kind == "components":
        two, three, wanted = [copy / "wasi2http.wasm"], [http / "wasi2.wasm", http / "wasi3.wasm", copy / "http3.wasm"], project / "test/WasiHttp/programs/rust/asks.txt"
        return [[program, "rules"], *([program, "run", "fake", http / ("http-%s.wasm" % one), http / "nothing.txt", *three] for one in ("fields", "request", "response")),
                [program, "run", "fake", http / "asks2.wasm", wanted, *two], [program, "run", "fake", http / "asks3.wasm", wanted, *three],
                [program, "run", "fake", http / "pieces2.wasm", wanted.parent / "pieces.txt", *two], [program, "run", "fake", http / "pieces3.wasm", wanted.parent / "pieces.txt", *three],
                [program, "run", "before", http / "asks2.wasm", http / "asks-before.txt", *two], [program, "run", "before", http / "asks3.wasm", http / "asks-before.txt", *three]]
    return [[program, "hostile", "30"], [program, "numbers", work / "numbers.txt"], [program, "libraries", work / "side-main.wasm", work / "side.wasm", work / "parser.wasm", cache / "languages/tools/grammars/node_modules/tree-sitter-wasms/out"],
            [program, "run", "emscripten", built / "exceptions-env.wasm", words / "exceptions.txt"], [program, "run", "dart", built / "dart-later.wasm", work / "later.txt"]]


def unity_ready(folder):
    """The package and the modules for unity/Check/Program.cs, as unity/check.sh makes them."""
    package, modules = Path(folder) / "package", Path(folder) / "modules"
    for one in ([project / "unity/stage.sh", package, Path(folder) / "package.zip"], [project / "unity/Check/make.sh", modules]):
        subprocess.run(one, capture_output=True, check=True)
    return package, modules


def notice_unity(fault, folder):
    """The component of the package on the stand-in for Unity, as the editor, with the parts of Tiny, and with Full for saved starts."""
    _, file, old, new = fault
    copy = Path(tempfile.mkdtemp(dir=folder))
    package, modules = unity
    shutil.copytree(package, copy / "package", symlinks=True)
    if old:
        path = copy / "package" / file.replace("unity/", "")
        code = path.read_text(encoding="utf-8")
        places = find(code, old)
        if len(places) != 1:
            return "stands there %d times" % len(places)
        path.write_text(code[:places[0][0]] + new + code[places[0][1]:], encoding="utf-8")
    ticks = subprocess.run([sys.executable, project / "unity/parts.py", "tiny"], capture_output=True, text=True, check=True).stdout.strip() if "SavedStart" not in file and "saved start" not in fault[0] else ""
    made = subprocess.run(["dotnet", "build", project / "unity/Check", "-c", "Release", "-v", "q", "-nologo", "-p:Package=%s" % (copy / "package"), "-p:Editor=true", "-p:Ticks=" + ticks.replace(";", "%3B"), "-p:BaseIntermediateOutputPath=%s/obj/" % copy, "-o", copy / "bin"], capture_output=True, text=True)
    if made.returncode:
        return "does not compile: " + next((l for l in made.stdout.split("\n") if "error" in l), "")
    (copy / "run").mkdir()
    try:
        return "noticed" if subprocess.run(["dotnet", copy / "bin/check.dll", copy / "package", modules], capture_output=True, timeout=120, cwd=copy / "run").returncode else "nobody noticed"
    except subprocess.TimeoutExpired:
        return "noticed"


def kind_of(fault):
    name, file, *_ = fault
    if (file or name).startswith("unity"):
        return "unity"
    if name.startswith("sockets"):
        return "sockets"
    if file.endswith(("WasiKeyValue.cs", "WasiLogging.cs", "WasiConfig.cs")):
        return "more"
    return "components" if file == "PocketWasm/WasiHttp.cs" else file.split("/")[0] if file else name


def notice(fault, folder):
    name, file, old, new = fault
    kind = kind_of(fault)
    if kind == "unity":
        return notice_unity(fault, folder)
    copy = Path(tempfile.mkdtemp(dir=folder))
    for one in ["src", "plugins", "test/Languages", "test/Extism", "test/Signatures", "test/WasiHttp", "test/WasiMore", "test/Safety", "test/Sockets", "test/ComponentPrograms", "test/Wasi"]:
        shutil.copytree(project / one, copy / one, ignore=shutil.ignore_patterns("obj", "bin"))
    if old:
        path = copy / "plugins" / file if (copy / "plugins" / file).exists() else copy / "src" / file
        code = path.read_text(encoding="utf-8")
        places = find(code, old)
        # A short piece of C may stand there twice: the first one counts, as in faults.txt.
        if len(places) != 1 and not (places and file.endswith((".c", ".h"))):
            return "stands there %d times" % len(places)
        path.write_text(code[:places[0][0]] + new + code[places[0][1]:], encoding="utf-8")
    if kind == "components":
        for one in ("wasi2http", "http3"):
            made = subprocess.run([copy / "plugins/components/build.sh", one, copy / (one + ".wasm")], capture_output=True, text=True)
            if made.returncode:
                return "does not compile: " + made.stderr[:300]
    if kind == "sockets":
        shutil.copy(sockets / "wasi3.wasm", copy)
        for command in ([copy / "plugins/components/build.sh", "sockets3", copy / "sockets3.wasm"], ["dotnet", "build", copy / "test/ComponentPrograms", "-c", "Release", "-v", "q", "-nologo", "-o", copy / "official"]):
            made = subprocess.run(command, capture_output=True, text=True)
            if made.returncode:
                return "does not compile: " + (made.stderr or made.stdout)[:300]
    test = {"languages": "Languages", "extism": "Extism", "signatures": "Signatures", "components": "WasiHttp", "more": "WasiMore", "sockets": "Sockets"}[kind]
    made = subprocess.run(["dotnet", "build", copy / "test" / test, "-c", "Release", "-v", "q", "-nologo", "-o", copy / "bin"], capture_output=True, text=True)
    if made.returncode:
        return "does not compile: " + next((l for l in made.stdout.split("\n") if "error" in l), "")
    for one in commands(kind, copy / "bin" / (test.lower() + ".dll"), copy):
        try:
            if subprocess.run(one if kind == "sockets" else ["dotnet", *one], capture_output=True, timeout=120).returncode:
                return "noticed"
        except subprocess.TimeoutExpired:
            return "noticed"
    return "nobody noticed"


def tried(fault, folder):
    """A fault that is noticed leaves nothing behind: each copy takes 8 MB."""
    own = tempfile.mkdtemp(dir=folder)
    what = notice(fault, own)
    if what == ("noticed" if fault[1] else "nobody noticed"):
        shutil.rmtree(own)
    return fault[0], what


def main():
    global extism, signed, http, more, unity, sockets, programs
    wanted = sys.argv[2] if sys.argv[1:2] == ["-name"] else ""
    folder = tempfile.mkdtemp(prefix="hosts.", dir=cache)
    todo = [one for one in faults() if wanted in one[0]]
    kinds = {kind_of(one) for one in todo}
    printed = lambda test: subprocess.run([project / "test" / test / "run.sh"], env={**os.environ, "FILL": "1"}, capture_output=True, text=True, check=True).stdout.split()
    if "extism" in kinds:
        extism = printed("Extism")
    if "signatures" in kinds:
        last = max(cache.glob("signatures.*/program"), key=lambda p: p.stat().st_mtime).parent
        signed = [last / "one.public", last / "two.public", last / "two.wasm", *(last / (one + ".wasm") for one in ("ours", "again", "theirs", "split-signed", "both") if (last / (one + ".wasm")).exists())]
    if "components" in kinds:
        http = Path(printed("WasiHttp")[-1])
    if "sockets" in kinds:
        sockets, programs = Path(printed("Sockets")[-1]), [Path(one) for one in printed("ComponentPrograms")]
    if "more" in kinds:
        more = printed("WasiMore")
    if "unity" in kinds:
        unity = unity_ready(folder)
    with ThreadPoolExecutor(4) as pool:
        # Without a fault the tests have to pass, or what they notice says nothing.
        clean = list(pool.map(lambda kind: tried((kind, "", "", ""), folder), sorted(kinds)))
        said = list(pool.map(lambda one: tried(one, folder), todo))
    bad = [one for one in clean if one[1] != "nobody noticed"] + [one for one in said if one[1] != "noticed"]
    for name, what in bad:
        print("%s: %s" % (name, what))
    print("%d faults in the host files, %d noticed" % (len(said), sum(what == "noticed" for _, what in said)))
    if not bad:
        shutil.rmtree(folder)
    sys.exit(bool(bad))


main()
