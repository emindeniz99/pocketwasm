#!/usr/bin/env python3
"""java.py DOOR [-name TEXT]: plants the mistakes of faults-java.txt, or those whose name has TEXT, in copies of samples/server/java and looks whether Hostile.java or the cases notice them. Ends with 1 when one gets through.

DOOR is the folder that GAME=tools/server/Door.cs tools/server/build.sh made. ASK and NET, two folders of tools/server/test/net.mjs: java.mjs leaves them when KEEP names a folder. Needs Maven and a JDK. Half a minute for each. plant.py does the same for the core.
"""
import filecmp
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

project = Path(__file__).resolve().parent.parent.parent
sample, tests = project / "samples/server/java", project / "tools/server/test/java"
door, kept = Path(sys.argv[1]).resolve(), Path(os.environ["KEEP"])
only = sys.argv[sys.argv.index("-name") + 1] if "-name" in sys.argv else ""
through = 0


def notices(folder, source):
    made = folder / "classes"
    shutil.rmtree(made, ignore_errors=True)
    subprocess.run(["javac", "-encoding", "UTF-8", "-cp", folder / "lib/*", "-d", made, *source.glob("*.java"), *tests.rglob("*.java")], check=True)
    shutil.copy(door / "engine.wasm", made)
    java = ["java", "-Xmx900m", "-Dfirst=true", "-cp", "%s:%s/lib/*" % (made, folder)]
    for program in (["Hostile"], ["pocketwasm.Cases", kept / "ask", folder / "to", "1", "door"]):
        (folder / "to").mkdir(exist_ok=True)
        try:
            r = subprocess.run([*java, *program], capture_output=True, text=True, timeout=900)
        except subprocess.TimeoutExpired:
            return "no end"
        if r.returncode:
            return ((r.stdout + "\n" + r.stderr).strip().split("\n") or ["?"])[0][:150]
    return next(("other bytes: " + one.name for one in sorted((kept / "net").glob("*.json")) if not filecmp.cmp(one, folder / "to" / one.name, False)), None)


with tempfile.TemporaryDirectory() as temp:
    folder = Path(temp)
    subprocess.run(["mvn", "-q", "-B", "-f", sample / "pom.xml", "dependency:copy-dependencies", "-DoutputDirectory=%s" % (folder / "lib")], check=True, cwd=sample)
    clean = notices(folder, sample / "src/main/java/pocketwasm")
    if clean:
        sys.exit("without a mistake the tests fail already: " + clean)
    for block in (project / "test/Faults/faults-java.txt").read_text(encoding="utf-8").split("\n\n")[1:]:
        name, file, old, new = (block.strip("\n") + "\n").split("\n")[:4]
        if not re.search(only, name):
            continue
        source = folder / "source"
        shutil.rmtree(source, ignore_errors=True)
        shutil.copytree(sample / "src/main/java/pocketwasm", source)
        text = (source / file).read_text(encoding="utf-8")
        if text.count(old[2:]) != 1:
            sys.exit("%s: the text is there %d times" % (name, text.count(old[2:])))
        text = text.replace(old[2:], new[2:]).replace("static final Members NONE", "static final Map<Members, Object> FIRST = new java.util.concurrent.ConcurrentHashMap<>();\n    static final Members NONE").replace("FIRST.compute", "Members.FIRST.compute")
        (source / file).write_text(text, encoding="utf-8")
        seen = notices(folder, source)
        through += not seen
        print("%s %s: %s" % ("noticed" if seen else "GOT THROUGH", name, seen), flush=True)
print("%d got through" % through)
sys.exit(through > 0)
