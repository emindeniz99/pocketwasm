// components hostile FOLDER [NAME]: small components that ask for much beside what they pay for, from hostile.py. Each has to end soon, in a WasmTrap or a result, and C# may hold little more than the limit says. run.sh gives each a process of its own, for some of them once ended it, where no catch sees anything. Without NAME all in this one.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using PocketWasm;

static class Hostile
{
    static int wrong;
    static string folder;

    // Of this process and not of the clock, for other programs run beside it.
    static double Seconds()
    {
#if NET
        return Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds;
#else
        return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
#endif
    }

    static ComponentFile Read(string name, bool check = true)
    {
        return new ComponentFile(File.ReadAllBytes(Path.Combine(folder, name + ".wasm")), check, 16 << 20);
    }

    static string End(Func<string> run)
    {
        try
        {
            return run();
        }
        catch (WasmTrap e)
        {
            return e.Kind.ToString();
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message;
        }
    }

    // most: seconds and megabytes.
    static void Try(string name, string want, double seconds, int megabytes, Func<string> run)
    {
        long before = GC.GetTotalMemory(true);
#if !NET
        // Mono takes three times as long, and there is only the clock.
        seconds *= 6;
#endif
        double start = Seconds();
        string got = End(run);
        double took = Seconds() - start;
        long holds = Held - before >> 20;
        Held = 0;
        bool isRight = got == want && took <= seconds && holds <= megabytes;
        if (!isRight)
            wrong++;
        Console.WriteLine(
            (isRight ? "right " : "WRONG ")
                + name
                + ": "
                + got
                + (got == want ? "" : ", want " + want)
                + "; "
                + took.ToString("0.00")
                + " s, C# holds "
                + Math.Max(0, holds)
                + " MB more"
        );
    }

    // What C# holds while the store is still there.
    static long Held;

    static void Look(object store)
    {
        Held = GC.GetTotalMemory(true);
        GC.KeepAlive(store);
    }

    static Limits Small(long fuel = 100000000)
    {
        return new Limits { Bytes = 16 << 20, Fuel = fuel };
    }

    // A call that waits for the game, and goes on when the game answers.
    static string Waits(string name, int calls)
    {
        var asked = new List<HostCall>();
        var one = new ComponentInstance(Read(name), new ComponentImports().Add("later", c =>
            {
                asked.Add(c);
                return c.Later();
            }));
        var all = new ComponentCall[calls];
        for (int i = 0; i < calls; i++)
            all[i] = one.Begin("run");
        for (int k = 0; k < 10; k++)
            foreach (ComponentCall call in all)
                call.Run(100000);
        string said = "";
        foreach (ComponentCall call in all)
            said +=
                call.IsDone ? "done "
                : call.IsWaiting ? "waits "
                : "runs ";
        foreach (HostCall c in asked)
            c.Done();
        foreach (ComponentCall call in all)
        {
            for (int k = 0; k < 100 && !call.Run(100000); k++) { }
            said += call.IsDone;
        }
        return said;
    }

    // Runs to its end with a store of this size, and looks what C# holds then.
    static string Fills(
        string name,
        string function,
        object argument,
        ComponentImports imports = null,
        Action between = null
    )
    {
        var store = new Store(Small());
        var one = new ComponentInstance(Read(name), imports, store);
        try
        {
            ComponentCall call = one.Begin(function, argument);
            for (int k = 0; k < 2000 && !call.Run(50000); k++)
                between?.Invoke();
            return call.IsDone ? "done" : "runs on";
        }
        finally
        {
            Look(store);
            GC.KeepAlive(one);
        }
    }

    static string Starts(string name, ComponentImports imports = null, bool check = true)
    {
        ComponentFile file = Read(name, check);
        var store = new Store(Small());
        ComponentInstance one = null;
        try
        {
            one = new ComponentInstance(file, imports, store);
            return "starts";
        }
        finally
        {
            Look(store);
            GC.KeepAlive(one);
        }
    }

    static string Calls(string name, string function, long fuel)
    {
        new ComponentInstance(Read(name), null, new Store(Small(fuel))).Call(function);
        return "done";
    }

    static void All(string only)
    {
        void one(string name, Action run)
        {
            if (only == null || only == name)
                run();
        }
#if !WASM_NO_ASYNC
        one("itself", () => Try("a component that waits for itself", "waits True", 1, 20, () => Waits("itself", 1)));
        one("chain", () =>
            Try("two calls down a chain of 40 components", "waits waits TrueTrue", 1, 20, () => Waits("chain", 2))
        );
        one("tuples", () =>
            Try("streams of a type that looks like another one", "Limit", 1, 20, () => Calls("tuples", "run", 100000))
        );
        one("records", () => Try("the same with long names", "Limit", 2, 20, () => Calls("records", "run", 20000)));
        one("results", () =>
            Try("results of a type that looks like another one", "done Limit", 1, 20, () =>
            {
                var it = new ComponentInstance(Read("results"), null, new Store(Small(1000000)));
                it.Call("run");
                return "done " + End(() => Calls("results", "run", 50000));
            })
        );
        one("borrowed", () =>
            Try("handles that waiting calls have on loan", "Limit", 4, 60, () => Fills("borrowed", "run", 200u))
        );
        one("borrowed", () =>
            Try("handles that calls have on loan and give back", "done", 4, 20, () => Fills("borrowed", "lend", 30u))
        );
        // The game forgets the calls, answers them after each slice, or asks whether somebody still wants them.
        foreach (string game in new[] { "forgets", "answers", "asks" })
            one("given-up", () =>
                Try(
                    "calls that a component gives up, and the game " + game,
                    game == "forgets" ? "Limit" : "done",
                    4,
                    30,
                    () =>
                    {
                        var open = new List<HostCall>();
                        return Fills(
                            "given-up",
                            "cancel",
                            2000u,
                            new ComponentImports().Add("load", c =>
                            {
                                if (game != "forgets")
                                    open.Add(c);
                                return c.Later();
                            }),
                            () =>
                            {
                                foreach (HostCall c in open)
                                    if (game == "answers")
                                        c.Done(1u);
                                    else if (!c.IsCancelled)
                                        throw new InvalidOperationException("the game does not hear of it");
                                open.Clear();
                            }
                        );
                    }
                )
            );
        one("given-up", () =>
            Try("calls that are over, and whose handles a component keeps", "done", 4, 20, () =>
                Fills("given-up", "keep", 2000u, new ComponentImports().Add("load", c =>
                    {
                        c.Later().Done(1u);
                        return null;
                    }))
            )
        );
        // Each of these calls lets the others run, and that looks at all the calls that were given up: steps, as for those that wait.
        one("given-up-start", () =>
            Try("calls that a component gives up while it starts", "Limit", 2, 20, () =>
            {
                ComponentImports game = new ComponentImports().Add("later", c => c.Later());
                return new ComponentInstance(Read("given-up-start"), game, new Store(Small(10000000))) == null
                    ? ""
                    : "starts";
            })
        );
#endif
        foreach (string thief in new[] { "thief", "thief-alone" })
            one(thief, () =>
                Try("a stranger that wants a function as a resource: " + thief, "5 Unlinkable 5", 2, 20, () =>
                {
                    string said = "";
                    ComponentImports imports = new ComponentImports()
                        .Add("game:host/log@1.0.0", "say", c =>
                        {
                            said += c[0] + " ";
                            return null;
                        })
                        .Add("say", c => null);
                    new ComponentInstance(Read("honest"), imports).Call("run");
                    said += End(() => new ComponentInstance(Read(thief), imports) == null ? "" : "starts") + " ";
                    new ComponentInstance(Read("honest"), imports).Call("run");
                    return said.Trim();
                })
            );
        one("giver", () =>
            Try("a resource that two components name and the game does not", "5", 2, 20, () =>
            {
                var store = new Store();
                ComponentImports imports = new ComponentImports().Add("game:host/things@1.0.0", "make", c => "a");
                imports.Add(new ComponentInstance(Read("taker"), imports, store));
                return new ComponentInstance(Read("giver"), imports, store).Call("run").ToString();
            })
        );
        one("long-import", () =>
            Try("a long name that modules import often", "Limit", 2, 20, () => Starts("long-import"))
        );
        one("long-import", () =>
            Try("the same when nobody checks the file", "Limit", 2, 20, () => Starts("long-import", null, false))
        );
        one("long-start", () =>
            Try("a component with a long name, started often", "Limit", 2, 40, () => Starts("long-start"))
        );
        one("long-link", () =>
            Try("a component with a module that links a long name, started often", "Limit", 2, 40, () =>
                Starts("long-link")
            )
        );
        one("many-imports", () =>
            Try("a large interface, imported often", "Limit", 3, 60, () => Starts("many-imports"))
        );
        one("many-exports", () =>
            Try("a large interface, exported often", "Limit", 3, 60, () => Starts("many-exports", Nothing()))
        );
        one("many-parameters", () =>
            Try("functions with many parameters", "Limit", 2, 60, () => Starts("many-parameters"))
        );
        one("long-interface", () =>
            Try("many resources of an interface with a long name", "Limit", 2, 60, () => Starts("long-interface"))
        );
        one("long-functions", () =>
            Try("many functions of an interface with a long name", "Limit", 2, 60, () =>
                Starts("long-functions", Nothing())
            )
        );
#if !WASM_NO_VALIDATOR
        // Only the check compares these.
        one("long-import-of-a-type", () =>
            Try("the same of a module that is imported", "Limit", 2, 20, () => Starts("long-import-of-a-type"))
        );
        one("long-label", () =>
            Try("types with a long name, compared often", "Limit", 2, 20, () => Starts("long-label"))
        );
        one("module-types", () =>
            Try("types of modules, compared often", "Limit", 2, 20, () => Starts("module-types"))
        );
        one("many-types", () =>
            Try("a large interface, given to others often", "Limit", 3, 60, () => Starts("many-types"))
        );
#endif
    }

    static ComponentImports Nothing()
    {
        return new ComponentImports { MissingFunctionsTrap = true };
    }

    public static int Run(string[] a)
    {
        folder = a[1];
        All(a.Length > 2 ? a[2] : null);
        return wrong == 0 ? 0 : 1;
    }
}
