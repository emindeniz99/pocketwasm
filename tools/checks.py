#!/usr/bin/env python3
"""checks.py [-write]: does all C# that a game takes from here ask il2cpp for the checks of arrays and of null? Without them a WebGL build lets a module write outside of its memory: src/WasmCore/Checks.cs.

- An assembly of our own has the two lines once, in a file of its folder: ASSEMBLIES.
- A file that a game copies has them itself, because it lands in an assembly of the game: COPIED. -write puts them into the files that lack them.
- Such a file also says "#nullable disable": a new project of .NET warns about null in each file that does not, and Unity does not ask for that. -write puts it there too.
- Nobody takes the check of an array away, but the places in LEFT_OUT, each with its reason beside the code.
What il2cpp then writes is looked at by bench/unchecked.py, which test/il2cpp.sh calls with CHECKS=off.
"""
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parent.parent
ASSEMBLIES = ["src/WasmCore"]
COPIED = ["plugins/**/*.cs", "tools/scripts/csharp/*.cs", "samples/two-engines/QuickJs.cs", "samples/two-engines/IScripts.cs",
          "samples/scripts/host/DemoGame.cs", "samples/scripts/host/EventBlocks.cs", "samples/scripts/host/EventHost.cs", "samples/scripts/host/EventOrder.cs", "samples/scripts/host/EventOutside.cs", "samples/scripts/host/EventStage.cs", "samples/scripts/host/EventViews.cs", "samples/scripts/host/UnityStage.cs", "samples/scripts/host/UnityEvents.cs", "samples/scripts/host/UnityGame.cs", "samples/sqlite/Sqlite.cs"]
# The rest of samples/ready are tests.
COPIED += ["samples/ready/%s.cs" % name for name in ("Embind", "Emscripten", "Layout", "Markdown", "Others", "Physics", "Shaper", "Ways", "Zstd")]
LEFT_OUT = {"src/WasmCore/Compiled.cs": 1, "src/WasmCore/Memory.cs": 1, "src/WasmCore/Cells.cs": 1}
NAME = "Unity.IL2CPP.CompilerServices."
LINES = "".join("[assembly: %sIl2CppSetOption(%sOption.%s, true)]\n" % (NAME, NAME, one) for one in ("NullChecks", "ArrayBoundsChecks"))
BLOCK = "#if UNITY_5_3_OR_NEWER\n// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.\n" + LINES + "#endif\n"
OBLIVIOUS = "#nullable disable\n"


def asks(text):
    return all(re.search(r"^\[assembly: (%s)?Il2CppSetOption\((%s)?Option\.%s, true\)\]$" % (NAME, NAME, one), text, re.M) for one in ("NullChecks", "ArrayBoundsChecks"))


def files(pattern):
    return [f for f in sorted(ROOT.glob(pattern)) if not {"obj", "bin"} & set(f.parts)]


def put(text):
    """The text with the block before its first type or namespace, behind the lines that begin with using."""
    lines = text.splitlines(keepends=True)
    first = next(i for i, line in enumerate(lines) if re.match(r"\ufeff?(namespace|public|internal|sealed|static|abstract|class|interface|enum|\[|/// )", line))
    while first and lines[first - 1].startswith("//"):
        first -= 1
    return "".join(lines[:first]) + BLOCK + "\n" + "".join(lines[first:])


bad = 0
for folder in ASSEMBLIES:
    if not any(asks(f.read_text(encoding="utf-8")) for f in files(folder + "/*.cs")):
        print("%s: no file asks for the checks" % folder)
        bad = 1
copied = [f for pattern in COPIED for f in files(pattern)]
for f in copied:
    text = f.read_text(encoding="utf-8")
    if asks(text) and OBLIVIOUS in text:
        continue
    if "-write" in sys.argv[1:]:
        text = text if asks(text) else put(text)
        if OBLIVIOUS not in text:
            text = text.replace("#if UNITY_5_3_OR_NEWER\n", OBLIVIOUS + "#if UNITY_5_3_OR_NEWER\n", 1)
        f.write_text(text, encoding="utf-8", newline="\n")
        print("%s: written" % f.relative_to(ROOT))
    else:
        print("%s: does not ask for the checks, or has no #nullable disable: tools/checks.py -write" % f.relative_to(ROOT))
        bad = 1
for f in files("src/**/*.cs") + files("unity/**/*.cs") + files("tools/to-csharp/src/*.cs") + copied:
    name = str(f.relative_to(ROOT))
    code = f.read_text(encoding="utf-8")
    away = len(re.findall(r"Il2CppSetOption\([^)]*(?:ArrayBoundsChecks|Bounds), false\)", code))
    if away != LEFT_OUT.get(name, 0):
        print("%s: takes the check of an array away in %d places, known are %d" % (name, away, LEFT_OUT.get(name, 0)))
        bad = 1
if not bad:
    print("%d files that a game copies and %d assembly ask for the checks" % (len(copied), len(ASSEMBLIES)))
sys.exit(bad)
