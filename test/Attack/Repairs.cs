// Ways around the repairs of the first faults: what stays counted after a call that failed, what is looked at only when a call goes well, and the same mistakes in other places.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using PocketWasm;
using static Build;

static class Repairs
{
    static readonly byte[] none = null;
    const string WASI = "wasi_snapshot_preview1";

    public static void All(Tests t)
    {
        Growing(t);
        Fuel(t);
        References(t);
        Results(t);
        Kept(t);
#if !WASM_NO_EXCEPTIONS
        Exceptions(t);
#endif
#if !WASM_NO_TRACES
        Names(t);
#endif
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        Starts(t);
#endif
        Lies(t);
#if !WASM_NO_STACKS
        Tables(t);
#endif
#if !WASM_NO_LOADER && WASM_SIGNATURES
        Versions(t);
        Files(t);
#endif
    }

    // ---- memory.grow and table.grow that have no fuel for the copy: the bytes were taken before

    static void Growing(Tests t)
    {
        foreach (bool table in new[] { false, true })
        {
            byte[] grow = table ? Join(0xD0, Func, 0x20, 0, 0xFC, 15, 0) : Join(0x20, 0, 0x40, 0);
            var one = Misbehave.Make(
                new Build()
                    .Type("i", "i")
                    .Function(0, none, grow)
                    .Add(4, Func, 0, 1)
                    .Add(5, 0, 1)
                    .Export("f", 0, 0)
                    .Bytes(),
                null,
                new Limits { Bytes = 32 << 20, Fuel = 10000 }
            );
            long before = one.Store.BytesUsed;
            string ends = "";
            for (int i = 0; i < 20; i++)
                ends = Misbehave.End(() => one.Call("f", table ? 1000000 : 100));
            string name = table ? "table.grow" : "memory.grow";
            // With pieces a memory grows without a copy, so little fuel is enough. Then what counts has to be there.
            long there = table ? 0 : one.Memory.Pages - 1 << 16;
            t.Check(
                name + " without fuel takes nothing",
                (ends == "Limit" || there > 0) && one.Store.BytesUsed - before - there < 1 << 16,
                "after 20 calls that failed ("
                    + ends
                    + ") "
                    + (one.Store.BytesUsed - before >> 10)
                    + " KB more count, and growing by one gives "
                    + one.Call("f", 1)
            );
        }
    }

    // ---- fuel that a module gets back, or that C# gives

    static void Fuel(Tests t)
    {
        // C# gives all the fuel there is, and calls the module again before it returns.
        Instance one = null;
        var imports = new Imports().Add("e", "h", ":", c =>
        {
            c.Caller.Store.Fuel = long.MaxValue;
            one.Call("g");
            return 0;
        });
        one = Misbehave.Make(
            new Build()
                .Type()
                .Add(2, "e", "h", 0, 0)
                .Function(0, none, 0x10, 0)
                .Function(
                    0,
                    none,
                    0x02,
                    0x40,
                    0x23,
                    0,
                    0x45,
                    0x0D,
                    0,
                    Repeat(50, 0x41, 1, 0x24, 0),
                    0x0B,
                    // A loop that goes back until the variable is 0 again, for only there somebody looks at the fuel.
                    Join(0x03, 0x40, 0x23, 0, 0x41, 1, 0x6A, 0x41, 3, 0x71, 0x24, 0, 0x23, 0, 0x0D, 0, 0x0B)
                )
                .Add(6, I32, 1, 0x41, 0, 0x0B)
                .Export("f", 0, 1)
                .Export("g", 0, 2)
                .Bytes(),
            imports
        );
        one.Call("g");
        t.Same("fuel-highest-inside", Misbehave.End(() => one.Call("f")), "returned");

        // A module that catches traps through C#, as Lua's pcall does. What fails inside must not give fuel.
        foreach (string how in new[] { "random_get", "readme" })
        {
            int calls = 0;
            Instance two = null;
            byte[] b = new Build()
                .Type()
                .Type("ii", "i")
                .Add(2, "e", "try", 0, 0)
                .Add(2, how == "readme" ? "e" : WASI, how, 0, 1)
                .Add(5, 0, 1)
                .Function(0, none, 0x03, 0x40, 0x10, 0, 0x0C, 0, 0x0B)
                .Function(0, none, 0x41, 0, 0x41, S(int.MinValue), 0x10, 1, 0x1A)
                .Export("f", 0, 2)
                .Export("g", 0, 3)
                .Bytes();
            var module = new Module(b);
            // The way that README.md shows: "take fuel for it: c.Spend(length)".
            var gives = new Imports().Add("e", "readme", "ii:i", c =>
            {
                c.Spend(c.Int(1));
                c.Bytes(0);
                return 0;
            });
#if !WASM_NO_WASI
            new Wasi().AddTo(gives, module);
#else
            if (how != "readme")
                continue;
#endif
            gives.Add("e", "try", ":", c =>
            {
                if (++calls > 100000)
                    throw new InvalidOperationException();
                try
                {
                    two.Call("g");
                }
                catch (WasmTrap e) when (e.Kind == TrapKind.Trap) { }
                return 0;
            });
            two = new Instance(module, gives, new Store(new Limits { Fuel = 100000 }));
            string end = Misbehave.End(() => two.Call("f"));
            t.Check(
                "a length below zero gives no fuel: " + how,
                end == "Limit",
                "with 100,000 steps still running after " + calls + " calls that trap: " + end
            );
        }
    }

    // ---- a function of C# whose type the module chooses gives a number, and the module says that it is a function

    static void References(Tests t)
    {
#if !WASM_NO_WASI
        var store = new Store();
        // Another module in the store. It gives nothing away.
        var secret = new Build().Type("", "i");
        for (int i = 0; i < 70; i++)
            secret.Function(0, none, 0x41, S(4242));
        new Instance(new Module(secret.Bytes()), null, store);
        string end = "";
        string how = Misbehave.End(() =>
        {
            var thief = new Module(
                new Build()
                    .Type("", "i")
                    .Type("", "r")
                    .Add(2, WASI, "sock_shutdown", 0, 1)
                    .Add(4, Func, 0, 1)
                    .Function(0, none, 0x41, 0, 0x10, 0, 0x26, 0, 0x41, 0, 0x11, 0, 0)
                    .Export("f", 0, 1)
                    .Bytes()
            );
            end = "gives " + new Instance(thief, new Wasi().AddTo(new Imports(), thief), store).Call("f");
        });
        t.Check(
            "a number is no function",
            end != "gives 4242",
            "a module calls a function of another module that nobody gave it, and gets its 4242"
        );
#endif
    }

    // ---- a third result that the module does not have

    static void Results(Tests t)
    {
        var imports = new Imports().Add("e", "h", null, c =>
        {
            c.SetResult(1, 7);
            c.SetResult(2, 8);
            return 6;
        });
        const int registers = 1000;
        string bad = "";
        // The call stands at each of the last places of the stack.
        for (int variables = registers - 30; variables < registers; variables++)
        {
            byte[] b = new Build()
                .Type()
                .Type("", "i")
                .Add(2, "e", "h", 0, 1)
                .Function(0, Join(1, U(variables), I32), 0x10, 0, 0x1A)
                .Export("f", 0, 1)
                .Bytes();
            string end = Misbehave.End(() =>
                Misbehave.Make(b, imports, new Limits { Registers = registers }).Call("f")
            );
            if (end != "returned" && end != "Limit" && end != "Trap")
                bad = variables + " variables: " + end;
        }
        t.Same("a result that the module does not have", bad, "");
    }

    // ---- lists that a module makes long

    static void Kept(Tests t)
    {
#if !WASM_NO_EXCEPTIONS
        const long limit = 32 << 20;
        var b = new Build().Type();
        const int functions = 8;
        for (int i = 0; i < functions; i++)
            b.Function(0, none, 0x1F, 0x40, U(200000), Repeat(200000, 2, 0), 0x0B).Export("f" + i, 0, i);
        byte[] file = b.Bytes();
        string end = "";
        long kept = Misbehave.Kept(
            () =>
            {
                Instance one = null;
                end = Misbehave.End(() =>
                {
                    one = Misbehave.Make(file, null, new Limits { Bytes = limit });
                    for (int i = 0; i < functions; i++)
                        one.Call("f" + i);
                });
                return one;
            },
            out long counted
        );
        t.Note(
            "  catch clauses, a file of "
                + (file.Length >> 10)
                + " KB: keeps "
                + (kept >> 20)
                + " MB, counts "
                + (counted >> 20)
                + " MB, limit "
                + (limit >> 20)
                + " MB: "
                + end
        );
        t.Check(
            "memory: catch clauses of several functions",
            kept < limit * 2 + file.Length,
            "keeps " + (kept >> 20) + " MB, and the limit is " + (limit >> 20) + " MB"
        );
#endif
        // Types with 900 parameters, each another one: 2.6 MB of a file that became 30 MB of lists, and each counted as 100 bytes.
        var types = new Build();
        for (int i = 0; i < 3000; i++)
        {
            byte[] takes = Repeat(900, I32);
            for (int k = 0; k < 12; k++)
                takes[k] = (i >> k & 1) == 0 ? I32 : I64;
            types.Type(Join(U(900), takes), new byte[] { 0 });
        }
        byte[] many = types.Bytes();
        foreach (int megabytes in new[] { 16, 256 })
            t.Same(
                "memory: large types, and maxBytes is " + megabytes + " MB",
                Misbehave.End(() => new Module(many, true, (long)megabytes << 20)),
                megabytes == 16 ? "Limit" : "returned"
            );
#if !WASM_NO_WASI
        // The names that a module wants of WASI go into the game's own dictionary, and the names that it exports too when another one gets them.
        const string prefix = "22:" + WASI;
        int state = 5381;
        for (int i = 1; i < prefix.Length; i += 2)
            state = unchecked(state * 33 ^ prefix[i]);
        List<string> same = Misbehave.SameHash(12000, state);
        string padding = new string('-', same[0].Length - 5);
        t.Note(
            "  names of imports with the old hash code: "
                + same.Count
                + ", "
                + (
                    Misbehave.OldHash(prefix + same[0]) == Misbehave.OldHash(prefix + same[same.Count - 1])
                        ? "equal"
                        : "NOT EQUAL"
                )
        );
        Func<Func<int, string>, long> time = name =>
        {
            var m = new Build().Type();
            for (int i = 0; i < 12000; i++)
                m.Add(2, WASI, name(i), 0, 0);
            var module = new Module(m.Bytes());
            long ms = 0;
            for (int i = 0; i < 2; i++)
                ms = Misbehave.Milliseconds(() => new Wasi().AddTo(new Imports(), module));
            return ms;
        };
        long plain = time(i => padding + (10000 + i)),
            equal = time(i => same[i]);
        t.Check(
            "imports with one hash code",
            equal < 20 * plain + 200,
            "12,000 names take " + equal + " ms, others " + plain + " ms"
        );
#endif
    }

#if !WASM_NO_EXCEPTIONS
    static byte[] Module()
    {
        // make: keeps an exception with 42 in a global. get: throws it again and gives the 42. fill: for ever new exceptions. many(n): so many exceptions of 1000 values into the table, then for ever new ones. clear: empties the table.
        byte[] drop = Join(0x02, Exn, 0x1F, 0x40, 1, 3, 0, 0x08, 1, 0x0B, 0x00, 0x0B, 0x1A);
        return new Build()
            .Type()
            .Type("i", "")
            .Type("", "i")
            .Type(Types(1000, I64), U(0))
            .Add(13, 0, 1)
            .Add(13, 0, 0)
            .Add(13, 0, 3)
            .Add(6, Exn, 1, 0xD0, Exn, 0x0B)
            .Add(4, Exn, 0, U(3000))
            .Function(0, none, 0x02, Exn, 0x1F, 0x40, 1, 3, 0, 0x41, 42, 0x08, 0, 0x0B, 0x00, 0x0B, 0x24, 0)
            .Export("make", 0, 0)
            .Function(2, none, 0x02, I32, 0x1F, 0x40, 1, 0, 0, 0, 0x23, 0, 0x0A, 0x0B, 0x00, 0x0B)
            .Export("get", 0, 1)
            .Function(0, none, 0x03, 0x40, drop, 0x0C, 0, 0x0B)
            .Export("fill", 0, 2)
            .Function(
                1,
                none,
                0x03,
                0x40,
                0x20,
                0,
                0x41,
                1,
                0x6B,
                0x22,
                0,
                0x02,
                Exn,
                0x1F,
                0x40,
                1,
                3,
                0,
                Repeat(1000, 0x42, 1),
                0x08,
                2,
                0x0B,
                0x00,
                0x0B,
                0x26,
                0,
                0x20,
                0,
                0x0D,
                0,
                0x0B,
                0x03,
                0x40,
                drop,
                0x0C,
                0,
                0x0B
            )
            .Export("many", 0, 3)
            .Function(0, none, 0x41, 0, 0xD0, Exn, 0x41, S(3000), 0xFC, 17, 0)
            .Export("clear", 0, 4)
            // small(n): exceptions without values into the places from n on, until the memory is full. hole(n): one place is free again, and then for ever new ones.
            .Function(
                1,
                none,
                0x03,
                0x40,
                0x20,
                0,
                0x02,
                Exn,
                0x1F,
                0x40,
                1,
                3,
                0,
                0x08,
                1,
                0x0B,
                0x00,
                0x0B,
                0x26,
                0,
                0x20,
                0,
                0x41,
                1,
                0x6A,
                0x21,
                0,
                0x0C,
                0,
                0x0B
            )
            .Export("small", 0, 5)
            .Function(1, none, 0x20, 0, 0xD0, Exn, 0x26, 0, 0x03, 0x40, drop, 0x0C, 0, 0x0B)
            .Export("hole", 0, 6)
            .Function(
                1,
                none,
                0x03,
                0x40,
                0x20,
                0,
                0x41,
                1,
                0x6B,
                0x22,
                0,
                0x02,
                Exn,
                0x1F,
                0x40,
                1,
                3,
                0,
                Repeat(1000, 0x42, 1),
                0x08,
                2,
                0x0B,
                0x00,
                0x0B,
                0x26,
                0,
                0x20,
                0,
                0x0D,
                0,
                0x0B
            )
            .Export("big", 0, 7)
            .Bytes();
    }

    static void Exceptions(Tests t)
    {
        // The fuel ends at each place, also in the middle of the collector. What a global holds has to be there afterwards.
        byte[] b = Module();
        var module = new Module(b);
        string bad = "";
        int lost = 0;
        for (int fuel = 1000; fuel < 6000; fuel++)
        {
            var one = new Instance(module, null, new Store(new Limits { Fuel = fuel }));
            one.Call("make");
            Misbehave.End(() => one.Call("fill"));
            string end = "";
            long got = 0;
            end = Misbehave.End(() => got = one.Call("get"));
            if (end != "returned" || got != 42)
            {
                if (lost++ == 0)
                    bad = "with " + fuel + " steps the global has lost its exception: " + end + " " + got;
            }
        }
        t.Check("a collection without fuel loses nothing", lost == 0, bad + ", " + lost + " of 5000 times");

        // Calls that end by a limit, for ever: what they left is garbage and must not count for good.
        string counts = "";
        foreach (int fuel in new[] { 40000, 3000000 })
        {
            var two = new Instance(module, null, new Store(new Limits { Fuel = fuel, Bytes = 8 << 20 }));
            long first = 0,
                most = 0;
            for (int i = 0; i < 3000; i++)
            {
                string end = Misbehave.End(() =>
                    two.Call(
                        i % 2 == 0 || fuel < 100000 ? "fill" : "many",
                        i % 2 == 0 ? new long[0]
                            : fuel < 100000 ? new long[0]
                            : new long[] { 2000 }
                    )
                );
                Misbehave.End(() => two.Call("clear"));
                if (i == 100)
                    first = two.Store.BytesUsed;
                most = Math.Max(most, two.Store.BytesUsed);
                if (fuel > 100000 && i > 60)
                    break;
            }
            counts +=
                fuel
                + " steps: "
                + (first >> 10)
                + " KB after 100 calls, "
                + (two.Store.BytesUsed >> 10)
                + " KB at the end; ";
            string make = Misbehave.End(() => two.Call("make"));
            if (make != "returned")
                counts += "then make: " + make + "; ";
        }
        t.Note("  exceptions of calls that failed: " + counts);
        t.Check("exceptions of calls that failed", counts.IndexOf("make") < 0, counts);

        // The memory is full of exceptions that are in use, so each new one makes the collector look at all of them.
        const long steps = 3000000,
            size = 27 << 20;
        var three = new Instance(module, null, new Store(new Limits { Fuel = steps * 10, Bytes = size }));
        // The code has to be there before the memory is full.
        Misbehave.End(() => three.Call("hole", 0));
        Misbehave.End(() => three.Call("small", 0));
        Misbehave.End(() => three.Call("clear"));
        Misbehave.End(() => three.Call("hole", 0));
        string first3 = Misbehave.End(() => three.Call("big", 2000)),
            then = Misbehave.End(() => three.Call("small", 2100));
        var four = Stopwatch.StartNew();
        string last = Misbehave.End(() => three.Call("hole", 2100));
        four.Stop();
        double ns = four.Elapsed.TotalMilliseconds * 1e6 / (steps * 10);
        t.Note(
            "  exceptions of 1000 values and small ones fill 27 MB ("
                + first3
                + ", "
                + then
                + "), then new ones: "
                + last
                + " after "
                + four.ElapsedMilliseconds
                + " ms"
        );
        t.Check(
            "step: exceptions when the memory is full",
            ns < 50 * Misbehave.Slower,
            ns.ToString("0.0") + " ns, so ten billion steps are " + (int)(ns * 10) + " s"
        );
    }
#endif

#if !WASM_NO_TRACES
    // ---- the names in the text of a trap

    static void Names(Tests t)
    {
        // Parts of 5 bytes in the section "name", each with the names of more functions than it has room for: the rest of the file once went by for each of them.
        byte[] module = new Build().Type().Function(0, none, 0).Export("f", 0, 0).Bytes(),
            parts = Repeat(50000, 1, 3, 0xFF, 0xFF, 1);
        byte[] names = Join("name", parts, Repeat(40000, 0, 0));
        var one = new Instance(new Module(Join(module, 0, U(names.Length), names)));
        string text = "";
        long ms = Misbehave.Milliseconds(() => text = Text(one));
        t.Check(
            "names that go on behind their part",
            text == "wasm-function[0]" && ms < 500,
            text + " after " + ms + " ms"
        );
        // The second part that has names, behind one of another kind, and a section behind it.
        names = Join("name", 0, 2, "m", 1, 7, 2, 1, "a", 0, "b", 1, 4, 1, 0, "c");
        one = new Instance(new Module(Join(module, 0, U(names.Length), names, 0, 2, "x")));
        t.Same("the name of a function", Text(one), "b");

        // Somebody asks for the text when the code is gone that the places are of: another function took the place of the one that it called.
        var late = new Instance(
            new Module(
                new Build().Type().Add(2, "e", "late", 0, 0).Function(0, none, 0x10, 0).Export("f", 0, 1).Bytes()
            ),
            new Imports { MissingFunctionsTrap = true }
        );
        WasmTrap early = null;
        try
        {
            late.Call("f");
        }
        catch (WasmTrap e)
        {
            early = e;
        }
        // The first one has the number of the missing one, so the code stays. The second one has its own.
        var with = new Module(new Build().Type().Function(0, none).Export("late", 0, 0).Bytes());
        for (int i = 0; i < 2; i++)
            late.Link("e", new Instance(with, null, late.Store));
        text = early.ToString();
        t.Check(
            "a text whose code is gone",
            text.Contains("    at wasm:wasm-function[1]\n") && Misbehave.End(() => late.Call("f")) == "returned",
            text
        );

        // Two functions of 1 MB that call each other until it is too deep, and a list of 1 MB with their names at its end. The text has 64 lines, and for each of them the function was translated and the list read anew.
        var two = new Build().Type();
        for (int i = 0; i < 2; i++)
            two.Function(0, none, 0x10, 1 - i, Repeat(300000, 0x41, 1, 0x1A));
        names = Join(U(250002), Repeat(250000, 9, "xy"), 0, "first", 1, "second");
        names = Join("name", 1, U(names.Length), names);
        one = new Instance(new Module(Join(two.Export("f", 0, 0).Bytes(), 0, U(names.Length), names)));
        WasmTrap deep = null;
        try
        {
            one.Call("f");
        }
        catch (WasmTrap e)
        {
            deep = e;
        }
        ms = Misbehave.Milliseconds(() => text = deep.ToString());
        string[] lines = text.Substring(text.IndexOf("    at first") is int at && at >= 0 ? at : 0).Split('\n');
        int right = 0;
        foreach (string line in lines)
            if (
                line.StartsWith("    at first (wasm:wasm-function[0]:0x")
                || line.StartsWith("    at second (wasm:wasm-function[1]:0x")
            )
                right++;
        t.Check(
            "a text with 64 lines of two large functions",
            right >= 63 && ms < 500 * Misbehave.Slower,
            right + " lines after " + ms + " ms: " + lines[0]
        );
        t.Note("  the text of a trap in two functions of 1 MB: " + ms + " ms");
    }

    // The function that the text of its trap names.
    static string Text(Instance one)
    {
        try
        {
            one.Call("f");
        }
        catch (WasmTrap e)
        {
            string s = e.ToString();
            int at = s.IndexOf("    at ");
            return at < 0 ? s : s.Substring(at + 7).Split(' ', '\n')[0].Replace("wasm:", "").Split(':')[0];
        }
        return "no trap";
    }
#endif

    // ---- a module whose exports have other types than the game was told

    static void Lies(Tests t)
    {
        // Each name is there, and has another type, is of another kind, or has less in it than the game thinks.
        var one = new Instance(
            new Module(
                new Build()
                    .Type("i", "i")
                    .Type("", "iii")
                    .Type("l", "l")
                    .Add(2, "game", "any", 0, 0)
                    .Function(0, none, 0x20, 0)
                    .Function(1, none, 0x41, 1, 0x41, 2, 0x41, 3)
                    .Function(0, none, 0x20, 0, 0x10, 0)
                    .Add(4, Func, 0, 1)
                    .Add(5, 0, 1)
                    .Add(6, I32, 0, 0x41, 7, 0x0B)
                    .Add(6, I32, 1, 0x41, 7, 0x0B)
                    .Export("same", 0, 1)
                    .Export("three", 0, 2)
                    .Export("asks", 0, 3)
                    .Export("table", 1, 0)
                    .Export("memory", 2, 0)
                    .Export("fixed", 3, 0)
                    .Export("changes", 3, 1)
                    .Bytes()
            ),
            // Without a type the module says what it takes and gives.
            new Imports().Add("game", "any", null, c => later(c))
        );
        var table = (Table)one.Export("table");
        var two = new long[2];
        void same(string what, Action a, string want)
        {
            string got = "returned";
            try
            {
                a();
            }
            catch (WasmTrap e)
            {
                got = e.Kind + ": " + e.Message;
            }
            catch (Exception e)
            {
                got = e.GetType().Name + ": " + e.Message;
            }
            t.Check("a lie, " + what, got.StartsWith(want), "got " + got + ", want " + want);
        }
        same("no argument", () => one.Call("same"), "Trap: the function takes 1 arguments and got 0");
        same("two arguments", () => one.Call("same", 1, 2), "Trap: the function takes 1 arguments and got 2");
        same(
            "64 bits for 32",
            () => one.Call("same", 1L << 40),
            "Trap: argument 0 is 1099511627776, and the function takes 32 bits there"
        );
        same(
            "more results",
            () => one.Function("three").Call(new long[0], two),
            "Trap: the function gives 3 results, and there is room for 2"
        );
        var enough = new long[4];
        one.Function("three").Call(new long[0], enough);
        t.Same("a lie, and room for one more", string.Join(" ", enough), "1 2 3 0");
        foreach (string name in new[] { "table", "memory", "fixed", "nobody", "" })
            same("no function: " + name, () => one.Call(name), "Unlinkable: the module exports no function " + name);
        foreach (int place in new[] { 1, -1, int.MaxValue })
            same("no such place in the table: " + place, () => table[place].Call(), "Trap: undefined element");
        t.Check("a lie, an empty place in the table", table[0] == null, "it is not null");
        same("a constant", () => ((Global)one.Export("fixed")).Value = 1, "Trap: the global cannot be changed");
        same(
            "64 bits for a global of 32",
            () => ((Global)one.Export("changes")).Value = 1L << 40,
            "Trap: 1099511627776 is more than the 32 bits of the global"
        );
        // What only the game can get wrong is its own exception as before, and the instance goes on.
        same("null for arguments", () => one.Call("same", null), "NullReferenceException");
        later = c => 5;
        t.Same("a lie, and the instance goes on", one.Call("same", 3) + " " + one.Call("asks", 1), "3 5");
#if !WASM_NO_PAUSE
        same(
            "no argument for a call that can stop",
            () => one.Begin("same"),
            "Trap: the function takes 1 arguments and got 0"
        );
        Pending waits = null;
        later = c =>
        {
            waits = c.Later();
            return 0;
        };
        Execution x = one.Begin("asks", 1);
        x.Run(1000);
        same("no late result", () => waits.Done(), "Trap: the function gives 1 results and got 0");
        same("a late one of 64 bits", () => waits.Done(1L << 40), "Trap: result 0 is more than 32 bits: 1099511627776");
        waits.Done(6);
        x.Run(1000);
        t.Same("a lie, and the call still waited", x.Result + "", "6");
#endif
    }

    static HostFunction later;

#if !WASM_NO_STACKS
    // ---- functions of C# that look into a table of the module that calls them

    static void Tables(Tests t)
    {
        // Another module of the store has a function that it does not export. The first function of a store has the number 1.
        var store = new Store();
        var secret = new Instance(
            new Module(
                new Build()
                    .Type("i")
                    .Type("", "i")
                    .Add(6, I32, 1, 0x41, 0, 0x0B)
                    .Function(0, none, 0x20, 0, 0x24, 0)
                    .Function(1, none, 0x23, 0)
                    .Export("seen", 0, 1)
                    .Bytes()
            ),
            null,
            store
        );
        // A table of numbers that the game gives out, and with objects also one of small whole numbers.
        foreach (string kind in new[] { "extern", "i31" })
        {
#if WASM_NO_GC
            if (kind == "i31")
                continue;
            byte[] type =  { Build.Extern },
                value =  { 0x20, 1 };
#else
            byte[] type =  { kind == "i31" ? (byte)0x6C : Build.Extern },
                value = kind == "i31" ? Join(0x20, 1, 0xFB, 28) : Join(0x20, 1, 0xFB, 28, 0xFB, 27);
#endif
            var build = new Build()
                .Type("ii", "i")
#if WASM_NO_GC
                .Type("ie", "")
#else
                .Type("ii", "")
#endif
                .Add(2, "stacks-1", "new", 0, 0)
                .Type("i", "i")
                .Add(2, "stacks-1", "resume", 0, 2)
                .Add(4, type, 0, 1)
                .Function(1, none, 0x41, 0, value, 0x26, 0, 0x41, 0, 0x41, 7, 0x10, 0, 0x10, 1, 0x1A)
                .Export("f", 0, 2);
            string bad = "";
            for (int number = -3; number < 8; number++)
            {
                var one = new Instance(new Module(build.Bytes()), new Stacks(store).AddTo(new Imports()), store);
                string end = Misbehave.End(() => one.Call("f", 0, number));
                if (end != "Trap" || secret.Call("seen") != 0)
                    bad += number + ": " + end + ", the other module saw " + secret.Call("seen") + "; ";
            }
            t.Same("a stack out of a table of " + kind, bad, "");
        }
    }
#endif

#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
    // ---- the state of a module whose author wants it to be taken for that of another one

    // The sum that once was all that a state knew of its module.
    static int Step(int h, int b)
    {
        return unchecked((h ^ b) * 0x01000193);
    }

    // The module with a section behind it whose last six bytes give it this sum: three forwards from its start and three backwards from the sum meet in the middle.
    static byte[] Twin(byte[] module, byte[] of)
    {
        byte[] r = Join(module, 0, 7, 0, 0, 0, 0, 0, 0, 0);
        int start = r.Length,
            end = of.Length,
            back = 1;
        for (int i = 0; i < r.Length - 6; i++)
            start = Step(start, r[i]);
        foreach (byte b in of)
            end = Step(end, b);
        for (int i = 0; i < 5; i++)
            back = unchecked(back * (2 - back * 0x01000193));
        var middle = new Dictionary<int, int>();
        for (int i = 0; i < 1 << 18; i++)
            middle[Step(Step(Step(start, i & 255), i >> 8 & 255), i >> 16)] = i;
        for (int i = 0; ; i++)
        {
            int h = end;
            for (int k = 0; k < 3; k++)
                h = unchecked(h * back) ^ i >> 8 * k & 255;
            if (!middle.TryGetValue(h, out int first))
                continue;
            for (int k = 0; k < 3; k++)
            {
                r[r.Length - 6 + k] = (byte)(first >> 8 * k);
                r[r.Length - 1 - k] = (byte)(i >> 8 * k);
            }
            return r;
        }
    }

    static void Starts(Tests t)
    {
        // The honest one pays what stands at 0, a 1. The other one has another number there, no import, and the same sum.
        byte[] honest = new Build()
                .Type("i")
                .Type()
                .Add(2, "game", "pay", 0, 0)
                .Function(1, none, 0x41, 0, 0x28, 2, 0, 0x10, 0)
                .Add(5, 0, 1)
                .Export("pay", 0, 1)
                .Add(11, 0, 0x41, 0, 0x0B, 1, 1)
                .Bytes(),
            other = Twin(new Build().Add(5, 0, 1).Add(11, 0, 0x41, 0, 0x0B, 1, 99).Bytes(), honest);
        int[] sums = { honest.Length, other.Length };
        foreach (byte b in honest)
            sums[0] = Step(sums[0], b);
        foreach (byte b in other)
            sums[1] = Step(sums[1], b);
        t.Same("two modules with one sum", sums[0] + "", sums[1] + "");
        long paid = 0;
        var imports = new Imports().Add("game", "pay", "i:", c => paid = c.Int(0));
        Module first = new Module(other),
            second = new Module(honest);
        string folder = Path.Combine(Path.GetTempPath(), "attack-start-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string bad = "";
            foreach (Module module in new[] { first, second, second, first, first })
            {
                var start = new SavedStart(folder + "/start", 1);
                Instance one = start.Start(module, imports, () => new Store(), x => { });
                if (module == second)
                    one.Call("pay");
                bad += (module == second ? "honest " + paid : "other") + " " + start.WasRestored + ", ";
            }
            t.Same(
                "a saved start of a module with the same sum",
                bad,
                "other False, honest 1 False, honest 1 True, other False, other True, "
            );
        }
        finally
        {
            Directory.Delete(folder, true);
        }
        byte[] state = new Instance(first).Save();
        t.Same(
            "a state of a module with the same sum",
            Misbehave.End(() => Instance.FromState(state, second, imports)),
            "Malformed"
        );
        // What says of which module a state is differs from one run of the program to the next, and within one it is the same.
        t.Same("a state twice", Convert.ToBase64String(new Instance(first).Save()), Convert.ToBase64String(state));
        // Each byte of the module counts, also the last ones, which fill no whole part.
        string missed = "";
        for (int length = 1; length < 30; length++)
        {
            byte[] file = Join(new Build().Add(5, 0, 1).Bytes(), 0, length, new byte[length]);
            byte[] its = new Instance(new Module(file)).Save();
            for (int at = file.Length - length + 1; at < file.Length; at++)
            {
                file[at] ^= 0x80;
                if (Misbehave.End(() => Instance.FromState(its, new Module(file))) != "Malformed")
                    missed += length + "/" + at + " ";
                file[at] ^= 0x80;
            }
            if (Misbehave.End(() => Instance.FromState(its, new Module(file))) != "returned")
                missed += length + " itself ";
        }
        t.Same("a state of a module with one byte changed", missed, "");
    }
#endif

#if !WASM_NO_LOADER && WASM_SIGNATURES
    // ---- what somebody can do with a file whose signature nobody has looked at yet

    static void Versions(Tests t)
    {
        // Sections of 3 bytes, each with a name that says it is as long as the rest of the file. Each name once cost as much as the file.
        var file = new byte[256 << 10];
        new Build().Bytes().CopyTo(file, 0);
        for (int i = 8; i < file.Length - 20000; i += 5)
        {
            // A name ends in the zeros at the end. Its length is good text too, so each name is: C2, 80 to BF, and a byte below 80.
            int length = file.Length - i - 5 - 200;
            if ((length >> 13 & 1) != 0)
                length = length >> 14 << 14 | 0x1FFF;
            file[i + 1] = 3;
            file[i + 2] = 0xC2;
            file[i + 3] = (byte)(0x80 | length >> 7 & 0x3F);
            file[i + 4] = (byte)(length >> 14);
        }
        string end = "";
        long ms = Misbehave.Milliseconds(() => end = Loader.VersionOf(file, out string name) + " " + name);
        t.Check("the version of a file of many sections", end == "-1 " && ms < 500, end + " after " + ms + " ms");

        // The name and the version stand in their own section, and not in what comes behind it.
        byte[] with(int size, params object[] about)
        {
            return Join(new Build().Bytes(), 0, size, "about", Join(about));
        }
        Func<byte[], string> says = b => Loader.VersionOf(b, out string of) + " " + of;
        // A signature that is one byte short, behind a length that takes a byte more than it has to.
        FileCheck check = Signature.Of(new byte[32]);
        byte[] cut = Join(new Build().Bytes(), 0, 0xD2, 0, "signature.ed25519", new byte[63]);
        t.Same("a signature that is cut off", Misbehave.End(() => check("shop", 1, cut)), "Malformed");

        t.Same("a file with its version", says(with(12, "shop", 3)), "3 shop");
        t.Same("a version behind its section", says(with(11, "shop", 3)), "-1 ");
        t.Same("a name that is longer than its section", says(Join(new Build().Bytes(), 0, 3, 5, "about", 3)), "-1 ");
        t.Same(
            "a version behind other sections",
            says(Join(new Build().Bytes(), 0, 2, "x", 0, 13, "about", "shop", 200, 1)),
            "200 shop"
        );
    }

    // ---- the game ends while the loader writes

    static void Files(Tests t)
    {
        string folder = Path.Combine(Path.GetTempPath(), "attack-loader-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            Func<int, byte[]> file = v =>
                new Build().Type("", "i").Function(0, none, 0x41, S(v)).Export("v", 0, 0).Bytes();
            Func<Loader, int, string> find = (l, least) =>
            {
                string r = "none";
                string end = Misbehave.End(() =>
                {
                    Module m = l.Find("p", least);
                    if (m != null)
                        r = "" + new Instance(m).Call("v");
                });
                return end == "returned" ? r : end;
            };
            var loader = new Loader(folder, null);
            string bad = "";
            int tried = 0;
            // Version old lies there whole. Of the new one each beginning is written, or zeros, or rubbish; then the game starts again, looks, and keeps the next one.
            foreach (int turn in new[] { 0, 1 })
            {
                byte[] whole = null;
                string place = null;
                for (int cut = 0; whole == null || cut <= whole.Length + 2; cut++)
                {
                    foreach (string f in Directory.GetFiles(folder))
                        File.Delete(f);
                    // Version 2 alone, in the first place or in the second.
                    if (turn == 1)
                        loader.Keep("p", 1, file(1));
                    string first = turn == 1 ? Directory.GetFiles(folder)[0] : null;
                    loader.Keep("p", 2, file(2));
                    if (first != null)
                        File.Delete(first);
                    string old = Directory.GetFiles(folder)[0];
                    byte[] kept = File.ReadAllBytes(old);
                    loader.Keep("p", 3, file(3));
                    string[] both = Directory.GetFiles(folder);
                    place = both[0] == old ? both[both.Length - 1] : both[0];
                    whole = File.ReadAllBytes(place);
                    if (
                        both.Length != 2
                        || Convert.ToBase64String(File.ReadAllBytes(old)) != Convert.ToBase64String(kept)
                    )
                    {
                        bad = "places: " + place;
                        break;
                    }
                    byte[] part = (byte[])whole.Clone();
                    bool isWhole = cut >= whole.Length;
                    if (!isWhole)
                    {
                        if (cut % 2 == 0)
                            Array.Resize(ref part, cut);
                        else
                            for (int i = cut; i < part.Length; i++)
                                part[i] = 0;
                    }
                    File.WriteAllBytes(place, part);
                    string got = find(loader, 0),
                        want = isWhole ? "3" : "2";
                    // Zeros behind the last byte that is not zero: whole.
                    if (got == "3" && !isWhole)
                    {
                        bool equal = part.Length == whole.Length;
                        for (int i = 0; equal && i < whole.Length; i++)
                            equal = part[i] == whole[i];
                        if (equal)
                            want = "3";
                    }
                    if (got != want)
                        bad = "cut at " + cut + ": " + got + ", want " + want;
                    if (find(loader, 3) != (want == "3" ? "3" : "none"))
                        bad = "cut at " + cut + ", from 3 on: " + find(loader, 3);
                    // The next one, and it too is cut before the old one goes.
                    loader.Keep("p", 4, file(4));
                    if (find(loader, 0) != "4")
                        bad = "after cut " + cut + ", 4 was kept: " + find(loader, 0);
                    tried++;
                }
            }
            t.Same("loader-cut", bad, "");
            t.Note("  a file cut at " + tried + " places");
            // Files that somebody put there.
            bad = "";
            var random = new Random(5);
            for (int i = 0; i < 3000; i++)
            {
                for (int k = 0; k < 2; k++)
                {
                    byte[] b = file(k);
                    if (random.Next(3) == 0)
                        Array.Resize(ref b, random.Next(b.Length));
                    else
                        b[random.Next(b.Length)] = (byte)random.Next(256);
                    if (random.Next(2) == 0)
                        File.WriteAllBytes(folder + "/p." + k, b);
                    else
                    {
                        File.Delete(folder + "/p." + k);
                        loader.Keep("p", random.Next(-3, 3), file(k));
                    }
                }
                string end = find(loader, random.Next(-3, 3));
                if (end != "none" && end != "0" && end != "1")
                    bad = end;
            }
            t.Same("loader-rubbish", bad, "");
            // The lowest and highest versions, and an older one that the game wants back.
            foreach (int v in new[] { int.MaxValue, int.MinValue, 0, -1, 5 })
            {
                loader.Keep("p", v, file(9));
                if (find(loader, v) != "9")
                    bad = v + ": " + find(loader, v);
            }
            t.Same("loader-versions", bad, "");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
#endif

    // ---- the most memory that this process ever had, for one module that is only read and called once. PEAK what megabytes

    public static int Peak(string what, int megabytes)
    {
        int n = megabytes << 20;
        byte[] b =
            what == "constants" ? Misbehave.One(none, Repeat(n / 3, 0x41, 0), Repeat(n / 3, 0x1A)).Bytes()
            : what == "blocks" ? Misbehave.One(none, Repeat(n / 3, 0x02, 0x40), Repeat(n / 3, 0x0B)).Bytes()
            : what == "ifs" ? Misbehave.One(none, Repeat(n / 5, 0x41, 0, 0x04, 0x40), Repeat(n / 5, 0x0B)).Bytes()
            : what == "clauses" ? Misbehave.One(none, 0x1F, 0x40, U(n / 2), Repeat(n / 2, 2, 0), 0x0B).Bytes()
            : Misbehave.One(none, Repeat(n, 0x01)).Bytes();
        GC.Collect();
        long start = Status("VmRSS");
        Module module = null;
        Instance one = null;
        string read = Misbehave.End(() => module = new Module(b));
        long afterRead = Status("VmHWM");
        string call =
            module == null
                ? ""
                : Misbehave.End(() =>
                {
                    one = new Instance(module, null, new Store(new Limits { Bytes = 32 << 20 }));
                    one.Call("f");
                });
        Console.WriteLine(
            what
                + ", "
                + megabytes
                + " MB: before "
                + start
                + " MB, most while it is read "
                + afterRead
                + " MB ("
                + read
                + "), most in all "
                + Status("VmHWM")
                + " MB ("
                + call
                + "), counts "
                + (one == null ? 0 : one.Store.BytesUsed >> 20)
                + " MB of 32"
        );
        return 0;
    }

    static long Status(string name)
    {
        foreach (string line in File.ReadAllLines("/proc/self/status"))
            if (line.StartsWith(name + ":"))
                return long.Parse(line.Substring(name.Length + 1).Replace("kB", "").Trim()) >> 10;
        return 0;
    }
}
