#!/usr/bin/env python3
"""features.py [SIZES]: writes docs/features.md: each feature of WebAssembly with its phase, the revision that the core follows, its define, its bytes, and how many official tests pass.

The tests run (test/Spec/run.sh, half a minute). The bytes come from docs/sizes.md; with SIZES, a file with what bench/size.sh printed, that page is written first. The phases come from the list of proposals at the commit LIST.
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
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/csharp-wasm-core-tests"))
LIST = "d53053c706660f928036b846ba51108f4c09bbd2"  # github.com/WebAssembly/proposals, 2026-11-20
JIT = "92ca4e20bd8d3c8cc36b5d84af3a638e5451453f"

# Name, define, the line of size.sh and the one that it comes on top of, the start of its tests' names in 3.0 or its folder of tests, what it is good for or costs.
CORE, CHECK = "the core", "with the validator"
FEATURES = [
    ("Core: numbers, control, tables, bulk memory, references", "", CORE, None, "", "always there"),
    ("Validator", "WASM_NO_VALIDATOR", CHECK, CORE, None, "8 of the 9 ms that QuickJS takes to read"),
    ("SIMD", "WASM_NO_SIMD", "and SIMD", CHECK, "simd_", "for modules that need it, not for speed: loops with it take about as long as without. No use of it, no cost: registers keep 64 bits"),
    ("Relaxed SIMD", "WASM_NO_RELAXED_SIMD", "and relaxed SIMD", "and SIMD", "relaxed-simd_", ""),
    ("Exceptions", "WASM_NO_EXCEPTIONS", "and exceptions", CHECK, "exceptions_", ""),
    ("Tail calls", "WASM_NO_TAIL_CALLS", "and tail calls", CHECK, "return_call", ""),
    ("Typed references to functions", "WASM_NO_FUNCTION_REFERENCES", "and typed references", CHECK, "br_on_n|call_ref|ref_as_non_null|local_init|type-", ""),
    ("Garbage collection", "WASM_NO_GC", "and garbage collection", "and typed references", "gc_", "[docs/objects.md](objects.md)"),
    ("Several memories", "WASM_NO_MEMORIES", "and other memories", CHECK, "multi-memory_", "all four of these are one part. An access to another memory costs three instructions"),
    ("Addresses of 64 bits", "WASM_NO_MEMORIES", None, None, "memory64_", "up to 4 GB"),
    ("Pages of 1 byte", "WASM_NO_MEMORIES", None, None, "/custom-page-sizes", ""),
    ("memory.discard", "WASM_NO_MEMORIES", None, None, "/memory-control", "no official tests yet; `test/Spec/own/memories.wast`"),
    ("Compact import section", "`WASM_PROPOSALS`", "and objects and proposals", "and garbage collection", "/compact-import-section", "all three of these are one part"),
    ("Wide arithmetic", "`WASM_PROPOSALS`", None, None, "/wide-arithmetic", ""),
    ("Atomic instructions and shared memories, for one agent", "`WASM_ATOMICS`", "and atomics", "and pausing", "/threads", "[docs/atomics.md](atomics.md). No thread starts: that is for the game. The other 13 tests expect that a module has one memory at most, which 3.0 dropped"),
    ("JIT interface: func.new", "`WASM_PROPOSALS`", None, None, "/jit-interface", "no official tests yet; `test/Safety`"),
]
PARTS = [("Memory in pieces", "and memory in pieces", CHECK, "memory takes room where it was written; some 2% of time ([docs/memory.md](memory.md))"), ("Modules that a tool made simple, with objects (`WASM_LOWERED`)", "and modules of tools/lower", "and memory in pieces", "in the place of garbage collection, exceptions and SIMD: [tools/lower](../tools/lower/README.md)"), ("Objects of C# for them, which Dart and Java want (`WASM_LOWERED_VALUES`)", "and modules of tools/lower with values", "and modules of tools/lower", "with the line above"), ("Saved states", "and saving a state", CHECK, ""), ("Functions as C#, only the place for them (`WASM_COMPILED`)", "and functions as C#", CHECK, "[tools/to-csharp](../tools/to-csharp/README.md)"), ("Pausing", "and pausing", CHECK, "2% of time"), ("Stacks for a plugin", "and stacks", "and pausing", "many calls of one module by turns: [docs/stacks.md](stacks.md)"),
         ("Joining", "and joining", CHECK, ""), ("The calls of a trap", "and the calls of a trap", CHECK, "which function, which instruction, and by [tools/where.mjs](../tools/where.mjs) which line"), ("Files and the rest for plugins (Services)", "and services", CHECK, ""), ("WASI without files", "and WASI", CHECK, ""), ("Loader", "and the loader", CHECK, "programs that already use files get it for almost nothing"),
         ("Loader with Ed25519", "and the loader with signatures", CHECK, "no expert has checked it"), ("**Everything**", "everything", None, "")]
# What is not there, and why.
LATER = {
    "threads": None,
    "stack-switching": "late: no compiler makes it yet. [Four functions](stacks.md) give a plugin the same without types and tags",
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
    """{(machine, level): {line: bytes}}"""
    tables, now = {}, None
    for line in text.splitlines():
        head = re.match(r"\| (\w+), (-O\w), stripping (\w+) \|", line)
        row = re.match(r"\| (.+?) \| (\d+) \| \d+ \| \d+ \|", line)
        if head:
            now = tables.setdefault((head[1] + " " + head[2], head[3]), {})
        elif row and now is not None:
            now[row[1]] = int(row[2])
    return tables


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


page = project / "docs/sizes.md"
if len(sys.argv) > 1:
    raw = Path(sys.argv[1]).read_text()
    assert len(sizes(raw)) == 8, "size.sh for x64 and arm64 with -O3 and -Os at both levels, please"
    page.write_text("""# What each part adds to a game

`bench/size.sh` printed this: what the core adds to an IL2CPP program for Linux, less the same program with empty classes, in bytes. Program and metadata are zipped, each alone, as an app store sends them. Each line from the third on is the core with the validator and that part.
ARM64 with `-Os` is a small Android build. Minimal is Unity's default stripping level for IL2CPP, High removes more. A game that already uses files, cryptography or the like of .NET pays less for the parts that need it.
[features.md](features.md) has the parts by feature.

""" + re.sub(r"^(\| \w+, -O)", r"\n\1", "\n".join(line for line in raw.splitlines() if line.startswith("|")), flags=re.M).strip() + "\n")
size = sizes(page.read_text())
known = proposals()
revisions = dict(re.findall(r'"([\w.-]+)": \(?"([0-9a-f]{40})"', (project / "test/Spec/prepare.py").read_text()))
revisions["jit-interface"] = JIT
main = tests("3.0")
special = "|".join(x[4] for x in FEATURES if x[4] and x[4][0] != "/")


def bytes_of(line, base):
    if line is None:
        return "| | |"
    r = "|"
    for level in ("Minimal", "High"):
        table = size.get(("arm64 -Os", level), {})
        r += " %.1f |" % ((table[line] - (table[base] if base else 0)) / 1000) if line in table and (base is None or base in table) else " ? |"
    return r


def link(repository, commit):
    return "[%s](https://github.com/WebAssembly/%s/tree/%s)" % (commit[:8], repository, commit)


def phase(name):
    one = next((p for p in known.values() if p.get("url", "").rstrip("/").lower().endswith("/" + name)), None)
    return "?" if one is None else str(one["phase"])


rows, problems = [], []
for name, define, line, base, where, note in FEATURES:
    if where is None:
        state, revision, result = "3.0", link("spec", revisions["3.0"]), ""
    elif where.startswith("/"):
        folder = where[1:]
        state, revision = "phase " + phase(folder), link(folder, revisions[folder])
        found = {} if folder in ("memory-control", "jit-interface") else tests(folder, "WASM_ATOMICS" if folder == "threads" else "WASM_PROPOSALS")
        result = [sum(x[i] for x in found.values()) for i in (0, 1, 2)]
    else:
        state, revision = "3.0", link("spec", revisions["3.0"])
        chosen = [v for k, v in main.items() if (re.match(where, k) if where else not re.match(special, k))]
        result = [sum(x[i] for x in chosen) for i in (0, 1, 2)]
    if result and result[2]:
        problems.append(name)
    said = "" if result == "" else "none yet" if not sum(result) else "{:,} of {:,}".format(result[0], sum(result[:2]))
    if "?" in state:
        problems.append("no phase for " + name)
    rows.append("| %s | %s | %s | %s %s %s | %s |" % (name, state, revision, define if define.startswith("`") or not define else "`" + define + "`", bytes_of(line, base), said, note))
text = """# Features

`tools/features.py` writes this page; change it there. Phases are those of the [list of proposals](https://github.com/WebAssembly/proposals/tree/%s) of 2026-11-20. The core follows the text of the revision that stands beside each feature, without additions of its own.

KB is what the part adds to a download: ARM64, `-Os`, zipped, at Unity's stripping levels Minimal and High. [sizes.md](sizes.md) has the other builds. A define that begins with `WASM_NO_` takes a part out of a build that has it; `WASM_PROPOSALS` adds the three that can still change, `WASM_ATOMICS` the atomic instructions.
The tests are the official ones, without those about the text format.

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
""" % (LIST, "\n".join(rows), "\n".join("| %s %s %s |" % (n, bytes_of(line, base), note) for n, line, base, note in PARTS))
for name, why in LATER.items():
    if why is not None:
        text += "| [%s](https://github.com/WebAssembly/%s) | %s | %s |\n" % (name, name, phase(name), why)
text += "\nProposals about JavaScript, the web and the text format have no place in this core. The Component Model is a part of its own, off without the define `WASM_COMPONENTS`: [components.md](components.md).\n"
(project / "docs/features.md").write_text(text)
print(text)
if problems:
    sys.exit("look at: " + ", ".join(problems))
