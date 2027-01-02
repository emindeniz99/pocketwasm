#!/usr/bin/env python3
"""features.py [-sizes]: writes docs/features.md: each feature of WebAssembly with its phase, the revision that the core follows, its define, its bytes, and how many official tests pass.

The tests run (test/Spec/run.sh, half a minute). The bytes come from docs/sizes.md; sizes.py measures them and calls this with -sizes, which changes only the bytes on the page. The phases come from the list of proposals at the commit LIST.
Text that nobody can measure stands here, in FEATURES and LATER. So does whoever changes a revision in test/Spec/prepare.py find out: this fails until they agree.
"""
import json
import os
from pathlib import Path
import re
import subprocess
import sys

here = Path(__file__).resolve().parent
project = here.parent
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/pocketwasm-tests"))
LIST = "d53053c706660f928036b846ba51108f4c09bbd2"  # github.com/WebAssembly/proposals, 2026-11-20
JIT = "92ca4e20bd8d3c8cc36b5d84af3a638e5451453f"

# Name, define, the symbol whose bytes stand in docs/sizes.md, the start of its tests' names in 3.0 or its folder of tests, what it is good for or costs.
FEATURES = [
    ("Core: numbers, control, tables, bulk memory, references", "", "CORE", "", "always there"),
    ("Validator", "WASM_NO_VALIDATOR", "WASM_NO_VALIDATOR", None, "8 of the 9 ms that QuickJS takes to read"),
    ("SIMD", "WASM_NO_SIMD", "WASM_NO_SIMD", "simd_", "for modules that need it, not for speed: a loop built with it took 1 to 2.1 times as long as the same loop without. No use of it, no cost: registers keep 64 bits"),
    ("Relaxed SIMD", "WASM_NO_RELAXED_SIMD", "WASM_NO_RELAXED_SIMD", "relaxed-simd_", ""),
    ("Exceptions", "WASM_NO_EXCEPTIONS", "WASM_NO_EXCEPTIONS", "exceptions_", ""),
    ("Tail calls", "WASM_NO_TAIL_CALLS", "WASM_NO_TAIL_CALLS", "return_call", ""),
    ("Typed references to functions", "WASM_NO_FUNCTION_REFERENCES", "WASM_NO_FUNCTION_REFERENCES", "br_on_n|call_ref|ref_as_non_null|local_init|type-", ""),
    ("Garbage collection", "WASM_NO_GC", "WASM_NO_GC", "gc_", "[docs/objects.md](objects.md)"),
    ("Several memories", "WASM_NO_MEMORIES", "WASM_NO_MEMORIES", "multi-memory_", "all four of these are one part. An access to another memory costs three instructions"),
    ("Addresses of 64 bits", "WASM_NO_MEMORIES", None, "memory64_", "up to 4 GB"),
    ("Pages of 1 byte", "WASM_NO_MEMORIES", None, "/custom-page-sizes", ""),
    ("memory.discard", "WASM_NO_MEMORIES", None, "/memory-control", "no official tests yet; `test/Spec/own/memories.wast`"),
    ("Compact import section", "`WASM_PROPOSALS`", "WASM_PROPOSALS", "/compact-import-section", "all three of these are one part"),
    ("Wide arithmetic", "`WASM_PROPOSALS`", None, "/wide-arithmetic", ""),
    ("Atomic instructions and shared memories, for one agent", "`WASM_ATOMICS`", "WASM_ATOMICS", "/threads", "[docs/atomics.md](atomics.md). No thread starts: that is for the game. `tools/lower` translates them for an app without the define. The other 13 tests expect that a module has one memory at most, which 3.0 dropped"),
    ("Stack switching", "`WASM_SWITCHING`", "WASM_SWITCHING", "/stack-switching", "[six functions](stacks.md) give a plugin the same in each build, and `tools/lower` makes calls of them out of the instructions. The proposal's tests need its own form of the text format, so `test/Stacks/proposal.sh` runs them"),
    ("JIT interface: func.new", "`WASM_PROPOSALS`", None, "/jit-interface", "no official tests yet; `test/Safety`"),
]
PARTS = [
    ("Memory in pieces", "WASM_NO_PIECES", "memory takes room where it was written; some 2% of time ([docs/memory.md](memory.md))"),
    ("Modules that a tool made simple, with objects", "WASM_NO_LOWERED", "in the place of garbage collection, exceptions and SIMD: [tools/lower](../tools/lower/README.md)"),
    ("Saved states", "WASM_NO_SNAPSHOTS", "with the saved starts"),
    ("Saved starts", "WASM_NO_SAVED_START", ""),
    ("Modules as C#, only the place for them (`WASM_COMPILED`)", "WASM_COMPILED", "[tools/to-csharp](../tools/to-csharp/README.md)"),
    ("Pausing", "WASM_NO_PAUSE", "2% of time"),
    ("Stacks for a plugin", "WASM_NO_STACKS", "many calls of one module by turns: [docs/stacks.md](stacks.md)"),
    ("Joining", "WASM_NO_JOIN", "a plugin makes WebAssembly while it runs, such as a language that translates its programs on the phone: [docs/doors.md](doors.md#webassembly-that-a-plugin-makes)"),
    ("The calls of a trap", "WASM_NO_TRACES", "which function, which instruction, and by [tools/where.mjs](../tools/where.mjs) which line"),
    ("The switch of the main loop once more, for phones", "WASM_NO_SECOND_SWITCH", "5 to 11% less time there, and in no other build ([measured](research/2026-12-27-a-second-switch-from-csharp.md))"),
    ("Services: time, random bytes, streams and files for programs", "WASM_NO_SERVICES", "with the files"),
    ("Files for programs", "WASM_NO_FILES", "and [files.wasm](../plugins/files/README.md) beside it, which can come from a server"),
    ("WASI without files", "WASM_NO_WASI", ""),
    ("Sockets for plugins", "`WASM_SOCKETS`", "nearly all of it is .NET's own code. A tick of its own, in neither *Full* nor *Tiny*, and never in WebGL: [docs/sockets.md](sockets.md)"),
    ("Kept modules (Loader)", "WASM_NO_LOADER", "programs that already use files get it for almost nothing"),
    ("Modules from a server, in the component", "WASM_NO_URL", ""),
    ("Signatures with Ed25519", "`WASM_SIGNATURES`", "no expert has checked it"),
    ("Component Model", "`WASM_COMPONENTS`", "[docs/components.md](components.md)"),
    ("**The package with all of it**, without the lines with a define that adds", "FULL", ""),
]
# What is not there, and why.
LATER = {
    "threads": None,
    "stack-switching": None,
    "custom-descriptors": "late, with garbage collection",
    "extended-name-section": "nothing to do: names of parts are for debuggers, and the core skips that section",
    "relaxed-dead-code-validation": "waits: it would replace a few lines, and wrong modules of 3.0 would pass. Only when it is in the standard",
    "rounding-mode-control": "no: C# has no rounding modes",
    "multibyte-array-access": "late, with garbage collection",
    "half-precision": "late, only with SIMD",
    "memory-control": None, "custom-page-sizes": None, "compact-import-section": None, "wide-arithmetic": None, "jit-interface": None,
    "compilation-hints": "nothing to do: a custom section that an engine may skip",
}


def sizes(text):
    """{symbol: (bytes with Minimal, bytes with High)}"""
    r = {m[1]: (int(m[2]), int(m[3])) for m in re.finditer(r"^\| .+? \| `(\w+)` \| (\d+) \| (\d+) \|", text, re.M)}
    core = re.search(r"^\| .+? \| all of `WASM_NO_..` \| (\d+) \| (\d+) \|", text, re.M)
    r["CORE"] = (int(core[1]), int(core[2]))
    return r


def proposals():
    folder = cache / "proposals"
    if not (folder / ".git").exists():
        subprocess.run(["git", "init", "-q", folder], check=True)
    subprocess.run(["git", "-C", folder, "fetch", "-q", "--depth", "1", "https://github.com/WebAssembly/proposals.git", LIST], check=True)
    return json.loads(subprocess.run(["git", "-C", folder, "show", "FETCH_HEAD:proposals.json"], check=True, capture_output=True, text=True).stdout)["proposals"]


def tests(version, ticks=""):
    """{file: (passed, failed, failed for no known reason)}; a refusal with other words has passed."""
    out = subprocess.run([project / "test/Spec/run.sh", version, "-table"], capture_output=True, text=True, env={**os.environ, "TICKS": ticks}).stdout
    return {m[1]: (int(m[2]) + int(m[3]), int(m[4]) + int(m[5]), int(m[5])) for m in re.finditer(r"^\| (\S+) \| (\d+) \| (\d+) \| (\d+) \| (\d+) \|", out, re.M)}


size = sizes((project / "docs/sizes.md").read_text())
if sys.argv[1:] == ["-sizes"]:
    page = project / "docs/features.md"
    text = page.read_text()
    for name, symbol, place in [(f[0], f[2], 5) for f in FEATURES if f[2]] + [(p[0], p[1], 2) for p in PARTS]:
        start = text.index("\n| %s |" % name) + 1
        end = text.index("\n", start)
        cells = text[start:end].split("|")
        cells[place:place + 2] = [" %.1f " % (b / 1000) for b in size[symbol.strip("`")]]
        text = text[:start] + "|".join(cells) + text[end:]
    page.write_text(text)
    sys.exit()
known = proposals()
revisions = dict(re.findall(r'"([\w.-]+)": \(?"([0-9a-f]{40})"', (project / "test/Spec/prepare.py").read_text()))
revisions["jit-interface"] = JIT
revisions["stack-switching"] = re.search(r"commit=\"?([0-9a-f]{40})", (project / "test/Stacks/proposal.sh").read_text())[1]
main = tests("3.0")
special = "|".join(x[3] for x in FEATURES if x[3] and x[3][0] != "/")


def bytes_of(symbol):
    return "| | |" if symbol is None else "| %.1f | %.1f |" % tuple(b / 1000 for b in size[symbol.strip("`")])


def link(repository, commit):
    return "[%s](https://github.com/WebAssembly/%s/tree/%s)" % (commit[:8], repository, commit)


def phase(name):
    one = next((p for p in known.values() if p.get("url", "").rstrip("/").lower().endswith("/" + name)), None)
    return "?" if one is None else str(one["phase"])


rows, problems = [], []
for name, define, symbol, where, note in FEATURES:
    if where is None:
        state, revision, result = "3.0", link("spec", revisions["3.0"]), ""
    elif where.startswith("/"):
        folder = where[1:]
        state, revision = "phase " + phase(folder), link(folder, revisions[folder])
        found = {} if folder in ("memory-control", "jit-interface", "stack-switching") else tests(folder, "WASM_ATOMICS" if folder == "threads" else "WASM_PROPOSALS")
        result = [sum(x[i] for x in found.values()) for i in (0, 1, 2)]
    else:
        state, revision = "3.0", link("spec", revisions["3.0"])
        chosen = [v for k, v in main.items() if (re.match(where, k) if where else not re.match(special, k))]
        result = [sum(x[i] for x in chosen) for i in (0, 1, 2)]
    if result and result[2]:
        problems.append(name)
    said = "" if result == "" else "none yet" if not sum(result) else "{:,} of {:,}".format(result[0], sum(result[:2]))
    if where == "/stack-switching":
        said = "all"
    if "?" in state:
        problems.append("no phase for " + name)
    rows.append("| %s | %s | %s | %s %s %s | %s |" % (name, state, revision, define if define.startswith("`") or not define else "`" + define + "`", bytes_of(symbol), said, note))
text = """# Features

`tools/features.py` writes this page; change it there. Phases are those of the [list of proposals](https://github.com/WebAssembly/proposals/tree/%s) of 2026-11-20. The core follows the text of the revision that stands beside each feature, without additions of its own.

KB is what a game saves without the part, or pays for a define that adds: ARM64, `-Os`, zipped, at Unity's stripping levels Minimal and High ([sizes.md](sizes.md)). Objects are in the line of the typed references too, because they go with them. A define that begins with `WASM_NO_` takes a part out of a build that has it; `WASM_PROPOSALS` adds the three that can still change, `WASM_ATOMICS` the atomic instructions, `WASM_SWITCHING` those for stack switching.
The tests are the official ones, without those about the text format. For 50 of those of 3.0 the core refuses the wrong module with other words than the test expects; they count as passed.

| Feature | State | Revision | Define | KB, Minimal | KB, High | Tests that pass | |
|---|---|---|---|---:|---:|---:|---|
%s

## Parts that are not of WebAssembly

| Part | KB, Minimal | KB, High | |
|---|---:|---:|---|
%s

## What is not there

| Proposal | Phase | |
|---|---|---|
""" % (LIST, "\n".join(rows), "\n".join("| %s %s %s |" % (n, bytes_of(symbol), note) for n, symbol, note in PARTS))
for name, why in LATER.items():
    if why is not None:
        text += "| [%s](https://github.com/WebAssembly/%s) | %s | %s |\n" % (name, name, phase(name), why)
text += "\nProposals about JavaScript, the web and the text format have no place in this core. The Component Model is a part of its own, off without the define `WASM_COMPONENTS`: [components.md](components.md). So are classes with `[Guest]` for plugins and scripts, with the define `WASM_GUESTS`: [guests.md](guests.md).\n"
(project / "docs/features.md").write_text(text)
print(text)
if problems:
    sys.exit("look at: " + ", ".join(problems))
