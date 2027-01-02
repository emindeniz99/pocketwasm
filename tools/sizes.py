#!/usr/bin/env python3
"""sizes.py [check | words [check] | try SYMBOL[=DEFINES] ...]: what the engine adds to the download of a game, measured with the il2cpp of Unity 6000.0 for ARM64 with Android's -Os, at the stripping levels Minimal and High, and written into all pages that show it.

Without an argument it builds some 60 programs in about ten minutes with 4 cores, the first time twelve, and writes docs/sizes.md, and from it the numbers of docs/features.md and README.md, unity/Size/README.md,
unity/Editor/WasmSizes.cs, which the page of settings shows, and each sentence that says such a size: sentences() has them. It ends with 1 when a package has grown by more than 2,000 bytes. What it needs and where it builds: bench/README.md. JOBS: builds at one time, one more than the cores without it.
check: fails when docs/sizes.md is of another core. It compares a hash of the code, in which comments and line breaks do not count, and needs nothing.
words: writes all of that again from docs/sizes.md and measures nothing, such as after somebody changed a sentence. words check: fails when a page says something else than docs/sizes.md, or a size that neither sentences() nor test/Pages/sizes.txt knows; test/check.sh pages runs it.
try: prints the size of some builds and writes nothing: FULL, TINY, CORE, a symbol of the page of settings, or a name with the defines behind it. With "ALONE;" in front of them it is the core without the package. LEVELS: Minimal, High, or both without it.
It also prints the whole game, for FLAGS and LINK, which bench/build.py gives to clang and to the linker.
WEB=js in front of try: a WebGL build in the place of ARM64, as Unity makes it when nobody chooses: exceptions "Explicitly Thrown Only". OPT: -O3 without it. The first build of each OPT compiles libil2cpp.
Each number is what the program has more than the same game without the engine: machine code and metadata, each zipped. unity/Size/Program.cs is the game; it uses each part that it has.
"""
import concurrent.futures
import hashlib
import itertools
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
page, settings = project / "docs/sizes.md", project / "unity/Editor/WasmSettings.cs"
LEVELS = {"Minimal": "Minimal", "High": "Experimental"}  # Unity's name for the linker


WEBGL = bool(os.environ.get("WEB"))


def core():
    """A hash of the code that is measured."""
    h = hashlib.sha256()
    for folder in ("src/PocketWasm", "src/PocketWasm.Components", "src/PocketWasm.Guests", "unity/Components"):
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
SMALLEST = "Component Model without async, in a game without the validator"
# What the first use of UnityWebRequest adds to this game, as C#. It has nothing of the engine, so nothing measures it again: the game with NONE less the game with NO_WEB, on 2026-12-26.
WEB = {"Minimal": 135156, "High": 231151}
# The package as a whole: the two choices of the page, and Tiny with less.
PACKAGES = [("**Full**, all of WebAssembly 3.0", "FULL"), ("**Tiny**, which a new project has", "TINY"), ("Tiny, in a game that asks no server", "OFFLINE"), ("The smallest: that, without all that Tiny has for later", "LEAN")]
FOR_LATER = "FILES LOWERED TRACES STACKS SERVICES"
# Parts that have no tick on the page, because only a project with sources of the core uses them.
MORE = [("Proposals that can still change", "WASM_PROPOSALS"), ("The instructions of the stack switching proposal", "WASM_SWITCHING")]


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
        if symbol in ("OFFLINE", "LEAN"):
            out = ["WASM_NO_URL", "WASM_NO_HTTP"] + ["WASM_NO_" + one for one in FOR_LATER.split() if symbol == "LEAN"]
            return ";".join([defines("TINY")] + out + [p["Symbol"] for p in all_parts if p.get("Needs") in out and p["Symbol"] not in out and p["InTiny"]])
        if symbol == "WASM_NO_ASYNC":
            return "WASM_COMPONENTS;WASM_NO_ASYNC"
        if symbol.startswith("WASM_NO_GUEST_"):
            return "WASM_GUESTS;" + symbol
        if symbol.startswith("WASM_FAST_"):
            return "WASM_GUESTS;WASM_COMPILED;" + symbol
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
            bash('ONLY=package TICKS="$2" KINDS=player "$project/unity/unity-csc.sh" "$UNITY" "$3/package" "$1/csc" > /dev/null; mv "$1"/csc/player/PocketWasm*.dll "$1/"; rm -r "${1:?}/csc"', folder, defines(symbol) + ("" if WEBGL else ";WASM_SECOND_SWITCH"), work)  # as phones have it
        if alone(symbol):
            (folder / "PocketWasm.Unity.dll").unlink()
        (work / (symbol + ".rsp")).write_text("-define:%s\n%s%s\n" % ("NONE" if empty else ("ALONE;" if alone(symbol) else "") + "WASM;" + defines(symbol),
            "-analyzer:%s\n" % (work / "package/Runtime/Analyzers/PocketWasm.Guests.Generator.dll") if "WASM_GUESTS" in defines(symbol) else "", project / "unity/Size/Program.cs"))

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
    symbols, r = ["FULL", "NONE", "TINY", "OFFLINE", "LEAN", "CORE", "CHECKED", "LEAST"] + [p["Symbol"] for p in parts()] + [s for _, s in MORE], {}
    total = {key: sum(both) for key, both in totals(symbols).items()}
    for level in LEVELS:
        none, full = total["NONE", level], total["FULL", level]
        for s in symbols:
            base = {"FULL": none, "TINY": none, "OFFLINE": none, "LEAN": none, "CORE": none, "CHECKED": none, "WASM_NO_ASYNC": total["WASM_COMPONENTS", level], "WASM_NO_GUEST_PLUGINS": total["WASM_GUESTS", level], "WASM_NO_GUEST_SCRIPTS": total["WASM_GUESTS", level], "LEAST": total["WASM_NO_VALIDATOR", level]}.get(s, full)
            if s.startswith("WASM_FAST_"):  # with the classes for guests and the place for C#, which have lines of their own
                base = total["WASM_GUESTS", level] + total["WASM_COMPILED", level] - full
            r[s, level] = abs(total[s, level] - base)
        r["WEB", level] = WEB[level]
    return r


def put(texts, path, pattern, new):
    """Puts new in the place of what the pattern finds, exactly once. texts: {page: its text}."""
    text = texts.get(path) or (project / path).read_text(encoding="utf-8")
    texts[path], n = re.subn(pattern, lambda m: new, text, flags=re.M)
    if n != 1:
        sys.exit("%s: the place for the numbers stands there %d times. Change the pattern in tools/sizes.py too, then tools/sizes.py words: %s" % (path, n, pattern))


def sentences(r):
    """Each sentence that says a size of docs/sizes.md: page, what comes before the numbers, the numbers, what comes after them. A test looks for sentences that are missing here."""
    kb = lambda bytes: "%.0f" % (bytes / 1000)
    usual, high = (lambda s: r[s, "Minimal"]), (lambda s: r[s, "High"])
    span = lambda a, b: "%s to %s" % tuple(kb(x) for x in sorted((a, b))) if kb(a) != kb(b) else kb(a)
    both = lambda s: span(usual(s), high(s))
    least, no_async, components = usual("LEAST"), usual("WASM_COMPONENTS") - usual("WASM_NO_ASYNC"), usual("WASM_COMPONENTS")
    plugins, scripts = (lambda of: of("WASM_GUESTS") - of("WASM_NO_GUEST_SCRIPTS")), (lambda of: of("WASM_GUESTS") - of("WASM_NO_GUEST_PLUGINS"))
    lowered = sum(usual(s) for s in ("WASM_NO_FUNCTION_REFERENCES", "WASM_NO_EXCEPTIONS", "WASM_NO_SIMD", "WASM_NO_RELAXED_SIMD"))  # objects go with the typed references
    largest = sorted(((usual(p["Symbol"]), p["Name"]) for p in parts() if p["Symbol"].startswith("WASM_NO_") and not p["IsExtra"]), reverse=True)[:6]
    return [
        ("README.md", "The core adds ", both("CHECKED"), " KB to the download of your game"),
        ("docs/README.md", "adds ", both("CHECKED"), " KB to a game's download with its validator, "),
        ("docs/README.md", " KB to a game's download with its validator, ", both("FULL"), " KB with every part"),
        ("docs/README.md", "The define `WASM_GUESTS` adds ", "%s KB for plugins, %s for scripts or %s for both" % (kb(plugins(usual)), kb(scripts(usual)), kb(usual("WASM_GUESTS"))), ", and nothing"),
        ("docs/README.md", "The define `WASM_COMPONENTS` adds ", span(least, components), " KB to a game that has the define"),
        ("docs/README.md", "The largest parts that a game can leave out: ", ", ".join("%s (%s KB)" % (name, kb(b)) for b, name in largest), "."),
        ("docs/components.md", "With it a phone downloads up to ", kb(components), " KB more, zipped"),
        ("docs/components.md", "| none | ", kb(components), " KB |"),
        ("docs/components.md", "| `WASM_NO_ASYNC` | ", kb(no_async), " KB |"),
        ("docs/components.md", "| `WASM_NO_ASYNC` and `WASM_NO_VALIDATOR` | ", kb(least), " KB |"),
        ("docs/components.md", "async and streams with it | ", span(least, no_async), " KB |"),
        ("docs/components.md", "20 for functions with any values | ", span(components - no_async + least, components), " KB |"),
        ("docs/languages.md", "That part adds ", "%s KB to a game's download, zipped, %s without async and %s without the check too" % (kb(components), kb(no_async), kb(least)), "."),
        ("docs/guests.md", "Plugins alone cost ", "%s KB zipped, scripts alone %s, both %s" % (kb(plugins(usual)), kb(scripts(usual)), kb(usual("WASM_GUESTS"))), ", and each further class"),
        ("docs/scripts.md", "In the app `ScriptHost` takes ", span(scripts(usual), scripts(high)), " KB, zipped"),
        ("plugins/files/README.md", "| `files.wasm`, this page | ", both("WASM_NO_FILES"), " KB, and 10 for the module"),
        ("plugins/wasi/README.md", "| `Wasi`: arguments, time, random numbers, streams | ", both("WASM_NO_WASI"), " KB |"),
        ("plugins/wasi/README.md", "| `Services` without files: the same, for this plugin | ", span(*(of("WASM_NO_SERVICES") - of("WASM_NO_FILES") for of in (usual, high))), " KB |"),
        ("plugins/wasi/README.md", "| Files for programs, a tick of their own | ", both("WASM_NO_FILES"), " KB |"),
        ("docs/sockets.md", "it adds ", both("WASM_NO_SOCKETS"), " KB to the download"),
        ("docs/stacks.md", "It is off. It adds ", "%.1f KB (%.1f" % (usual("WASM_SWITCHING") / 1000, high("WASM_SWITCHING") / 1000), " with the stripping level High"),
        ("docs/stacks.md", "Stacks add ", "%.1f KB (%.1f" % (usual("WASM_NO_STACKS") / 1000, high("WASM_NO_STACKS") / 1000), " with the stripping level High"),
        ("plugins/components/join/README.md", " of the core, which are ", both("WASM_NO_STACKS"), " KB more in a game"),
        ("tools/lower/README.md", "its download gets some ", "%d" % (round(lowered / 10000) * 10), " KB smaller"),
        ("unity/settings.md", "and *Tiny* adds ", "%s KB and not %s" % (kb(usual("OFFLINE")), kb(usual("TINY"))), ". A plugin that asks"),
        ("unity/settings.md", "*Tiny* adds ", "%s KB. Without all that it has for later it adds %s" % (kb(usual("TINY")), kb(usual("LEAN"))), ". Choose *Custom*"),
        ("tools/lower/README.md", "It is ", both("WASM_NO_LOWERED"), " KB of a download"),
        ("unity/settings.md", "*Tiny* adds ", kb(usual("TINY")), " KB. Without all that it has for later"),
    ]


NUMBERS = r"[\dA-Z][^|\n]*?"  # what stands between the words before and after


def unknown():
    """The sizes in the pages that say what something adds to a game, and that nobody knows: neither sentences() nor test/Pages/sizes.txt, which says where each was measured."""
    listed = [line.split(" | ") for line in (project / "test/Pages/sizes.txt").read_text(encoding="utf-8").splitlines() if line and line[0] != "#"]
    used, wrong = set(), []
    known = [(page, before, after) for page, before, _, after in sentences(from_page())]
    for page in subprocess.run(["git", "-C", project, "ls-files", "*.md"], capture_output=True, text=True, check=True).stdout.split():
        # Reports and decisions say what was so on their day. The other two are written by tools.
        if "research/" in page or page.startswith("test/") or page.startswith("PLAN") or page in ("docs/decisions.md", "docs/sizes.md", "docs/features.md", "unity/Size/README.md", "CHANGELOG.md"):
            continue
        for number, line in enumerate((project / page).read_text(encoding="utf-8").splitlines(), 1):
            places = [m.span() for of, before, after in known if of == page for m in re.finditer(re.escape(before) + NUMBERS + re.escape(after), line)]
            for m in re.finditer(r"\d[\d.,]* (KB|MB)\b", line):
                around = line[max(0, m.start() - 90):m.end() + 60]
                if not re.search(r"WASM_[A-Z]|\badds?\b|\bsaves another\b|in the app\b|for the app\b|download gets|a game's download|WebGL build", around) or any(a <= m.start() < b for a, b in places):
                    continue
                mine = [k for k, one in enumerate(listed) if one[0] == page and one[1] in line]
                used.update(mine)
                if not mine:
                    wrong.append("%s:%d: nobody knows where this size is from: ...%s... Is it one of docs/sizes.md, then add it to sentences() in tools/sizes.py. If not, say in test/Pages/sizes.txt where it was measured" % (page, number, around.strip()))
    return wrong + ["test/Pages/sizes.txt: no page says this any more: " + " | ".join(one) for k, one in enumerate(listed) if k not in used]


def write(r, measured):
    names = PACKAGES + [(p["Name"], p["Symbol"]) for p in parts()]
    row = lambda name, s: "| %s | %s | %d | %d |\n" % (name, "" if s == "LEAST" else "`%s`" % s, r[s, "Minimal"], r[s, "High"])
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
| The core alone, without the package | Symbol | Minimal | High |
|---|---|---:|---:|
| Numbers, control, tables, bulk memory, and nothing else | all of `WASM_NO_..` | %d | %d |
| The same with the validator | | %d | %d |

`UnityWebRequest` adds %d bytes with Minimal and %d with High to a game that does not use it yet, and Unity's C++ behind it: in an APK 550 to 620 KB together. The tick *Modules from a server* brings it in. Without that tick a game that asks no server has none of it.

In a WebGL build Full adds 172 KB with gzip, which Unity takes by itself, and 129 with Brotli; Tiny adds 129 and 95, without a network 109 and 80, and [the smallest app](../unity/settings.md#the-smallest-app) 77 and 59 ([measured](research/2026-12-27-later-on-the-web.md#with-requests) on 2026-12-28 by `WEB=js tools/sizes.py try FULL TINY`).

[features.md](features.md) has the parts by feature, with their tests. `bench/size.sh` compares two states of the core, also for x64 and with `-O3`, which made an earlier core some 14%% larger.
""" % (measured, "".join(row(*x) for x in PACKAGES),
       "".join(row(*x) for x in names[len(PACKAGES):] if x[1].startswith("WASM_NO_")),
       "".join(row(*x) for x in names[len(PACKAGES):] + MORE + [(SMALLEST, "LEAST")] if not x[1].startswith("WASM_NO_")),
       *(r[s, level] for s in ("CORE", "CHECKED") for level in LEVELS), r["WEB", "Minimal"], r["WEB", "High"]), encoding="utf-8", newline="\n")


def from_page():
    """{(symbol, level): bytes} as docs/sizes.md has them."""
    r, names = {}, {"Numbers, control, tables, bulk memory, and nothing else": "CORE", "The same with the validator": "CHECKED", SMALLEST: "LEAST"}
    for name, symbol, usual, high in re.findall(r"^\| ([^|]+) \| ([^|]*?) ?\| (\d+) \| (\d+) \|$", page.read_text(encoding="utf-8"), flags=re.M):
        symbol = names.get(name) or symbol.strip("`")
        r[symbol, "Minimal"], r[symbol, "High"] = int(usual), int(high)
    r.update({("WEB", level): b for level, b in WEB.items()})
    return r


def words():
    """{page: its text} with the numbers of docs/sizes.md."""
    r, texts = from_page(), {}
    names = PACKAGES + [(p["Name"], p["Symbol"]) for p in parts()]
    kb = lambda s: "%.1f | %.1f" % tuple(r[s, level] / 1000 for level in LEVELS)
    cases = "".join('                case "%s": return isHigh ? %d : %d;\n' % (s, r[s, "High"], r[s, "Minimal"]) for _, s in names + [("", "WEB")] if s not in ("OFFLINE", "LEAN"))
    put(texts, "unity/Editor/WasmSizes.cs", r'(^ +case "\w+": return .*\n)+', cases)
    put(texts, "unity/Size/README.md", r"(?<=\|---\|---:\|---:\|\n)(\|.*\n)+",
        "".join("| %s | %s |\n" % (name, kb(s)) for name, s in names + [("`UnityWebRequest`, for a game that does not use it yet", "WEB")]))
    put(texts, "docs/README.md", r"(?<=\|---\|---:\|---:\|\n)(\| (The core alone|The same with|Tiny|Full).*\n)+", "".join("| %s | %d | %d |\n" % (name, *(round(r[s, level] / 1000) for level in LEVELS)) for name, s in (
        ("The core alone, as sources", "CORE"), ("The same with the validator", "CHECKED"), ("Tiny: the package for modules from a server", "TINY"), ("Full: the package with all of WebAssembly 3.0", "FULL"))))
    for where, before, numbers, after in sentences(r):
        put(texts, where, re.escape(before) + NUMBERS + re.escape(after), before + numbers + after)
    return texts


def write_words():
    for where, text in words().items():
        (project / where).write_text(text, encoding="utf-8", newline="\n")
    subprocess.run([sys.executable, project / "tools/features.py", "-sizes"], check=True)


if __name__ == "__main__":
    if sys.argv[1:] == ["check"]:
        measured = re.search(r"for the core `(\w+)`", page.read_text(encoding="utf-8"))
        if not measured or measured[1] != core():
            sys.exit("WRONG: docs/sizes.md, the README and the page of settings show the sizes of the core %s, and this is %s: tools/sizes.py measures them again, in ten minutes" % (measured[1] if measured else "?", core()))
        print("the sizes are those of this core, " + core())
    elif sys.argv[1:] == ["words"]:
        write_words()
    elif sys.argv[1:] == ["words", "check"]:
        stale = ["%s says another size than docs/sizes.md: ...%s... tools/sizes.py words writes it" % (where, new.strip()[:160]) for where, text in words().items()
                 for old, new in itertools.zip_longest((project / where).read_text(encoding="utf-8").splitlines(), text.splitlines(), fillvalue="") if old != new]
        for one in stale + unknown():
            print("WRONG", one)
        print("%d sentences say a size of docs/sizes.md" % len(sentences(from_page())))
        sys.exit(1 if stale or unknown() else 0)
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
        measured, was, now = core(), from_page(), measure()
        write(now, measured)
        write_words()
        if core() != measured:
            print("The code changed meanwhile: the tables are those of the core before.")
        # One line of C# can bring a class of .NET into the app that il2cpp compiles anew for its types, and test/grows.sh sees nothing of that in the DLL.
        grown = ["%s %s from %d to %d" % (*key, was[key], now[key]) for key in was if key[0] in ("CORE", "CHECKED", "LEAN", "OFFLINE", "TINY", "FULL") and now[key] > was[key] + 2000]
        if grown:
            sys.exit("WRONG: grown by more than 2,000 bytes: " + ", ".join(grown) + ". Can it be smaller? If it has to grow, commit the pages and say why")
    else:
        sys.exit(__doc__)
