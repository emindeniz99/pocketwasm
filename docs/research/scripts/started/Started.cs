// A started QuickJS as an ordinary module, beside a plain start and a SavedStart: app quickjs.wasm started.wasm FOLDER ROUNDS. The best of ROUNDS, in milliseconds. run.sh makes it.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;
using PocketWasm.Samples;

/// <summary>What a game would need to do it on the device: 60 lines, and started.wasm.</summary>
sealed class Tool
{
    readonly Instance tool;
    Instance running;

    public Tool(Module module)
    {
        var imports = new Imports()
            .Add("state", "global", "iii:l", c => ((Global)running.Export(c.Text(0))).Value)
            .Add("state", "size", "ii:i", c => Of(c.Text(0)).Size)
            .Add("state", "read", "iii:", c => Read(c));
        tool = new Instance(module, imports, new Store(new Limits { Fuel = long.MaxValue }));
    }

    Memory Of(string name)
    {
        return (Memory)running.Export(name);
    }

    long Read(Call c)
    {
        Memory from = Of(c.Text(0)),
            to = (Memory)tool.Export("memory");
        const int Piece = 1 << 16;
        for (int i = 0; i < (int)from.Size; i += Piece)
            to.Write(c.Int(2) + i, from.Read(i, Piece));
        return 0;
    }

    byte[] Do(string what, byte[] file)
    {
        var memory = (Memory)tool.Export("memory");
        long at = tool.Call("room", file.Length);
        ((Memory)tool.Export("memory")).Write((int)at, file);
        long r = tool.Call(what, at, file.Length);
        int length = (int)(r >> 33);
        byte[] result = memory.Read((int)r, length).ToArray();
        tool.Call("done", (int)r, length);
        tool.Call("done", at, file.Length);
        return (r >> 32 & 1) == 0 ? result : throw new Exception(Encoding.UTF8.GetString(result));
    }

    public byte[] Instrument(byte[] file)
    {
        return Do("instrument", file);
    }

    public byte[] Snapshot(byte[] file, Instance started)
    {
        running = started;
        return Do("snapshot", file);
    }
}

static class Program
{
    static double Best(int rounds, Action f)
    {
        double best = double.MaxValue;
        for (int i = 0; i < rounds; i++)
        {
            if (i % 8 == 0)
                GC.Collect();
            long t = Stopwatch.GetTimestamp();
            f();
            best = Math.Min(best, (Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency);
        }
        return best;
    }

    // The library of docs/research/2026-12-25-saved-start/Start.cs: classes with methods, and a list of objects.
    static string Library(int classes)
    {
        var b = new StringBuilder("const all = [];\n");
        for (int i = 0; i < classes; i++)
            b.Append("class Item")
                .Append(i)
                .Append(" {\n\tconstructor(price, level) { this.price = price; this.level = level; this.tags = ['a', 'b', 'c" + i + "']; }\n\tget cost() { return Math.round(this.price * (1 + this.level / 10)); }\n")
                .Append("\tcanBuy(player) { if (player.gold < this.cost) return `needs ${this.cost - player.gold} more`; return player.level >= this.level; }\n")
                .Append("\tbuy(player) { const r = this.canBuy(player); if (r !== true) throw new Error(r); player.gold -= this.cost; player.items.push(this); }\n}\n")
                .Append("for (let i = 0; i < 10; i++) all.push(new Item")
                .Append(i)
                .Append("(i * 10, i));\n");
        return b.ToString();
    }

    static string F(double x)
    {
        return x.ToString("0.0");
    }

    // What stays in memory of a module read from FILE and an instance of it: bytes that C# holds, after a collection.
    static long Held(Func<object> make)
    {
        long before = GC.GetTotalMemory(true);
        object all = make();
        long held = GC.GetTotalMemory(true) - before;
        GC.KeepAlive(all);
        return held;
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        byte[] file = File.ReadAllBytes(a[0]),
            toolFile = File.ReadAllBytes(a[1]);
        int rounds = int.Parse(a[3]);
        var module = new Module(file);
        Console.WriteLine("QuickJS read and checked " + F(Best(rounds, () => new Module(file))) + " ms, not checked " + F(Best(rounds, () => new Module(file, false))) + " ms");
        Console.WriteLine("the tool read and checked " + F(Best(3, () => new Module(toolFile))) + " ms, not checked " + F(Best(3, () => new Module(toolFile, false))) + " ms");
        var toolModule = new Module(toolFile, false);
        Console.WriteLine("| library | plain start | saved start | started module: begins | reads, not checked | reads, checked | file | made on the device: instrument | start | snapshot | a script after a saved start | after the started module |");
        Console.WriteLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
        foreach (int classes in new[] { 0, 10, 100, 400 })
        {
            string library = Library(classes),
                path = Path.Combine(a[2], "quickjs" + classes);
            QuickJs scripts = null;
            Func<Imports> imports = () =>
            {
                scripts = new QuickJs();
                scripts.Give("log", x => null);
                Imports i = scripts.AddTo(new Imports { MissingFunctionsTrap = true });
                new Wasi().AddTo(i, module);
                return i;
            };
            Action<Instance> first = x =>
            {
                x.Call("_initialize");
                scripts.First(x);
                scripts.Run(library);
            };
            Func<Store> store = () => new Store();
            Func<double> script = () => (double)scripts.Run("all.reduce((s, x) => s + x.cost, 0)");
            Instance on = null;
            double normal = Best(rounds, () =>
            {
                Imports i = imports();
                on = new Instance(module, i, store());
                first(on);
            });
            double want = script();

            var saved = new SavedStart(path, 1);
            saved.Start(module, imports(), store, first);
            Action again = () =>
            {
                on = saved.Start(module, imports(), store, first);
                if (!saved.WasSaved)
                    throw new Exception("not a saved start");
            };
            double next = Best(rounds, again),
                savedScript = double.MaxValue;
            for (int i = 0; i < rounds; i++)
            {
                again();
                scripts.Use(on);
                savedScript = Math.Min(savedScript, Best(1, () => script()));
            }

            // On the device, once: the tool, the start with the functions of the game, the tool.
            byte[] instrumented = null,
                started = null;
            Tool tool = null;
            double t1 = Best(1, () =>
                {
                    tool = new Tool(toolModule);
                    instrumented = tool.Instrument(file);
                }),
                t2 = Best(1, () =>
                {
                    Imports i = imports();
                    on = new Instance(new Module(instrumented, false), i, store());
                    first(on);
                }),
                t3 = Best(1, () => started = tool.Snapshot(file, on));
            File.WriteAllBytes(path + "-started.wasm", started);
            // Made by make.mjs from the library that the first run writes. From here on it stands for the one of the device.
            if (File.Exists(path + "-node.wasm"))
                started = File.ReadAllBytes(path + "-node.wasm");
            File.WriteAllText(path + ".js", library);

            var made = new Module(started);
            Action begin = () => on = new Instance(made, imports(), store());
            double begins = Best(rounds, begin),
                reads = Best(rounds, () => new Module(started, false)),
                checks = Best(rounds, () => new Module(started)),
                startedScript = double.MaxValue;
            for (int i = 0; i < rounds; i++)
            {
                begin();
                scripts.Use(on);
                startedScript = Math.Min(startedScript, Best(1, () => { if (script() != want) throw new Exception("another result"); }));
            }
            Console.WriteLine("| " + (library.Length / 1000.0).ToString("0") + " KB | " + F(normal) + " | " + F(next) + " | " + F(begins) + " | " + F(reads) + " | " + F(checks) + " | " + started.Length / 1000 + " KB | " + F(t1) + " | " + F(t2) + " | " + F(t3) + " | " + F(savedScript) + " | " + F(startedScript) + " |");
            File.WriteAllBytes(path + "-begins.wasm", started);
            long heldSaved = Held(() =>
                {
                    var m = new Module(File.ReadAllBytes(a[0]), false);
                    return new object[] { m, saved.Start(m, imports(), store, first) };
                }),
                heldStarted = Held(() =>
                {
                    var m = new Module(File.ReadAllBytes(path + "-begins.wasm"), false);
                    return new object[] { m, new Instance(m, imports(), store()) };
                });
            Console.Error.WriteLine("held in memory with a library of " + library.Length / 1000 + " KB: saved start " + heldSaved / 1000 + " KB, started module " + heldStarted / 1000 + " KB");
        }
        return 0;
    }
}
