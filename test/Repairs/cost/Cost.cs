// cost [MODULES]: what a call of a method costs that nobody repairs, over all of many.py, and of one that Lua, JavaScript or a plugin repairs.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using LiveGame;
using WasmCore;

[Guest]
public sealed partial class Priced
{
    public int Bonus = 3;

    [CanRepair]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public partial int Price(int item, int level);

    [MethodImpl(MethodImplOptions.NoInlining)]
    int OldPrice(int item, int level)
    {
        return item * level + Bonus;
    }

    [GuestHidden]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public int Plain(int item, int level)
    {
        return item * level + Bonus;
    }
}

static class Cost
{
    static double Best(int rounds, Action act)
    {
        double best = double.MaxValue;
        for (int i = 0; i < 7; i++)
        {
            var watch = Stopwatch.StartNew();
            act();
            best = Math.Min(best, watch.Elapsed.TotalMilliseconds * 1e6 / rounds);
        }
        return best;
    }

    static int Main(string[] a)
    {
        var many = new Many();
        var it = new Things { Name = "sword" };
        var one = new Priced();
        int sum = 0;
        const int n = 20000000;
        double plain = Best(n, () =>
            {
                for (int i = 0; i < n; i++)
                    sum += one.Plain(i, 3);
            }),
            marked = Best(n, () =>
            {
                for (int i = 0; i < n; i++)
                    sum += one.Price(i, 3);
            });
        Console.WriteLine(
            "one method, ns a call: plain " + plain.ToString("0.00") + ", with a mark " + marked.ToString("0.00")
        );
        if (All.Count > 0)
        {
            int rounds = 20000000 / All.Count;
            All.Each(many, 1, it);
            long before = GC.GetTotalMemory(true);
            int collections = GC.CollectionCount(0);
            Console.WriteLine(
                All.Count
                    + " methods in turn, ns a call: "
                    + Best(rounds * All.Count, () =>
                        {
                            for (int i = 0; i < rounds; i++)
                                All.Each(many, i, it);
                        })
                        .ToString("0.00")
            );
            Console.WriteLine(
                "garbage: "
                    + (GC.GetTotalMemory(false) - before)
                    + " bytes, "
                    + (GC.CollectionCount(0) - collections)
                    + " collections"
            );
        }
        if (a.Length == 0)
            return sum == 1 ? 1 : 0;
        Repairs repairs = null;
        repairs = new Repairs(new MarkedMethods());
#if !WASM_NO_GUEST_SCRIPTS
        foreach (string language in new[] { "lua", "js" })
        {
            repairs = new Repairs(new MarkedMethods());
            repairs.Failed += (by, method, e) => Console.WriteLine("WRONG " + method + ": " + e.Message);
            var module = new Module(
                File.ReadAllBytes(Path.Combine(a[0], language == "js" ? "quickjs.wasm" : "lua.wasm"))
            );
            var scripts = new ScriptHost();
            repairs.Give(scripts);
            Imports imports = scripts.AddTo(new Imports());
            if (language == "js")
                new Wasi().AddTo(imports, module);
            var engine = new Instance(module, imports);
            engine.Call("_initialize");
            scripts.First(engine);
            bool isLua = language == "lua";
            var load = Stopwatch.StartNew();
            repairs.Run(
                "r",
                scripts,
                isLua
                    ? "repair('Priced.Price', function(p, item, level) return item + level end)"
                    : "repair('Priced.Price', (p, item, level) => item + level)",
                language
            );
            Console.WriteLine(
                language
                    + ", loaded in "
                    + load.Elapsed.TotalMilliseconds.ToString("0.0")
                    + " ms, ns a call: "
                    + Best(20000, () =>
                        {
                            for (int i = 0; i < 20000; i++)
                                sum += one.Price(i, 3);
                        })
                        .ToString("0")
            );
            if (one.Price(5, 3) != 8)
                Console.WriteLine("WRONG");
            repairs.Run(
                "r",
                scripts,
                isLua
                    ? "repair('Priced.Price', function(p, item, level) return old(item, level) + 1 end)"
                    : "repair('Priced.Price', (p, item, level) => old(item, level) + 1)",
                language
            );
            long was = GC.GetTotalMemory(true);
            for (int i = 0; i < 1000; i++)
                sum += one.Price(i, 3);
            Console.WriteLine(
                language
                    + " with the old code, ns a call: "
                    + Best(20000, () =>
                        {
                            for (int i = 0; i < 20000; i++)
                                sum += one.Price(i, 3);
                        })
                        .ToString("0")
                    + ", bytes a call: "
                    + (GC.GetTotalMemory(false) - was) / 1000
            );
            repairs.TakeOut("r");
        }
#endif
#if !WASM_NO_GUEST_PLUGINS
        var plugin = new Module(File.ReadAllBytes(Path.Combine(a[0], "cost.wasm")));
        var host = new GuestHost();
        repairs.Use("p", new Instance(plugin, repairs.AddTo(new Imports(), plugin, host)), host);
        Console.WriteLine(
            "a plugin, ns a call: "
                + Best(1000000, () =>
                    {
                        for (int i = 0; i < 1000000; i++)
                            sum += one.Price(i, 3);
                    })
                    .ToString("0")
        );
        if (one.Price(5, 3) != 8)
            Console.WriteLine("WRONG");
        repairs.TakeOut("p");
#endif
        Console.WriteLine(
            "taken back, ns a call: "
                + Best(n, () =>
                    {
                        for (int i = 0; i < n; i++)
                            sum += one.Price(i, 3);
                    })
                    .ToString("0.00")
        );
        return sum == 1 ? 1 : 0;
    }
}
