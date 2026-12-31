#!/usr/bin/env python3
"""events.py PROJECT MODULES CHECKOUT NAME...: makes the project of players.sh into one that runs the five events of tools/scripts and Lua in place of the programs of Loads.cs, with the same states of the core. MODULES: the folder that ../2026-12-26-is-our-fast-form-right/modules.sh prints. CHECKOUT: the project whose tools/scripts/csharp and bench/programs/Work.cs all states use, so that only the core differs."""
import re
import shutil
import sys
from pathlib import Path

g, modules, project, names = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3]), sys.argv[4:]
EVENTS = ["offer", "daily", "wheel", "questions", "hunt"]
to = g / "Assets/Bench"
for one in EVENTS:
    shutil.copy(modules / (one + ".wasm"), to / "Resources" / ("event-%s.wasm.bytes" % one))
    shutil.copy(modules / (one + ".json"), to / "Resources" / ("event-%s.json.bytes" % one))
shutil.copy(modules / "lua.wasm", to / "Resources/event-lua.wasm.bytes")
RUN = """
internal static class Run
{
    // Texts can be long and have tabs, so a line has a number for them.
    static uint Sum(string s)
    {
        uint r = 2166136261;
        foreach (char one in s)
            r = (r ^ one) * 16777619;
        return r;
    }

    static void Time(string what, int rounds, Func<string> f)
    {
        double best = 1e9;
        string r = null;
        for (int i = 0; i < rounds; i++)
        {
            var w = System.Diagnostics.Stopwatch.StartNew();
            r = f();
            best = Math.Min(best, w.Elapsed.TotalMilliseconds);
        }
        Bench.Line(what + "\\t" + best.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) + "\\t" + Sum(r));
    }

    internal static void Main()
    {
        var files = new Dictionary<string, byte[]>();
        Work.File_ = name =>
        {
            if (!files.TryGetValue(name, out byte[] b))
                files[name] = b = UnityEngine.Resources.Load<UnityEngine.TextAsset>("event-" + name).bytes;
            return b;
        };
        // Three days of an event, with a new instance of a module whose code is there, and from the bytes on.
        foreach (string n in Work.Events)
        {
            Module module = Work.Read(n);
            Time("event " + n, 40, () => Work.Event(module, n));
            Time("first " + n, 10, () => Work.Event(n));
        }
        foreach (Step one in Work.All())
            if (one.Group == "Lua")
                Time("Lua " + one.Name, one.Name == "start" ? 5 : 10, one.Ready());
    }
}
"""
for name in names:
    core = g / "Assets/Cores" / name
    for f in ("Script.cs", "JzScript.cs", "Utf8.cs"):
        text = (project / "tools/scripts/csharp" / f).read_text(encoding="utf-8")
        (core / f).write_text(re.sub(r"\bPocketWasm\b", "Core_" + name, text), encoding="utf-8")
    text = (project / "bench/programs/Work.cs").read_text(encoding="utf-8")
    usings = re.findall(r"^using [^;(]+;\n", text, re.M)
    body = re.sub(r"^using [^;(]+;\n", "", text, flags=re.M)
    whole = "#if BENCH_COPIES\n" + "".join(usings) + "\nnamespace Engine_%s\n{\n" % name + body + RUN + "}\n#endif\n"
    (to / (name + ".cs")).write_text(re.sub(r"\bPocketWasm\b", "Core_" + name, whole), encoding="utf-8")
text = (to / "Bench.cs").read_text(encoding="utf-8")
for name in names:
    old = "Engine_%s.Engine.Main(files);" % name
    assert text.count(old) == 1, old
    text = text.replace(old, "Engine_%s.Run.Main();" % name)
(to / "Bench.cs").write_text(text, encoding="utf-8")
