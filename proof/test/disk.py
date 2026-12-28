#!/usr/bin/env python3
"""disk.py FOLDER [PART...]: the traces that TLC found, and all beside them, with the real C#. FOLDER is what build.sh prints.
STEP: only each so manyth place of the second trouble, 3 without it; 1 is all, some ten minutes.
A program gives rewards or keeps modules while disk.c ends it, takes the battery out, holds a file or fails a call, at each call that there is.
Then it starts again without trouble, and the bag has to have each reward once. APP: another build of the program, such as one of IL2CPP."""

import os
import shutil
import subprocess
import sys
import tempfile
from collections import Counter
from concurrent.futures import ThreadPoolExecutor

out = os.path.abspath(sys.argv[1])
parts = sys.argv[2:] or ["ended", "busy", "fails", "loader", "walk", "share", "race"]
app = os.environ.get("APP", "").split() or ["dotnet", out + "/bin/play.dll"]
step = int(os.environ.get("STEP", "3"))
top = tempfile.mkdtemp(prefix="run.", dir=out)
quiet = {**os.environ, "DOTNET_EnableDiagnostics": "0", "DOTNET_TieredPGO": "0", "DOTNET_TieredCompilation": "1"}


class Phone:
    """One phone, with what is on its disk for certain in a folder of its own."""

    def __init__(self, name, sub="events"):
        self.home = os.path.join(top, name)
        self.files = os.path.join(self.home, sub) if sub else self.home
        self.certain = os.path.join(top, "certain-" + name)
        os.makedirs(self.files)
        os.makedirs(self.certain)

    def run(self, *what, **trouble):
        env = {**quiet, "LD_PRELOAD": out + "/disk.so", "DISK": self.files + "/", "CERTAIN": self.certain + "/"}
        env.update({key: str(n) for key, n in trouble.items() if n})
        r = subprocess.run([*app, *what], env=env, capture_output=True, text=True, cwd=self.home)
        return r.stdout.split("\n")

    def play(self, rewards, **trouble):
        return self.run("play", self.home, out + "/greedy.wasm", rewards, **trouble)

    def bag(self):
        return self.run("bag", self.home)


def lines(prepare, run, kind):
    """The changes or openings that a run makes when nothing goes wrong."""
    phone = Phone("count" + str(len(os.listdir(top))), run[1])
    prepare(phone)
    log = phone.home + "/counts"
    run[0](phone, COUNTS=log)
    return [line for line in open(log) if line.startswith(kind)] if os.path.exists(log) else []


def counted(*what):
    return len(lines(*what))


def judge(phone, told, wanted):
    """What is wrong with the bag: now, and after a start without trouble."""
    said = phone.bag()
    lost = [r for r in told if "has " + r not in said]
    if lost:
        return "the script heard that it is given, and it is gone: " + " ".join(lost)
    phone.play(",".join(wanted))
    said = phone.bag()
    has = Counter(line[4:] for line in said if line.startswith("has "))
    things = sum(int(line[7:]) for line in said if line.startswith("things "))
    if has != Counter(wanted) or things != len(wanted):
        return "wanted " + " ".join(wanted) + ", and the bag has " + (" ".join(sorted(has.elements())) or "nothing") + ", %d things" % things
    if "coins 1000" not in said:
        return "the coins are gone: " + said[0]
    return ""


def true(lines):
    return [line[:-5] for line in lines if line.endswith(" true")]


def ended(n, m):
    # The system ends the app in the first reward, and the battery dies in the next start.
    phone = Phone(f"ended-{n}-{m}")
    told = true(phone.play("chest", END_AT=n)) + true(phone.play("chest,cup", DARK_AT=m))
    return judge(phone, told, ["chest", "cup"])


def busy(n, m):
    # With two files for the bag, and the system ends the app later: a battery that dies would bring the file back that was written over.
    phone = Phone(f"busy-{n}-{m}")
    told = true(phone.play("chest,key")) + true(phone.play("cup,hat", BUSY_AT=n, END_AT=m))
    return judge(phone, told, ["chest", "key", "cup", "hat"])


def fails(n, m):
    phone = Phone(f"fails-{n}-{m}")
    told = true(phone.play("chest")) + true(phone.play("cup,hat,shop/hat" if m % 2 else "cup,shop/hat,hat", FAIL_AT=n, DARK_AT=m))
    return judge(phone, told, ["chest", "cup", "hat", "shop/hat"])


def loader(n, m):
    # A new version whose save is cut off, then an older one from a slow server, then the battery dies.
    phone = Phone(f"loader-{n}-{m}", "")
    phone.run("keep", phone.home, "2")
    kept = 2
    for version, trouble in ((4, {"END_AT": n}), (3, {"DARK_AT": m} if m else {})):
        if "kept %d" % version in phone.run("keep", phone.home, str(version), **trouble):
            kept = max(kept, version)
    if not m:
        # After Keep came back.
        dark(phone)
    said = phone.run("newest", phone.home)[0]
    return "" if said.startswith("newest ") and int(said[7:]) >= kept else f"{kept} was kept, and there is: {said}"


def dark(phone):
    for name in os.listdir(phone.files):
        if os.path.isfile(phone.files + "/" + name):
            os.remove(phone.files + "/" + name)
    for name in os.listdir(phone.certain):
        shutil.copy(phone.certain + "/" + name, phone.files)


def chest(phone):
    phone.play("chest")


def two(phone):
    phone.play("chest,key")


def is_silent(calls):
    """Whether this runtime says nothing when a flush fails: the first reward is given all the same."""
    if os.environ.get("SILENT"):
        return True
    place = next(i for i, line in enumerate(calls, 1) if "flush" in line and "key-demo-2eplayer.1" in line)
    phone = Phone("silent")
    chest(phone)
    return "cup" in true(phone.play("cup,hat,shop/hat", FAIL_AT=place))


wrong = 0
for part in parts:
    if part in ("race", "walk", "share"):
        said = subprocess.run([*app, *(["race", "200000"] if part == "race" else [part, out + "/%s.wasm" % {"walk": "asks", "share": "share"}[part], "1", "20000"])], capture_output=True, text=True)
        print(said.stdout.strip() + said.stderr.strip()[-500:])
        wrong += said.returncode != 0
        continue
    if part == "ended":
        first = counted(lambda p: None, (lambda p, **t: p.play("chest", **t), "events"), "change")
        second = counted(chest, (lambda p, **t: p.play("chest,cup", **t), "events"), "change") + 8
        tries = [(n, m) for n in range(1, first + 1) for m in range(second + 1)]
    elif part == "busy":
        n = counted(two, (lambda p, **t: p.play("cup,hat", **t), "events"), "opening")
        m = counted(two, (lambda p, **t: p.play("cup,hat", **t), "events"), "change")
        tries = [(a, b) for a in range(1, n + 1) for b in range(m + 1)]
    elif part == "fails":
        calls = lines(chest, (lambda p, **t: p.play("cup,hat,shop/hat", **t), "events"), "change")
        m = len(calls)
        # Mono, IL2CPP and .NET 10.0.13 on Linux say nothing when a flush fails, and then no C# can know it.
        silent = [i + 1 for i, line in enumerate(calls) if "flush" in line] if is_silent(calls) else []
        tries = [(a, b) for a in range(1, m + 1) if a not in silent and a + 1 not in silent for b in [0, *range(a + 2, m + 4)]]
        if silent:
            print(f"fails: left out {len(silent)} places where a flush fails, for this runtime does not say so")
    else:
        m = counted(lambda p: p.run("keep", p.home, "2"), (lambda p, **t: p.run("keep", p.home, "4", **t), ""), "change")
        tries = [(a, b) for a in range(1, m + 1) for b in range(m + 3)]
    # Another third for each place of the first trouble, and always the end.
    last = max(b for _, b in tries)
    tries = [(a, b) for a, b in tries if (a + b) % step == 0 or b in (0, last)]
    with ThreadPoolExecutor(os.cpu_count()) as pool:
        bad = [(t, r) for t, r in zip(tries, pool.map(lambda t, f=globals()[part]: f(*t), tries)) if r]
    for t, r in bad[:4]:
        print(f"WRONG {part} {t[0]} {t[1]}: {r}")
    print(f"{part}: {len(tries)} runs, {len(bad)} wrong")
    wrong += len(bad)
shutil.rmtree(top)
sys.exit(1 if wrong else 0)
