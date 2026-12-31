// Modules that tools/to-csharp turned into C#: attack compiled FOLDER [KNOWN], and attack deep FILE, which may end the process. The same program runs with the core alone, where all has to be right too.
using System;
using System.IO;
using System.Threading;
using PocketWasm;

static class CompiledModules
{
    static Instance Make(string folder, string name, Store store = null, Imports imports = null)
    {
        return new Instance(new Module(File.ReadAllBytes(Path.Combine(folder, name + ".wasm"))), imports, store);
    }

    static long Cost(Instance one, long before, params long[] a)
    {
        one.Call("f", a);
        one.Call("f", a);
        return before - one.Store.Fuel;
    }

    public static void All(string folder, Tests t)
    {
        const long fuel = 1000000000;
        Func<Store> store = () => new Store(new Limits { Fuel = fuel });
        // 1000 ifs of six instructions in each of 100 rounds. Two instructions are one step.
        long cost = Cost(Make(folder, "pieces", store()), fuel, 100, 1);
        t.Check("steps in small pieces", cost > 150000, "700,000 instructions cost " + cost);
        long idle = Cost(Make(folder, "pieces", store()), fuel, 100, 0);
        t.Check("steps in pieces that do not run", idle < cost * 0.6, "they cost " + idle + " and with them " + cost);
        // Three ifs in each of 100,000 rounds.
        cost = Cost(Make(folder, "few", store()), fuel, 100000, 1);
        t.Check(
            "steps in few small pieces",
            cost > 600000,
            "1,500,000 instructions, without those that only move something, cost " + cost
        );
        // Each round throws once: it costs some steps, and gives none.
        cost = Cost(Make(folder, "throws", store()), fuel, 1000);
        t.Check("steps that an exception gives back", cost > 5000, "1000 rounds with an exception cost " + cost);

        Instance nan = Make(folder, "nan");
        t.Same(
            "bits of a constant NaN",
            nan.Call("f").ToString("x") + " " + nan.Call("g").ToString("x") + " " + nan.Call("h").ToString("x"),
            "7f95bd0b 7f95bd0b 7ff000000015bd0b"
        );

        Imports late = new Imports();
        late.MissingFunctionsTrap = true;
        var world = store();
        Instance needs = Make(folder, "needs", world, late);
        needs.Link("late", Make(folder, "late", world));
        string got = "";
        foreach (string one in new[] { "f", "through" })
            try
            {
                got += one + " " + needs.Call(one) + ", ";
            }
            catch (WasmTrap e)
            {
                got += one + ": " + e.Message + ", ";
            }
        t.Same("Link reaches compiled code", got, "f 7, through 7, ");

        // Limits.Fuel is there to bound the time, so a step may not take much longer than others.
        // Not with il2cpp: clang needs more than four minutes for this function.
        if (File.Exists(Path.Combine(folder, "variables.wasm")))
        {
            var limits = new Limits { Fuel = fuel };
            Instance variables = Make(folder, "variables", new Store(limits));
            variables.Call("f", 10);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            variables.Call("f", 20000);
            double time = watch.Elapsed.TotalMilliseconds * 1e6;
            long steps = fuel - variables.Store.Fuel;
            t.Check(
                "steps of a function with many variables",
                time / steps < 25,
                steps
                    + " steps took "
                    + (time / 1e6).ToString("F0")
                    + " ms, "
                    + (time / steps).ToString("F1")
                    + " ns each"
            );
        }

        var both = store();
        Instance a = Make(folder, "keeps", both),
            b = Make(folder, "grows", both, new Imports().Add("a", a));
        a.Call("set", b.Call("me"));
        string end = "";
        try
        {
            end = a.Call("f") + " " + a.Call("at8");
        }
        catch (WasmTrap e)
        {
            end = e.Message;
        }
        t.Same("a memory that another module makes grow", end, "99 55");
    }

    // Recursion until a limit, on a thread with as much stack as the main thread of iOS and Windows. When the count of the stack is wrong, the process ends here.
    public static int Deep(string file)
    {
        string end = "";
        var thread = new Thread(
            () =>
            {
                var one = Make(Path.GetDirectoryName(file), Path.GetFileNameWithoutExtension(file));
                end = one.Call("go", 5) + ", ";
                try
                {
                    end += one.Call("go", 10000000);
                }
                catch (WasmTrap e)
                {
                    end += e.Message;
                }
            },
            1 << 20
        );
        thread.Start();
        thread.Join();
        Console.WriteLine(end);
        return end == "5, call stack exhausted" ? 0 : 1;
    }
}
