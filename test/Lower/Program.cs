// lower OBJECTS.wasm VALUES.wasm [TOOL.wasm IN.wasm OUT.wasm...]: a module of tools/lower with objects (objects.wat) and one with values of the game (values.wat), and all that can happen to its collector from the side of the game. Ends with 1 when something is wrong.
// lower - waits FOLDER [write]: modules that wait, see Safety/Atomics.cs. lower BOTH.wasm pair: two modules made one. Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using PocketWasm;

static class Program
{
    static int right,
        wrong;
    static byte[] file,
        values;

    static void Is(string what, long got, long want)
    {
        if (got == want)
        {
            right++;
            return;
        }
        if (wrong++ < 20)
            Console.WriteLine("WRONG " + what + ": " + got + ", not " + want);
    }

    static Instance Make(Limits limits = null, Store store = null)
    {
        store = store ?? new Store(limits ?? new Limits());
        // What stands there is what guest_words found in the exception.
        Imports imports = Lowered
            .AddTo(new Imports())
            .Add("guest", "again", "i:", c =>
                throw new WasmTrap(TrapKind.Exception, "words " + c.Memory.ReadInt(c.Int(0)))
            );
        return new Instance(new Module(file), imports, store);
    }

    // A value of the game.
    sealed class Made
    {
        public Instance Of;
        public int Number;
    }

    static bool Traps(Action f, TrapKind kind = TrapKind.Limit)
    {
        try
        {
            f();
            return false;
        }
        catch (WasmTrap e) when (e.Kind == kind)
        {
            return true;
        }
    }

    // A call whose fuel ends anywhere, also in the middle of a collection, and then others that have to be right.
    static void Cut()
    {
        var limits = new Limits();
        Instance x = Make(limits);
        long full = limits.Fuel;
        int want = (int)x.Call("keep", 2000);
        var random = new System.Random(7);
        int cut = 0;
        for (int i = 0; i < 1500; i++)
        {
            // Every second one begins shortly before a collection does.
            limits.Fuel = i % 2 == 0 ? random.Next(100, 60000) : i * 7 + 50;
            if (
                Traps(() =>
                    x.Call(i % 2 == 0 ? "churn" : "lower.collect", i % 2 == 0 ? new long[] { 1000 } : new long[0])
                )
            )
                cut++;
            limits.Fuel = full;
            if (i % 10 == 0)
            {
                Is("a chain after " + i + " cuts", (int)x.Call("sum"), want);
                Is("objects in variables after " + i + " cuts", (int)x.Call("variables", 50), 2 * 50 * 51);
            }
        }
        // The same between two tail calls: the next call, which makes none, must not go on with what the first one was about to do.
        for (int fuel = 50; fuel < 1500; fuel++)
        {
            limits.Fuel = fuel;
            Traps(() => x.Call("circle", 20));
            limits.Fuel = full;
            Is("a tail call after one that " + fuel + " steps cut off", (int)x.Call("circle", 0), 0);
        }
        Is("cut off", cut > 1000 ? 1 : 0, 1);
        Is("the module still works", (int)x.Call("churn", 2000), (int)Make().Call("churn", 2000));
        // Nothing is lost for good: a cell that a cut left alone comes back. So much stays that no collection comes to its end with this fuel, and then nothing new gets a place either.
        x.Call("keep", 30000);
        long pages = x.Memory.Pages;
        for (int i = 0; i < 300; i++)
        {
            limits.Fuel = random.Next(100, 60000);
            Traps(() => x.Call("churn", 1000));
        }
        limits.Fuel = full;
        x.Call("churn", 3000);
        Is(
            "the heap stays small: " + (x.Memory.Pages - pages) + " more pages",
            x.Memory.Pages - pages < 100 ? 1 : 0,
            1
        );
    }

    // What the game alone remembers.
    static void Hold()
    {
        Instance x = Make();
        var held = new long[100];
        var numbers = new long[100];
        for (int i = 0; i < held.Length; i++)
            numbers[i] = x.Call("lower.hold", held[i] = x.Call("give", 30 + i));
        // Some go, and others take their places.
        for (int i = 0; i < held.Length; i += 3)
            x.Call("lower.release", numbers[i]);
        for (int i = 0; i < held.Length; i += 3)
            numbers[i] = x.Call("lower.hold", held[i] = x.Call("give", 30 + i));
        x.Call("churn", 500);
        x.Call("lower.collect");
        for (int i = 0; i < held.Length; i++)
            Is("object " + i + " that the game holds", (int)x.Call("take", held[i]), (30 + i) * (31 + i));
        Is("the places are used again", Array.TrueForAll(numbers, n => n < 200) ? 1 : 0, 1);
        // The same one twice is held until both let go. Numbers that nobody got do nothing.
        long twice = x.Call("lower.hold", held[7]);
        x.Call("lower.release", numbers[7]);
        x.Call("lower.release", numbers[7]);
        x.Call("lower.release", -1);
        x.Call("lower.release", 100000);
        x.Call("churn", 500);
        Is("held twice", (int)x.Call("take", held[7]), 37 * 38);
        x.Call("lower.release", twice);
        for (int i = 0; i < 300; i++)
            x.Call("lower.hold", held[8]);

        var many = new long[50];
        for (int i = 0; i < many.Length; i++)
        {
            many[i] = x.Call("give_any", 20 + i);
#if !WASM_NO_GC
            // The value of the game is one of C# here.
            keep.Add(x.Store.Hold(many[i]));
#endif
        }
        x.Call("churn", 2000);
        for (int i = 0; i < many.Length; i++)
        {
            Is("object " + i + " that went out as a value", (int)x.Call("take_any", many[i]), (20 + i) * (21 + i));
            Is("and once more", (int)x.Call("take_any", many[i]), (20 + i) * (21 + i));
        }

        // The game cannot look inside, and another instance has nothing behind it.
        Is("an object of a module is none of C#", x.Store.Object(many[3]) == null ? 1 : 0, 1);
        Is(
            "an object of another instance",
            Traps(() => Make(null, x.Store).Call("take_any", many[3]), TrapKind.Trap) ? 1 : 0,
            1
        );

        // A global that both change.
        x.Call("show", 40);
        x.Call("lower.collect");
        x.Call("churn", 500);
        Is("an object in a global that the game sees", (int)x.Call("shown_sum"), 40 * 41);
        var shown = (Global)x.Export("shown");
        x.Call("show", 1);
        shown.Value = many[9];
        x.Call("lower.collect");
        x.Call("churn", 500);
        Is("an object that the game put there", (int)x.Call("shown_sum"), 29 * 30);

#if WASM_NO_GC
        x.Call("keep", 5);
        Is("one object is one value", x.Call("kept_any") == x.Call("kept_any") ? 1 : 0, 1);
#endif

        // Without anybody who holds it a big one goes.
        x.Call("lower.collect");
        long pages = x.Memory.Pages;
        for (int i = 0; i < 50; i++)
            x.Call("lower.release", x.Call("lower.hold", x.Call("give", 5000)));
        Is(
            "what nobody holds goes: " + (x.Memory.Pages - pages) + " more pages",
            x.Memory.Pages - pages < 200 ? 1 : 0,
            1
        );
    }

#if !WASM_NO_GC
    static readonly List<Held> keep = new List<Held>();
#endif

    // Calls that stand still in the middle, of two instances in one store, while others collect.
    static void Paused()
    {
        var limits = new Limits();
        Instance x = Make(limits),
            y = Make(limits, x.Store);
        x.Store.AnyOrder = true;
        int a = (int)x.Call("keep", 300),
            b = (int)y.Call("keep", 200);
        for (int steps = 300; steps < 30000; steps = steps * 3 / 2)
        {
            Execution one = x.Function("variables").Begin(60);
            for (int k = 0; !one.Run(steps); k++)
            {
                Execution two = (k % 2 == 0 ? y : x).Function("variables").Begin(20);
                two.Run(steps / 2);
                x.Call("lower.collect");
                y.Call("lower.collect");
                x.Call("churn", 100);
                y.Call("churn", 3);
                while (!two.Run(100000)) { }
                Is("a call on top of a paused one", (int)two.Results[0], 2 * 20 * 21);
            }
            Is("a call in slices of " + steps, (int)one.Results[0], 2 * 60 * 61);
        }
        // One that is paused while it fills an array, which has no type yet.
        for (int steps = 300; steps < 3000; steps += 100)
        {
            Execution one = x.Function("filled").Begin(20);
            while (!one.Run(steps))
            {
                x.Call("lower.collect");
                x.Call("filled", 60);
            }
            Is("an array that was filled in slices of " + steps, (int)one.Results[0], 200 * 210);
        }
        // One that is paused while it takes a page, and others need pages too.
        for (int steps = 500; steps < 12000; steps += 500)
        {
            Execution one = x.Function("variables").Begin(1000);
            for (int k = 0; !one.Run(steps); k++)
                if (k % 8 == 0)
                {
                    x.Call("lower.collect");
                    x.Call("churn", 150);
                }
            Is("a page in slices of " + steps, (int)one.Results[0], 2 * 1000 * 1001);
        }
        // Calls that go on by turns, so that each time most of them lie beside the stack.
        for (int steps = 200; steps < 20000; steps *= 3)
        {
            var turns = new Execution[6];
            for (int i = 0; i < turns.Length; i++)
                turns[i] = (i % 2 == 0 ? x : y).Function("variables").Begin(20 + i);
            for (bool done = false; !done; )
            {
                done = true;
                foreach (Execution one in turns)
                    done &= one.IsDone || one.Run(steps);
            }
            for (int i = 0; i < turns.Length; i++)
                Is("a call by turns", (int)turns[i].Results[0], 2 * (20 + i) * (21 + i));
        }
        x.Call("keep_exception", 30);
        Collect(x);
        x.Call("churn", 500);
        Is("an object that an exception in a global carries", (int)x.Call("exception_sum"), 30 * 31);
        // Tail calls in a circle, whose arguments are on their way while the call stands still.
        x.Call("circle", 1);
        for (int steps = 50; steps < 3000; steps += 37)
        {
            Execution one = x.Function("circle").Begin(200);
            while (!one.Run(steps))
            {
                Collect(x);
                x.Call("churn", 5);
            }
            Is("arguments of a tail call in slices of " + steps, (int)one.Results[0], 200 * 201);
        }
        Is("the first instance", (int)x.Call("sum"), a);
        Is("the second instance", (int)y.Call("sum"), b);
        // Slices that are shorter than what a page of cells costs, and nothing else that would keep one.
        foreach (int steps in new[] { 100, 1000, 5000 })
        {
            Instance z = Make(null, new Store(new Limits()) { AnyOrder = true });
            Execution one = z.Function("circle").Begin(100);
            int slices = 0;
            while (slices < 2000 && !one.Run(steps))
            {
                z.Call("lower.collect");
                slices++;
            }
            Is("a call comes to its end in slices of " + steps + ": " + slices, slices < 2000 ? 1 : 0, 1);
        }
    }

    // As a core of before 2026-12-28 did it, which looked only into the list of globals that the module writes: new files have to be right there too.
    static void Collect(Instance x)
    {
        x.Call("lower.collect");
        // IL2CPP may leave the name out. The file is the same one.
        if (Environment.Version.Major < 5)
            return;
        var field = typeof(Instance).GetField(
            "Items",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
        );
        var items = (Extern[][])field.GetValue(x);
        // It is there from the collection before, behind the one page that this module has for itself. Nothing but numbers above 0 has a place there, and no variable of the module has the same as one that the tool made.
        var listed = new HashSet<int>();
        for (int i = 0; i < 16; i++)
            listed.Add(x.Memory.ReadInt(65536 + 0x104000 + 4 * i));
        Extern[] all = items[3];
        items[3] = Array.FindAll(all, one => listed.Contains((int)((Global)one).Value));
        x.Call("lower.collect");
        items[3] = all;
    }

#if WASM_NO_GC
    static long Value(Instance x, int i)
    {
        return i;
    }

    static long Number(Instance x, long value)
    {
        return value;
    }
#else
    static long Value(Instance x, int i)
    {
        return x.Store.Reference(i);
    }

    static long Number(Instance x, long value)
    {
        return (int)x.Store.Object(value);
    }
#endif

    static void Rest()
    {
        Instance x = Make();
        Is("objects in 5,000 functions", (int)x.Call("deep", 5000), 5000 * 5001 / 2);
        foreach (int n in new[] { -1, int.MinValue, 0x40000001, 0x40000000, 0x10000000, 0x0FFFFFC0 })
            Is("an array of " + n, Traps(() => x.Call("huge", n), TrapKind.Trap) ? 1 : 0, 1);
        x.Call("wide", 200000);
        for (int i = 0; i < 3; i++)
            x.Call("lower.collect");
        x.Call("churn", 200);
        Is(
            "more objects than the mark stack has room for",
            (int)x.Call("wide_sum"),
            unchecked((int)(200000L * 199999 / 2))
        );
        Is("a table of objects", (int)x.Call("in_table", 100), 100 * 101);
        x.Call("nulls", 300000);
        x.Call("lower.collect");
        Is("a long array costs steps", new Limits().Fuel - x.Store.Fuel > 300000 ? 1 : 0, 1);
        // Cells between those that stay are used again: the game holds one chain of eleven.
        var each = new Limits();
        Instance holey = Make(each);
        long small = 0;
        for (int i = 0; i < 20000; i++)
        {
            holey.Call("lower.hold", holey.Call("give", 1));
            holey.Call("give", 10);
            if (i == 2000)
                small = holey.Memory.Pages;
        }
        Is(
            "cells are used again: " + (holey.Memory.Pages - small) + " pages",
            holey.Memory.Pages - small < 60 ? 1 : 0,
            1
        );
        // A chain in each page, so the collector writes to each cell between them.
        holey.Call("lower.collect");
        Is("each cell costs: " + (each.Fuel - holey.Store.Fuel), each.Fuel - holey.Store.Fuel > 270000 ? 1 : 0, 1);
        Is("a million tail calls in a circle", x.Call("even", 1000001), 0);

#if !WASM_NO_TRACES
        try
        {
            x.Call("throws");
        }
        catch (WasmTrap e)
        {
            Is(
                "the lines say that it was an exception",
                e.Report().Contains("at lower.uncaught_exception (") ? 1 : 0,
                1
            );
        }
#endif

        // Another module calls it through a table.
        var caller = new Instance(
            new Module(Convert.FromBase64String(Caller)),
            new Imports().Add("x", "seen", x.Export("seen")),
            x.Store
        );
        Is("an exception that leaves through a table", Traps(() => caller.Call("f"), TrapKind.Exception) ? 1 : 0, 1);
        for (int i = 0; i < 20; i++)
            try
            {
                x.Call("throws_chain", i);
                Is("an exception that nobody catches", 0, 1);
            }
            catch (WasmTrap e)
            {
                Is("the words of exception " + i + ": " + e.Message, e.Message == "words " + i * (i + 1) ? 1 : 0, 1);
                Is("objects after an exception", (int)x.Call("deep", 50), 50 * 51 / 2);
            }

        // Values of the game: the places of those that are gone come back.
        // At first one is alive, then a thousand.
        for (int i = 0; i < 100000; i++)
            x.Call("text", 0, Value(x, i + 1));
        for (int i = 0; i < 600000; i++)
            x.Call("text", i, Value(x, i + 1));
        for (int i = 0; i < 1000; i++)
            Is("a value of the game", Number(x, x.Call("text_at", i)), 599000 + i + 1);
        // How many places the table for them ever had: runtime.wat keeps that behind the one page that this module has for itself. A thousand are alive.
        int places = x.Memory.ReadInt(65536 + 160);
        Is("places for them", places, 16384);

        // No room for the list of objects to follow, which doubles at 131,072: none may be forgotten.
        var tight = new Limits();
        Instance t = Make(tight);
        // Some pages are free then, and what stands in them is old.
        t.Call("keep", 400000);
        t.Call("forget");
        t.Call("lower.collect");
        t.Call("wide", 132000);
        long most = tight.Bytes;
        tight.Bytes = t.Store.BytesUsed + 1000;
        t.Call("lower.release", -1);
        // The store does not count what it was not allowed, so ask .NET. IL2CPP ends the program at this question.
        bool asks = Environment.Version.Major >= 5;
        long made = asks ? GC.GetAllocatedBytesForCurrentThread() : 0;
        t.Call("lower.collect");
        made = asks ? GC.GetAllocatedBytesForCurrentThread() - made : 0;
        Is("no list that is not allowed: " + made, made < 200000 ? 1 : 0, 1);
        tight.Bytes = most;
        t.Call("churn", 10000);
        Is("a collection without room", (int)t.Call("wide_sum"), unchecked((int)(132000L * 131999 / 2)));

        // Any number in a paused call may look like a reference: to every 8 bytes behind the lists of the collector, which are 1.3 MB from the end of the module's own page on.
        t = Make();
        t.Store.AnyOrder = true;
        int sum = (int)t.Call("keep", 3000);
        // Its page has some bytes behind the last cell of 40.
        t.Call("wide", 8);
        for (int at = 0x154000; at < Math.Min(t.Memory.Pages << 16, 0x180000); at += 8)
        {
            Execution call = t.Function("variables").Begin(at + 7);
            call.Run(1);
            t.Call("lower.collect");
            call.Stop();
        }
        Is("numbers that look like references", (int)t.Call("sum"), sum);

        // A memory that is full: each call ends, and when there is room again the module goes on.
        var limits = new Limits { Bytes = 12 << 20 };
        x = Make(limits);
        int want = (int)x.Call("keep", 1000);
        for (int i = 0; i < 20; i++)
        {
            Is("a full memory", Traps(() => x.Call("wide", 400000), TrapKind.Trap) ? 1 : 0, 1);
            Is("what was there before", (int)x.Call("sum"), want);
        }
        x.Call("forget");
        x.Call("lower.collect");
        x.Call("wide", 50000);
        Is("room again", (int)x.Call("wide_sum"), unchecked((int)(50000L * 49999 / 2)));
    }

    static Instance MakeValues(Store store)
    {
        int made = 0;
        Imports imports = new Imports()
            .Add("game", "make", ":e", c => store.Reference(new Made { Of = c.Caller, Number = made++ }))
            .Add("game", "later", ":e", c => 0)
            .Add("game", "check", "eee:i", c =>
            {
                Made x = store.Object(c.Long(0)) as Made,
                    y = store.Object(c.Long(1)) as Made,
                    z = store.Object(c.Long(2)) as Made;
                return
                    x != null
                    && y != null
                    && z != null
                    && x.Of == c.Caller
                    && y.Of == x.Of
                    && z.Of == x.Of
                    && x.Number + 1 == y.Number
                    && y.Number + 1 == z.Number
                    ? 1
                    : 0;
            });
        return new Instance(new Module(values), new Stacks(store).AddTo(imports), store);
    }

    // Objects of C# that a module got: those that it has stay, and the others go.
    static void Given()
    {
        var store = new Store(new Limits()) { AnyOrder = true };
        Instance x = MakeValues(store),
            y = MakeValues(store);
        Is("values in a variable, a global and a table", x.Call("values", 100000), 1);
        Is("values of a stack that stands still", x.Call("in_stack", 100000), 1);
        Is("values in variables", x.Call("in_variable", 100000), 1);
        Is("few places for the others: " + store.BytesUsed, store.BytesUsed < 1 << 20 ? 1 : 0, 1);
        // The same while calls stand still, of two instances, so that one of them lies beside the stack.
        for (int steps = 300; steps < 30000; steps *= 3)
        {
            var turns = new[] { x.Function("in_variable").Begin(3000), y.Function("in_variable").Begin(4000) };
            for (bool done = false; !done; )
            {
                done = true;
                foreach (Execution one in turns)
                    done &= one.IsDone || one.Run(steps);
            }
            foreach (Execution one in turns)
                Is("values of a call by turns", one.Results[0], 1);
        }
        // C# passes on many, and the module never calls C#.
        var some = new WeakReference[100];
        Pass(x, some);
        Is("few places for what C# passed on: " + store.BytesUsed, store.BytesUsed < 1 << 20 ? 1 : 0, 1);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        // The collectors of IL2CPP and Mono take each number on the stack for a reference, so an old list of the store may stay by chance, with the objects in it.
        int alive = 0;
        foreach (WeakReference one in some)
            alive += one.IsAlive ? 1 : 0;
        Is("what nobody has goes from C# too: " + alive, alive <= (Environment.Version.Major >= 5 ? 0 : 10) ? 1 : 0, 1);
        Is("null is null", store.Reference(null), 0);
        Is(
            "no object behind another number",
            store.Object(12345) == null && store.Object(-1) == null && store.Object(0) == null ? 1 : 0,
            1
        );
#if !WASM_NO_SNAPSHOTS
        string said = "";
        try
        {
            x.Save();
        }
        catch (InvalidOperationException e)
        {
            said = e.Message;
        }
        Is("a state with values of the game is refused: " + said, said.Contains("outside of the module") ? 1 : 0, 1);
        x.Call("clear");
        x.Restore(x.Save());
#if WASM_NO_GC
        // Somebody who changes a state cannot have the values that the game gave to others. The first number of an object is 0x60000000, and it stands in the state where the module had null.
        byte[] state = x.Save();
        int had = 0;
        for (int at = 12; at + 4 <= state.Length; at += 4)
        {
            if (BitConverter.ToInt32(state, at) != 0)
                continue;
            byte[] changed = (byte[])state.Clone();
            BitConverter.GetBytes(0x60000000).CopyTo(changed, at);
            try
            {
                x.Restore(changed);
                for (int i = 0; i < 100; i++)
                    had += store.Object(x.Call("at", i)) != null ? 1 : 0;
            }
            catch (WasmTrap) { }
        }
        x.Restore(state);
        Is("a changed state gives a module no object of the game", had, 0);
#endif
#endif
        // A result that is there, for a stack and for a call that go on when C# gave out many others.
        Pending waits = null;
        var answer = new Made();
        int others = 0;
        store = new Store(new Limits()) { AnyOrder = true };
        x = new Instance(
            new Module(values),
            new Stacks(store)
                .AddTo(new Imports())
                .Add("game", "later", null, c =>
                {
                    waits = c.Later();
                    return 0;
                })
                .Add("game", "make", null, c =>
                {
                    if (others++ == 3)
                        waits.Done(store.Reference(answer));
                    return store.Reference(new object());
                })
                .Add("game", "check", null, c => 1),
            store
        );
        Execution all = x.Function("stack_waits").Begin(100000);
        while (!all.Run(5000)) { }
        Is("a result for a stack", store.Object(all.Results[0]) == answer ? 1 : 0, 1);
        for (int apart = 0; apart < 2; apart++)
        {
            all = x.Function("call_waits").Begin();
            all.Run(100);
            waits.Done(store.Reference(answer));
            others = 10;
            // The second time another call stands where this one did.
            if (apart == 0)
                x.Call("values", 100000);
            else
                for (Execution other = x.Function("values").Begin(100000); !other.Run(100000); ) { }
            Is("a result for a call", all.Run(1000) && store.Object(all.Results[0]) == answer ? 1 : 0, 1);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Pass(Instance x, WeakReference[] some)
    {
        for (int i = 0; i < 50000; i++)
        {
            var one = new Made { Of = x, Number = i };
            if (i % 400 == 0 && i / 400 < some.Length)
                some[i / 400] = new WeakReference(one);
            x.Call("put", i, x.Store.Reference(one));
        }
        for (int i = 0; i < 1000; i++)
            Is("a value that C# passed on", ((Made)x.Store.Object(x.Call("at", i))).Number, 49000 + i);
    }

    // The tool as a module on this core, which needs no import and no part.
    static void Device(byte[] tool, byte[] module, byte[] want)
    {
        byte[] got = Lower(tool, module);
        Is("made on the device", got.AsSpan().SequenceEqual(want) ? 1 : 0, 1);
        try
        {
            Lower(tool, module.AsSpan(0, module.Length / 2).ToArray());
            Is("half a module", 0, 1);
        }
        catch (WasmTrap e)
        {
            Is("half a module: " + e.Message, e.Message.Contains("unexpected end") ? 1 : 0, 1);
        }
    }

    static byte[] Lower(byte[] tool, byte[] module)
    {
        var one = new Instance(
            new Module(tool),
            null,
            new Store(new Limits { Bytes = 256 << 20, Fuel = 50000000 + 3000L * module.Length })
        );
        ReadOnlySpan<byte> At(long two) =>
            one.Memory.Read(one.Memory.ReadInt((int)two), one.Memory.ReadInt((int)two + 4));
        try
        {
            one.Memory.Write((int)one.Call("room", module.Length), module);
            return At(one.Call("lower", module.Length, 0, 0, 0)).ToArray();
        }
        catch (WasmTrap e) when (e.Kind == TrapKind.Trap)
        {
            throw new WasmTrap(e.Kind, System.Text.Encoding.UTF8.GetString(At(one.Call("said"))), e);
        }
    }

    // Whatever it does, it ends well or in a WasmTrap that says what the module did.
    static void Stands(Action call)
    {
        try
        {
            call();
        }
        catch (WasmTrap e) when (e.Kind != TrapKind.Engine) { }
        right++;
    }

    // What a usual plugin does seldom: numbers that look like objects, an array that nobody wrote to, and a heap with free pages when the marks do not fit.
    static void Seldom()
    {
        Instance x = Make(null, new Store(new Limits()) { AnyOrder = true });
#if !WASM_NO_PAUSE
        // With objects of the core's own, what "give" gives is no address.
        bool isSmall = Array.IndexOf(Module.Parts.Split(' '), "gc") < 0;
        long one = isSmall ? x.Call("give", 5) : 0;
        for (int i = -40; isSmall && i < 40; i++)
        {
            // The number stands in a register of a call that waits.
            Execution waits = x.Begin("churn", one + i);
            waits.Run(50);
            x.Call("lower.collect");
            waits.Stop();
        }
#endif
        x.Call("nulls", 200000);
        x.Call("lower.collect");
        x.Call("forget");
        int want = (int)x.Call("keep", 30000);
        x.Call("nulls", 200000);
        x.Call("nulls", 10);
        x.Call("wide", 40000);
        x.Call("lower.collect");
        Is("a chain beside free pages", (int)x.Call("sum"), want);
        // The same with room for few marks, so that the collector goes over the heap once more, free pages and all.
        for (long bytes = 7 << 19; bytes < 9 << 20; bytes += 1 << 15)
        {
            Instance little = Make(new Limits { Bytes = bytes });
            Action all = () =>
            {
                little.Call("nulls", 800000);
                little.Call("nulls", 10);
                little.Call("lower.collect");
                little.Call("wide", 40000);
                int is_ = (int)little.Call("wide_sum");
                little.Call("lower.collect");
                Is("an array after a collection without room", (int)little.Call("wide_sum"), is_);
            };
            // It has too little for the module, or for the marks, or for neither.
            _ = Traps(() => Traps(all), TrapKind.Trap);
        }
        // Values that C# gives while a module waits for it: they go when that one is done.
        var store = new Store(new Limits());
        Instance values = null;
        bool isIn = false;
        values = new Instance(
            new Module(Program.values),
            new Stacks(store)
                .AddTo(new Imports())
                .Add("game", "make", null, c =>
                {
                    if (!isIn)
                    {
                        isIn = true;
                        for (int i = 0; i < 5000; i++)
                            values.Call("put", 1, store.Reference(new object()));
                        isIn = false;
                    }
                    return store.Reference(new object());
                })
                .Add("game", "later", null, c => 0)
                .Add("game", "check", null, c => 1),
            store
        );
        Is("values given inside of a call", values.Call("values", 10), 1);
    }

    // A module of strangers that calls what only a collector should.
    static void Hostile()
    {
        var random = new System.Random(3);
        byte[] text = Convert.FromBase64String(Stranger);
        long[] some = { 0, 1, -1, 7, 8, int.MaxValue, int.MinValue, 65535, 65536, 65532, 1024, 4, -8, 100000 };
        var many = new Limits { Fuel = 100000 };
        var store = new Store(many);
        var x = new Instance(new Module(text), Lowered.AddTo(new Imports()), store);
        for (int i = 0; i < 20000; i++)
        {
            var a = new long[4];
            for (int k = 0; k < 4; k++)
                a[k] = random.Next(3) == 0 ? random.Next() - random.Next() : some[random.Next(some.Length)];
            Stands(() =>
            {
                x.Call("clean", a);
                x.Call("unbox", x.Call("box", a[0]));
            });
        }
        // Heaps that look nearly right: a table of 60 pages, four types, objects that refer to each other, and some numbers that are wrong. The last argument is a register that may refer to one.
        const int heap = 0x150000;
        for (int i = 0; i < 3000; i++)
        {
            Memory m = x.Memory;
            int Any()
            {
                return random.Next(40) == 0
                    ? (int)some[random.Next(some.Length)]
                    : heap + random.Next(60 << 11) * 8 - 1;
            }
            m.WriteInt(128, random.Next(50) == 0 ? random.Next() : 60);
            m.WriteInt(164, Any());
            for (int k = 0; k < 60; k++)
                m.WriteInt(
                    1024 + 4 * k,
                    random.Next(30) == 0 ? random.Next() - random.Next()
                        : random.Next(5) == 0 ? 64 + 256 * random.Next(4)
                        : random.Next(30)
                );
            // Types without references, an array of them, one with two of them, and one that is wrong.
            int[] types = { 0, 0, 0, 1, 0, 0x144100, 0, random.Next(), 0, 0 };
            for (int k = 0; k < types.Length; k++)
                m.WriteInt(0x144000 + 4 * k, types[k]);
            m.WriteInt(0x144100, random.Next(20) == 0 ? random.Next() : 2);
            m.WriteInt(0x144104, 4);
            m.WriteInt(0x144108, 8);
            for (int k = 0; k < 400; k++)
            {
                int o = Any() + 1 & 0x1FFFF8;
                m.WriteInt(o, random.Next(5));
                m.WriteInt(o + 4, random.Next(3) == 0 ? random.Next(40) : Any());
                m.WriteInt(o + 8, Any());
                m.WriteInt(0x104000 + 4 * (k % 50), Any());
            }
            Stands(() => x.Call("clean", 0, heap, random.Next(50), Any()));
        }
        // One page of each kind, and a register with a place in it. Only the start of a cell gets a mark: not its middle, the head of the page, a piece at the end that is too short, a number that is no reference, and a page behind the last one. No kind has cells of values here.
        void Marks(string what, int kind, int inside, int register, int want)
        {
            Memory m = x.Memory;
            int at = heap + inside,
                word = at - (at & 0x3FFF) + ((at & 0x3FFF) >> 8 << 2);
            m.WriteInt(128, 1);
            m.WriteInt(164, 0);
            m.WriteInt(176, 0);
            m.WriteInt(1024, kind);
            m.WriteInt(1028, 1);
            m.WriteInt(0x144000, 0);
            m.WriteInt(at, 0);
            m.WriteInt(word, 0);
            x.Call("clean", 0, heap, 0, heap + register);
            Is(what + " of kind " + kind + ", place " + inside, m.ReadInt(word) >> (inside >> 3 & 31) & 1, want);
        }
        for (int kind = 1; kind < 29; kind++)
        {
            int size = kind <= 8 ? kind * 8 : (kind - 1) % 4 + 5 << (kind - 1) / 4 + 2,
                last = 256 + 0x3F00 / size * size;
            Marks("the last cell", kind, last - size, last - size - 1, 1);
            if (last <= 0x3FF8)
                Marks("the end", kind, last, last - 1, 0);
            if (size > 8)
                Marks("the middle of a cell", kind, last - size + 8, last - size + 7, 0);
            Marks("a number", kind, last - size, last - size + 1, 0);
            Marks("the head of the page", kind, 8, 7, 0);
            Marks("the page behind", kind, 0x4000 + 256, 0x4000 + 255, 0);
        }
        Marks("a large object", 64, 256, 255, 1);
        Marks("the middle of a large object", 64, 264, 263, 0);
        Marks("the second page of a large object", 65, 256, 255, 0);
        // One page of cells, and a register that means each place in it: also the rest behind the last cell.
        for (int kind = 1; kind < 30; kind++)
        for (int inside = 0x3F00 - 512; inside < 0x3F00; inside += 8)
        {
            // A page without an object is free after the call.
            x.Memory.WriteInt(128, 1);
            x.Memory.WriteInt(1024, kind);
            Stands(() => x.Call("clean", 0, heap, 0, heap + 256 + inside - 1));
        }

        // A long array that nobody wrote to: there is no memory behind most of it.
        x = new Instance(new Module(text), Lowered.AddTo(new Imports()), new Store());
        x.Memory.WriteInt(128, 26);
        x.Memory.WriteInt(164, heap + 255);
        x.Memory.WriteInt(1024, 64 + 256 * 26);
        x.Memory.WriteInt(0x14400C, 1);
        x.Memory.WriteInt(heap + 256, 1);
        x.Memory.WriteInt(heap + 260, 100000);
        x.Call("clean", 0, heap, 0, 0);
        Is("the mark of an array without memory", x.Memory.ReadInt(heap + 4), 1);
        x = new Instance(new Module(text), Lowered.AddTo(new Imports()), store);
        Is("the same number comes back", x.Call("unbox", x.Call("box", 23)), 23);
        // Whatever number a module names, it gets no object of C#, and no object of another module.
        many.Fuel = 100000000;
        var other = new Instance(new Module(text), Lowered.AddTo(new Imports()), store);
        long key = store.Reference("the key of another plugin");
#if !WASM_NO_GC
        keep.Add(store.Hold(key));
#endif
        for (int i = -300; i < 300; i++)
            foreach (long about in new[] { key, 0L, int.MinValue })
            {
                int n = (int)(about + i);
                long boxed = x.Call("box", n);
                Is("no object behind " + n, store.Object(boxed) == null ? 1 : 0, 1);
                Is(n + " comes back", x.Call("unbox", boxed), n);
                Is(n + " is nothing for another module", other.Call("unbox", boxed), 0);
#if WASM_NO_GC
                // Those above 0 are good until the next one.
                if (n > 0)
                    continue;
                long same = other.Call("box", n);
                Is(n + " of two modules", x.Call("unbox", boxed) & other.Call("unbox", same), n);
#endif
            }
        Is("the object is still there", store.Object(key) is string ? 1 : 0, 1);
        // Where the module's own numbers are, and not one that the game gave.
        Is("a number of the game", x.Call("unbox", 12345) + x.Call("unbox", 0) + x.Call("unbox", key), 0);
#if WASM_NO_GC
        // One that looks like an object of a module, and that nobody gave out.
        Is("a number behind all objects", x.Call("unbox", -1), 0);
        // The number beside that of an object is one of the game.
        Is("an even number", x.Call("unbox", x.Call("box", -7) - 1), 0);
#endif
        // What a global has is there after a collection.
        x.Memory.WriteInt(128, 1);
        x.Memory.WriteInt(164, 0);
        x.Memory.WriteInt(176, 0);
        x.Memory.WriteInt(1024, 1);
        x.Memory.WriteInt(heap + 264, 0);
        x.Call("set", heap + 264 - 1);
        x.Call("clean", 0, heap, 0, 0);
        Is("a mark for a global", x.Memory.ReadInt(heap + 4), 2);
        // More pages than there are would give steps back.
        foreach (int pages in new[] { -1, int.MinValue, int.MinValue + 60, (1 << 18) + 1 })
        {
            x.Memory.WriteInt(128, pages);
            // So many that the first look at the pages does not end them.
            many.Fuel = 1L << 40;
            Is(pages + " pages", Traps(() => x.Call("clean", 0, heap, 0, 0), TrapKind.Trap) ? 1 : 0, 1);
            Is("no steps come back", store.Fuel <= many.Fuel ? 1 : 0, 1);
        }
#if !WASM_NO_GC
        Is("another value is none", x.Call("unbox", store.Reference("text")), 0);
#endif
        Is("nothing to call back", Traps(() => x.Call("whole", 1), TrapKind.Unlinkable) ? 1 : 0, 1);
        x = new Instance(new Module(Convert.FromBase64String(Other)), Lowered.AddTo(new Imports()), store);
        Is("something else to call back", Traps(() => x.Call("whole"), TrapKind.Unlinkable) ? 1 : 0, 1);
        x = new Instance(new Module(Convert.FromBase64String(Direct)), Lowered.AddTo(new Imports()), store);
        foreach (string one in new[] { "clean", "lower.slow", "wait", "around" })
            Is(
                one + " without a module that calls it",
                Traps(
                    () =>
                        x.Call(
                            one,
                            new long[
                                one == "around" ? 0
                                : one[0] == 'l' ? 2
                                : one[0] == 'w' ? 4
                                : 3
                            ]
                        ),
                    // Its lower.slow is none of its own.
                    one == "around"
                        ? TrapKind.Unlinkable
                        : TrapKind.Trap
                )
                    ? 1
                    : 0,
                1
            );
    }

    // Imports lower.clean, box, unbox and whole, and exports a function for each that does nothing but call it; clean has one more argument. "set" writes a global. 40 pages of memory, and no function "lower.slow".
    const string Stranger =
        "AGFzbQEAAAABKQdgA39/fwF/YAF/AW9gAW8Bf2ACf38Bf2AEf39/fwF/YAF/AX9gAX8AAjcEBWxvd2VyBWNsZWFuAAAFbG93ZXIDYm94AAEFbG93ZXIFdW5ib3gAAgVsb3dlcgV3aG9sZQADAwYFBAECBQYFAwEAKAYGAX8BQQALBy4GBm1lbW9yeQIABWNsZWFuAAQDYm94AAUFdW5ib3gABgV3aG9sZQAHA3NldAAICioFCgAgACABIAIQAAsGACAAEAELBgAgABACCwgAIAAgABADCwYAIAAkAAsAGgRuYW1lAQ0EAAFyAQFiAgF1AwF3BwQBAAFn";

    // Imports the table "seen" and calls what is in it.
    const string Caller = "AGFzbQEAAAABBAFgAAACDAEBeARzZWVuAXAAAQMCAQAHBQEBZgAACgkBBwBBABEAAAs=";

    // Its lower.slow takes nothing.
    const string Other =
        "AGFzbQEAAAABCgJgAn9/AX9gAAACDwEFbG93ZXIFd2hvbGUAAAMDAgEBBxYCCmxvd2VyLnNsb3cAAQV3aG9sZQACCg4CAgALCQBBAEEAEAAaCwALBG5hbWUBBAEAAXc=";

    // Exports what it imports: lower.clean, wait, and whole as its own lower.slow, which the function "around" calls.
    const string Direct =
        "AGFzbQEAAAABGgRgA39/fwF/YAJ/fwF/YAR/fn9/AX9gAAF/AioDBWxvd2VyBWNsZWFuAAAFbG93ZXIFd2hvbGUAAQVsb3dlcgR3YWl0AAIDAgEDBQMBAAEHJgQFY2xlYW4AAApsb3dlci5zbG93AAEEd2FpdAACBmFyb3VuZAADCgoBCABBAEEAEAELABEEbmFtZQEKAwABYwEBdwIBcw==";

    static int Main(string[] a)
    {
        if (a[1] == "waits")
        {
            // The waiting tests of test/Safety. With a third name: only the modules that they need, for tools/lower.
            if (a.Length > 3)
            {
                foreach (string one in new[] { "3m", "1own" })
                    File.WriteAllBytes(
                        Path.Combine(a[2], one + ".wasm"),
                        Atomics.Bytes(one[0] - '0', one.Substring(1))
                    );
                return 0;
            }
            Atomics.File = (flag, memory) => File.ReadAllBytes(Path.Combine(a[2], flag + memory + ".wasm"));
            Atomics.All((good, what) => Is(what, good ? 1 : 0, 1));
            Console.WriteLine("waiting in a translated module: " + right + " right, " + wrong + " wrong");
            return wrong == 0 ? 0 : 1;
        }
        file = File.ReadAllBytes(a[0]);
        if (a.Length == 2 && a[1] == "pair")
        {
            // Two modules as one: pair/a.wat and pair/b.wat.
            Instance both = Make();
            Is("no exception", both.Call("try", 5), 5);
            Is("an exception from one module into the other", both.Call("try", -5), 95);
            Is("an object from one module in the other", both.Call("get", 7), 7);
            return wrong == 0 ? 0 : 1;
        }
        values = File.ReadAllBytes(a[1]);
        Cut();
        Hold();
        Paused();
        Rest();
        Given();
        Seldom();
        Hostile();
        for (int i = 3; i + 1 < a.Length; i += 2)
            Device(File.ReadAllBytes(a[2]), File.ReadAllBytes(a[i]), File.ReadAllBytes(a[i + 1]));
        Console.WriteLine("a collector from the side of the game: " + right + " right, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
