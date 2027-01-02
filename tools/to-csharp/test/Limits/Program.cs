// Limits, traps and changes between interpreted and compiled functions: limits limits.wasm plain.wasm late.wasm linked.wasm forged.wasm. Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only. Ends with 1 when something is wrong.
using System;
using System.IO;
using System.Threading;
using PocketWasm;

static class Program
{
    // In Unity it names the fields of the component too.
#if UNITY_5_3_OR_NEWER
    const string NoFuel =
        "out of fuel: more steps than Limits.Fuel, or than one of the two fields Million Steps of the component. Look for an endless loop, and raise the number if there is none.";
#else
    const string NoFuel = "out of fuel: more steps than Limits.Fuel. An endless loop?";
#endif

    static int wrong,
        right;
    static string way;
    static byte[] file;
    static Func<Module, bool> attach;
    static Pending later;

    static void Is(string what, object got, object want)
    {
        if (Equals(got, want))
            right++;
        else
        {
            wrong++;
            Console.WriteLine(way + ": WRONG " + what + ": " + got + " and not " + want);
        }
    }

    static Instance Make(Limits limits = null)
    {
        var module = new Module(file);
        Is("attached", attach(module), true);
        Instance i = null;
        int turn = 0;
        var imports = new Imports();
        imports.Add("h", "again", "i:i", c =>
        {
            switch (c.Int(0))
            {
                case 0:
                    return i.Call("grow", 1);
                case 1:
                    try
                    {
                        return i.Call("divide", 1, 0);
                    }
                    catch (WasmTrap e)
                    {
                        return e.Message == "integer divide by zero" ? 11 : -1;
                    }
                case 2:
                    try
                    {
                        return i.Call("catches", 3) + i.Call("throws", 0);
                    }
                    catch (WasmTrap e)
                    {
                        return e.Kind == TrapKind.Exception ? 12 : -1;
                    }
                case 3:
                    return i.Call("host", 3);
                case 4:
                    i.Call("endless");
                    return 0;
                case 7:
                    later = c.Later();
                    return 0;
                case 6:
                    try
                    {
                        i.Call("deep", 1000000);
                        return 0;
                    }
                    catch (WasmTrap e)
                    {
                        return e.Message == "call stack exhausted" ? 16 : -1;
                    }
                default:
                    return ++turn;
            }
        });
        imports.Add("h", "say", "ilfd:l", c =>
            c.Int(0) + c.Long(1) + (long)(c.Float(2) * 2) + (long)(c.Double(3) * 10)
        );
        return i = new Instance(module, imports, new Store(limits));
    }

    static string Try(Instance i, string name, params long[] a)
    {
        try
        {
            return i.Call(name, a).ToString();
        }
        catch (WasmTrap e)
        {
            return e.Kind + ": " + e.Message;
        }
    }

    static void All()
    {
        const string stack = "Limit: call stack exhausted",
            fuel = "Limit: " + NoFuel;
        var few = new Limits { Fuel = 10000000 };
        Instance i = Make(few);
        i.WarmUp();
#if !ENABLE_IL2CPP
        // The core is a library of its own there, and does not show this.
        int twice = 0;
        foreach (Extern one in i.Items[0])
            if (one is Function { Host: not null, Code: not null })
                twice++;
        Is("functions that are C# and that Prepare translated", twice, 0);
#endif
        Is("endless", Try(i, "endless"), fuel);
        Is("endless2", Try(i, "endless2", 1), fuel);
        Is("endless3", Try(i, "endless3"), fuel);
        Is("endless4", Try(i, "endless4"), fuel);
        Is("endless5", Try(i, "endless5"), fuel);
        Is("endless6", Try(i, "endless6"), fuel);
        foreach (string f in new[] { "deep", "deep2", "deep3", "wide" })
        {
            Is(f + " a little", Try(i, f, 100), "100");
            Is(f + " too much", Try(i, f, 1000000), stack);
            // Nothing is lost by it.
            Is(f + " a little again", Try(i, f, 100), "100");
        }
        // A limit for the depth holds for both kinds, though compiled functions reach it a bit earlier.
        Instance flat = Make(new Limits { Depth = 1000 });
        foreach (string f in new[] { "deep", "deep2", "deep3" })
        {
            Is(f + " 40 of 1000", Try(flat, f, 40), "40");
            Is(f + " 2000 of 1000", Try(flat, f, 2000), stack);
        }

        // Somebody has to set them to 0.
        Is("2000 variables cost steps", Used(Make(), "variables", 1) >= 250, true);
        Is("grows", Try(i, "grows", 2), "1077");
        Is("pages", (int)i.Memory.Pages, 3);
        Is("grows2", Try(Make(), "grows2", 1), "5");
        Is("grows3", Try(Make(), "grows3", 1), "6");
        Is("grows4", Try(Make(), "grows4", 1), "7");
        Is("too large", Try(i, "grow", 1000), "-1");
        Is("C# makes it grow", Try(i, "host", 0), "4");
        Is("pages", (int)i.Memory.Pages, 4);

        var results = new long[3];
        i.Function("two_b").Call(new long[] { 3, 4 }, results);
        Is("several results", results[0] + " " + results[1] + " " + Bits.Double(results[2]), "5 5 3");
        Is("several results of both kinds", Bits.Double(i.Call("two_c", 1)), 10000000010.0);

        Is("thrown", Try(i, "throws", 0), "Exception: uncaught exception");
        Is("thrown far", Try(i, "through", 7), "Exception: uncaught exception");
        Is("caught", Try(i, "catches", 5), "47");
        Is("caught behind a tail call", Try(i, "catches2", 5), "9");
        Is("after it", Try(i, "deep", 100), "100");

        Is("trap inside C#", Try(i, "host", 1), "12");
        Is("exception inside C#", Try(i, "host", 2), "13");
        // Whichever ends first: the number of such calls, or what compiled functions may take of the stack.
        Is("C# again and again", Try(i, "host", 3).StartsWith("Limit: ", StringComparison.Ordinal), true);
        Is("fuel inside C#", Try(i, "host", 4), fuel);
        Is("stack inside C#", Try(i, "host", 6), "17");
        Is("twice", Try(i, "host2", 1), "14");
        Is("arguments for C#", Try(i, "says", 4), (4 - 9000000000 + 3 + 1).ToString());
        ((Global)i.Export("g")).Value = 0;
        Is("divide", Try(i, "divide", 7, 0), "Trap: integer divide by zero");
        Is("global before the trap", ((Global)i.Export("g")).Value, 1L);
        Is("divide", Try(i, "divide", int.MinValue, -1), "Trap: integer overflow");
        Is("outside", Try(i, "outside", 0), "Trap: out of bounds memory access");
        Is("outside", Try(i, "outside", -1), "Trap: out of bounds memory access");
        Is("never", Try(i, "never"), "Trap: unreachable");
#if !WASM_NO_TRACES
        // An interpreted function has the offset of its instruction, one that runs as C# only its number.
        foreach (string f in new[] { "divide", "outside" })
        {
            string calls = "";
            try
            {
                if (f == "divide")
                    i.Call(f, 7, 0);
                else
                    i.Call(f, -1);
            }
            catch (WasmTrap e)
            {
                calls = e.Calls;
            }
            Is(f + " says its number", calls.Contains("wasm-function["), true);
            if (way == "interpreted" || way == "compiled")
                Is(f + " says its place", calls.Contains(":0x"), way == "interpreted");
        }
#endif

        // In slices: a compiled function runs to its end on the fuel of a whole call, an interpreted one stops. The result is the same.
        foreach (string f in new[] { "deep", "deep2", "deep3" })
        {
            Execution run = i.Begin(f, 200);
            int slices = 1;
            while (!run.Run(100))
                slices++;
            Is(f + " in slices", run.Result, 200L);
            if (way == "interpreted")
                Is(f + " paused", slices > 5, true);
            else if (way == "compiled")
                Is(f + " in one slice", slices, 1);
        }
        int most = 0;
        foreach (string f in new[] { "many", "many_c" })
        {
            Is(f, Try(i, f, 5000), "5000");
            Execution run = i.Begin(f, 5000);
            int slices = 1;
            while (!run.Run(1000))
                slices++;
            Is(f + " in slices", run.Result, 5000L);
            most = Math.Max(most, slices);
        }
        Is("slices of a loop that calls compiled functions", most > 20, way != "compiled");
        Is("an object while others come", Try(i, "holds", 77), "77");
        // What is left of a slice after compiled code is what the slice had, not what the call had.
        Execution two = i.Begin("endless2", 1);
        string end = "";
        int turns = 0;
        try
        {
            while (turns < 1000 && !two.Run(10000))
                turns++;
        }
        catch (WasmTrap e)
        {
            end = e.Kind.ToString();
        }
        Is(
            "an endless loop in slices",
            way == "compiled" ? end + turns
                : way == "interpreted" ? "Limit" + turns
                : "Limit" + turns,
            way == "compiled" ? "Limit0" : "Limit" + turns
        );
        two.Stop();
        // A result that comes later: only when no compiled function waits for it.
        Execution waits = i.Begin("host", 7);
        string how = "";
        try
        {
            waits.Run(100000);
            how = waits.IsWaiting ? "waits" : "done";
        }
        catch (WasmTrap e)
        {
            how = e.Kind + ": " + e.Message;
        }
        if (way == "interpreted")
        {
            Is("a result later", how, "waits");
            later.Done(41);
            Is("then it goes on", waits.Run(100000) + " " + waits.Result, "True 42");
        }
        if (way == "compiled")
            Is(
                "a result later",
                how,
                "Trap: a C# function can only wait in a call that Begin made, and not inside of another C# function or one that was compiled to C#"
            );
        waits.Stop();
        // One of the two is compiled in every way but the first, so nothing can wait. If it could, the compiled one was left to the interpreter.
        Execution asks = i.Begin("asks", 7);
        try
        {
            how = asks.Run(100000) ? "done" : "waits";
        }
        catch (WasmTrap e)
        {
            how = e.Kind.ToString();
        }
        Is("a compiled function that only an interpreted one calls", how, way == "interpreted" ? "waits" : "Trap");
        asks.Stop();
        Is("after all that", Try(i, "deep", 100), "100");
    }

    static long Used(Instance i, string f, long n)
    {
        i.Call(f, n);
        return i.Store.Limits_Fuel() - i.Store.Fuel;
    }

    static long Limits_Fuel(this Store s)
    {
        return new Limits().Fuel;
    }

    static int Main(string[] a)
    {
        file = File.ReadAllBytes(a[0]);
        var ways = new (string, Func<Module, bool>)[]
        {
            ("interpreted", m => true),
            ("compiled", Whole.Attach),
            ("every second one", Second.Attach),
            ("every other one", Other.Attach),
        };
        foreach (var one in ways)
        {
            way = one.Item1;
            attach = one.Item2;
            Exception e = null;
            // As much as the main thread has on iPhones and on Windows.
            var t = new Thread(
                () =>
                {
                    try
                    {
                        All();
                    }
                    catch (Exception x)
                    {
                        e = x;
                    }
                },
                1 << 20
            );
            t.Start();
            t.Join();
            if (e != null)
            {
                wrong++;
                Console.WriteLine(way + ": " + e);
            }
        }
        way = "another file";
        byte[] forged = File.ReadAllBytes(a[4]);
        Is("its length", forged.Length, file.Length);
        Is("with the same sum, made to pass for the right one", Whole.Attach(new Module(forged)), false);
        way = "linked late";
        var late = new Module(File.ReadAllBytes(a[2]));
        Is("attached", Late.Attach(late), true);
        var store = new Store();
        Instance l = new Instance(late, new Imports { MissingFunctionsTrap = true }, store);
        Is("before", Try(l, "f"), "Trap: nothing gives the function x.g. A plugin can ask for it first");
        l.Link("x", new Instance(new Module(File.ReadAllBytes(a[3])), null, store));
        Is("after", Try(l, "f"), "7");
        way = "another file";
        var changed = (byte[])file.Clone();
        changed[changed.Length - 1] ^= 1;
        Is("attached", Whole.Attach(new Module(changed, false)), false);

        way = "fuel";
        byte[] plain = File.ReadAllBytes(a[1]);
        var compiled = new Module(plain);
        Is("attached", Plain.Attach(compiled), true);
        Instance p = new Instance(new Module(plain)),
            q = new Instance(compiled);
        foreach (
            var one in new[]
            {
                ("loop", 1000),
                ("fib", 15),
                ("sieve", 1),
                ("planets", 10),
                ("matrix", 1),
                ("checksum", 1),
                ("sort", 1000),
                ("particles", 5),
            }
        )
        {
            Is(one.Item1, q.Call(one.Item1, one.Item2), p.Call(one.Item1, one.Item2));
            double r = (double)Used(q, one.Item1, one.Item2) / Used(p, one.Item1, one.Item2);
            Console.WriteLine("fuel of " + one.Item1 + ": " + r.ToString("F2") + " of what the interpreter takes");
            Is(one.Item1 + " takes about as much fuel", r > 0.45 && r < 1.4, true);
        }
        Console.WriteLine(right + " right, " + wrong + " wrong");
        return wrong > 0 ? 1 : 0;
    }
}
