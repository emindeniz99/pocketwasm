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

LOADER, CHECKED = core / "src/WasmCore/Loader.cs", re.compile(r"(const int Validator = )\w+;")
VALIDATOR = ["src/WasmCore/Validator.cs", "src/WasmCore/Operations.cs"]
# The file and the words between which it stands, and what to do when its meaning is another one.
AGREED = {
    "bridge": ([("plugins/guests/guest.h", "// ---- C#", "struct g_type {"), ("plugins/guests/guest.h", 'GUEST_EXPORT("guest_start")', "\n}\n"), ("src/WasmCore.Guests/Packed.cs", "internal const byte Null", "const string Kinds")],
               "An engine of a server or of a kept file speaks the bridge of before. When a byte means something else, a function takes something else or a new kind can come: raise the name of the module \"guest\", as guest-2, in guest.h, lua-settings.h and ScriptHost.cs, and build the engines."),
    "files": ([("plugins/files/files.c", "enum { TEXT,", "\n"), ("plugins/files/files.c", "#define SIGN", "\n"), ("plugins/files/files.c", "static u32 have[3]", "\n")],
              "A files.wasm can come from a server, and folders of before are on phones. Another number at the door: give it a new one behind the others. Another form of the lists: another SIGN, and code that reads the one before."),
    "heap": ([("tools/lower/src/runtime.wat", None, None), ("src/WasmCore/LoweredHeap.cs", "const uint PagesAt", "// Objects that are marked")],
             "Modules that were translated before have the heap of before, and C# collects it. When a place or a word of the heap means something else: raise the name of the module \"lower\", as lower-2, there and in Lowered.cs."),
    "scripts": ([("tools/scripts/package.json", '"jz"', "\n"), ("tools/scripts/glue.mjs", "const fixed =", "\n")],
                "Phones have a JzScript.cs that knows the values of this JZ. Run test/Versions/run.sh, and events of the new JZ with the JzScript.cs of the last release. When that does not go: raise the name of the module \"host\", as host-2, in glue.mjs, compile.mjs and JzScript.cs. A game of before says then that it cannot run the event."),
    "orders": ([("tools/scripts/order.mjs", "return JSON.stringify({ name, game,", "\n")],
               "A game of before reads an order and passes over a field that it does not know. When the field is a limit or a condition, that game gives more than the team wants: write \"order-2\" into functions of such an order. No game of before has a function with this name, so none begins the event."),
    "doors": ([("src/WasmCore/Services.cs", "const string Functions =", ";"), ("src/WasmCore/Services.cs", 'imports.Add("app", "sleep"', "c =>"), ("src/WasmCore/Imports.cs", "public const int NotThere", ";"), ("src/WasmCore/WasiHttp.cs", "public enum HttpError", "}"), ("src/WasmCore/WasiHttp.cs", "public Imports AddTo(Imports imports)", "// The bytes of its bodies")],
              "Apps that shipped answer these functions as before, and plugins are made for them: docs/doors.md. A function keeps its types and its meaning, and a new one gets a new name and has a result."),
    "compiled": ([("src/WasmCore/Compiled.cs", None, None)],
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
    want = "0x" + total([(f,) for f in VALIDATOR])[:6].upper()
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
