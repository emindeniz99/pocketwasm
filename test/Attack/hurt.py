#!/usr/bin/env python3
"""hurt.py [COUNT] [SEED]: COUNT damaged modules, ten million without a number, with the validator, in four processes: each has to end in a WasmTrap or a result, within two seconds. Damaged are new modules of every maker of endure.py.
Half of them are damaged and run inside of the program of test/Safety on .NET, three tenths as il2cpp makes it with -O3 and -Os. The last fifth has more damage in the code, a neighbour in the same store that must stay as it is, and the verdict of the validator against that of wasm-tools.
"""
import concurrent.futures
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
project = here.parent.parent
count, seed = int(sys.argv[1]) if len(sys.argv) > 1 else 10000000, int(sys.argv[2]) if len(sys.argv) > 2 else 1
work = Path(subprocess.run(["bash", "-c", '. "$0/common.sh"; echo "$work"', here], check=True, capture_output=True, text=True).stdout.strip())
folder = Path(tempfile.mkdtemp(prefix="hurt.", dir=work))
smith = Path(os.environ.get("SMITH", work / "smith-target/release/smith"))
ticks = "WASM_SIGNATURES;WASM_PROPOSALS;WASM_ATOMICS"


def run(*arguments, out=None, **env):
    with open(out, "w") if out else tempfile.TemporaryFile("w+") as f:
        code = subprocess.run([str(x) for x in arguments], env=dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", TICKS=ticks, **env), stdout=f, stderr=None if out else subprocess.STDOUT, cwd=here).returncode
        if out:
            if code:
                raise RuntimeError(str(arguments))
            return None
        f.seek(0)
        return code, f.read()


def programs():
    made = {}
    il2cpp = """set -euo pipefail; . "$0/bench/common.sh"; dll="$(mktemp -d "$BENCH/build/dll.XXXX")"; library "$dll" "$TICKS"
{ echo "-define:$TICKS"; sources "$0/test/Safety"; } > "$dll/safety.rsp"; il2cpp hurt-safety "$dll" "@$dll/safety.rsp" Experimental"""
    def last(what, r):
        if r[0]:
            sys.exit(what + r[1][-1000:])
        return Path(r[1].split("\n")[-2])
    with concurrent.futures.ThreadPoolExecutor(5) as pool:
        net = pool.submit(run, "dotnet", "build", project / "test/Safety", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", '-p:Ticks="%s"' % ticks, "-o", folder / "safety")
        waits = {"safety -O3": pool.submit(run, "bash", "-c", il2cpp, project, OPT="-O3"), "safety -Os": pool.submit(run, "bash", "-c", il2cpp, project, OPT="-Os"),
                 "attack -O3": pool.submit(run, here / "il2cpp.sh", OPT="-O3"), "attack .NET": pool.submit(run, here / "build.sh")}
        if net.result()[0]:
            sys.exit(net.result()[1][-1000:])
        made["safety .NET"] = ["dotnet", folder / "safety/safety.dll"]
        for name, one in waits.items():
            a = last(name, one.result())
            made[name] = ["dotnet", a / "attack.dll"] if ".NET" in name else [a / "app"]
    return made


def modules(n, at):
    """Some modules of every maker, one line each with the module in the first column."""
    s = seed * 1000000 + n * 10
    parts = [(smith, s, 60), (smith, s + 1, 60, "objects"), (smith, s + 2, 60, "memories"), (smith, s + 3, 60, "every"), (sys.executable, here / "casts.py", 5, s, at), (sys.executable, here / "refs.py", 10, s, at), (sys.executable, here / "loops.py", 10, s, at), (sys.executable, here / "loops.py", 10, s + 1, at, "proposals"), (sys.executable, here / "loops.py", 10, s + 2, at, "atomics")]
    lines = []
    for i, one in enumerate(parts):
        run(*one, out=at / "part")
        lines += [x.split("\t")[0].strip() for x in open(at / "part")]
    for file, letter, p in (("make.js", "M", "simd tail exceptions memories"), ("objects.js", "G", "simd exceptions")):
        run("node", "--experimental-wasm-exnref", project / "test/Random" / file, s, 40, p, out=at / "part")
        lines += [x.split("\t")[2].strip() for x in open(at / "part") if x[0] == letter]
    return lines


def job(n, made):
    at = folder / str(n)
    at.mkdir()
    lines = modules(n, at)
    k = n % 10
    if k < 8:
        name, size = "safety .NET" if k < 5 else "safety -O3" if k < 7 else "safety -Os", 50000
        (at / "in").write_text("".join("M\t\t%s\n" % x for x in lines))
        code, said = run(*made[name], "damage", seed * 100000 + n, size, at / "in")
        good = code == 0 and "WRONG" not in said and "\n%d tests, 0 wrong" % size in said
        numbers = re.search(r"(\d+) refused, (\d+) calls returned, (\d+) trapped; the slowest took (\d+) ms", said)
    else:
        name, size = "attack .NET" if k == 8 else "attack -O3", 50000
        (at / "in").write_text("".join(x + "\n" for x in lines))
        numbers, good, all_ = None, True, [0, 0, 0, 0]
        # In parts, because each writes a file of some 100 MB.
        said = ""
        for part in range(5):
            run("node", "--experimental-wasm-exnref", here / "damage.mjs", seed * 1000000 + n * 10 + part, size // 5, at / "in", out=at / "hurt")
            run(smith, "verdict", at / "hurt", out=at / "judged")
            code, text = run(*made[name], "damage", at / "judged")
            r = re.search(r"(\d+) damaged modules, (\d+) taken, (\d+) calls, (\d+) use parts that only V8 has, 0 wrong, the slowest took (\d+) ms", text)
            appeals = (at / "judged.appeals").read_text()
            # wasm-tools has only the proposals that the core has, so a part that the core lacks is a fault too.
            appeals += "".join("0\t" + x + "\n" for x in (at / "judged.parts").read_text().splitlines())
            # Every engine has limits of its own, such as for array.new_fixed with 2^31 elements in code that nothing reaches.
            appeals = "".join(x + "\n" for x in appeals.splitlines() if not re.search(r"\t(too much work to check|more than [^\t]*)$", x))
            good = good and code == 0 and r is not None and not appeals
            said += text + appeals
            if r:
                all_ = [all_[0] + int(r[1]) - int(r[2]), all_[1] + int(r[2]), all_[2] + int(r[3]), max(all_[3], int(r[5]))]
        numbers = [0, *all_]
    if good:
        shutil.rmtree(at)
    else:
        (at / "said").write_text(said)
    line = "%s %d %s %s" % ("right" if good else "WRONG", size, name, " ".join(str(numbers[i]) for i in (1, 2, 3, 4)) if numbers else "?")
    with open(folder / "results", "a") as f:
        f.write(line + "\n")
    if not good:
        print("WRONG", at, said[:1500], flush=True)
    return name, size, good, [int(numbers[i]) for i in (1, 2, 3, 4)] if numbers else None


def main():
    made, sums, wrong = programs(), {}, 0
    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        for name, size, good, n in pool.map(lambda x: job(x, made), range(-(-count // 50000))):
            wrong += not good
            if n:
                a = sums.setdefault(name, [0, 0, 0, 0, 0])
                sums[name] = [a[0] + size, a[1] + n[0], a[2] + n[1], a[3] + n[2], max(a[4], n[3])]
    for name, (size, refused, returned, trapped, slowest) in sorted(sums.items()):
        print("%-12s %9d damaged modules: %9d refused, %9d %s, %9d %s; the slowest took %d ms" % (name, size, refused, returned, "calls returned" if "safety" in name else "taken", trapped, "trapped" if "safety" in name else "calls", slowest))
    print("%d damaged modules, %d jobs WRONG; %s" % (sum(x[0] for x in sums.values()), wrong, folder))
    sys.exit(1 if wrong else 0)


main()
