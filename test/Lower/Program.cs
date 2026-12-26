// lower OBJECTS.wasm [TOOL.wasm IN.wasm OUT.wasm...]: a module of tools/lower with objects (objects.wat), and all that can happen to its collector from the side of the game. Ends with 1 when something is wrong. Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using WasmCore;

static class Program
{
    static int right,
        wrong;
    static byte[] file;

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
        return new Instance(new Module(file), Lowered.AddTo(new Imports()), store);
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
        Is("cut off", cut > 1000 ? 1 : 0, 1);
        Is("the module still works", (int)x.Call("churn", 2000), (int)Make().Call("churn", 2000));
        // Nothing is lost for good: a cell that a cut left alone comes back.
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
        Is("the first instance", (int)x.Call("sum"), a);
        Is("the second instance", (int)y.Call("sum"), b);
    }

    // A value of the game that says how many of its kind are alive.
    sealed class Text
    {
        public static int Alive;
        public readonly int Number;

        public Text(int number)
        {
            Number = number;
            System.Threading.Interlocked.Increment(ref Alive);
        }

        ~Text()
        {
            System.Threading.Interlocked.Decrement(ref Alive);
        }
    }

#if WASM_NO_GC && !WASM_LOWERED_VALUES
    // Then a value of the game is a number.
    static long Value(Instance x, int i)
    {
        return i;
    }

    static int Number(Instance x, long value)
    {
        return (int)value;
    }
#else
    static long Value(Instance x, int i)
    {
        return x.Store.Reference(new Text(i));
    }

    static int Number(Instance x, long value)
    {
        return x.Store.Object(value) is Text one ? one.Number : 0;
    }

    static bool Few()
    {
        for (int i = 0; i < 10 && Text.Alive > 100000; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        return Text.Alive <= 100000;
    }

    // A module that nobody translated, with values of the game in a variable, a global and a table, while C# makes many others.
    static void Values()
    {
        var store = new Store(new Limits());
        var module = new Module(Convert.FromBase64String(Plain));
        Imports imports = new Imports().Add("g", "make", "i:e", c => store.Reference(new Text(c.Int(0))));
        Instance x = new Instance(module, imports, store),
            y = new Instance(module, imports, store);
        Is("a value in a variable", Number(x, x.Call("go", 300000)), -1);
        var turns = new[] { x.Function("go").Begin(100000), y.Function("go").Begin(100000) };
        for (int left = 2; left > 0; )
            foreach (Execution one in turns)
                if (!one.IsDone && one.Run(3000))
                {
                    left--;
                    Is("a value in a variable of a paused call", Number(x, one.Result), -1);
                }
        Is("a value in a global", Number(y, ((Global)y.Export("g")).Value), -2);
#if !WASM_NO_STACKS
        // One that only a stack has, which waits meanwhile.
        x = new Instance(new Module(Convert.FromBase64String(Waiting)), new Stacks(store).AddTo(imports), store);
        Is("a value in a variable of a stack", Number(x, x.Call("go", 300000)), -3);
#endif
        Is("the others are gone", Few() ? 1 : 0, 1);
        store.Reference(new Text(0));
    }

    const string Waiting =
        "AGFzbQEAAAABGAVgAX8AYAJ/fwF/YAF/AX9gAABgAX8BbwI+BAhzdGFja3MtMQNuZXcAAQhzdGFja3MtMQZyZXN1bWUAAghzdGFja3MtMQdzdXNwZW5kAAMBZwRtYWtlAAQDAwIABAQFAXABAQEGBgFvAdBvCwcKAgF0AQACZ28ABQkJAQIAQQALAAEECjwCEAEBb0F9EAMhARACIAEkAAspAQF/QQBBABAAIQEgARABGgNAIAAQAxogAEEBayIADQALIAEQARojAAsANgRuYW1lASMFAANuZXcBBnJlc3VtZQIHc3VzcGVuZAMEbWFrZQQEdGFzawQEAQABZgcEAQABZw==";
#endif

    const string Plain =
        "AGFzbQEAAAABBgFgAX8BbwIKAQFnBG1ha2UAAAMCAQAEBAFvAAoGBgFvAdBvCwcOAwF0AQABZwMAAmdvAAEKLQErAQFvQX8QACEBQX4QACQAQQNBfRAAJgADQCAAEAAaIABBAWsiAA0ACyABCwAqBG5hbWUBBAEAAW0CCQEBAgABbgEBYQMGAQEBAAFsBQQBAAF0BwQBAAFn";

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

        // Values of the game: the places of those that are gone come back.
        for (int i = 0; i < 600000; i++)
            x.Call("text", i, Value(x, i + 1));
        for (int i = 0; i < 1000; i++)
            Is("a value of the game", Number(x, x.Call("text_at", i)), 599000 + i + 1);
        Is("few places for them", x.Store.BytesUsed < 100 << 20 ? 1 : 0, 1);
#if WASM_NO_GC && WASM_LOWERED_VALUES
        Is("the others are gone from C#", Few() ? 1 : 0, 1);
#endif

        // A memory that is full: each call ends, and when there is room again the module goes on.
        var limits = new Limits { Bytes = 40 << 20 };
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
            return At(one.Call("lower", module.Length, 512, 0, 0)).ToArray();
        }
        catch (WasmTrap e) when (e.Kind == TrapKind.Trap)
        {
            throw new WasmTrap(e.Kind, System.Text.Encoding.UTF8.GetString(At(one.Call("said"))), e);
        }
    }

    // A module of strangers that calls what only a collector should.
    static void Hostile()
    {
        var random = new System.Random(3);
        byte[] text = Convert.FromBase64String(Stranger);
        long[] some = { 0, 1, -1, 7, 8, int.MaxValue, int.MinValue, 65535, 65536, 65532, 1024, 4, -8, 100000 };
        var store = new Store(new Limits { Fuel = 100000 });
        var x = new Instance(new Module(text), Lowered.AddTo(new Imports()), store);
        for (int i = 0; i < 20000; i++)
        {
            var a = new long[5];
            for (int k = 0; k < 5; k++)
                a[k] = random.Next(3) == 0 ? random.Next() - random.Next() : some[random.Next(some.Length)];
            try
            {
                x.Call("roots", a);
                x.Call("unbox", x.Call("box", a[0]));
                right++;
            }
            catch (WasmTrap)
            {
                right++;
            }
        }
        Is("the same number comes back", x.Call("unbox", x.Call("box", int.MinValue + 23)), int.MinValue + 23);
#if WASM_NO_GC && WASM_LOWERED_VALUES
        long secret = store.Reference("another's");
        Is("no number becomes an object of C#", store.Object(x.Call("box", secret)) == null ? 1 : 0, 1);
        Is("or a function", x.Call("box", 2) < 0 ? 1 : 0, 1);
#endif
#if !WASM_NO_GC
        Is("another value is none", x.Call("unbox", store.Reference("text")), 0);
#endif
        Is("nothing to call back", Traps(() => x.Call("whole", 1), TrapKind.Unlinkable) ? 1 : 0, 1);
        x = new Instance(new Module(Convert.FromBase64String(Other)), Lowered.AddTo(new Imports()), store);
        Is("something else to call back", Traps(() => x.Call("whole"), TrapKind.Unlinkable) ? 1 : 0, 1);
    }

    // Imports lower.roots, box, unbox and whole, and exports a function for each that does nothing but call it. One page of memory, and no function "lower.slow".
    const string Stranger =
        "AGFzbQEAAAABHwVgBX9/f39/AX9gAX8Bb2ABbwF/YAJ/fwF/YAF/AX8CNwQFbG93ZXIFcm9vdHMAAAVsb3dlcgNib3gAAQVsb3dlcgV1bmJveAACBWxvd2VyBXdob2xlAAMDBQQAAQIEBQMBAAEHHwQFcm9vdHMABANib3gABQV1bmJveAAGBXdob2xlAAcKJwQOACAAIAEgAiADIAQQAAsGACAAEAELBgAgABACCwgAIAAgABADCwAUBG5hbWUBDQQAAXIBAWICAXUDAXc=";

    // Its lower.slow takes nothing.
    const string Other =
        "AGFzbQEAAAABCgJgAn9/AX9gAAACDwEFbG93ZXIFd2hvbGUAAAMDAgEBBxYCCmxvd2VyLnNsb3cAAQV3aG9sZQACCg4CAgALCQBBAEEAEAAaCwALBG5hbWUBBAEAAXc=";

    static int Main(string[] a)
    {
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
        Cut();
        Hold();
        Paused();
        Rest();
#if !WASM_NO_GC || WASM_LOWERED_VALUES
        Values();
#endif
        Hostile();
        for (int i = 2; i + 1 < a.Length; i += 2)
            Device(File.ReadAllBytes(a[1]), File.ReadAllBytes(a[i]), File.ReadAllBytes(a[i + 1]));
        Console.WriteLine("a collector from the side of the game: " + right + " right, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
