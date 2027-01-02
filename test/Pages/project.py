#!/usr/bin/env python3
"""project.py FOLDER [WORD]: a new project of Unity, for each first page and each sample. FOLDER: with the staged package in Packages and what the pages wrote and built in Assets, as "pages.py unity" makes it. WORD: only what has it in its name. One minute.

It begins with the parts that the package gives a new project, or with Full, and gets the ticks that the text of the page names, and nothing else: "tick *Name*" in the part of the page that is played, or in the line of the sample in unity/README.md. So a page that forgets one is wrong, and so is a tick that does not bring what the page needs. project/Project.cs plays it, as in the editor and as in a build.
"""
from concurrent.futures import ThreadPoolExecutor
import glob
import os
import re
import shutil
import subprocess
import sys

here = os.path.dirname(os.path.abspath(__file__))
root = os.path.dirname(os.path.dirname(here))
# What is played: the symbol for Project.cs, the page, where the part of it begins and ends, and the names for Project.cs.
PAGES = [
    ("FIRST_SCRIPT", "unity/first-script.md", "# Your first script", "## Go on", ["first-script js", "first-script ts", "first-script lua", "first-script py"]),
    ("FIRST_PLUGIN", "unity/first-plugin.md", "# Your first plugin", "## One class", ["first-plugin c", "first-plugin rust"]),
    ("ONE_CLASS", "unity/first-plugin.md", "## One class", "## When something", ["one-class"]),
    ("SERVER", "unity/server.md", "# Modules from", "## A version", ["server"]),
    ("READY", "unity/settings.md", "### What your game needs", "### Plugins that ask", ["ready"]),
    ("FILES", "unity/settings.md", "## Files of a program", "## Other ticks", ["files"]),
]
SAMPLES = ["Orbit", "Offer", "Event", "Wasi", "JavaScript"]


def between(text, first, last):
    at = text.index(first)
    return text[at:text.index(last, at + 1)]


def play(folder, word=""):
    """A list of (what, None or what is wrong)."""
    folder = os.path.abspath(folder)
    package = os.path.join(folder, "Packages/com.emindeniz99.pocketwasm")
    work = os.path.join(os.path.dirname(folder), "project")
    os.makedirs(work)
    env = {**os.environ, "DOTNET_NOLOGO": "1", "DOTNET_CLI_TELEMETRY_OPTOUT": "1"}
    result = []

    def run(command, **more):
        return subprocess.run(command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, env=env, cwd=root, **more)

    def text(page):
        return open(os.path.join(root, page), encoding="utf-8").read()

    # What the page of the first script makes of its script for a server. The component takes a text, so it runs as one.
    shutil.copy(os.path.join(folder, "shop.js"), os.path.join(folder, "Assets/shop.js.txt"))
    # The programs that the page of settings speaks of, and the engine that who wants Python builds.
    assets = os.path.join(folder, "Assets")
    rust = ["rustc", "-C", "opt-level=s", "-C", "strip=symbols", "--target", "wasm32-wasip1", "-o"]
    for command in (
        rust + [f"{assets}/scores.wasm", "samples/files/scores.rs"],
        rust + [f"{work}/plain.wasm", "test/Pages/later.rs"],
        ["plugins/languages/alone/build.sh", f"{work}/alone"],
        ["node", f"{work}/alone/alone.mjs", f"{work}/plain.wasm", f"{assets}/program.wasm"],
        ["test/Guests/python.sh", assets],
    ):
        r = run(command)
        if r.returncode:
            return [(" ".join(command)[:120], r.stdout[-1500:])]

    # What there is to play: its symbol, its ticks, its C#, its names.
    entries = [("PACKAGE", (), [], ["package"])]
    for symbol, page, first, last, names in PAGES:
        part = between(text(page), first, last)
        own = [os.path.join(folder, x) for x in re.findall(r"^```csharp (\S+)$", part, re.M)]
        if not own:
            result.append((f"{page}: {first}", "no C# to play"))
        entries.append((symbol, tuple(re.findall(r"\btick \*([^*]+)\*", part)), own, names))
    for name in SAMPLES:
        line = re.search(rf"^- \*\*{name}\*\*: .*$", text("unity/README.md"), re.M)[0]
        own = [x for x in glob.glob(f"{package}/Samples~/{name}/**/*.cs", recursive=True) if not x.endswith("/Checks.cs")]
        entries.append(("JAVASCRIPT" if name == "JavaScript" else "SAMPLES", tuple(re.findall(r"\btick \*([^*]+)\*", line)), own, [name]))
    if not os.path.exists(f"{assets}/python.wasm"):
        print("NOT TRIED: Python in a new project, WITH_PYTHON=1 builds the engine")
        entries = [(s, t, own, [n for n in names if n != "first-script py"]) for s, t, own, names in entries]
    if word:
        entries = [(s, t, own, [n for n in names if word in n]) for s, t, own, names in entries]
    entries = [e for e in entries if e[3]]

    def build(out, editor, ticks, parts, own):
        """Unity compiles all C# of a project together."""
        os.makedirs(f"{out}/own")
        for x in own:
            shutil.copy(x, f"{out}/own/")
        r = run(["dotnet", "build", "test/Pages/project", "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", f"-p:Package={package}", f"-p:Own={out}/own", f"-p:Editor={editor}",
                 "-p:Ticks=" + ticks.replace(";", "%3B"), "-p:Parts=" + "%3B".join(sorted(parts)), f"-p:BaseIntermediateOutputPath={out}/obj/", "-o", f"{out}/bin"])
        return None if r.returncode == 0 else "\n".join(sorted(set(re.findall(r"[^/\n]*: error .*?(?= \[|$)", r.stdout, re.M)))[:8]) or r.stdout[-1500:]

    # Nothing was ticked when Unity compiled the package for the first time.
    problem = build(f"{work}/settings", "true", "", (), [])
    if problem:
        return [("the package in a new project", problem)]
    sets = sorted({t for _, t, _, _ in entries})
    asked = [(kind, t) for kind in ("new", "full") for t in sets]
    os.makedirs(f"{work}/settings/run")
    r = subprocess.run(["dotnet", f"{work}/settings/bin/project.dll", "ticks"], input="".join("|".join((kind,) + t) + "\n" for kind, t in asked), stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, env=env, cwd=f"{work}/settings/run")
    if r.returncode or len(r.stdout.split("\n")) != len(asked) + 1:
        return [("the page of settings", r.stdout[-1500:])]
    defines = dict(zip(asked, r.stdout.split("\n")))

    def one(kind, ticks, editor):
        mine = [e for e in entries if e[1] == ticks]
        where = f"{'a new project' if kind == 'new' else 'a project with Full'}, {'the editor' if editor else 'a build'}, {' and '.join(ticks) or 'no tick'}"
        out = f"{work}/{kind}-{sets.index(ticks)}-{'editor' if editor else 'build'}"
        problem = build(out, "true" if editor else "false", defines[kind, ticks], {e[0] for e in mine}, [x for e in mine for x in e[2]])
        if problem:
            return [(f"{where}: {', '.join(n for e in mine for n in e[3])}", problem)]
        # The samples look into the folder Assets.
        os.makedirs(f"{out}/run/Assets")
        for e in mine:
            for x in glob.glob(f"{package}/Samples~/{e[3][0]}/**/*", recursive=True) if e[0] in ("SAMPLES", "JAVASCRIPT") else []:
                if os.path.isfile(x):
                    shutil.copy(x, f"{out}/run/Assets/")
        try:
            r = subprocess.run(["dotnet", f"{out}/bin/project.dll", "play", folder] + [n for e in mine for n in e[3]], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, env=env, cwd=f"{out}/run", timeout=300)
        except subprocess.TimeoutExpired:
            return [(where, "it does not end")]
        lines = [x for x in r.stdout.split("\n") if x]
        got = [(f"{where}: {x[3:]}", None) if x.startswith("ok ") else (where, x) for x in lines]
        if r.returncode not in (0, 1) or not lines:
            got.append((where, f"ends with {r.returncode}"))
        return got

    with ThreadPoolExecutor(3) as pool:
        for got in pool.map(lambda x: one(*x), [(kind, t, editor) for kind, t in asked for editor in (True, False)]):
            result += got
    return result


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    bad = 0
    all = play(*sys.argv[1:3])
    for what, problem in all:
        bad += problem is not None
        print(f"ok {what}" if problem is None else f"WRONG {what}: {problem}")
    print(f"new projects: {len(all) - bad} right, {bad} wrong")
    sys.exit(1 if bad else 0)
