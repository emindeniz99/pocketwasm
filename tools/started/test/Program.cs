// started.dll PAIRS...: MODULE STARTED for each program, with a function "prepare" that the start called. Every function check_... gives the same in both. Then scripts ENGINE... : scripts of a game on engines that have started with its library. beginning FILE: what the tool has to know of the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;

[Guest("game")]
public sealed partial class Game
{
    [GuestHidden]
    public readonly List<string> Said = new List<string>();

    public void Log(string text)
    {
        Said.Add(text);
    }
}

// The next version of the game has this too.
[Guest("shop")]
public sealed partial class Shop
{
    public void Buy(string text) { }
}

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

    static Imports Of(ScriptHost scripts, Module engine)
    {
        return new Wasi { Write = (stream, bytes) => { } }.AddTo(scripts.AddTo(new Imports()), engine);
    }

    static void Scripts(string file)
    {
        var game = new Game();
        var engine = new Module(File.ReadAllBytes(file));
        string name = Path.GetFileNameWithoutExtension(file) + ": ",
            give = file.Contains("lua") ? "return " : "";
        ScriptHost scripts = new ScriptHost().Add(game);
        scripts.StartRestored(new Instance(engine, Of(scripts, engine), new Store(new Limits { Fuel = 100_000_000 })));
        scripts.Checkpoint();
        Is(name + "a script with the library", Convert.ToInt32(scripts.Run(give + "buy(3)")), 7);
        Is(name + "and once more", Convert.ToInt32(scripts.Run(give + "buy(2)")), 5);
        Is(name + "the game's function", string.Join(", ", game.Said), "bought 3, bought 2");
        string end = "";
        try
        {
            scripts.Run(file.Contains("lua") ? "while true do end" : "for (;;);");
        }
        catch (ScriptError e)
        {
            end = e.Message;
        }
        Is(name + "a script without end", end.StartsWith("the script was stopped"), true);
        Is(name + "after it the engine is as it began", Convert.ToInt32(scripts.Run(give + "gold")), 10);

        ScriptHost next = new ScriptHost().Add(new Game()).Add(new Shop());
        end = "";
        try
        {
            next.StartRestored(new Instance(engine, Of(next, engine)));
        }
        catch (WasmTrap e)
        {
            end = e.Message;
        }
        Is(name + "an engine that started for another version of the game", end.Contains("another version"), true);
    }

    static int Main(string[] a)
    {
        if (a[0] == "beginning")
        {
            File.WriteAllBytes(a[1], new ScriptHost().Add(new Game()).Beginning());
            return 0;
        }
        int i = 0;
        for (; a[i] != "scripts"; i += 2)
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

        foreach (string file in a.Skip(i + 1))
            Scripts(file);
        Console.WriteLine("started: " + good + " right, " + bad + " wrong");
        return bad > 0 ? 1 : 0;
    }
}
