// What an app of today lacks, each shown by a few lines: docs/research/2026-12-31-what-cannot-come-later.md. run.sh starts it.
using System;
using System.Collections.Generic;
using System.IO;
using LiveGame;
using PocketWasm;

static class Gaps
{
    static string folder;

    static void Main(string[] a)
    {
        folder = a[0];
        if (a.Length > 1)
            NaNs();
        else
        {
            Zone();
            Again();
            NewEngine();
            Plans();
            Limit();
            NaNs();
        }
    }

    static byte[] File_(string name)
    {
        return File.ReadAllBytes(Path.Combine(folder, name + ".wasm"));
    }

    static ScriptHost Engine(string name)
    {
        var scripts = new ScriptHost();
        var engine = new Instance(
            new Module(File_(name)),
            scripts.AddTo(new Imports()),
            new Store(new Limits { Fuel = 500000000, Bytes = 32 << 20 })
        );
        engine.Call("_initialize");
        scripts.Start(engine);
        return scripts;
    }

    static void Title(string text)
    {
        Console.WriteLine("\n" + text);
    }

    // The player's time zone. run.sh sets TZ to New York.
    static void Zone()
    {
        Title("1. A summer evening in New York, 20:00 there");
        var at = new DateTime(2026, 7, 2, 0, 0, 0, DateTimeKind.Utc);
        Console.WriteLine(
            "   C#:         "
                + at.ToLocalTime().ToString("HH:mm")
                + ", minutes from UTC "
                + TimeZoneInfo.Local.GetUtcOffset(at).TotalMinutes
        );
        Console.WriteLine(
            "   JavaScript: "
                + Engine("quickjs")
                    .Run(
                        "const d = new Date('2026-07-02T00:00:00Z'); d.getHours() + ' o\\'clock, getTimezoneOffset ' + d.getTimezoneOffset()"
                    )
        );
        Console.WriteLine("   Lua:        os is " + Engine("lua").Run("return type(os)"));
    }

    // A plugin with what the component gives each module: Services.
    static void Again()
    {
        Title("2. The same plugin twice: a random number and the time");
        for (int i = 0; i < 2; i++)
            Console.WriteLine("   as it comes:                " + Ask(new Services().AddTo(new Imports())));
        for (int i = 0; i < 2; i++)
        {
            long now = 1000;
            uint x = 7;
            Console.WriteLine(
                "   two functions of the game:  "
                    + Ask(
                        new Services()
                            .AddTo(new Imports())
                            .Add("app", "time", "i:l", c => now += 5)
                            .Add("app", "random", "ii:", c =>
                            {
                                for (int k = 0; k < c.Int(1); k++)
                                    c.Memory.Write(
                                        c.Int(0) + k,
                                        new[] { (byte)((x = x * 1664525 + 1013904223) >> 24) }
                                    );
                                return 0;
                            })
                    )
            );
        }
    }

    static string Ask(Imports imports)
    {
        var one = new Instance(new Module(File_("chance")), imports);
        return one.Call("random") + ", " + one.Call("time");
    }

    // An engine of a later day that wants a function more of ScriptHost.
    static void NewEngine()
    {
        Title("3. An engine from a server asks for guest.zone");
        foreach (bool unknown in new[] { false, true })
        {
            Imports imports = new ScriptHost().AddTo(new Imports());
            if (unknown)
                imports.AddUnknown("guest");
            string said;
            try
            {
                said = "starts, and gets " + new Instance(new Module(File_("zone")), imports).Call("zone");
            }
            catch (WasmTrap e)
            {
                said = e.Kind + ": " + e.Message;
            }
            Console.WriteLine((unknown ? "   with AddUnknown(\"guest\"): " : "   today: ") + said);
        }
    }

    sealed class Phone
    {
        public string App,
            On,
            Mine = "";
    }

    // Version 5 breaks in app 2.1 alone. All three apps give the same functions.
    static void Plans()
    {
        Title("4. Shop 5 breaks in app 2.1 only. Which version does each app run?");
        var phones = new[]
        {
            new Phone { App = "2.0", On = "android" },
            new Phone { App = "2.1", On = "android" },
            new Phone { App = "2.1", On = "ios" },
            new Phone
            {
                App = "2.2",
                On = "ios",
                Mine = "slow",
            },
        };
        // The first line is for one app: the version before, under a number of its own.
        Show("today, a line for app-2.1", phones, "app-2.1", p => Module.Parts);
        Func<Phone, string> words = p => Module.Parts + " app-" + p.App + " " + p.On + " " + p.Mine;
        Show("with the words", phones, "app-2.1", words);
        Show("with the words, only on iOS", phones, "app-2.1 ios", words);
        Show("with the words, slow phones", phones, "slow", words);
    }

    static void Show(string what, Phone[] phones, string needs, Func<Phone, string> parts)
    {
        var plan = new Plan
        {
            live = 1,
            plugins = new[]
            {
                new Line
                {
                    name = "shop",
                    version = 6,
                    needs = needs.Split(' '),
                },
                new Line { name = "shop", version = 5 },
            },
        };
        string said = "";
        foreach (Phone p in phones)
        {
            var kept = new Dictionary<string, string> { ["player"] = "one" };
            var live = new LivePlan(
                key => kept.TryGetValue(key, out string v) ? v : null,
                (key, v) => kept[key] = v,
                text => plan
            );
            live.Follow("{}");
            // What LivePlugins.Begin does.
            var tried = new List<int>();
            Line line;
            while ((line = live.Choose("shop", tried)) != null && line.Lacks(parts(p), (m, n, t) => false) != null)
                tried.Add(line.version);
            said += "  " + p.App + " " + p.On + (p.Mine == "" ? "" : " " + p.Mine) + ": " + line?.version;
        }
        Console.WriteLine("   " + what + ":" + said);
    }

    // The app says 4 MB. The next plugin begins with 6.
    static void Limit()
    {
        Title("5. A plugin that begins with 6 MB, in an app that says 4");
        try
        {
            new Instance(new Module(File_("large")), null, new Store(new Limits { Bytes = 4 << 20 }));
        }
        catch (WasmTrap e)
        {
            Console.WriteLine("   " + e.Kind + ": " + e.Message);
        }
    }

    // On another processor: run.sh.
    static void NaNs()
    {
        Title("6. 0/0 on " + System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture);
        var one = new Instance(new Module(File_("nan")));
        Console.WriteLine("   a plugin, the bits:         " + one.Call("bits", 0).ToString("x"));
        Console.WriteLine("   the same, cleaned by a tool: " + one.Call("clean", 0).ToString("x"));
        Console.WriteLine(
            "   Lua:                        " + Engine("lua").Run("local x = 0.0 return tostring(x / x)")
        );
        Console.WriteLine(
            "   JavaScript:                 "
                + Engine("quickjs")
                    .Run("const x = Number('0'); x / x + ', ' + new Uint8Array(new Float64Array([x / x]).buffer)[7]")
        );
    }
}
