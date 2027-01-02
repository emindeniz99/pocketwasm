#!/usr/bin/env python3
"""forms.py [-check | -agreed NAME]: what a version of the core may not change in silence, for files of before are on phones and servers. docs/versions.md has the whole list.

Without a word it writes the sum of the validator's code into Loader.cs: a phone checks each kept module again when the validator is another one. Nobody has to raise a number.
-check: changes nothing, and ends with 1 when that sum is old, or when code changed whose other half somebody has already: it says what to look at. When the meaning is still the same, or its name was raised, -agreed NAME writes that down in forms.txt.
"""
import hashlib
from pathlib import Path
import re
import sys

core = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(core / "tools"))
from find_code import tokens  # noqa: E402

LOADER, CHECKED = core / "src/PocketWasm/Loader.cs", re.compile(r"(const int Validator = )\w+;")
# The file and the words between which it stands, and what to do when its meaning is another one.
AGREED = {
    "bridge": ([("plugins/guests/guest.h", "// ---- C#", "struct g_type {"), ("plugins/guests/guest.h", 'GUEST_EXPORT("guest_start")', "\n}\n"), ("src/PocketWasm.Guests/Packed.cs", "internal const byte Null", "const string Kinds")],
               "An engine of a server or of a kept file speaks the bridge of before. When a byte means something else, a function takes something else or a new kind can come: raise the name of the module \"guest\", as guest-2, in guest.h, lua-settings.h and ScriptHost.cs, and build the engines."),
    "files": ([("plugins/files/files.c", "enum { TEXT,", "\n"), ("plugins/files/files.c", "#define SIGN", "\n"), ("plugins/files/files.c", "static u32 have[3]", "\n")],
              "A files.wasm can come from a server, and folders of before are on phones. Another number at the door: give it a new one behind the others. Another form of the lists: another SIGN, and code that reads the one before."),
    "heap": ([("tools/lower/src/runtime.wat", None, None), ("src/PocketWasm/LoweredHeap.cs", "const uint PagesAt", "// Objects that are marked")],
             "Modules that were translated before have the heap of before, and C# collects it. When a place or a word of the heap means something else: raise the name of the module \"lower\", as lower-2, there and in Lowered.cs."),
    "scripts": ([("tools/scripts/package.json", '"jz"', "\n"), ("tools/scripts/glue.mjs", "const fixed =", "\n")],
                "Phones have a JzScript.cs that knows the values of this JZ. Run test/Versions/run.sh, and events of the new JZ with the JzScript.cs of the last release. When that does not go: raise the name of the module \"host\", as host-2, in glue.mjs, compile.mjs and JzScript.cs. A game of before says then that it cannot run the event."),
    "orders": ([("tools/scripts/order.mjs", "return JSON.stringify({ name, game,", "\n")],
               "A game of before reads an order and passes over a field that it does not know. When the field is a limit or a condition, that game gives more than the team wants: write \"order-2\" into functions of such an order. No game of before has a function with this name, so none begins the event."),
    "doors": ([("src/PocketWasm/Services.cs", "const string Functions =", ";"), ("src/PocketWasm/Services.cs", 'imports.Add("app", "sleep"', "c =>"), ("src/PocketWasm/Imports.cs", "public const int NotThere", ";"), ("src/PocketWasm/Imports.cs", "static string Asked(Item one)", "// made: whether"), ("src/PocketWasm/Sockets.cs", "const string Functions =", ";"), ("src/PocketWasm/Sockets.cs", "static readonly ushort[] Names =", ";"), ("src/PocketWasm/Sockets.cs", "static IPEndPoint At(", "static IPEndPoint Any("), ("src/PocketWasm/WasiHttp.cs", "public enum HttpError", "}"), ("src/PocketWasm/WasiHttp.cs", "public Imports AddTo(Imports imports)", "// The bytes of its bodies"), ("src/PocketWasm/Joiner.cs", "const int NoModule", ";"), ("src/PocketWasm/Joiner.cs", "public Imports AddTo(Imports imports)", "static Instance Maker(Call c)"), ("unity/Components/WasmBehaviour.cs", "const int GoesAway", ";"), ("unity/Components/WasmBehaviour.cs", 'to.Export("app_event")', "\n")],
              "Apps that shipped answer these functions as before, and plugins are made for them: docs/doors.md. A function keeps its types and its meaning, and a new one gets a new name and has a result. The same for app_event: a number keeps its meaning, and a new one comes behind the last. And for a question, HAS-gift: with another meaning it needs another name or another type."),
    "folder": ([("src/PocketWasm/ServicesFiles.cs", "string Path(int i)", "// The first is all blocks"), ("unity/Components/WasmBehaviour.cs", "void GiveFolder(Module module)", "// What the plugin wrote and did not close")],
               "Phones have the files of plugins under the name that this code makes, and plugins of a server bring files.wasm in a section that it looks for. With another name both are lost to an app that updates: leave the names as they are, or look for the old ones too."),
    "limits": ([("samples/live-game/LivePlugins.cs", "switch (words[0])", "this app does not know the limit")],
               "Plans on servers name these limits, and apps of before read them. A name keeps its meaning, and a new limit gets a new one, here and in publish.mjs."),
    "texts": ([("samples/live-game/LivePlugins.cs", "byte[] said = ", ";"), ("samples/live-game/LivePlan.cs", "public bool Is(byte[] file)", "}"), ("samples/live-game/publish.mjs", "sums = { bytes", "\n")],
              "Apps that are out look at the scripts of a plan with this sum and this signature. Another form gets another name in the line, beside the old one, or no such app takes a script any more."),
    "compiled": ([("src/PocketWasm/Compiled.cs", None, None)],
                 "Projects have C# that to-csharp wrote before. When it would still compile and mean something else: raise Compiled.Form2, as Form3, there and in Writer.cs. An old file is an error of the compiler then."),
}


def code(file, first=None, last=None):
    """The words of it, without comments and blanks."""
    text = (core / file).read_text(encoding="utf-8")
    if first is not None:
        at = text.find(first)
        if at < 0 or text.count(first) != 1:
            sys.exit("forms.py: %s has %r %d times, and it marks a place: change AGREED" % (file, first, text.count(first)))
        text = text[at:text.index(last, at + len(first))]
    if file.endswith(".cs") or file.endswith(".c") or file.endswith(".h"):
        return " ".join(tokens(text)[0])
    return " ".join(re.sub(r";;[^\n]*", "", text).split())


def total(pieces):
    return hashlib.sha256("\n".join(code(*p) for p in pieces).encode()).hexdigest()


def declared(words):
    """The names that a member of a class declares: a method, a property, or the fields of one line."""
    while words[0] == "[":
        words = words[words.index("]") + 1:]
    names, depth, last = [], 0, ""
    for i, word in enumerate(words):
        if word == "(" and depth == 0:
            return names + [last]
        if depth == 0 and word in (",", ";", "=", "{", "=>") and last:
            names.append(last)
        if word in ("{", "=>"):
            break
        depth += word in "([{<" and word != "" and len(word) == 1
        depth -= word in ")]}>" and len(word) == 1
        last = word
    return names


def members():
    """All of src/PocketWasm: (class, the names that it declares, its words, its bases) for each member of each class, in the order of the files."""
    all_of = []
    for file in sorted((core / "src/PocketWasm").glob("*.cs")):
        words = tokens(file.read_text(encoding="utf-8-sig"))[0]
        # Each brace knows how deep it stands. The branches of an #if all begin where it stands.
        depth, before, types, start = 0, [], [], 0
        for i, word in enumerate(words):
            if word.startswith("#"):
                what = word[1:].split()[0]
                if what == "if":
                    before.append(depth)
                elif what in ("else", "elif"):
                    depth = before[-1]
                elif what == "endif":
                    before.pop()
            elif word == "{":
                depth += 1
                head = [w for w in words[start:i] if not w.startswith("#")]
                kind = next((k for k in ("class", "struct", "interface", "enum") if k in head and "(" not in head[:head.index(k)]), None)
                if kind and depth == len(types) + 2:
                    name = head[head.index(kind) + 1]
                    types.append((name, head[head.index(kind) + 2:], kind))
                    if kind == "enum":
                        all_of.append((name, [name], words[start:words.index("}", i)], []))
                    start = i + 1
                elif depth == 1:
                    start = i + 1
            elif word == "}":
                depth -= 1
                if types and depth == len(types):
                    types.pop()
                    start = i + 1
                elif types and depth == len(types) + 1 and words[i + 1] not in (";", "=", ","):
                    all_of.append((types[-1][0], declared([w for w in words[start:i + 1] if not w.startswith("#")] or [""]), words[start:i + 1], types[-1][1] + [x[0] for x in types[:-1]]))
                    start = i + 1
            elif word == ";" and depth == len(types) + 1:
                if types:
                    all_of.append((types[-1][0], declared([w for w in words[start:i + 1] if not w.startswith("#")] or [""]), words[start:i + 1], types[-1][1] + [x[0] for x in types[:-1]]))
                start = i + 1
    return all_of


def validator():
    """The code of the validator, wherever it stands, and what it uses, and what that uses. x.name is a member of any class that the validator names, or that a field has which it names, and a plain name one of the class itself, of those that it comes from and of the one around it.
    A class that only others name has no rule: a store and an instance are there after the check. What reads a file, such as Module.Read, runs at each start, checked or not, so it is here only where the validator calls it."""
    all_of = members()
    known, classes, dotted, plain, taken, direct = {kind for kind, *_ in all_of}, {"Validator"}, set(), {}, set(), set()

    def named(words):
        """The classes in some code. ExternKind.Memory and a method with the name of a class are none."""
        return {word for before, word, after in zip([""] + words, words, words[1:] + [""]) if word in known and before not in (".", "?.") and (after != "(" or before == "new")}

    while True:
        more = [i for i, (kind, own, _, around) in enumerate(all_of) if i not in taken and kind in classes and (
            kind == "Validator" or "Validator" in around or dotted & set(own) or plain.get(kind, set()) & set(own))]
        if not more:
            return [all_of[i] for i in sorted(taken)]
        for i in more:
            taken.add(i)
            kind, _, words, around = all_of[i]
            head = words[:next((k for k, word in enumerate(words) if word in ("(", "{", "=", ";", "=>")), 0)]
            if kind == "Validator" or "Validator" in around:
                classes |= named(words) | set(around) & known
                direct |= set(words)
            elif direct & set(all_of[i][1]) and words[len(head)] != "(":
                classes |= named(head) - set(all_of[i][1])
            for before, word in zip([""] + words, words):
                if before in (".", "?."):
                    dotted.add(word)
                elif before == "new":
                    # A constructor has the name of its class.
                    plain.setdefault(word, set()).add(word)
                elif word[0].isalpha() and word not in known:
                    for one in [kind] + around:
                        plain.setdefault(one, set()).add(word)


def main():
    how = sys.argv[1] if len(sys.argv) > 1 else ""
    if how not in ("", "-check", "-agreed") or len(sys.argv) != (3 if how == "-agreed" else 2 if how else 1):
        sys.exit(__doc__)
    written = core / "tools/forms.txt"
    agreed = dict(line.split() for line in written.read_text().splitlines()) if written.exists() else {}
    if how == "-agreed":
        if sys.argv[2] not in AGREED:
            sys.exit("forms.py knows " + ", ".join(AGREED))
        agreed[sys.argv[2]] = total(AGREED[sys.argv[2]][0])
        written.write_text("".join("%s %s\n" % one for one in sorted(agreed.items())))
        return 0
    text = LOADER.read_text(encoding="utf-8")
    want = "0x" + hashlib.sha256("\n".join(" ".join(words) for _, _, words, _ in validator()).encode()).hexdigest()[:6].upper()
    new = CHECKED.sub(lambda m: m[1] + want + ";", text)
    if how == "":
        LOADER.write_text(new, encoding="utf-8")
        return 0
    wrong = []
    if new != text:
        wrong.append("the validator changed: run tools/forms.py, so that phones check their modules again")
    for name, (pieces, what) in AGREED.items():
        if agreed.get(name) != total(pieces):
            wrong.append("%s changed. %s\n  Then: tools/forms.py -agreed %s" % (name, what, name))
    print("\n".join("WRONG: " + w for w in wrong) or "%d forms are those that somebody looked at" % (len(AGREED) + 1))
    return len(wrong) > 0


sys.exit(main())
