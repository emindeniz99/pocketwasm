#!/usr/bin/env python3
"""every_change.py [COUNT]: plants each small change of three files of the host of events and says whether test/AttackBlocks and the host's own test notice it. COUNT: only so many, spread over all.

Writes a line for each into every-change.jsonl in the cache, and goes on there the next time. Some ten a minute with 4 cores. For another pair of tests change FILES, SECOND and the modules.
Each run has a folder of its own: the demo game saves where it stands, and two at a time in one folder disturb each other.
"""
from concurrent.futures import ThreadPoolExecutor
import json
import os
from pathlib import Path
import queue
import re
import shutil
import subprocess
import sys

project = Path(__file__).resolve().parents[3]
cache = Path(os.environ.get("TESTS", Path.home() / ".cache/csharp-wasm-core-tests")) / "every-change"
SAMPLES, HOST, SECOND = "samples/scripts", "samples/scripts/host", "test/AttackBlocks"
FILES = ["EventBlocks.cs", "EventViews.cs", "EventHost.cs"]
COPIED = ["src/WasmCore", "tools/scripts/csharp", HOST, "test/AttackAround", SECOND, "test/Safety", "unity/Components"]
SWAPS = [("<=", "<"), (">=", ">"), (" < ", " <= "), (" > ", " >= "), ("==", "!="), ("!=", "=="), (" + ", " - "), (" - ", " + "), (" && ", " || "), (" || ", " && "), ("true", "false"), ("false", "true"), ("++", "--")]
env = {**os.environ, "MSBUILDDISABLENODEREUSE": "1", "UseSharedCompilation": "false", "NODE_NO_WARNINGS": "1"}


def changes(file):
    text = (project / HOST / file).read_text(encoding="utf-8")
    for number, line in enumerate(re.finditer(r"[^\n]*\n", text), 1):
        code, at = line[0].split("//")[0], line.start()
        if code.strip().startswith(("#", "using", "*", "/*")):
            continue
        found = [(at + m.start(), a, b) for a, b in SWAPS for m in re.finditer(re.escape(a), code)]
        found += [(at + m.start(), m[0], str(int(m[0]) + 1)) for m in re.finditer(r"(?<![\w.\"])\d+(?![\w.\"])", code)]
        if re.fullmatch(r"\s*[^{}]*;\s*", code) and not re.match(r"\s*(int|long|return|break|goto|var|bool|public|internal|readonly|private|const)\b", code):
            found.append((at + len(code) - len(code.lstrip()), code.strip(), ";"))
        question = re.match(r"\s*(?:else )?if \((.*)\)\s*$", code)
        if question:
            found += [(at + question.start(1), question[1], word) for word in ("true", "false")]
        for place, old, new in found:
            yield "%s:%d:%d %s -> %s" % (file, number, place, old[:70], new), file, text, text[:place] + new + text[place + len(old):]


def modules(folder):
    folder.mkdir(parents=True)
    build, own = ["node", project / "tools/scripts/build.mjs"], ["--game", project / SAMPLES / "game.d.ts"]
    for f in [*(project / HOST).glob("*.ts"), *(project / SAMPLES / "templates").glob("*.ts"), project / SECOND / "hostile.ts"]:
        subprocess.run([*build, f, *own, "-o", folder / (f.stem + ".wasm")], check=True, stdout=subprocess.DEVNULL, env=env)
    for f in (project / SAMPLES / "templates").glob("*.schema.json"):
        shutil.copy(f, folder)
    settings = json.loads((folder / "race.schema.json").read_text(encoding="utf-8"))["properties"]
    (folder / "race.json").write_text(json.dumps({k: v.get("default") for k, v in settings.items()}), encoding="utf-8")
    read = 'import(process.argv[1] + "/rules.mjs").then(async r => { const fs = await import("node:fs"); fs.writeFileSync(process.argv[2], JSON.stringify(r.read(fs.readFileSync(process.argv[1] + "/" + r.from, "utf8")))) })'
    subprocess.run(["node", "-e", read, project / SAMPLES, folder / "rules.json"], check=True, env=env)
    subprocess.run(["node", project / SECOND / "alike.mjs", project / SAMPLES / "preview.mjs", project / SAMPLES / "rules.mjs", project / HOST / "EventHost.cs", folder / "alike.txt", "1"], check=True, env=env)


def look(copy, source, program, *arguments):
    """What a test says of the change in this copy: None when it does not compile."""
    out = copy / ("out-" + program)
    made = subprocess.run(["dotnet", "build", copy / source, "-c", "Release", "-v", "q", "-nologo", "-clp:NoSummary", "-p:Core=%s" % copy, "-o", out], capture_output=True, text=True, env={**env, "WASM_OBJ": str(copy / "obj")})
    if made.returncode:
        return None
    shutil.rmtree(copy / "run", ignore_errors=True)
    (copy / "run").mkdir()
    try:
        r = subprocess.run(["dotnet", out / (program + ".dll"), *arguments], cwd=copy / "run", capture_output=True, text=True, timeout=120)
    except subprocess.TimeoutExpired:
        return ["too long"]
    return [x[:140] for x in r.stdout.split("\n") if x.startswith("WRONG")] or (["ends: " + r.stderr[:140]] if r.returncode else [])


def main():
    all = [("nothing", FILES[0], *[(project / HOST / FILES[0]).read_text(encoding="utf-8")] * 2), *(x for f in FILES for x in changes(f))]
    if len(sys.argv) > 1:
        all = all[::max(1, len(all) // int(sys.argv[1]))]
    ready, results = cache / "modules", cache.parent / "every-change.jsonl"
    shutil.rmtree(cache, ignore_errors=True)
    modules(ready)
    copies = queue.Queue()
    for i in range(os.cpu_count()):
        copy = cache / str(i)
        for one in COPIED:
            shutil.copytree(project / one, copy / one, ignore=shutil.ignore_patterns("obj", "bin"))
        shutil.copy(project / "Directory.Build.props", copy)
        copies.put(copy)
    have = {json.loads(x)["change"] for x in results.read_text().splitlines()} if results.exists() else set()

    def one(change):
        name, file, right, wrong = change
        copy = copies.get()
        try:
            (copy / HOST / file).write_text(wrong, encoding="utf-8")
            r = {"change": name, "host": look(copy, HOST, "host", ready)}
            if r["host"] is not None:
                r["second"] = look(copy, SECOND, "blocks", ready, project / SECOND / "known.txt")
            with open(results, "a") as to:
                to.write(json.dumps(r) + "\n")
            print("%-14s %s" % ("no C#" if r["host"] is None or r["second"] is None else " ".join(k for k in ("host", "second") if r[k]) or "nobody", name), flush=True)
        finally:
            # With the time of now, or MSBuild keeps the wrong one.
            (copy / HOST / file).write_text(right, encoding="utf-8")
            copies.put(copy)

    with ThreadPoolExecutor(os.cpu_count()) as pool:
        list(pool.map(one, (x for x in all if x[0] not in have)))


if __name__ == "__main__":
    main()
