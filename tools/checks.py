#!/usr/bin/env python3
"""checks.py [-write]: does all C# that a game takes from here ask il2cpp for the checks of arrays and of null? Without them a WebGL build lets a module write outside of its memory: src/PocketWasm/Checks.cs.

- An assembly of our own has the two lines once, in a file of its folder: ASSEMBLIES.
- A file that a game copies has them itself, because it lands in an assembly of the game: COPIED. -write puts them into the files that lack them.
- Such a file also says "#nullable disable": a new project of .NET warns about null in each file that does not, and Unity does not ask for that. -write puts it there too.
- Nobody takes the check of an array away, but the places in LEFT_OUT, each with its reason beside the code.
- Cell.At is one of them, so Store.Run looks at the place itself: STEPS says what each operation has to do.
- The main loop for phones is made from the one that people write: twice.py.
- Nothing in the package hooks into a build of Unity or gives il2cpp, clang or the linker anything: HOOKS, and docs/decisions.md says why.
- A catch with a filter does not take what the catch before it throws on: rethrown() says why.
- No number is made smaller with checked((int)n): il2cpp looks only whether n is too large, and makes 705032704 less of -5000000000. n == (int)n says it.
- The trial on a phone gives the programs of test/ as many arguments as their run.sh does, and the converted ones the same plugins.
- No text is searched for a text without StringComparison.Ordinal, but in the generator, which runs beside the compiler.
What il2cpp then writes is looked at by bench/unchecked.py, which test/il2cpp.sh calls with CHECKS=off.
"""
from pathlib import Path
import re
import sys

import twice

ROOT = Path(__file__).resolve().parent.parent
ASSEMBLIES = ["src/PocketWasm"]
COPIED = ["plugins/**/*.cs", "tools/scripts/csharp/*.cs",
          "samples/live-game/*.cs", "samples/scripts/host/DemoGame.cs", "samples/scripts/host/EventBlocks.cs", "samples/scripts/host/EventHost.cs", "samples/scripts/host/EventOrder.cs", "samples/scripts/host/EventOutside.cs", "samples/scripts/host/EventStage.cs", "samples/scripts/host/EventViews.cs", "samples/scripts/host/UnityStage.cs", "samples/scripts/host/UnityEvents.cs", "samples/scripts/host/UnityGame.cs", "samples/sqlite/Sqlite.cs"]
# The rest of samples/ready are tests.
COPIED += ["samples/ready/%s.cs" % name for name in ("Embind", "Emscripten", "Layout", "Markdown", "Others", "Physics", "Shaper", "Ways", "Zstd")]
LEFT_OUT = {"src/PocketWasm/Compiled.cs": 1, "src/PocketWasm/Memory.cs": 1, "src/PocketWasm/Cells.cs": 1}
PACKAGE = ["src/**/*.cs", "unity/Components/**/*.cs", "unity/Editor/**/*.cs", "unity/Samples/**/*.cs"]
HOOKS = r"\b(I(?:Pre|Post)processBuild\w*|IPreprocessShaders|IProcessScene\w*|PostProcess(?:Build|Scene)\w*|IPost(?:BuildPlayer|Generate)\w*|IFilterBuildAssemblies|IIl2CppProcessor|IUnityLinkerProcessor|BuildPlayerProcessor|BuildPlayerWindow|OnPostGenerateGradleAndroidProject|SetAdditionalIl2CppArgs|SetIl2Cpp\w+|SetManagedStrippingLevel|emscriptenArgs)\b"
NAME = "Unity.IL2CPP.CompilerServices."
LINES = "".join("[assembly: %sIl2CppSetOption(%sOption.%s, true)]\n" % (NAME, NAME, one) for one in ("NullChecks", "ArrayBoundsChecks"))
BLOCK = "#if UNITY_5_3_OR_NEWER\n// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.\n" + LINES + "#endif\n"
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


# Store.Run reads each cell with Cell.At, which has no check in IL2CPP. The place moves by 1 there, and the last cell of a function does not go on. Whoever moves it by more, or takes other code, has to go to one of these labels, where the main loop looks at it, or leave the loop.
STEPS = {"Taken": "Fuel += go; pc += go; if (Fuel < pc || (uint)pc >= (uint)c.Length) { if (go >= 0 && (uint)pc < (uint)c.Length) break; Stop(f, pc, fp); return; }",
         "Look": "if ((uint)pc >= (uint)c.Length) { Stop(f, pc, fp); return; }",
         "Go": "if ((uint)pc >= (uint)c.Length) { Stop(f, pc, fp); return; } for (; ; ) { long i = Cell.At(c, pc++); switch ((byte)i) {"}
LOOKS = {"Taken", "Look", "Go", "Resume", "Enter", "Outside"}
MOVES = r"\bpc\s*(?:\+\+|--|[-+*/%&|^]=|<<=|>>=|=(?!=))|(?:\+\+|--)\s*pc\b|\b(?:ref|out)\s+(?:pc|c)\b|\bc\s*=(?!=)"


def steps(text):
    """What is wrong with the main loop, a line each."""
    text = re.sub(r"//[^\n]*|^\s*#[^\n]*", "", text, flags=re.M)
    text = re.sub(r'"(?:[^"\\\n]|\\.)*"', '""', text)
    flat = " ".join(text.split())
    run = flat[flat.index("void Run(Function to, int at)"):]
    run = run[:run.index(" Outside:")]
    for label, first in STEPS.items():
        if not re.search(r"\b%s: %s" % (label, re.escape(first)), run):
            yield "%s: does not begin with the look at the place" % label
    loop = run[run.index(STEPS["Go"]) + len(STEPS["Go"]):]
    # Cases that stand together are one, and so are the cases that a goto leads into from one that moved the place.
    cases = re.split(r"(?=\b(?:case [^:?]+|default):)", loop)
    cases = [one for one in cases if one.strip()]
    home = {label: k for k, one in enumerate(cases) for label in re.findall(r"(?<![\w?] )\b([A-Z]\w*):(?!:)", re.sub(r"\bcase [^:]+:|\bdefault:", "", one))}
    moved = [k for k, one in enumerate(cases) if re.search(MOVES, one.replace(STEPS["Taken"], ""))]
    for k in moved:
        one = cases[k]
        for label in set(re.findall(r"\bgoto (\w+)", one)) - LOOKS:
            if label not in home:
                yield "goto %s: which operation is that?" % label
            elif home[label] not in moved:
                moved.append(home[label])
        # Behind Taken and Look the place is right again.
        for label in ("Taken", "Look"):
            one = one.replace("%s: %s break;" % (label, STEPS[label]), "return;")
        if re.search(r"\b(?:break|continue);", one):
            yield "%s moves the place, or goes on for one that does, and then takes the next cell without a look: goto Look, or a jump goto Taken" % one.split(":")[0]
        if not re.search(r"(?:\bgoto \w+;|\breturn;)[ }]*$", one):
            yield "%s moves the place and runs into the next operation" % one.split(":")[0]


def rethrown(text):
    """The il2cpp of Unity 2022.3 puts a catch inside of a later one that has a filter, and so its "throw;" arrives there, which C# does not do: docs/research/2026-12-27-unity-2022.md. Such a filter leaves the type out itself."""
    earlier, end = [], -1
    for m in re.finditer(r"\bcatch\s*\(([\w.]+)[^)]*\)\s*(when\s*\()?", text):
        if end < 0 or re.sub(r"(?m)//.*|^\s*#.*", "", text[end:m.start()]).strip():
            earlier = []
        begin = text.index("{", m.end())
        if m[2]:
            for kind in earlier:
                if not re.search(r"!\(\w+ is %s\)" % re.escape(kind), text[m.end():begin]):
                    yield text[:m.start()].count("\n") + 1, m[1], kind
        depth, end = 0, begin
        while True:
            depth += {"{": 1, "}": -1}.get(text[end], 0)
            end += 1
            if depth == 0:
                break
        if re.search(r"\bthrow;", text[begin:end]):
            earlier.append(m[1])


for problem in steps((ROOT / "src/PocketWasm/Interpreter.cs").read_text(encoding="utf-8")):
    print("src/PocketWasm/Interpreter.cs, Store.Run: " + problem)
    bad = 1
if twice.problem():
    print(twice.problem())
    bad = 1
for f in files("src/**/*.cs"):
    # The made loop has the calls of the one that it is made from.
    if f.name not in ("Cells.cs", twice.MADE.name):
        known = 1 if f.name == "Interpreter.cs" else 0
        calls = len(re.findall(r"\bCell\s*\.\s*At\s*\(", f.read_text(encoding="utf-8")))
        if calls != known:
            print("%s: calls Cell.At %d times, known are %d: only the main loop knows that its place is right" % (f.relative_to(ROOT), calls, known))
            bad = 1
for pattern in PACKAGE:
    for f in files(pattern):
        for hook in sorted(set(re.findall(HOOKS, f.read_text(encoding="utf-8")))):
            print("%s: %s. The package does not touch how Unity builds a game: docs/decisions.md" % (f.relative_to(ROOT), hook))
            bad = 1
for f in sorted({f for pattern in PACKAGE for f in files(pattern)} | set(copied)):
    for line, kind, before in rethrown(f.read_text(encoding="utf-8")):
        print("%s:%d: the filter of catch (%s) has to say !(e is %s): Unity 2022.3 gives it what the catch before throws on" % (f.relative_to(ROOT), line, kind, before))
        bad = 1
    for m in re.finditer(r"(?<!un)checked\s*\(\s*\(\s*(?:s?byte|u?short|u?int|char)\s*\)", f.read_text(encoding="utf-8")):
        print("%s:%d: il2cpp does not see here that a number is too small: compare it, n == (int)n" % (f.relative_to(ROOT), f.read_text(encoding="utf-8")[:m.start()].count("\n") + 1))
        bad = 1
    # CA1310 of the analyzers of .NET, the one rule of theirs that found something: proof/tools.md.
    for m in () if "Generator" in f.parts else re.finditer(r'\.(?:IndexOf|LastIndexOf|StartsWith|EndsWith)\((?:"(?:[^"\\]|\\.)*"|\w+Text)((?:, \w+)*)\)', f.read_text(encoding="utf-8")):
        print("%s:%d: %s searches as the language of the phone does, slowly, and finds letters that nobody sees: StringComparison.Ordinal" % (f.relative_to(ROOT), f.read_text(encoding="utf-8")[:m.start()].count("\n") + 1, m[0]))
        bad = 1
# What a script does has one way into its module, class Inside, which counts the steps and gives no call more than what is left.
script = (ROOT / "tools/scripts/csharp/Script.cs").read_text(encoding="utf-8")
for one in re.findall(r"public (?:int|long) (\w+)", (ROOT / "src/PocketWasm/Limits.cs").read_text(encoding="utf-8")):
    if not re.search(r"\b%s = limits\.%s," % (one, one), script):
        print("tools/scripts/csharp/Script.cs: Inside does not carry Limits.%s over, so a script does not keep to it" % one)
        bad = 1
for name in ("JzScript.cs", "ScriptcScript.cs"):
    for one in sorted(set(re.findall(r"\b(?:Instance|Function|Execution)\b(?=[ .]\w)|new Store\b", re.sub(r"//[^\n]*", "", (ROOT / "tools/scripts/csharp" / name).read_text(encoding="utf-8"))))):
        print("tools/scripts/csharp/%s: %s: a script calls its module by Inside of Script.cs alone, which counts the steps" % (name, one))
        bad = 1
# The trial on a phone calls the programs of these tests itself. What run.sh passes to them it has to pass too, or it ends outside of an array, and only on a phone.
trial = (ROOT / "unity/Trial/Parts.cs").read_text(encoding="utf-8")
for test, name in (("Wasi", "WasiTests"), ("ComponentPrograms", "ProgramTests"), ("WasiMore", "MoreTests")):
    passed = [a for a in re.search(r"^arguments=\((.*)\)$", (ROOT / "test" / test / "run.sh").read_text(encoding="utf-8"), re.M)[1].split() if a != '"$@"']
    given = [a for a in re.search(name + r"\.Program\.Main,\n(.*?)\n\s*\);", trial, re.S)[1].split(",\n") if '"-few"' not in a]
    if len(given) != len(passed):
        print("unity/Trial/Parts.cs: the trial gives %s %d arguments, and test/%s/run.sh passes %d: %s. files.py has to pack what is new" % (name, len(given), test, len(passed), " ".join(passed)))
        bad = 1
# The same for the converter: each plugin that test/ComponentConverter/tasks.sh gives to the programs. The one for sockets was missing, and the trial said "unknown import" on two devices.
passed = re.findall(r"/(\w+)\.wasm", re.search(r"^run programs programs (.*)$", (ROOT / "test/ComponentConverter/tasks.sh").read_text(encoding="utf-8"), re.M)[1])
given = re.search(r'ConvertTests\.Program\.Main,\s*"programs",(.*?)\n\s*\);', trial, re.S)[1]
for one in passed:
    if {"join": "join,", "wasi2": "wasi,"}.get(one, '"plugins/%s.wasm"' % one) not in given:
        print("unity/Trial/Parts.cs: the trial gives the converted programs no %s.wasm, and test/ComponentConverter/tasks.sh does" % one)
        bad = 1
if not bad:
    print("%d files that a game copies and %d assembly ask for the checks" % (len(copied), len(ASSEMBLIES)))
sys.exit(bad)
