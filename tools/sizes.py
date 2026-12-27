#!/usr/bin/env python3
"""sizes.py [check | try SYMBOL[=DEFINES] ...]: what the engine adds to the download of a game, measured with the il2cpp of Unity 6000.0 for ARM64 with Android's -Os, at the stripping levels Minimal and High, and written into all pages that show it.

Without an argument it builds some 60 programs in about ten minutes with 4 cores, the first time twelve, and writes docs/sizes.md, the numbers of docs/features.md, docs/components.md and README.md, unity/Size/README.md
and unity/Editor/WasmSizes.cs, which the page of settings shows. What it needs and where it builds: bench/README.md. JOBS: builds at one time, one more than the cores without it.
check: fails when docs/sizes.md is of another core. It compares a hash of the code, in which comments and line breaks do not count, and needs nothing.
try: prints the size of some builds and writes nothing: FULL, TINY, CORE, a symbol of the page of settings, or a name with the defines behind it. With "ALONE;" in front of them it is the core without the package. LEVELS: Minimal, High, or both without it.
It also prints the whole game, for FLAGS and LINK, which bench/build.py gives to clang and to the linker.
WEB=js in front of try: a WebGL build in the place of ARM64, as Unity makes it when nobody chooses: exceptions "Explicitly Thrown Only". OPT: -O3 without it. The first build of each OPT compiles libil2cpp.
Each number is what the program has more than the same game without the engine: machine code and metadata, each zipped. unity/Size/Program.cs is the game; it uses each part that it has.
"""
import concurrent.futures
import hashlib
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import time

from find_code import tokens

project = Path(__file__).resolve().parent.parent
page, settings, numbers = project / "docs/sizes.md", project / "unity/Editor/WasmSettings.cs", project / "unity/Editor/WasmSizes.cs"
LEVELS = {"Minimal": "Minimal", "High": "Experimental"}  # Unity's name for the linker


WEBGL = bool(os.environ.get("WEB"))


def core():
    """A hash of the code that is measured."""
    h = hashlib.sha256()
    for folder in ("src/WasmCore", "src/WasmCore.Components", "src/WasmCore.Guests", "unity/Components"):
        for f in sorted((project / folder).glob("*.cs")):
            h.update("\0".join([f.name] + list(tokens(f.read_text(encoding="utf-8-sig"))[0])).encode())
    h.update("\0".join(tokens((project / "unity/Size/Program.cs").read_text(encoding="utf-8"))[0]).encode())
    return h.hexdigest()[:16]


def bash(script, *arguments):
    """Runs a script with the functions of bench/common.sh and gives what it prints."""
    r = subprocess.run(["bash", "-c", 'set -euo pipefail; . "%s/bench/common.sh"; %s' % (project, script), "bash"] + [str(a) for a in arguments],
                       capture_output=True, text=True, env={**os.environ, "JOBS": "2", **(
        {"OPT": os.environ.get("OPT", "-O3"), "CHECKS": "off", "LINK": "--js-library %s" % (project / "unity/Browser/WasmBrowser.jslib")} if WEBGL else {"OPT": "-Os", "ARCH": "arm64"})})
    if r.returncode != 0:
        sys.exit("\n".join((r.stderr or r.stdout).splitlines()[-12:]))
    return r.stdout


def parts():
    """The parts of the page of settings: name, symbol, what it needs, whether it is in Tiny or an extra."""
    found = []
    for one in settings.read_text(encoding="utf-8").split("new Part")[1:]:
        p = dict(re.findall(r'(\w+)\s*=\s*"([^"]*)"', one[:one.index("},") if "}," in one else None]))
        if "Symbol" in p:
            found.append({**p, "InTiny": "InTiny = true" in one, "IsExtra": "IsExtra = true" in one})
    return found


# The smallest Component Model: what it adds to a game without the validator.
LEAST = "WASM_COMPONENTS;WASM_NO_ASYNC;WASM_NO_VALIDATOR"
# What the first use of UnityWebRequest adds to this game, as C#. It has nothing of the engine, so nothing measures it again: the game with NONE less the game with NO_WEB, on 2026-12-26.
WEB = {"Minimal": 135156, "High": 231151}
# Parts that have no tick on the page, because only a project with sources of the core uses them.
MORE = [("Proposals that can still change", "WASM_PROPOSALS"), ("The instructions of the stack switching proposal", "WASM_SWITCHING"), ("Modules as C#, only the place for them", "WASM_COMPILED")]


def totals(symbols, own={}):
    """{(symbol, level): zipped bytes of the program and of its metadata}. own: names with defines of their own."""
    bash('"$bench/unity.sh"; "$bench/%s.sh"' % ("web" if WEBGL else "arm64"))
    all_parts = parts()
    of = {p["Symbol"]: p for p in all_parts}
    work = Path(tempfile.mkdtemp(prefix="sizes.", dir=bash('echo "$BENCH/build"').strip()))
    bash('"$project/unity/stage.sh" "$1/package"', work)

    def defines(symbol):
        if symbol in own:
            return own[symbol].replace("ALONE;", "")
        if symbol == "TINY":
            return ";".join(p["Symbol"] for p in all_parts if p["Symbol"].startswith("WASM_NO_") and not p["InTiny"] and not p["IsExtra"])
        if symbol == "WASM_LOWERED":
            return defines("TINY") + ";WASM_LOWERED"
        if symbol == "WASM_NO_ASYNC":
            return "WASM_COMPONENTS;WASM_NO_ASYNC"
        if symbol.startswith("WASM_NO_GUEST_"):
            return "WASM_GUESTS;" + symbol
        if symbol == "LEAST":
            return LEAST
        if symbol in ("CORE", "CHECKED"):
            return ";".join(p["Symbol"] for p in all_parts if p["Symbol"].startswith("WASM_NO_") and p["Symbol"] != "WASM_NO_ASYNC" and (symbol, p["Symbol"]) != ("CHECKED", "WASM_NO_VALIDATOR"))
        if symbol.startswith("WASM_NO_"):  # and the parts that go with it
            return ";".join([symbol] + [p["Symbol"] for p in all_parts if p.get("Needs") == symbol and p["Symbol"].startswith("WASM_NO_")])
        return "NONE" if symbol == "FULL" else symbol

    def alone(symbol):
        return symbol in ("CORE", "CHECKED") or "ALONE" in own.get(symbol, "")

    def compiled(symbol):
        folder, empty = work / symbol, symbol == "NONE"  # the game without the engine
        (folder / "engine").mkdir(parents=True)
        # The parts of the engine that this game and the package refer to. Unity leaves the others out of a build too.
        bash('for one in CoreModule SharedInternalsModule UnityWebRequestModule; do cp "%s/UnityEngine.$one.dll" "$1/engine/"; done' % (
            "$BENCH/6000.0/PlaybackEngines/WebGLSupport/Variations/nondevelopment/Data/Managed" if WEBGL else "$UNITY/PlaybackEngines/LinuxStandaloneSupport/Variations/il2cpp/Managed"), folder)
        if not empty:
            bash('ONLY=package TICKS="$2" KINDS=player "$project/unity/unity-csc.sh" "$UNITY" "$3/package" "$1/csc" > /dev/null; mv "$1"/csc/player/WasmCore*.dll "$1/"; rm -r "${1:?}/csc"', folder, defines(symbol), work)
        if alone(symbol):
            (folder / "WasmCore.Unity.dll").unlink()
        (work / (symbol + ".rsp")).write_text("-define:%s\n%s%s\n" % ("NONE" if empty else ("ALONE;" if alone(symbol) else "") + "WASM;" + defines(symbol),
            "-analyzer:%s\n" % (work / "package/Runtime/Analyzers/WasmCore.Guests.Generator.dll") if "WASM_GUESTS" in defines(symbol) else "", project / "unity/Size/Program.cs"))

    def built(symbol, level):
        # il2cpp reads all of .NET with Minimal, and four of them side by side are quicker with one thread each.
        out = bash(("export DOTNET_PROCESSOR_COUNT=1 DOTNET_TieredCompilation=0; " if level == "Minimal" else "") + 'out="$(il2cpp "sizes-$1" "$2/$1" "@$2/$1.rsp" "$3")"; size_of "$out"; rm -r "${out:?}"', symbol, work, LEVELS[level]).split()
        return tuple(map(int, out)) if WEBGL else (int(out[2]), int(out[3]))

    started, total = time.time(), {}
    with concurrent.futures.ThreadPoolExecutor(int(os.environ.get("JOBS", (os.cpu_count() or 4) + 1))) as pool:
        # The first program of each level compiles what the others share. Meanwhile the other cores have the C#.
        compiled(symbols[0])
        jobs = {(symbols[0], level): pool.submit(built, symbols[0], level) for level in LEVELS}
        ready = {s: pool.submit(compiled, s) for s in symbols[1:]}
        for job in list(jobs.values()) + list(ready.values()):
            job.result()
        jobs.update({(s, level): pool.submit(built, s, level) for s in ready for level in LEVELS})
        for key, job in jobs.items():
            total[key] = job.result()
            print("%4d s  %s %s: %d" % (time.time() - started, *key, sum(total[key])), flush=True)
    shutil.rmtree(work)
    return total


def measure():
    """{(symbol, level): bytes that it adds or that a game saves without it}"""
    symbols, r = ["FULL", "NONE", "TINY", "CORE", "CHECKED", "LEAST"] + [p["Symbol"] for p in parts()] + [s for _, s in MORE], {}
    total = {key: sum(both) for key, both in totals(symbols).items()}
    for level in LEVELS:
        none, full = total["NONE", level], total["FULL", level]
        for s in symbols:
            base = {"FULL": none, "TINY": none, "CORE": none, "CHECKED": none, "WASM_NO_ASYNC": total["WASM_COMPONENTS", level], "WASM_NO_GUEST_PLUGINS": total["WASM_GUESTS", level], "WASM_NO_GUEST_SCRIPTS": total["WASM_GUESTS", level], "LEAST": total["WASM_NO_VALIDATOR", level], "WASM_LOWERED": total["TINY", level]}.get(s, full)
            r[s, level] = abs(total[s, level] - base)
        r["WEB", level] = WEB[level]
    return r


def put(path, pattern, new):
    """Puts new in the place of what the pattern finds, exactly once."""
    text = path.read_text(encoding="utf-8")
    text, n = re.subn(pattern, lambda m: new, text, flags=re.M)
    if n != 1:
        sys.exit("%s: the place for the numbers stands there %d times: %s" % (path.relative_to(project), n, pattern))
    path.write_text(text, encoding="utf-8", newline="\n")


def write(r, measured):
    names = [("**Full**, which a new project has", "FULL"), ("**Tiny**, for modules from a server", "TINY")] + [(p["Name"], p["Symbol"]) for p in parts()]
    kb = lambda s: "%.1f | %.1f" % tuple(r[s, level] / 1000 for level in LEVELS)
    row = lambda name, s: "| %s | `%s` | %d | %d |\n" % (name, s, r[s, "Minimal"], r[s, "High"])
    page.write_text("""# What each part adds to a game

`tools/sizes.py` measured this and wrote it, for the core `%s`: `tools/sizes.py check` fails when the code is another one. The numbers are bytes: what a game for ARM64 with Android's `-Os` has more than the same game without the engine, machine code and metadata, each zipped, by the il2cpp of Unity 6000.0.
Unity's own C++ is not in them.

**Minimal is the column that counts: it is what Unity does when nobody chooses.** With IL2CPP a new project of 2022.3 and of 6000.0 has the stripping level Minimal ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/ManagedCodeStripping.html)), *IL2CPP Code Generation: Faster runtime* ([Unity](https://docs.unity3d.com/2022.3/Documentation/Manual/IL2CPP.html)), the C++ configuration Release and the incremental collector, and these numbers are measured so. New projects of four versions [print the same](research/scripts/unity-defaults/defaults.txt), and Unity gives il2cpp no option `EnableFullSharing` then. Android in 2022.3 has Mono until somebody chooses IL2CPP, which the stores need. **In real builds the package added 2 to 5 KB more than here,** 203 to 207 KB for Full on Android and iOS ([measured](research/2026-12-27-the-size-in-real-projects.md)).
High is for a game that has this level already.

The [game](../unity/Size/Program.cs) uses each part that it has. With High a game that does not use a part does not pay for it either, with or without its tick.
Read a line as good to about 3 KB: zip packs the whole program again each time. A game that already uses files or cryptography of .NET pays less for the parts that need them.

| The package for Unity, with its component | Symbol | Minimal | High |
|---|---|---:|---:|
%s
| What a game saves without it | Symbol | Minimal | High |
|---|---|---:|---:|
%s
| What it pays for it | Symbol | Minimal | High |
|---|---|---:|---:|
%s
The line about translated modules is on top of Tiny, for a game with Full has no use for them.

| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | %d | %d |
| The same with the validator | | %d | %d |

`UnityWebRequest` adds %d bytes with Minimal and %d with High to a game that does not use it yet, and Unity's C++ behind it: on a phone 620 KB together.

In a WebGL build Full adds 148 KB with gzip, which Unity takes by itself, and 113 with Brotli; Tiny adds 101 and 73 ([measured](research/2026-12-27-the-size-in-webgl.md) on 2026-12-27 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14%% larger.
""" % (measured, "".join(row(*x) for x in names[:2]),
       "".join(row(*x) for x in names[2:] if x[1].startswith("WASM_NO_")),
       "".join(row(*x) for x in names[2:] + MORE if not x[1].startswith("WASM_NO_")),
       *(r[s, level] for s in ("CORE", "CHECKED") for level in LEVELS), r["WEB", "Minimal"], r["WEB", "High"]), encoding="utf-8", newline="\n")
    cases = "".join('                case "%s": return isHigh ? %d : %d;\n' % (s, r[s, "High"], r[s, "Minimal"]) for _, s in names + [("", "WEB")])
    put(numbers, r'(^ +case "\w+": return .*\n)+', cases)
    put(project / "unity/Size/README.md", r"(?<=\|---\|---:\|---:\|\n)(\|.*\n)+",
        "".join("| %s | %s |\n" % (name, kb(s)) for name, s in names + [("`UnityWebRequest`, for a game that does not use it yet", "WEB")]))
    readme = project / "README.md"
    thousands = lambda s: [round(r[s, level] / 1000) for level in LEVELS]
    put(readme, r"(?<=\|---\|---:\|---:\|\n)(\| (The core alone|The same with|Tiny|Full).*\n)+", "".join("| %s | %d | %d |\n" % (name, *thousands(s)) for name, s in (
        ("The core alone, as sources", "CORE"), ("The same with the validator", "CHECKED"), ("Tiny: the package for modules from a server", "TINY"), ("Full: the package with all of WebAssembly 3.0", "FULL"))))
    put(readme, r"its C# files add \d+ KB to a game's download, with the validator\. The Unity package adds \d+ to \d+ KB", "its C# files add %d KB to a game's download, with the validator. The Unity package adds %d to %d KB" % tuple(thousands(s)[0] for s in ("CHECKED", "TINY", "FULL")))
    put(readme, r"adds \d+ to \d+ KB to a game that has the define", "adds %d to %d KB to a game that has the define" % (thousands("LEAST")[0], thousands("WASM_COMPONENTS")[0]))
    largest = sorted(((r[p["Symbol"], "Minimal"], p["Name"]) for p in parts() if p["Symbol"].startswith("WASM_NO_") and not p["IsExtra"]), reverse=True)[:6]
    put(readme, r"^The largest parts that a game can leave out: .*", "The largest parts that a game can leave out: " + ", ".join("%s (%d KB)" % (name, round(b / 1000)) for b, name in largest) + ".")
    components, usual = project / "docs/components.md", lambda s: r[s, "Minimal"] / 1000
    put(components, r"^\| none \| \d+ KB \|", "| none | %.0f KB |" % usual("WASM_COMPONENTS"))
    put(components, r"^\| `WASM_NO_ASYNC` \| \d+ KB \|", "| `WASM_NO_ASYNC` | %.0f KB |" % (usual("WASM_COMPONENTS") - usual("WASM_NO_ASYNC")))
    put(components, r"^\| `WASM_NO_ASYNC` and `WASM_NO_VALIDATOR` \| \d+ KB \|", "| `WASM_NO_ASYNC` and `WASM_NO_VALIDATOR` | %.0f KB |" % usual("LEAST"))
    subprocess.run([sys.executable, project / "tools/features.py", "-sizes"], check=True)


if __name__ == "__main__":
    if sys.argv[1:] == ["check"]:
        measured = re.search(r"for the core `(\w+)`", page.read_text(encoding="utf-8"))
        if not measured or measured[1] != core():
            sys.exit("WRONG: docs/sizes.md, the README and the page of settings show the sizes of the core %s, and this is %s: tools/sizes.py measures them again, in ten minutes" % (measured[1] if measured else "?", core()))
        print("the sizes are those of this core, " + core())
    elif sys.argv[1:2] == ["try"] and len(sys.argv) > 2:
        LEVELS = {level: LEVELS[level] for level in os.environ.get("LEVELS", "Minimal High").split()}
        own = dict(one.split("=", 1) for one in sys.argv[2:] if "=" in one)
        names = [one.split("=", 1)[0] for one in sys.argv[2:]]
        total = totals(["NONE"] + names, own)
        for level in LEVELS:
            none = total["NONE", level]
            if WEBGL:
                for name in ["NONE"] + names:
                    it = [a - b if name != "NONE" else a for a, b in zip(total[name, level], none)]
                    print("%s %-14s" % (level, name) + "".join(" | %s: .wasm %d, .js %d, metadata %d, together %d" % (how, *it[k:k + 3], sum(it[k:k + 3])) for k, how in ((0, "bytes"), (3, "gzip"), (6, "Brotli"))))
                continue
            print("%s, the game without the engine: %d" % (level, sum(none)))
            for name in names:
                it = total[name, level]
                print("%-24s adds %7d, metadata %6d of it" % (name, sum(it) - sum(none), it[1] - none[1]))
    elif len(sys.argv) == 1:
        measured = core()
        write(measure(), measured)
        if core() != measured:
            print("The code changed meanwhile: the tables are those of the core before.")
    else:
        sys.exit(__doc__)
