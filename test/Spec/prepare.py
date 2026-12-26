#!/usr/bin/env python3
"""prepare.py [2.0|3.0|own|lime1|legacy|old|PROPOSAL]...: brings the official tests of WebAssembly into the cache and makes files of them that test/Spec/Program.cs reads. Once; without a version, all.
own: the tests in the folder own beside this file, each time. legacy: exceptions as they were before 3.0, which this core refuses and tools/lower translates; only when it is named. old: ours for the same, in test/Lower/old. PROPOSAL: the tests that a proposal adds, such as custom-page-sizes.

Needs git and wasm-tools (cargo install wasm-tools --version 1.264.0 --locked). Nothing of it is committed. TESTS: the folder, ~/.cache/csharp-wasm-core-tests without it.

A file NAME.txt has a line for each command, with tabs between the fields:
  module LINE FILE NAME NEEDS       define LINE FILE NAME NEEDS     instance LINE NAME MODULE     register LINE AS NAME
  refuse LINE FILE KIND TEXT        KIND: malformed, invalid, unlinkable, uninstantiable
  thread LINE NAME MODULE           end LINE     wait LINE NAME     what a thread does stands between; it knows no module of others but MODULE
  WHAT LINE NAME FIELD ARGUMENTS EXPECTED     WHAT: return, trap, exhaustion, exception, action, get
In names %00001f is the character 31. NEEDS: the proposals that the module cannot do without, as wasm-tools says. A value is TYPE:BITS, BITS a number, null, nc or na (canonical or arithmetic NaN), any; v128 is v:LANE:BITS,BITS...
"""
from concurrent.futures import ThreadPoolExecutor
import fcntl
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

COMMITS = {"2.0": "fffc6e12fa454e475455a7b58d3b5dc343980c10", "3.0": "7296ef2a49f97948933a429d754ef3beb4a132ac"}  # the tag wg-2.0, and main on 2026-12-21
# Proposals that are not in 3.0: the revision, and the tests in test/core that they add.
MORE = {"custom-page-sizes": ("61c873a1860acad2772539164f284cc5110f1b1b", "custom-page-sizes/*.wast"),
        "compact-import-section": ("c968af8596355ad5ba4f78a1d2b291bd136ca249", "compact-import-section/*.wast"),
        "wide-arithmetic": ("93d0a5a7f5a2e09671fd1a6f1320d6af97a10b0a", "wide-arithmetic.wast"),
        "threads": ("cc535ada1aa21cfaa3cabf3ac73b89acef78a0a0", "threads/*.wast memory.wast exports.wast imports.wast binary.wast"),  # main on 2026-07-30
        "memory-control": ("62fac131de7e6406c9c05b493457025c2e42a15c", "")}  # it has no tests yet, only a text
# The set of features that compilers of C, C++ and Rust agree on, without garbage collection and vectors: github.com/WebAssembly/tool-conventions, Lime.md. It is no proposal, so it is not in MORE.
LIME = ("dddb5044c101ea82789825e8e6eb5e3c733eaade", "lime1.wast")
PROPOSALS = [*MORE, "gc", "function-references", "memory64", "multi-memory", "relaxed-simd", "exceptions", "tail-call", "simd"]
home = Path(os.environ.get("TESTS", Path.home() / ".cache/csharp-wasm-core-tests"))
tools = shutil.which("wasm-tools") or str(Path.home() / ".cache/tools/cargo/bin/wasm-tools")


def run(*command, **more):
    return subprocess.run([str(c) for c in command], check=True, **more)


NAMES = {"compact-import-section": "compact-imports"}  # where wasm-tools has another name for a proposal


def valid(file, without):
    features = ",".join(["wasm3"] + [NAMES.get(one, one) for one in MORE if one not in without] + ["-" + NAMES.get(w, w) for w in without])
    return subprocess.run([tools, "validate", "--features=" + features, str(file)], capture_output=True).returncode == 0


def needs(file):
    """The proposals that a module needs."""
    if valid(file, PROPOSALS):
        return ""
    if version in ("legacy", "old"):
        return "legacy-exceptions"
    assert valid(file, []), "%s is no valid module" % file
    without = []
    for one in PROPOSALS:
        if valid(file, without + [one]):
            without.append(one)
    return ",".join(p for p in PROPOSALS if p not in without) or "?"


def value(v):
    kind, bits = v["type"], v.get("value")
    if kind == "either":
        return "|".join(value(one) for one in v["values"])
    if kind == "v128":
        return "v:%s:%s" % (v["lane_type"], ",".join(short(b) for b in bits))
    return "%s:%s" % (kind, "any" if bits is None else short(bits))


def short(bits):
    return {"nan:canonical": "nc", "nan:arithmetic": "na"}.get(bits, bits)


def plain(name):
    """A name without tabs and the like: %00001f is the character 31."""
    return "".join(c if "!" <= c <= "~" and c != "%" else "%%%06x" % ord(c) for c in name or "")


def flat(commands):
    """The commands of a thread behind it, up to an "end"."""
    for c in commands:
        yield c
        if c["type"] == "thread":
            yield from flat(c["commands"])
            yield {"type": "end", "line": c["line"]}


def unfold(text):
    """The old exceptions without (do ...) and (catch ...), for wasm-tools knows them only as single words. Lines keep their numbers."""
    words = re.findall(r'\(;.*?;\)|;;[^\n]*|"(?:[^"\\]|\\.)*"|\n|[ \t]+|\(|\)|[^\s()"]+', text, re.S)
    out, open_ = [], []
    for k, w in enumerate(words):
        if w == "(":
            head = words[k + 1]
            if head in ("catch", "catch_all") and open_[-1][0] != "try":
                head = "of try_table"
            # Among the operands of another instruction only what stands in parentheses is allowed.
            alone = head == "try" and open_ and open_[-1][0] not in ("func", "then", "else", "block", "loop", "do", "catch", "catch_all")
            open_.append((head, alone))
            if alone:
                out.append("(block " + "".join(re.findall(r"\(result[^)]*\)", "".join(words[k:k + 12]).split("(do")[0])) + " ")
            out.append("" if head in ("try", "do", "catch", "catch_all", "delegate") else "(")
        elif w == ")":
            head, alone = open_.pop()
            out.append({"try": " end", "do": " ", "catch": " ", "catch_all": " ", "delegate": " \0"}.get(head, ")") + (")" if alone else ""))
        else:
            out.append("" if w == "do" and words[k - 1] == "(" else w)
    # What ends with delegate has no end.
    return re.sub(r"\0\s*end", lambda m: m[0][1:-3], "".join(out))


def convert(source, folder, out):
    name = str(source.relative_to(folder).with_suffix("")).replace("/", "_")
    to = out / name
    to.mkdir(parents=True, exist_ok=True)
    if version == "legacy":
        text = unfold(source.read_text())
        source = to / "all.wast"
        source.write_text(text)
    run(tools, "json-from-wast", source, "-o", to / "all.json", "--wasm-dir", to)
    lines, texts = [], 0
    for c in flat(json.loads((to / "all.json").read_text())["commands"]):
        kind, line = c["type"], c["line"]
        file = c.get("binary_filename") or c.get("filename", "")
        if kind in ("module", "module_definition"):
            lines.append(["module" if kind == "module" else "define", line, file, plain(c.get("name")), needs(to / file)])
        elif kind == "module_instance":
            lines.append(["instance", line, plain(c.get("instance")), plain(c.get("module"))])
        elif kind == "thread":
            lines.append(["thread", line, plain(c["name"]), plain(c.get("shared_module"))])
        elif kind in ("end", "wait"):
            lines.append([kind, line, plain(c.get("thread"))])
        elif kind == "register":
            lines.append(["register", line, plain(c["as"]), plain(c.get("name"))])
        elif kind in ("assert_malformed", "assert_invalid", "assert_unlinkable", "assert_uninstantiable"):
            if file.endswith(".wat"):
                texts += 1  # about the text format, which has no place here
            else:
                lines.append(["refuse", line, file, kind[7:], c["text"]])
        else:
            a = c["action"]
            what = "get" if a["type"] == "get" else kind.replace("assert_", "")
            lines.append([what, line, plain(a.get("module")), plain(a["field"]), " ".join(value(v) for v in a.get("args", [])),
                          " ".join(value(v) for v in c.get("expected", [])) or c.get("text", "")])
    for one in lines:
        for field in one:
            assert "\t" not in str(field) and "\n" not in str(field), one
    (out / (name + ".txt")).write_text("texts\t%d\n" % texts + "".join("\t".join(map(str, one)) + "\n" for one in lines), encoding="utf-8")


# Two at the same time: the second one waits, and finds what the first one made.
home.mkdir(exist_ok=True, parents=True)
lock = open(home / "spec.lock", "w")
fcntl.flock(lock, fcntl.LOCK_EX)
for version in sys.argv[1:] or [*COMMITS, *(one for one in MORE if MORE[one][1]), "lime1", "own"]:
    if version in ("own", "old"):
        folder, out = Path(__file__).resolve().parent / ("own" if version == "own" else "../Lower/old"), home / ("tests-" + version)
        out.mkdir(exist_ok=True, parents=True)
        for f in sorted(folder.glob("*.wast")):
            convert(f, folder, out)
        continue
    out, spec = home / ("tests-" + version), home / ("spec-" + version)
    if (out / "complete").exists():
        continue
    if not (spec / ".git").exists():
        run("git", "init", "-q", spec)
    commit, tests = LIME if version == "lime1" else MORE.get(version) or (COMMITS["3.0" if version == "legacy" else version], "**/*.wast")
    run("git", "-C", spec, "fetch", "-q", "--depth", "1", "https://github.com/WebAssembly/%s.git" % ("tool-conventions" if version == "lime1" else version if version in MORE else "spec"), commit)
    run("git", "-C", spec, "checkout", "-q", "--detach", commit)
    folder = spec / {"lime1": "tests", "legacy": "test/legacy/exceptions/core"}.get(version, "test/core")
    out.mkdir(exist_ok=True)
    with ThreadPoolExecutor(os.cpu_count()) as pool:
        list(pool.map(lambda f: convert(f, folder, out), sorted(f for one in tests.split() for f in folder.glob(one))))
    (out / "complete").touch()
    print("%s: %d files in %s" % (version, len(list(out.glob("*.txt"))), out))
