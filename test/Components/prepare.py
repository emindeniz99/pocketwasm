#!/usr/bin/env python3
"""prepare.py: brings the official tests of the Component Model into the cache and makes files of them that test/Components/Program.cs reads. Once; those of the folder own beside this file each time. Prints the folder.

Needs git and wasm-tools (cargo install wasm-tools --version 1.264.0 --locked). Nothing of it is committed. TESTS: the folder, ~/.cache/pocketwasm-tests without it.

A file NAME.txt has a line for each command, with tabs between the fields:
  module LINE FILE      define LINE FILE NAME      instance LINE MODULE
  refuse LINE FILE TEXT      stop LINE FILE TEXT (it is good, but making an instance of it fails)
  return LINE FIELD ARGUMENTS EXPECTED      trap LINE FIELD ARGUMENTS TEXT
A value is i:NUMBER, f:BITS, d:BITS, b:0 or b:1, c:NUMBER, s:HEX, n (none), [ VALUES ], < NAME [VALUE] > for a case, { NAMES } for flags.
"""
from concurrent.futures import ThreadPoolExecutor
import fcntl
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

COMMIT = "5a1a972d35f3583bc818577cf787ecf21f8bc0a2"  # main on 2026-12-22
home = Path(os.environ.get("TESTS", Path.home() / ".cache/pocketwasm-tests"))
tools = shutil.which("wasm-tools") or str(Path.home() / ".cache/tools/cargo/bin/wasm-tools")


def run(*command):
    return subprocess.run([str(c) for c in command], check=True)


def case(name, value):
    return "< %s %s>" % (name, "" if value is None else show(value) + " ")


def show(v):
    kind, x = v["type"], v.get("value")
    if kind == "bool":
        return "b:%d" % x
    if kind in ("f32", "f64"):
        return ("f:" if kind == "f32" else "d:") + x
    if kind == "char":
        return "c:%d" % ord(x)
    if kind == "string":
        return "s:" + x.encode().hex()
    if kind in ("list", "tuple"):
        return "[ %s]" % "".join(show(one) + " " for one in x)
    if kind == "record":
        return "[ %s]" % "".join(show(one) + " " for _, one in x)
    if kind == "variant":
        return case(x["case"], x.get("payload"))
    if kind == "enum":
        return case(x, None)
    if kind == "option":
        return "n" if x is None else show(x)
    if kind == "result":
        return case("ok", x["Ok"]) if "Ok" in x else case("error", x["Err"])
    if kind == "flags":
        return "{ %s}" % "".join(one + " " for one in x)
    return "i:" + x


def convert(source, folder, out):
    name = str(source.relative_to(folder).with_suffix("")).replace("/", "_")
    to = out / name
    to.mkdir(parents=True, exist_ok=True)
    run(tools, "json-from-wast", source, "-o", to / "all.json", "--wasm-dir", to)
    lines, texts = [], 0
    for c in json.loads((to / "all.json").read_text())["commands"]:
        kind, line, file = c["type"], c["line"], c.get("filename", "")
        if file.endswith(".wat"):
            texts += 1  # about the text format, which has no place here
        elif kind == "module":
            lines.append(["module", line, file])
        elif kind == "module_definition":
            lines.append(["define", line, file, c.get("name", "")])
        elif kind == "module_instance":
            lines.append(["instance", line, c.get("module", "")])
        elif kind in ("assert_malformed", "assert_invalid"):
            lines.append(["refuse", line, file, c["text"]])
        elif kind in ("assert_unlinkable", "assert_uninstantiable"):
            lines.append(["stop", line, file, c["text"]])
        else:
            a = c["action"]
            assert a["type"] == "invoke" and "module" not in a, c
            lines.append(["trap" if kind == "assert_trap" else "return", line, a["field"], " ".join(show(v) for v in a.get("args", [])), " ".join(show(v) for v in c.get("expected", [])) or c.get("text", "")])
    (out / (name + ".txt")).write_text("texts\t%d\n" % texts + "".join("\t".join(map(str, one)) + "\n" for one in lines), encoding="utf-8")


def convert_all(folder, out):
    with ThreadPoolExecutor(os.cpu_count()) as pool:
        list(pool.map(lambda f: convert(f, folder, out), sorted(folder.glob("**/*.wast"))))


if len(sys.argv) == 3:  # FOLDER OUT: other files of the same kind
    convert_all(Path(sys.argv[1]), Path(sys.argv[2]))
    sys.exit()
# Two at the same time: the second one waits, and finds what the first one made.
home.mkdir(exist_ok=True, parents=True)
lock = open(home / "components.lock", "w")
fcntl.flock(lock, fcntl.LOCK_EX)
out, spec = home / "components", home / "component-model"
if not (out / "complete").exists():
    if not (spec / ".git").exists():
        run("git", "init", "-q", spec)
    run("git", "-C", spec, "fetch", "-q", "--depth", "1", "https://github.com/WebAssembly/component-model.git", COMMIT)
    run("git", "-C", spec, "checkout", "-q", "--detach", COMMIT)
    out.mkdir(exist_ok=True, parents=True)
    convert_all(spec / "test", out)
    (out / "complete").touch()
# Another test can be reading these at this moment, for it got them before. So they are made beside them, and each takes its place at once.
own, made = home / "components-own", home / "components-own.new"
shutil.rmtree(made, ignore_errors=True)
(made / "hostile").mkdir(parents=True)
convert_all(Path(__file__).resolve().parent / "own", made)
for name in ("host", "asks"):
    run(tools, "parse", Path(__file__).resolve().parent / f"own/{name}.wat", "-o", made / f"{name}.wasm")
run(sys.executable, Path(__file__).resolve().parent / "hostile.py", made / "hostile", tools)
for one in sorted(made.rglob("*")):
    if one.is_file():
        to = own / one.relative_to(made)
        to.parent.mkdir(exist_ok=True, parents=True)
        os.replace(one, to)
shutil.rmtree(made)
print(out)
