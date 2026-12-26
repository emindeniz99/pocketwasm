#!/usr/bin/env python3
"""endure.py [MINUTES] [SEED] [FOLDER]: random modules of every maker with new seeds, for so many minutes in four processes, against V8 and wasmtime.

Each job takes one way to run the core and one set of ticks, both in turn, and builds the programs:
  net, il2cpp -O3, il2cpp -Os: interpreted, at once and in slices; six modules beside each other in one store; then what the core promises beyond the standard (attack more).
  whole, half: the modules as C# of tools/to-csharp, all functions or about half of them, on .NET and with il2cpp.
The ticks are those of test/check.sh: all parts, each part left out, each left in alone. Where a part is missing, a module of it has to be refused.
Every job adds lines to FOLDER/results. What differs keeps its files there; the last lines give the sums. The exit status is 1 when anything was wrong. FOLDER of an earlier run: goes on with it. ONLY: an expression that the ticks have to match, such as "ATOMICS|NO_GC$".
"""
import base64
import collections
import concurrent.futures
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import threading
import time

here = Path(__file__).resolve().parent
project = here.parent.parent
minutes, seed = float(sys.argv[1]) if len(sys.argv) > 1 else 120, int(sys.argv[2]) if len(sys.argv) > 2 else 1
work = Path(subprocess.run(["bash", "-c", '. "$0/common.sh"; newnode; echo "$work"', here], check=True, capture_output=True, text=True).stdout.strip())
bench = Path(os.environ.get("BENCH", Path.home() / ".cache/csharp-wasm-core-bench"))
folder = Path(sys.argv[3]) if len(sys.argv) > 3 else Path(tempfile.mkdtemp(prefix="endure.", dir=work))
folder.mkdir(exist_ok=True)
results, lock, begun = folder / "results", threading.Lock(), time.time()
OLD, NEW = ["node", "--experimental-wasm-exnref", "--stack-size=3900"], [str(work / "node-v26.15.1-linux-x64/bin/node"), "--stack-size=3900"]
smith, referee = work / "smith-target/release/smith", work / "referee-target/release/referee"

# Name: how it is made, V8, whether wasmtime judges too, modules for a job, the parts without which it makes no sense to run it.
MAKERS = {
    "plain": (lambda s, n, at: [smith, s, n, "plain"], OLD, True, 500, ""),
    "all": (lambda s, n, at: [smith, s, n], OLD, True, 500, ""),
    "objects": (lambda s, n, at: [smith, s, n, "objects"], NEW, True, 500, ""),
    "memories": (lambda s, n, at: [smith, s, n, "memories"], NEW, True, 500, ""),
    "every": (lambda s, n, at: [smith, s, n, "every"], None, True, 500, "PROPOSALS"),
    "casts": (lambda s, n, at: ["python3", here / "casts.py", n, s, at], OLD, True, 60, ""),
    "refs": (lambda s, n, at: ["python3", here / "refs.py", n, s, at], NEW, True, 100, ""),
    "loops": (lambda s, n, at: ["python3", here / "loops.py", n, s, at], NEW, True, 60, ""),
    "atomics": (lambda s, n, at: ["python3", here / "loops.py", n, s, at, "atomics"], NEW, True, 60, "ATOMICS"),
    "proposals": (lambda s, n, at: ["python3", here / "loops.py", n, s, at, "proposals"], None, True, 60, "PROPOSALS"),
}
# Those of test/Random, which hold what V8 did, and the parts that they need.
RANDOM = [("make.js", "", ""), ("make.js", "simd tail exceptions", "SIMD TAIL_CALLS EXCEPTIONS"), ("make.js", "simd", "SIMD"), ("make.js", "simd operations", "SIMD"), ("make.js", "tail", "TAIL_CALLS"), ("make.js", "exceptions", "EXCEPTIONS"),
          ("make.js", "simd tail exceptions memories", "SIMD TAIL_CALLS EXCEPTIONS MEMORIES"), ("make.js", "memories", "MEMORIES"), ("make.js", "simd tail exceptions memories atomics", "SIMD TAIL_CALLS EXCEPTIONS MEMORIES +ATOMICS"), ("make.js", "simd atomics operations", "SIMD +ATOMICS"), ("objects.js", "", "GC"), ("objects.js", "simd exceptions", "GC SIMD EXCEPTIONS")]


def sets():
    none = re.search(r'none="([^"]*)"', (project / "test/check.sh").read_text())[1].split()
    more = {"WASM_NO_SIMD": ["WASM_NO_RELAXED_SIMD"], "WASM_NO_FUNCTION_REFERENCES": ["WASM_NO_GC"]}
    needs = {out[0]: one for one, out in more.items()}
    out = ["WASM_NO_VALIDATOR"] + none
    made = [[], ["WASM_PROPOSALS"], ["WASM_ATOMICS"], ["WASM_ATOMICS", "WASM_PROPOSALS"], ["WASM_PROFILE"], ["WASM_COMPILED"]] + [[one] + more.get(one, []) for one in out] + [[x for x in out if x not in (one, needs.get(one))] for one in out] + [["WASM_ATOMICS", "WASM_COMPILED", "WASM_PROFILE"] + out]
    made = [one for one in made if re.search(os.environ.get("ONLY", ""), ";".join(one))]
    # The core refuses to be built with signatures and without the loader, which reads them.
    return [";".join(one if "WASM_NO_LOADER" in one else ["WASM_SIGNATURES"] + one) for one in made]


def call(arguments, env=None, out=None, limit=1500):
    """The exit status and what the command says; None as status when it did not end in time."""
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", **(env or {}))
    with open(out, "w") if out else tempfile.TemporaryFile("w+") as f:
        p = subprocess.Popen([str(x) for x in arguments], env=env, stdout=f, stderr=subprocess.STDOUT if not out else subprocess.PIPE, text=True, cwd=here, start_new_session=True)
        try:
            errors = p.communicate(timeout=limit)[1]
        except subprocess.TimeoutExpired:
            os.killpg(p.pid, 9)
            p.wait()
            return None, "not at its end after %d s" % limit
        if out:
            return p.returncode, errors or ""
        f.seek(0)
        return p.returncode, f.read()


def note(**what):
    with lock:
        with open(results, "a") as f:
            f.write(json.dumps(dict(what, at=round(time.time() - begun))) + "\n")
        if what.get("wrong"):
            print("WRONG", json.dumps(what)[:1500], flush=True)


def last(text):
    lines = [x for x in text.splitlines() if re.match(r"\d+ modules, ", x)]
    return lines[-1] if lines else ""


def check(job, what, code, text, keep):
    """One run of a program: right only with its status, its last line and no other word of a fault."""
    line = last(text)
    wrong = code != 0 or not line or not re.search(r"\b0 (differ|wrong)", line) or re.search("DIFFERS|WRONG|REPAIRED|Unhandled", text)
    if wrong:
        kept = Path(tempfile.mkdtemp(prefix="wrong.", dir=folder))
        for f in keep:
            shutil.copy(f, kept)
        (kept / "said.txt").write_text("%s\n%s\n%s\n%s" % (job, what, code, text))
        note(job=job, what=what, wrong=1, code=code, kept=str(kept), said=text[:600])
    else:
        numbers = [int(x) for x in re.findall(r"\d+", line)]
        lacks = re.search(r"(\d+) use what is not", line)
        note(job=job, what=what, modules=numbers[0], checked=numbers[1], lacks=int(lacks[1]) if lacks else 0, line=line)


def build(arguments, env, job, what):
    code, text = call(arguments, env)
    lines = [x for x in text.split("\n") if x]
    if code != 0 or not lines or not Path(lines[-1]).is_dir():
        note(job=job, what="build of " + what, wrong=1, code=code, said=text[-600:])
        return None
    return Path(lines[-1])


def programs(way, ticks, job):
    """How to call attack and random, built with these ticks, and the folders to take away."""
    env = {"TICKS": ticks}
    if way == "net":
        a = build([here / "build.sh"], env, job, "attack")
        to = folder / ("random-%s" % job.split()[0])
        # Two projects, because the core has names that .NET has too.
        for name, files, more in (("core", project / "src/WasmCore/*.cs", ""), ("random", "%s/test/Random/Program.cs;%s/test/Slices.cs" % (project, project), '<ProjectReference Include="../core/core.csproj" />')):
            (to / name).mkdir(parents=True, exist_ok=True)
            (to / name / (name + ".csproj")).write_text("""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>%s</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><InvariantGlobalization>true</InvariantGlobalization>
<EnableDefaultCompileItems>false</EnableDefaultCompileItems><DefineConstants>$(DefineConstants);%s</DefineConstants></PropertyGroup><ItemGroup><Compile Include="%s" />%s</ItemGroup></Project>""" % ("Library" if name == "core" else "Exe", ticks, files, more))
        code, text = call(["dotnet", "build", to / "random", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-o", to / "bin"])
        if code:
            note(job=job, what="build of random", wrong=1, said=text[:600])
        return a and ["dotnet", a / "attack.dll"], None if code else ["dotnet", to / "bin/random.dll"], [a, to, a and a.parent.parent / "projects" / a.name]
    env["OPT"] = way.split()[1]
    a = build([here / "il2cpp.sh"], env, job, "attack")
    b = build(["bash", "-c", """set -euo pipefail; . "$0/bench/common.sh"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$TICKS"
{ echo "-define:$TICKS"; sources "$0/test/Random"; echo "$0/test/Slices.cs"; } > "$dll/random.rsp"; il2cpp endure-random "$dll" "@$dll/random.rsp" Experimental""", project], env, job, "random")
    return a and [a / "app"], b and [b / "app"], [a, b]


def make(name, count, s, at):
    """The modules of one maker, and each judge's file."""
    how, v8, wasmtime, _, _ = MAKERS[name]
    (at / name).mkdir()
    text = at / (name + ".txt")
    code, said = call(how(s, count, at / name), out=text)
    if code:
        raise RuntimeError("%s %d: %s" % (name, s, said[:400]))
    judged = []
    # The stack of V8's own thread has to be as large as it is told.
    if v8:
        code, said = call(["bash", "-c", 'ulimit -s 65536; exec "$@"', "-", *v8, here / "smith.mjs", text], out=at / (name + ".v8"))
        if code:
            raise RuntimeError("V8 with %s %d: %s" % (name, s, said[:400]))
        judged.append(at / (name + ".v8"))
    if wasmtime:
        code, said = call([referee, text], out=at / (name + ".wt"))
        if code:
            raise RuntimeError("wasmtime with %s %d: %s" % (name, s, said[:400]))
        judged.append(at / (name + ".wt"))
    shutil.rmtree(at / name)
    return text, judged


def attack(job, program, ticks, name, s, at, env, text, judged):
    out = {x[8:] for x in ticks.split(";") if x.startswith("WASM_NO_")}
    env = dict(env)
    if out & {"SIMD", "RELAXED_SIMD", "EXCEPTIONS", "TAIL_CALLS", "FUNCTION_REFERENCES", "GC", "MEMORIES"}:
        env["MISSING"] = "1"
    what = "%s seed %d" % (name, s)
    for i, one in enumerate(judged):
        check(job, "%s, %s" % (what, "wasmtime" if one.suffix == ".wt" else "V8"), *call(program + ["smith", one], env), [one])
    if "PAUSE" not in out:
        check(job, what + ", in slices", *call(program + ["smith", judged[0]], dict(env, PAUSE="1")), [judged[0]])
        # The program says how many modules it ran, and that can be none: many import something.
        code, said = call(program + ["beside", judged[0]], env)
        if code or not said.startswith("0 modules"):
            check(job, what + ", beside", code, said, [judged[0]])
    check(job, what + ", more", *call(program + ["more", text], env), [text])


def interpreted(number, way, ticks):
    job = "%d %s [%s]" % (number, way, ticks.replace("WASM_", ""))
    out = {x[8:] for x in ticks.split(";") if x.startswith("WASM_NO_")}
    at = folder / ("job%d" % number)
    at.mkdir()
    a, b, gone = programs(way, ticks, job)
    s = seed * 1000000 + number * 100
    for i, (name, maker) in enumerate(MAKERS.items()):
        if a and (not maker[4] or "WASM_" + maker[4] in ticks):
            text, judged = make(name, maker[3], s + i, at)
            attack(job, a, ticks, name, s + i, at, {}, text, judged)
    for i, (file, parts, needs) in enumerate(RANDOM):
        if b and not out & set(needs.split()) and ("+ATOMICS" not in needs or "WASM_ATOMICS" in ticks):
            text = at / ("random%d.txt" % i)
            code, said = call(["node", "--experimental-wasm-exnref", project / "test/Random" / file, s + 50 + i, 20 if "operations" in parts else 400, parts], out=text)
            if code:
                raise RuntimeError(said[:400])
            what = "%s [%s] seed %d" % (file, parts, s + 50 + i)
            check(job, what, *call(b + [text]), [text])
            if "PAUSE" not in out:
                check(job, what + ", in slices", *call(b + [text], {"SLICES": "1"}), [text])
    for one in gone:
        if one and one.exists():
            shutil.rmtree(one)
    shutil.rmtree(at)


def compiled(number, way, ticks):
    """way: whole or half, then net, -O3 or -Os."""
    job = "%d %s [%s]" % (number, way, ticks.replace("WASM_", ""))
    out = {x[8:] for x in ticks.split(";") if x.startswith("WASM_NO_")}
    at = folder / ("job%d" % number)
    (at / "modules").mkdir(parents=True)
    s = seed * 1000000 + number * 100
    part, how = way.split()
    made = {}
    # What a build lacks cannot become C#.
    fit = [n for n in MAKERS if not MAKERS[n][4] and (n == "plain" or not out & {"SIMD", "RELAXED_SIMD", "EXCEPTIONS", "TAIL_CALLS", "FUNCTION_REFERENCES", "GC", "MEMORIES"})]
    fit += [n for n in MAKERS if MAKERS[n][4] and "WASM_" + MAKERS[n][4] in ticks]
    for i, name in enumerate(fit):
        made[name] = make(name, {"casts": 6, "refs": 12, "loops": 8, "proposals": 8, "atomics": 8}.get(name, 30), s + i, at)
        for j, line in enumerate(open(made[name][0])):
            (at / "modules" / ("%s%04d.wasm" % (name, j))).write_bytes(base64.b64decode(line.split("\t")[0]))
    env = {"TICKS": ticks.replace("WASM_COMPILED;", ""), "HOW": "net" if how == "net" else "il2cpp", "OPT": how if how != "net" else "-O3"}
    if part == "half":
        env["HALF"] = str(number)
    a = build([here / "tocsharp.sh", at / "modules"], env, job, "C#")
    if a:
        for i, name in enumerate(fit):
            attack(job, ["dotnet", a / "attack.dll"] if how == "net" else [a / "app"], ticks, name, s + i, at, {}, *made[name])
        shutil.rmtree(a)
    shutil.rmtree(at)


def jobs():
    """Each set of ticks in each way, the ways mixed so that a run that ends early has some of all."""
    all_ = sets()
    ways = ["net", "il2cpp -O3", "il2cpp -Os"]
    # Compiled code needs the parts of its modules, and has its own define already.
    whole = [t for t in all_ if "WASM_COMPILED" not in t and len(t.split(";")) < 5]
    parts = [p + " " + h for p in ("whole", "half") for h in ("net", "-O3", "-Os")]
    number = 0
    for turn in range(1000000):
        for i, ticks in enumerate(all_):
            number += 1
            yield interpreted, number, ways[(i + turn) % 3], ticks
            if i % 2 == 0:
                number += 1
                k = turn * len(all_) + i
                yield compiled, number, parts[k // 2 % 6], whole[(k // 2 + k // 12) % len(whole)]


def total():
    sums, wrong, done = collections.defaultdict(lambda: [0, 0, 0, 0]), 0, set()
    for line in open(results):
        r = json.loads(line)
        done.add(r["job"])
        wrong += r.get("wrong", 0)
        if "modules" in r:
            way = " ".join(r["job"].split(" [")[0].split()[1:])
            for key in (way + (", in slices" if "in slices" in r["what"] else ", beside" if ", beside" in r["what"] else ", more" if ", more" in r["what"] else ""), "maker " + re.sub(r" seed.*", "", r["what"])):
                sums[key][0] += 1
                sums[key][1] += r["modules"]
                sums[key][2] += r["checked"]
                sums[key][3] += r["lacks"]
    for key, (runs, modules, checked, lacks) in sorted(sums.items()):
        print("%-60s %6d runs %10d modules %12d checked, %8d refused by a build without the part" % (key, runs, modules, checked, lacks))
    print("%d jobs, %d WRONG, %d minutes; %s" % (len(done), wrong, (time.time() - begun) / 60, folder))
    return wrong


def main():
    if minutes == 0:
        sys.exit(1 if total() else 0)
    call(["cargo", "build", "-q", "--release", "--manifest-path", here / "smith/Cargo.toml"], {"CARGO_TARGET_DIR": str(work / "smith-target")})
    call(["cargo", "build", "-q", "--release", "--manifest-path", here / "referee/Cargo.toml"], {"CARGO_TARGET_DIR": str(work / "referee-target")})
    # A job that was cut off begins again, so what it said before does not count.
    before = [json.loads(x) for x in open(results)] if results.exists() else []
    done = {int(x["job"].split()[0]) for x in before if x["what"] in ("done", "the job itself")}
    results.write_text("".join(json.dumps(x) + "\n" for x in before if int(x["job"].split()[0]) in done))
    queue = (j for j in jobs() if j[1] not in done)

    def worker():
        while time.time() - begun < minutes * 60:
            with lock:
                run, number, way, ticks = next(queue)
            began = time.time()
            if (folder / ("job%d" % number)).exists():
                shutil.rmtree(folder / ("job%d" % number))
            try:
                run(number, way, ticks)
                note(job="%d %s [%s]" % (number, way, ticks.replace("WASM_", "")), what="done", seconds=round(time.time() - began))
            except Exception as e:
                note(job="%d %s [%s]" % (number, way, ticks.replace("WASM_", "")), what="the job itself", wrong=1, said=repr(e)[:600])

    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        for f in [pool.submit(worker) for _ in range(4)]:
            f.result()
    sys.exit(1 if total() else 0)


main()
