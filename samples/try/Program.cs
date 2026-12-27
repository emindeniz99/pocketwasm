// A minute with the engine: dotnet run -c Release --project samples/try. A plugin in C, a script in JavaScript, an event, and a plugin that never ends, each with what it costs.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using WasmCore;

static class Program
{
    static byte[] Bytes(string name)
    {
        using Stream from = typeof(Program).Assembly.GetManifestResourceStream(name);
        var to = new MemoryStream();
        from.CopyTo(to);
        return to.ToArray();
    }

    // The mean of so many calls in microseconds.
    static double Each(int times, Action act)
    {
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < times; i++)
            act();
        return watch.Elapsed.TotalMilliseconds * 1000 / times;
    }

    static void Costs(TextWriter to, byte[] file, double ready, double call, Instance instance)
    {
        to.WriteLine(
            $"   It costs: {file.Length:N0} bytes to download, {ready:0.0} ms until it is ready, {call:0.0} µs for a call, {instance.Memory?.Size / 1024 ?? 0:N0} KB of memory\n"
        );
    }

    static void Plugin(TextWriter to)
    {
        to.WriteLine("1. A plugin in C, loot.wasm, says what is in a chest");
        byte[] file = Bytes("loot.wasm");
        var watch = Stopwatch.StartNew();
        bool shows = true;
        var imports = new Imports().Add("game", "give", "iii:", c =>
        {
            if (shows)
                to.WriteLine($"   {c.Int(2)} {c.Text(0)}");
            return 0;
        });
        var plugin = new Instance(
            new Module(file),
            imports,
            new Store(new Limits { Fuel = 5_000_000, Bytes = 1 << 20 })
        );
        double ready = watch.Elapsed.TotalMilliseconds;
        plugin.Call("open", 3);
        plugin.Call("open", 7);
        shows = false;
        Costs(to, file, ready, Each(2000, () => plugin.Call("open", 7)), plugin);

        to.WriteLine("2. The same plugin never ends");
        watch.Restart();
        try
        {
            plugin.Call("forever");
        }
        catch (WasmTrap e)
        {
            to.WriteLine($"   {e.Kind}: {e.Message.Split('\n')[0]}");
        }
        to.WriteLine(
            $"   The game goes on after {watch.Elapsed.TotalMilliseconds:0} ms: you choose how many steps a call may take\n"
        );
    }

    static void Script(TextWriter to)
    {
        to.WriteLine("3. A script in JavaScript, shop.js, sells a potion and waits for the player");
        byte[] file = Bytes("quickjs.wasm");
        var watch = Stopwatch.StartNew();
        var game = new Game { Out = to };
        var module = new Module(file);
        var scripts = new ScriptHost().Give(game);
        var store = new Store(new Limits { Fuel = 50_000_000, Bytes = 32 << 20 });
        var engine = new Instance(module, new Wasi().AddTo(scripts.AddTo(new Imports()), module), store);
        engine.Call("_initialize");
        scripts.First(engine);
        scripts.Run(Encoding.UTF8.GetString(Bytes("shop.js")), "shop.js");
        double ready = watch.Elapsed.TotalMilliseconds;
        for (int visit = 0; visit < 2; visit++)
        {
            scripts.Call("shop");
            for (int frame = 0; scripts.IsWaiting; frame++) // your Update
            {
                if (frame == 3)
                    game.Window.SetResult(0); // the player presses yes
                scripts.Update();
            }
        }
        Costs(to, file, ready, Each(2000, () => scripts.Call("worth", 7)), engine);
    }

    static void Event(TextWriter to)
    {
        to.WriteLine("4. An event in JavaScript that became a module, offer.wasm, chooses an offer for each player");
        byte[] file = Bytes("offer.wasm");
        var watch = Stopwatch.StartNew();
        var offer = new Instance(new Module(file), new Imports());
        double ready = watch.Elapsed.TotalMilliseconds;
        string[] names = { "a handful of gems", "a bag of gems", "a chest of gems", "the welcome back" };
        void show(string who, double level, double gold, double days)
        {
            long chosen = offer.Call("choose", Bits.Of(level), Bits.Of(gold), Bits.Of(days));
            int number = (int)Bits.Double(chosen);
            to.WriteLine(
                $"   {who}: "
                    + (
                        number < 0
                            ? "no offer"
                            : $"{names[number]} for {Bits.Double(offer.Call("price", chosen, Bits.Of(days)))} gold"
                    )
            );
        }
        show("A beginner", 1, 200, 0);
        show("Back after nine days", 6, 500, 9);
        show("Without gold", 20, 5, 0);
        Costs(
            to,
            file,
            ready,
            Each(2000, () => offer.Call("choose", Bits.Of(6.0), Bits.Of(500.0), Bits.Of(9.0))),
            offer
        );
    }

    static void Main()
    {
        // .NET translates C# when it first runs, which would count for the engine. So all of it runs once before.
        foreach (TextWriter to in new[] { TextWriter.Null, Console.Out })
        {
            Plugin(to);
            Script(to);
            Event(to);
        }
        Console.WriteLine(
            "Times are of this machine with .NET. A cheap phone takes several times as long: docs/languages.md"
        );
    }
}
