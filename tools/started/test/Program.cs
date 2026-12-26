// started.dll PAIRS...: MODULE STARTED for each program, with a function "prepare" that the start called. Every function check_... gives the same in both. Then quickjs STARTED: scripts of a game on a started QuickJS.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WasmCore;
using WasmCore.Samples;

static class Program
{
    static int good,
        bad;

    static void Is(string what, object is_, object should)
    {
        if (Equals(is_, should))
            good++;
        else
        {
            bad++;
            Console.WriteLine("WRONG " + what + ": " + is_ + " and not " + should);
        }
    }

    static Instance Begin(string file, Store store = null)
    {
        var module = new Module(File.ReadAllBytes(file));
        var imports = new Imports();
        new Wasi().AddTo(imports, module);
        return new Instance(module, imports, store);
    }

    static int Main(string[] a)
    {
        int i = 0;
        for (; a[i] != "quickjs"; i += 2)
        {
            string name = Path.GetFileNameWithoutExtension(a[i]);
            Instance plain = Begin(a[i]);
            if (plain.Export("_initialize") != null)
                plain.Call("_initialize");
            plain.Call("prepare");
            // It has no fuel for the start, so it cannot do it once more.
            Instance started = Begin(a[i + 1], new Store(new Limits { Fuel = 30_000_000 }));
            Is(name + " has no _initialize any more", started.Export("_initialize"), null);
            string[] checks = plain.Module.ExportNames.Where(x => x.StartsWith("check_")).ToArray();
            Is(name + " has checks", checks.Length > 5, true);
            foreach (string check in checks)
                Is(name + "." + check, started.Call(check), plain.Call(check));
            // A second one begins at the same place, and not where the first one is.
            Instance second = Begin(a[i + 1]);
            foreach (string check in checks)
                Is(name + "." + check + ", second", second.Call(check), Begin(a[i + 1]).Call(check));
        }

        var said = new List<string>();
        var scripts = new QuickJs();
        scripts.Give("log", x =>
        {
            said.Add((string)x[0]);
            return null;
        });
        var quickjs = new Module(File.ReadAllBytes(a[i + 1]));
        Imports all = scripts.AddTo(new Imports { MissingFunctionsTrap = true });
        new Wasi().AddTo(all, quickjs);
        scripts.Use(new Instance(quickjs, all));
        Is("a script with the library", scripts.Run("buy(3)"), 7.0);
        Is("and once more", scripts.Run("buy(2)"), 5.0);
        Is("the game's function", string.Join(", ", said), "bought 3, bought 2");
        try
        {
            scripts.Run("for (;;);");
            Is("a script without end", "ended", "too much time");
        }
        catch (Exception e)
        {
            Is("a script without end", e.Message, "too much time");
        }
        Is("after it the engine is as it began", scripts.Run("gold"), 10.0);
        Console.WriteLine("started: " + good + " right, " + bad + " wrong");
        return bad > 0 ? 1 : 0;
    }
}
