#!/usr/bin/env python3
"""run.py [MODEL...]: TLC goes through all states of the models of this folder, twelve minutes with 4 cores that do other things too. MODEL: Saving, Loader, Waiting, Stacks, Shared, Scripts.
Before that it looks whether each step of a model still has its line of C#, in steps.txt.
Each model has to hold as the code is, and the rule that is written here has to break for each fault that is planted, and for each assumption that is taken away. TRACE=1 prints how it breaks.
It needs Java 11 or newer, and downloads TLC (tla2tools.jar, 2.3 MB) by its hash into ~/.cache."""

import hashlib
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
import urllib.request

here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(here, "..", "tools"))
from find_code import find  # noqa: E402

cache = os.path.join(os.environ.get("TESTS", os.path.expanduser("~/.cache/pocketwasm-tests")), "tla")
URL = "https://github.com/tlaplus/tlaplus/releases/download/v1.7.4/tla2tools.jar"
HASH = "936a262061c914694dfd669a543be24573c45d5aa0ff20a8b96b23d01e050e88"


def saving(rewards="One", starts=3, fails=1, busy=1, saves=1, apps=1, names="TRUE", broken=""):
    events = {"One": ["race"], "Two": ["race"], "Events2": ["race", "shop"]}[rewards]
    return {"Files": ["bag", *events], "Apps": range(1, apps + 1), "Rewards": "<- " + rewards, "MaxStarts": starts, "MaxFails": fails, "MaxBusy": busy, "MaxSaves": saves, "NamesLast": names, "Broken": broken}


def loader(apps=1, keeps=3, fails=1, starts=3, names="TRUE", broken=""):
    return {"Files": ["module"], "Apps": range(1, apps + 1), "Versions": [1, 2, 3], "MaxStarts": starts, "MaxKeeps": keeps, "MaxFails": fails, "MaxBusy": 1, "NamesLast": names, "Broken": broken}


def waiting(calls=3, questions=1, threads=2, order="FALSE", broken=""):
    return {"Calls": range(1, calls + 1), "Questions": questions, "Threads": range(1, threads + 1), "AnyOrder": order, "Broken": broken}


def stacks(tasks=3, numbers=2, questions=1, broken=""):
    return {"Tasks": tasks, "Numbers": numbers, "Questions": questions, "Broken": broken}



def shared(calls=3, questions=1, yields=1, order="FALSE", broken=""):
    return {"Calls": calls, "Questions": questions, "Yields": yields, "AnyOrder": order, "Broken": broken}


def scripts(questions=2, things=1, places=1, starts=2, broken=""):
    return {"Questions": questions, "Things": range(1, things + 1), "Places": range(1, places + 1), "MaxStarts": starts, "Broken": broken}


# Of each model: what has to hold, then (the numbers, what breaks or None, the least number of states: a model that stands still proves nothing).
MODELS = {
    "Saving": (
        ["NeverTwice", "NothingLost", "WordKept", "AllThere"],
        [],
        [
            (saving("Events2"), None, 200000),
            (saving("Two", starts=4, fails=2), None, 200000),
            (saving(apps=2), None, 5000),
            # faults that were in the code
            (saving("Two", busy=0, saves=0, broken="noted too early"), "NothingLost", 0),
            (saving(broken="known in memory"), "NothingLost", 0),
            (saving(broken="read and not flushed"), "NothingLost", 0),
            (saving(broken="empty bag"), "AllThere", 0),
            (saving(broken="gap"), "NothingLost", 0),
            (saving(broken="blind"), "WordKept", 0),
            (saving("Events2", broken="same number"), "NothingLost", 0),
            (saving(apps=2, busy=0, broken="no lock"), "AllThere", 0),
            # faults that were planted
            (saving(broken="closed at once"), "NothingLost", 0),
            (saving(broken="no names"), "NeverTwice", 0),
            (saving(broken="no flush"), "WordKept", 0),
            (saving(broken="over the good one"), "WordKept", 0),
            # assumptions
            (saving(names="FALSE"), "WordKept", 0),
            (saving(broken="a flush fails and nobody says so"), "NothingLost", 0),
        ],
    ),
    "Loader": (
        ["OnlyGood", "KeptStays", "NeverOlder"],
        ["TwoStay"],
        [
            (loader(keeps=5, fails=2), None, 400000),
            (loader(apps=2, keeps=4), None, 400000),
            # a fault that was in the code: one that reads, and two that write meanwhile, or one that does it twice
            (loader(apps=2, keeps=4, fails=0, starts=2, broken="one look"), "NeverOlder", 0),
            # faults that were planted
            (loader(apps=2, keeps=4, fails=0, broken="one look, the other way"), "NeverOlder", 0),
            (loader(broken="uncertain"), "KeptStays", 0),
            (loader(broken="blind"), "KeptStays", 0),
            (loader(apps=2, broken="no lock"), "KeptStays", 0),
            (loader(broken="over a newer one"), "KeptStays", 0),
            (loader(broken="any mark"), "OnlyGood", 0),
            (loader(broken="takes all"), "KeptStays", 0),
            (loader(broken="no flush"), "KeptStays", 0),
            (loader(broken="one only"), "TwoStay", 0),
            (loader(broken="once more"), "TwoStay", 0),
            (loader(names="FALSE"), "KeptStays", 0),
        ],
    ),
    "Waiting": (
        ["RightAnswer", "OneCounts", "OneInside", "PlainMay", "Lists"],
        [],
        [
            (waiting(questions=2, threads=1), None, 200000),
            (waiting(questions=2, threads=1, order="TRUE"), None, 1000000),
            (waiting(threads=1), "live", 8000),
            (waiting(calls=2, threads=1, order="TRUE"), "live", 1000),
            (waiting(broken="a race"), "OneCounts", 0),
            (waiting(broken="any turn"), "PlainMay", 0),
            (waiting(broken="a gap in the pile"), "Lists", 0),
            (waiting(order="TRUE", broken="a wrong place"), "Lists", 0),
            (waiting(broken="an answer goes in at once"), "RightAnswer", 0),
            (waiting(broken="no look"), "OneCounts", 0),
        ],
    ),
    "Stacks": (
        ["RightAnswer", "OnceOpen", "NoneGone", "NoneHalf", "NeverStuck"],
        [],
        [
            (stacks(questions=2), None, 400000),
            (stacks(tasks=4, numbers=3), None, 400000),
            (stacks(), "live", 10000),
            (stacks(broken="does not look"), "RightAnswer", 0),
            (stacks(broken="by the number"), "RightAnswer", 0),
            (stacks(broken="open ones stay"), "RightAnswer", 0),
            (stacks(broken="waits for nobody"), "NeverStuck", 0),
        ],
    ),
    "Shared": (
        ["RightAnswer", "SeesTheEnd", "NoneSpins", "OthersStay", "NeverStuck"],
        [],
        [
            (shared(), None, 1000),
            (shared(order="TRUE"), None, 1000),
            (shared(calls=2, questions=2, yields=2), None, 1000),
            (shared(calls=2, questions=2, yields=2, order="TRUE"), None, 1000),
            (shared(calls=2), "live", 100),
            (shared(calls=2, order="TRUE"), "live", 100),
            (shared(yields=0, order="TRUE"), "live", 1000),
            (shared(broken="Turns is not looked at"), "SeesTheEnd", 0),
            (shared(order="TRUE", broken="a look counts"), "NoneSpins", 0),
            (shared(broken="a trap ends all tasks"), "OthersStay", 0),
            (shared(broken="the first answer"), "RightAnswer", 0),
            (shared(broken="waits for nobody"), "NeverStuck", 0),
        ],
    ),
    "Scripts": (
        ["OnlyOnce", "ErrorOnce", "RightAnswer", "NoneLost", "NoneHangs", "RightObject"],
        [],
        [
            (scripts(), None, 100000),
            (scripts(questions=3, things=0, places=0, starts=1), None, 100000),
            (scripts(questions=1, things=2, places=2), None, 10000),
            # the fault that was in the code
            (scripts(broken="given again"), "OnlyOnce", 0),
            # faults that were planted
            (scripts(broken="over at the end"), "OnlyOnce", 0),
            (scripts(broken="left behind"), "NoneLost", 0),
            (scripts(broken="an error each time"), "ErrorOnce", 0),
            (scripts(broken="never remembers"), "NoneHangs", 0),
            (scripts(broken="none forgotten"), "NoneLost", 0),
            (scripts(things=2, places=2, broken="objects stay"), "RightObject", 0),
            (scripts(broken="numbers begin anew"), "RightAnswer", 0),
            (scripts(broken="forgets nothing"), "NoneLost", 0),
        ],
    ),
}


def text(value):
    if isinstance(value, (list, range)):
        return "= {" + ", ".join('"%s"' % v if isinstance(v, str) else str(v) for v in value) + "}"
    return value if str(value).startswith("<-") else "= " + str(value)


def jar():
    path = os.path.join(cache, "tla2tools-1.7.4.jar")
    if not os.path.exists(path):
        os.makedirs(cache, exist_ok=True)
        data = urllib.request.urlopen(URL).read()
        if hashlib.sha256(data).hexdigest() != HASH:
            sys.exit("tla2tools.jar has another hash than the one that is written here")
        with open(path + ".part", "wb") as f:
            f.write(data)
        os.replace(path + ".part", path)
    return path


def steps():
    """A model of something else proves nothing: each step has its line of C#, and that line is there."""
    wrong, known = 0, {}
    for line in open(os.path.join(here, "steps.txt")):
        if line.startswith("#") or not line.strip():
            continue
        step, file, code = (x.strip() for x in line.split("|", 2))
        known.setdefault(step.split()[0], set()).add(step.split()[1])
        if file != "-" and not find(open(os.path.join(here, "..", file), encoding="utf-8").read(), code):
            print("WRONG steps.txt, %s: %s has no more: %s" % (step, file, code))
            wrong += 1
    for model in MODELS:
        text = open(os.path.join(here, model + ".tla")).read()
        # What Next names, by way of Work too.
        parts = [re.search(r"\n%s ==(.*?)\n(?:\n|\w+ ==)" % name, text + "\n\n", re.S) for name in (r"Next", r"Work\(a\)")]
        names = set(re.findall(r"\b([A-Z]\w*)\b", " ".join(re.sub(r"\\in \w+|\\\w+", "", p[1]) for p in parts if p))) - {"Work", "BOOLEAN", "Numbers", "Tasks", "Questions", "Q", "C"}
        for name in sorted(names ^ known[model]):
            print("WRONG steps.txt: %s %s is not in both, the table and the model" % (model, name))
            wrong += 1
    print("%s steps.txt: each step has its line of C#" % ("WRONG" if wrong else "ok   "))
    return wrong


def main():
    tlc, wrong = jar(), steps()
    out = tempfile.mkdtemp(prefix="run.", dir=cache)
    # TLC looks for the numbers beside the model, and leaves files there.
    for name in os.listdir(here):
        if name.endswith(".tla"):
            shutil.copy(os.path.join(here, name), out)
    for model in sys.argv[1:] or MODELS:
        invariants, properties, runs = MODELS[model]
        for i, (numbers, breaks, least) in enumerate(runs):
            live = breaks == "live"
            broken = numbers["Broken"]
            # With one worker a fault breaks the same thing each time.
            lines = ["SPECIFICATION " + ("Fair" if live else "Spec")]
            lines += ["PROPERTY NoneLost"] if live else ["INVARIANTS " + (breaks if breaks in invariants else " ".join(invariants))] + ["PROPERTY " + p for p in properties]
            lines += ["CONSTANTS"] + ["    %s %s" % (k, text(v)) for k, v in {**numbers, "Broken": [broken] if broken else []}.items()]
            cfg = os.path.join(out, "%s-%d.cfg" % (model, i))
            with open(cfg, "w") as f:
                f.write("\n".join(lines) + "\n")
            start = time.time()
            command = ["java", "-XX:+UseParallelGC", "-cp", tlc, "tlc2.TLC", "-workers", "auto" if live or not breaks else "1", "-deadlock", "-metadir", "states", "-config", os.path.basename(cfg), model + ".tla"]
            said = subprocess.run(command, capture_output=True, text=True, cwd=out).stdout
            states = re.findall(r"([\d,]+) distinct states found", said)
            states = int(states[-1].replace(",", "")) if states else 0
            found = re.findall(r"(?:Invariant|property|Temporal properties?) (\w+) (?:is|was|were) violated", said)
            holds = "No error has been found" in said
            good = holds and states >= least if live or not breaks else found[:1] == [breaks]
            what = "holds" if holds else "breaks " + " ".join(found) if found else "TLC: " + " ".join(re.findall(r"Error: .*", said)[:2])
            shown = ", ".join("%s %s" % (k, len(v) if isinstance(v, (list, range)) else str(v).replace("<- ", "")) for k, v in numbers.items() if k not in ("Files", "Broken"))
            print("%s %s: %s%s: %s, %s states, %d s" % ("ok   " if good else "WRONG", model, broken and "with \"%s\", " % broken, shown + (", each comes to its end" if live else ""), what, format(states, ","), time.time() - start), flush=True)
            if not good or os.environ.get("TRACE") and found:
                print(said[-6000:])
            wrong += not good
    print("models: %d wrong" % wrong)
    sys.exit(1 if wrong else 0)


main()
