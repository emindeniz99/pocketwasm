#!/usr/bin/env python3
"""ways.py SAID KNOWN: whether each line of the generator says what to do in place of what guests cannot have. SAID: what names.dll says with TALK=1.
A line has a way out when something stands behind the reason itself: "it is an indexer; give guests a method" has one, "guests cannot have the type char" has none."""
import re, sys

BARE = re.compile(r"(guests cannot have the type [^;:]+?|it is generic|guests need an object of it|guests can use fields, properties and methods only|it is static, and guests have objects only)$")
# The case, what stands in the line, and what it is.
ASKED = [
    ("dictionaries and sets", "Game.Prices", "a dictionary"), ("dictionaries and sets", "Game.Tags", "a set"),
    ("dictionaries and sets", "Game.Now", "a time"), ("dictionaries and sets", "Game.Money", "a decimal"),
    ("dictionaries and sets", "Game.Key", "a char"), ("dictionaries and sets", "Game.Place", "a tuple"),
    ("interfaces of a game", "Game.Team", "a list that is read only"), ("interfaces of a game", "Game.Numbers", "an IEnumerable"),
    ("events and delegates", "Game.Damaged", "an event"), ("events and delegates", "Game.On(", "a delegate as a parameter"),
    ("a generic base with the mark", "Unit<T>", "a generic base"), ("static class with the mark", "Tools", "a static class"),
    ("an async class", "Game.Fade()", "a coroutine of Unity"), ("flags in places", "Game.Resists", "flags"),
    ("an indexer and more", "Bag.this[int]", "an indexer"),
]
said = {}
for line in open(sys.argv[1]):
    if line.startswith("    ") and ": " in line:
        case, rest = line.strip().split(": ", 1)
        said[case] = rest.split(" | ")
known = {}
for line in open(sys.argv[2]):
    if line.startswith("ways "):
        name, why = line[5:].split(" | ", 1)
        known[name] = why
count = wrong = expected = 0
def check(name, good, what):
    global count, wrong, expected
    count += 1; is_known = known.pop(name, None)
    if good and is_known: wrong += 1; print("REPAIRED", name + ": take it out of known.txt")
    elif not good and is_known: expected += 1; print("known", name + ":", what)
    elif not good: wrong += 1; print("WRONG", name + ":", what)
for case, member, name in ASKED:
    line = next((l for l in said.get(case, []) if "'" + member in l), None)
    reason = re.sub(r"; \[GuestHidden\] says that this is meant.*", "", line or "").strip()
    check("a way out for " + name, bool(line) and not BARE.search(reason), reason or "nothing is said")
# [Guest] on an interface is an error of C#, so this advice leads nowhere.
line = " ".join(said.get("an interface with the mark", []))
check("the advice for an interface", "has no [Guest]" not in line, line)
line = next((l for l in said.get("a generic base", []) if "Hp" in l), "")
check("the advice for a member of a generic base", "has no [Guest]" not in line, line)
for name in known: wrong += 1; print("NOT TRIED", name)
print(f"{count} tests, {wrong} wrong, {expected} known faults")
sys.exit(1 if wrong or not count else 0)
