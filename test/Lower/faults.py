#!/usr/bin/env python3
"""faults.py [TEXT...]: plants each fault of faults.txt in a copy of tools/lower or of the core and looks whether a test notices it. TEXT: only those whose name has one of them. Ends with 1 when one gets through."""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import queue
import shutil
import subprocess
import sys
import tempfile

if sys.argv[1:2] in (["-h"], ["-help"], ["--help"]):
    sys.exit(__doc__)

here = Path(__file__).resolve().parent
project = here.parent.parent
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/pocketwasm-tests"))
os.environ["PATH"] += ":%s" % (Path.home() / ".cache/tools/cargo/bin")
work = Path(tempfile.mkdtemp(prefix="faults.", dir=cache / "lower"))
TICKS = "TRANSLATED;WASM_NO_SIMD;WASM_NO_RELAXED_SIMD;WASM_NO_EXCEPTIONS;WASM_NO_TAIL_CALLS;WASM_NO_FUNCTION_REFERENCES;WASM_NO_GC;WASM_NO_MEMORIES"
# What a fault in a core with objects of its own begins with.
FULL = "with all parts: "
# Of the official tests those that are about something that is translated.
FILES = "br_on_null call_indirect call_ref data elem exceptions_throw exceptions_throw_ref exceptions_try_table gc_array gc_array_copy gc_array_fill gc_array_init_data gc_array_init_elem gc_array_new_data gc_array_new_elem gc_br_on_cast gc_br_on_cast_fail gc_extern gc_i31 gc_ref_cast gc_ref_eq gc_ref_test gc_struct gc_type-subtyping memory64_memory64 memory64_memory_grow64 multi-memory_load0 multi-memory_memory_copy0 multi-memory_memory_grow multi-memory_store1 multi-memory_traps0 multi-memory_memory-multi ref_null return_call return_call_indirect return_call_ref simd_simd_address simd_simd_i8x16_arith simd_simd_i16x8_arith simd_simd_memory-multi simd_simd_store table table_grow".split()


def run(*command, **more):
    return subprocess.run([str(x) for x in command], capture_output=True, text=True, **more)


def programs(folder, source, ticks=TICKS, some=(("lower", "Lower"), ("random", "Random"), ("spec", "Spec"), ("stacks", "Stacks"))):
    """The test programs with a core. None, or what the compiler says."""
    for name, project_folder in some:
        r = run("dotnet", "build", source / "test" / project_folder, "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", '-p:Ticks="%s"' % ticks, "-o", folder / name)
        if r.returncode:
            return r.stdout[:500]
    return None


def noticed(lower, folder, programs):
    """The first test that fails with this tool and these programs, or None."""
    def ends(*command):
        try:
            return run(*command, timeout=200, env={**os.environ, "DOTNET_GCHeapHardLimit": "0x60000000"}).returncode
        except subprocess.TimeoutExpired:
            return 9
    if run(lower, work / "objects.wasm", folder / "objects.wasm").returncode or ends("dotnet", programs / "lower/lower.dll", folder / "objects.wasm", work / "values.wasm"):
        return "objects"
    if run(lower, work / "table.wasm", folder / "x.wasm").returncode != 1:
        return "module"
    if run(lower, "-memory", work / "alone.wasm", folder / "alone.wasm").returncode or run("node", here / "alone.mjs", folder / "alone.wasm").returncode:
        return "module"
    # What an app with everything of 3.0 has stays, and what it has not is made of what it has.
    full = "simd relaxed-simd exceptions tail-calls function-references gc memories"
    for name, more, stays in ("objects", "", True), ("bytes", "", True), ("waiting", "", False), ("waiting", " atomics", True), ("stacks", "", False), ("stacks", " stack-switching", True):
        if run(lower, "-for", full + more, "-map", folder / "for.map", work / (name + ".wasm"), folder / "for.wasm").returncode or ((folder / "for.wasm").read_bytes() == (work / (name + ".wasm")).read_bytes()) != stays or (folder / "for.map").exists() == stays:
            return "module"
        (folder / "for.map").unlink(missing_ok=True)
    for k in range(4):
        run(lower, work / "order.wasm", folder / ("order%d.wasm" % k))
    if len({(folder / ("order%d.wasm" % k)).read_bytes() for k in range(4)}) > 1:
        return "module"
    (folder / "waits").mkdir()
    for file in (work / "waits").glob("*.wasm"):
        run(lower, file, folder / "waits" / file.name)
    if ends("dotnet", programs / "lower/lower.dll", "-", "waits", folder / "waits"):
        return "waits"
    (folder / "switching").mkdir()
    for file in switching.glob("*.txt"):
        shutil.copy(file, folder / "switching")
    for file in switching.glob("*.calls.wasm"):
        before = file.with_name(file.name + ".all")
        run(lower, "-hide", before if before.exists() else file.with_name(file.name.replace(".calls", "")), folder / "switching" / file.name)
    run(lower, work / "owned.wasm", folder / "switching/owned.wasm")
    if ends("dotnet", programs / "stacks/stacks.dll", "official", folder / "switching", "3"):
        return "switching"
    for k, file in enumerate(random):
        made = run("python3", here / "modules.py", lower, file)
        (folder / "random.txt").write_text(made.stdout)
        if ends("dotnet", programs / "random/random.dll", folder / "random.txt", "-first", "-lowered"):
            return "random %d" % k
    if ends("python3", here / "prepare.py", lower, cache / "tests-3.0", folder / "lowered-3.0", *FILES) or ends("dotnet", programs / "spec/spec.dll", folder / "lowered-3.0", "-lowered", "-known", work / "known.txt", *FILES):
        return "official"
    for old in ("legacy", "old", "threads", "own"):
        if ends("python3", here / "prepare.py", lower, cache / ("tests-" + old), folder / ("lowered-" + old)) or ends("dotnet", programs / "spec/spec.dll", folder / ("lowered-" + old), "-lowered", "-known", work / ("known-%s.txt" % old)):
            return "old exceptions"
    return None


def one(fault):
    name, file, old, new = fault
    worker = workers.get()
    try:
        folder = Path(tempfile.mkdtemp(prefix="one.", dir=work))
        if file.endswith(".cs"):
            shutil.copytree(project / "src/PocketWasm", folder / "src/PocketWasm", ignore=shutil.ignore_patterns("obj", "bin"))
            shutil.copytree(project / "test", folder / "test", ignore=shutil.ignore_patterns("obj", "bin"))
            plant(folder / "src/PocketWasm" / file, old, new)
            if name.startswith(FULL):
                problem = programs(folder / "programs", folder, "", (("lower", "Lower"),))
                run(good, work / "objects.wasm", folder / "objects.wasm")
                r = run("dotnet", folder / "programs/lower/lower.dll", folder / "objects.wasm", work / "values.wasm")
                return name, "does not compile: " + problem if problem else "objects" if r.returncode else None
            problem = programs(folder / "programs", folder)
            return name, "does not compile: " + problem if problem else noticed(good, folder, folder / "programs")
        shutil.copytree(project / "tools/lower", folder / "tool", ignore=shutil.ignore_patterns("target"))
        # Cargo takes the folders of one worker for one project, and a build.rs with its old date for the one that it ran before, which may have had a fault.
        (folder / "tool/build.rs").touch()
        plant(folder / "tool" / (file if file == "build.rs" else "src/" + file), old, new)
        if file == "lib.rs":  # what only the module of the tool has
            r = run(folder / "tool/build.sh", folder / "out", env={**os.environ, "TESTS": folder})
            if r.returncode:
                return name, "does not compile: " + r.stderr[-700:]
            for module in ("objects.wasm", "large.wasm"):
                run(good, work / module, folder / "want.wasm")
                if run("node", folder / "out/lower.mjs", work / module, folder / "made.wasm").returncode or (folder / "want.wasm").read_bytes() != (folder / "made.wasm").read_bytes():
                    return name, "module"
            return name, None
        r = build(folder / "tool", worker)
        if r.returncode:
            return name, "does not compile: " + r.stderr[-700:]
        shutil.copy(worker / "release/lower", folder / "lower")
        return name, noticed(folder / "lower", folder, plain)
    finally:
        workers.put(worker)


def plant(file, old, new):
    text = file.read_text()
    assert text.count(old) >= 1, (file.name, old)
    file.write_text(text.replace(old, new, 1))


def build(tool, target):
    return run("cargo", "build", "-q", "--release", "--locked", "--target-dir", target, "--manifest-path", tool / "Cargo.toml", env={**os.environ, "CARGO_PROFILE_RELEASE_LTO": "off", "CARGO_PROFILE_RELEASE_CODEGEN_UNITS": "16", "CARGO_PROFILE_RELEASE_OPT_LEVEL": "1"})


faults = []
for part in (here / "faults.txt").read_text().split("\n\n")[1:]:
    lines = part.strip("\n").split("\n")
    text = {c: "\n".join(x[2:] for x in lines[2:] if x[:2] == c) for c in ("< ", "> ")}
    faults.append((lines[0], lines[1], text["< "], text["> "]))
# Before the long part: whether each still names something.
for name, file, old, _ in faults:
    where = project / ("src/PocketWasm" if file.endswith(".cs") else "tools/lower" if file == "build.rs" else "tools/lower/src") / file
    if old not in where.read_text():
        sys.exit("%s: %s has no such place any more: %s" % (name, file, old))
if len(sys.argv) > 1:
    faults = [f for f in faults if any(x in f[0] for x in sys.argv[1:])]
# Those of the project are made anew each time.
assert run("python3", project / "test/Spec/prepare.py", "own", "old").returncode == 0
random = []
for k, (script, parts, count) in enumerate((("objects.js", "", 300), ("objects.js", "simd exceptions", 300), ("make.js", "simd tail exceptions memories", 300), ("make.js", "exceptions", 300), ("make.js", "simd operations", 30), ("make.js", "tail", 1500), ("make.js", "atomics operations", 30))):
    file = work / ("random%d.txt" % k)
    file.write_text(run("node", "--experimental-wasm-exnref", project / "test/Random" / script, 4000 + k, count, parts).stdout)
    random.append(file)
assert run("wasm-tools", "parse", here / "objects.wat", "-o", work / "objects.wasm").returncode == 0
assert run("wasm-tools", "parse", here / "values.wat", "-o", work / "values.wasm").returncode == 0
for name, text in ("waiting", here.parent / "Later/files/threads.wat"), ("stacks", here.parent / "Later/files/switching.wat"):
    assert run("wasm-tools", "parse", text, "-o", work / (name + ".wasm")).returncode == 0
assert run("wasm-tools", "parse", "-", "-o", work / "bytes.wasm", input='(module (memory (export "m") 9 9 (pagesize 1)))').returncode == 0
assert run("wasm-tools", "parse", here / "order.wat", "-o", work / "order.wasm").returncode == 0
assert run("wasm-tools", "parse", here / "alone.wat", "-o", work / "alone.wasm").returncode == 0
assert run("wasm-tools", "parse", "-", "-o", work / "table.wasm", input='(module (import "a" "t" (table 1 funcref)) (type $f (func)) (type $c (cont $f)) (func $g) (elem declare func $g) (func (resume $c (cont.new $c (ref.func $g)))))').returncode == 0
assert run("wasm-tools", "parse", project / "test/Stacks/owned.wat", "-o", work / "owned.wasm").returncode == 0
switching = Path(run(project / "test/Stacks/proposal.sh", env={**os.environ, "LOWER": "1", "FILL": "1"}).stdout.strip().split("\n")[-1])
assert run("wasm-tools", "parse", "-", "-o", work / "large.wasm", input='(module (memory 16) (tag $t) (func (throw $t)) (data (i32.const 0) "%s"))' % ("x" * 900000)).returncode == 0
assert build(project / "tools/lower", work / "target0").returncode == 0
good = work / "lower"
shutil.copy(work / "target0/release/lower", good)
plain = work / "programs"
assert programs(plain, project) is None
(work / "waits").mkdir()
assert run("dotnet", plain / "lower/lower.dll", "-", "waits", work / "waits", "write").returncode == 0
# The test program wants each line of the list to fail.
(work / "known.txt").write_text("".join(x + "\n" for x in (here / "known.txt").read_text().split("\n") if x.startswith("lowered-3.0") and x.split(" ")[1].split(":")[0] in FILES))
for old in ("legacy", "own"):
    (work / ("known-%s.txt" % old)).write_text("".join(x + "\n" for x in (here / "known.txt").read_text().split("\n") if x.startswith("lowered-" + old)))
(work / "known-threads.txt").touch()
(work / "known-old.txt").touch()
(work / "none").mkdir()
first = noticed(good, work / "none", plain)
assert first is None, "without a fault it fails: " + first
workers = queue.Queue()
count = max(1, (os.cpu_count() or 2) // 2)
for k in range(count):
    workers.put(work / ("target%d" % k))
through = 0
with ThreadPoolExecutor(count) as pool:
    for name, by in pool.map(one, faults):
        if by is None or by.startswith("does not"):
            through += 1
        print(("NOT NOTICED  " if by is None else "noticed by %-10s " % by) + name, flush=True)
print("%d faults, %d not noticed; %s" % (len(faults), through, work))
sys.exit(through > 0)
