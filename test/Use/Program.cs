// What a game uses beside the core: use FOLDER [short]: run.sh fills the folder; short: fewer damaged states. Snapshots, WASI, the loader with its signatures, a plugin in Rust, QuickJS.
// Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only. Ends with 1 when something is wrong.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;

static class Program
{
    static int tests,
        wrong;
    static string folder;
    static int rounds;

    static void Check(bool good, string what)
    {
        tests++;
        if (good)
            return;
        wrong++;
        Console.WriteLine("WRONG " + what);
    }

    static void Same(string got, string want, string what)
    {
        Check(got == want, what + ": got " + got + ", want " + want);
    }

    // How it ends: the kind of the trap, the name of another exception, or "".
    static string End(Action f)
    {
        try
        {
            f();
            return "";
        }
        catch (WasmTrap e)
        {
            return e.Kind.ToString();
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }

    static byte[] Bytes(string name)
    {
        return File.ReadAllBytes(Path.Combine(folder, name));
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        folder = a[0];
        rounds = a.Length > 1 ? 1000 : 20000;
        foreach (
            var part in new (string, Action)[]
            {
#if !WASM_NO_SNAPSHOTS
                ("snapshots", Snapshots),
                ("damaged states", Damaged),
                ("shared states", Shared),
#endif
#if !WASM_NO_SAVED_START
                ("saved starts", SavedStarts),
#endif
                ("plugin", Plugin),
#if !WASM_NO_WASI
                ("WASI", Program_),
                ("hostile WASI", Hostile),
#endif
#if !WASM_NO_LOADER
                ("signatures", Signatures),
                ("loader", Loading),
#endif
#if !WASM_NO_WASI && !WASM_NO_SNAPSHOTS
                ("QuickJS", QuickJs),
                ("Lua", Lua),
#endif
            }
        )
        {
            int before = tests,
                bad = wrong;
            var w = Stopwatch.StartNew();
            try
            {
                part.Item2();
            }
            catch (Exception e)
            {
                Check(false, part.Item1 + " ended with " + e);
            }
            Console.WriteLine(
                part.Item1
                    + ": "
                    + (tests - before)
                    + " tests, "
                    + (wrong - bad)
                    + " wrong, "
                    + w.ElapsedMilliseconds
                    + " ms"
            );
        }
        Console.WriteLine(tests + " tests, " + wrong + " wrong");
        return wrong > 0 ? 1 : 0;
    }

#if !WASM_NO_SNAPSHOTS
    // ---- snapshots

    // A module with everything that has a state: a memory of 1 to 9 pages, two variables, one more that holds a function, a table that can grow, a data segment and an element segment that it can use or drop.
    // put(at, x), get(at), count() adds 1 to a variable, grow(pages), longer(n) makes the table longer with function 7, call(i) calls a function of the table, fill() copies the data segment to 100, drop() drops both segments, items() copies the element segment to 0,
    // hold(): the variable holds function 7, held() puts it into the table at 0.
    static Build State()
    {
        var b = new Build()
            .Type("ii", "")
            .Type("i", "i")
            .Type("", "i")
            .Type("", "")
            .Function(0, null, 0x20, 0, 0x20, 1, 0x36, 2, 0)
            .Function(1, null, 0x20, 0, 0x28, 2, 0)
            .Function(2, null, 0x23, 0, 0x41, 1, 0x6A, 0x24, 0, 0x23, 1, 0x42, 1, 0x7C, 0x24, 1, 0x23, 0)
            .Function(1, null, 0x20, 0, 0x40, 0)
            .Function(1, null, 0xD2, 7, 0x20, 0, 0xFC, 15, 0)
            .Function(1, null, 0x20, 0, 0x11, 2, 0)
            .Function(3, null, 0x41, 0xE4, 0, 0x41, 0, 0x41, 4, 0xFC, 8, 0, 0)
            .Function(2, null, 0x41, 0xCD, 0)
            .Function(3, null, 0xFC, 9, 0, 0xFC, 13, 0)
            .Function(3, null, 0x41, 0, 0x41, 0, 0x41, 2, 0xFC, 12, 0, 0)
            .Function(3, null, 0xD2, 7, 0x24, 2)
            .Function(3, null, 0x41, 0, 0x23, 2, 0x26, 0)
            .Add(4, 0x70, 1, 2, 20)
            .Add(5, 1, 1, 9)
            .Add(6, 0x7F, 1, 0x41, 5, 0x0B)
            .Add(6, 0x7E, 1, 0x42, 0x7F, 0x0B)
            .Add(6, 0x70, 1, 0xD0, 0x70, 0x0B)
            .Add(9, 1, 0, 2, 7, 2)
            .Add(12, 1)
            .Add(11, 1, 4, 1, 2, 3, 4)
            .Export("m", 2, 0)
            .Export("t", 1, 0);
        string[] names =
        {
            "put",
            "get",
            "count",
            "grow",
            "longer",
            "call",
            "fill",
            "seven",
            "drop",
            "items",
            "hold",
            "held",
        };
        for (int i = 0; i < names.Length; i++)
            b.Export(names[i], 0, i);
        return b;
    }

    static void Snapshots()
    {
        var module = new Module(State().Bytes());
        var one = new Instance(module);
        for (int i = 0; i < 3; i++)
            one.Call("count");
        one.Call("grow", 2);
        one.Call("put", 150000, 123456);
        one.Call("put", 8, -1);
        one.Call("put", 196604, 9);
        one.Call("longer", 3);
        one.Call("hold");
        byte[] state = one.Save();
        Check(state.Length < 300, "zeros take no room: " + state.Length + " bytes for 3 pages");

#if NET
        // A phone has to have room for the state once, and not three to five times, as an array that grows takes. Only .NET can say it: il2cpp ends the process when somebody asks.
        var full = new Instance(module);
        full.Call("grow", 2);
        for (int i = 0; i < 190000; i += 4)
            full.Call("put", i, 7);
        full.Save();
        long asked = GC.GetAllocatedBytesForCurrentThread();
        int length = full.Save().Length;
        asked = GC.GetAllocatedBytesForCurrentThread() - asked;
        Check(length >= 190000 && asked < length + 10000, "a state of " + length + " bytes asked for " + asked);
#endif

#if !WASM_NO_MEMORIES
        // Three memories: the first one, one with addresses of 64 bits, one whose size is no whole number of words. put(k, x) writes x at 5 in each.
        var several = new Module(
            new Build()
                .Type("i")
                .Add(5, 0, 1)
                .Add(5, 4, 2)
                .Add(5, 8, Build.U(70001), 0)
                .Function(
                    0,
                    null,
                    0x41,
                    5,
                    0x20,
                    0,
                    0x36,
                    0,
                    0,
                    0x42,
                    5,
                    0x20,
                    0,
                    0x36,
                    64,
                    1,
                    0,
                    0x41,
                    0xF0,
                    0xA2,
                    4,
                    0x20,
                    0,
                    0x3A,
                    64,
                    2,
                    0
                )
                .Export("put", 0, 0)
                .Export("a", 2, 0)
                .Export("b", 2, 1)
                .Export("c", 2, 2)
                .Bytes()
        );
        var first3 = new Instance(several);
        first3.Call("put", 77);
        var second3 = Instance.FromState(first3.Save(), several);
        first3.Call("put", 78);
        Func<Instance, string> all3 = x =>
        {
            string r = "";
            foreach (string n in new[] { "a", "b", "c" })
            {
                var m = (Memory)x.Export(n);
                r += m.Size + ":" + (n == "c" ? m[70000] : m.ReadInt(5)) + " ";
            }
            return r;
        };
        Same(
            all3(second3) + all3(first3),
            "65536:77 131072:77 70001:77 65536:78 131072:78 70001:78 ",
            "a state with three memories"
        );
#endif

        Action<Instance, string> right = (x, what) =>
        {
            Same(
                x.Memory.Pages
                    + " "
                    + x.Call("get", 150000)
                    + " "
                    + x.Call("get", 8)
                    + " "
                    + x.Call("get", 196604)
                    + " "
                    + x.Call("get", 100)
                    + " "
                    + x.Call("get", 60000),
                "3 123456 -1 9 0 0",
                what + ": memory"
            );
            Same(End(() => x.Call("get", 196608)), "Trap", what + ": the end of the memory");
            Same(
                ((Table)x.Export("t")).Length + " " + x.Call("call", 4) + " " + End(() => x.Call("call", 0)),
                "5 77 Trap",
                what + ": table"
            );
            x.Call("held");
            x.Call("fill");
            Same(
                x.Call("call", 0) + " " + x.Call("get", 100) + " " + x.Call("count"),
                "77 67305985 9",
                what + ": variables and segments"
            );
        };
        right(Instance.FromState(state, module, null, null), "a new instance");
        right(Instance.FromState(state, new Module(State().Bytes()), null, null), "of the same file read again");
        // The state goes on from where it was, whatever came meanwhile.
        one.Call("grow", 5);
        one.Call("put", 8, 3);
        one.Call("put", 60000, 3);
        one.Call("longer", 10);
        one.Call("drop");
        one.Call("count");
        Same(End(() => one.Call("fill")), "Trap", "a dropped segment");
        one.Restore(state);
        right(one, "the instance itself");
        one.Call("items");
        one.Call("drop");
        Same(one.Call("call", 1) + "", "10", "the element segment is back, and items() put count() into the table");
        byte[] later = one.Save();
        one.Restore(state);
        one.Restore(later);
        Same(
            End(() => one.Call("fill")) + End(() => one.Call("items")),
            "TrapTrap",
            "dropped segments stay dropped in a state"
        );

        // Going back and forth costs nothing for good.
        long used = one.Store.BytesUsed;
        for (int i = 0; i < 3000; i++)
        {
            one.Restore(state);
            one.Call("grow", 3);
            one.Call("longer", 5);
            one.Restore(later);
        }
        Same(one.Store.BytesUsed + "", used + "", "bytes after 3,000 times");
        var small = new Store(new Limits { Bytes = 150000 });
        Same(
            End(() => Instance.FromState(state, module, null, small)),
            "Limit",
            "a state that is larger than the limit"
        );

        // Into a memory that keeps its size, or was smaller.
        one.Restore(state);
        one.Call("put", 60000, 3);
        one.Restore(state);
        right(one, "at the same size");
        var smaller = new Instance(module);
        smaller.Call("put", 60000, 3);
        smaller.Restore(state);
        right(smaller, "a smaller one");
#if !WASM_NO_SIMD
        // A vector: set() makes both halves 7, half(1) reads the upper one of a variable that starts with 1 and 2.
        var vector = new Module(
            new Build()
                .Type("", "")
                .Type("", "l")
                .Function(0, null, 0x42, 7, 0xFD, 18, 0x24, 0)
                .Function(1, null, 0x23, 0, 0xFD, 29, 1)
                .Add(6, 0x7B, 1, 0xFD, 12, 1, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0x0B)
                .Export("set", 0, 0)
                .Export("half", 0, 1)
                .Bytes()
        );
        var v = new Instance(vector);
        byte[] two_ = v.Save();
        v.Call("set");
        byte[] seven = v.Save();
        v.Restore(two_);
        Same(v.Call("half") + " " + Instance.FromState(seven, vector).Call("half"), "2 7", "vectors");
#endif

        // Several in one store: functions have other numbers there.
        var store = new Store();
        new Instance(module, null, store);
        right(Instance.FromState(state, module, null, store), "the second one of a store");

        // The other way round: a state of the second one, for the only one of a store.
        var second = new Instance(module, null, store);
        second.Restore(state);
        right(Instance.FromState(second.Save(), module), "from the second one of a store");
        // Code has a global that never changes as a number, also the code of another module that imports it from there. A state from a host that gave another one is no state for this one.
        var fixedOne = new Module(
            new Build()
                .Type("", "i")
                .Add(2, "e", "speed", 3, 0x7F, 0)
                .Function(0, null, 0x23, 0)
                .Export("speed", 3, 0)
                .Export("get", 0, 0)
                .Bytes()
        );
        Func<int, Instance> at = speed =>
        {
            var its = new Store();
            return new Instance(fixedOne, new Imports().Add("e", "speed", new Global(its, 'i', speed)), its);
        };
        Instance slow = at(5),
            fast = at(7);
        var from = new Imports();
        from.Add("e", slow);
        var reads = new Instance(fixedOne, from, slow.Store);
        string before = slow.Call("get") + " " + reads.Call("get");
        string refused = End(() => slow.Restore(fast.Save()));
        Same(
            before + " " + refused + " " + slow.Call("get") + " " + reads.Call("get"),
            "5 5 Malformed 5 5",
            "a global that never changes"
        );

        // The same but for one number in the code.
        byte[] changed = State().Bytes();
        for (int i = 0; i < changed.Length - 2; i++)
            if (changed[i] == 0x41 && changed[i + 1] == 0xCD)
                changed[i + 1]++;
        Same(
            End(() => Instance.FromState(state, new Module(changed))),
            "Malformed",
            "the state of an older version of the module"
        );

        // What cannot be saved, and when.
        var other = new Instance(module, null, one.Store);
        var import = new Build()
            .Type("", "i")
            .Add(2, "e", "f", 0, 0)
            .Add(2, "e", "g", 3, 0x70, 1)
            .Add(4, 0x70, 0, 1)
            .Add(9, 3, 0, 1, 0)
            .Export("f", 0, 0)
            .Function(0, null, 0x41, 0, 0xD2, 0, 0x26, 0, 0x41, 1)
            .Function(0, null, 0x41, 0, 0x11, 0, 0)
            .Export("put", 0, 1)
            .Export("call", 0, 2)
            .Bytes();
        var m2 = new Module(import);
        Func<Instance> make = () =>
        {
            var s = new Store();
            return new Instance(
                m2,
                new Imports().Add("e", "f", ":i", c => 55).Add("e", "g", new Global(s, 'r', 0, true)),
                s
            );
        };
        Instance two = make(),
            three = make();
        two.Call("put");
        three.Restore(two.Save());
        Same(three.Call("call") + "", "55", "a table with a function of C# that the module imported");
        var user = new Build()
            .Type("", "i")
            .Add(9, 3, 0, 1, 0)
            .Add(2, "e", "t", 1, 0x70, 0, 1)
            .Function(0, null, 0x41, 7)
            .Function(0, null, 0x41, 0, 0xD2, 0, 0x26, 0, 0x41, 1)
            .Export("put", 0, 1)
            .Bytes();
        new Instance(new Module(user), new Imports().Add("e", "t", other.Export("t")), one.Store).Call("put");
        Same(End(() => other.Save()), "InvalidOperationException", "a table with a function of another module");
        Same(End(() => three.Restore(state)), "Malformed", "the state of another module");
        var host = new Build()
            .Type("", "i")
            .Add(2, "e", "f", 0, 0)
            .Function(0, null, 0x10, 0)
            .Export("go", 0, 1)
            .Bytes();
        Instance runs = null;
        string said = null;
        runs = new Instance(new Module(host), new Imports().Add("e", "f", ":i", c =>
            {
                said = End(() => runs.Save()) + End(() => runs.Restore(new byte[8]));
                return 4;
            }));
        Same(runs.Call("go") + said, "4InvalidOperationExceptionInvalidOperationException", "while the module runs");
        // No memory, no table, nothing.
        var nothing = new Module(new Build().Type("", "i").Function(0, null, 0x41, 3).Export("f", 0, 0).Bytes());
        Same(
            Instance.FromState(new Instance(nothing).Save(), nothing, null, null).Call("f") + "",
            "3",
            "a module without a state"
        );
        // The start function has run already.
        var starts = new Module(
            new Build()
                .Type("", "")
                .Add(5, 0, 1)
                .Add(8, 0)
                .Function(0, null, 0x41, 0, 0x41, 0, 0x28, 2, 0, 0x41, 1, 0x6A, 0x36, 2, 0)
                .Export("m", 2, 0)
                .Bytes()
        );
        var first = new Instance(starts);
        Same(
            first.Memory[0] + " " + Instance.FromState(first.Save(), starts, null, null).Memory[0],
            "1 1",
            "the start function runs once"
        );
        int calls = 0;
        var tells = new Module(
            new Build().Type("", "").Add(2, "e", "f", 0, 0).Add(8, 1).Function(0, null, 0x10, 0).Bytes()
        );
        var count = new Imports().Add("e", "f", ":", c => ++calls);
        Instance.FromState(new Instance(tells, count).Save(), tells, count);
        Same(calls + "", "1", "calls of C# by the start function");
    }

    // A state that is cut, longer or changed somewhere: a WasmTrap or an instance that works, and no endless loop.
    static void Damaged()
    {
        var module = new Module(State().Bytes());
        var one = new Instance(module);
        one.Call("grow", 1);
        one.Call("put", 70000, 5);
        one.Call("longer", 3);
        byte[] state = one.Save();
        for (int length = 0; length < state.Length; length++)
        {
            var cut = new byte[length];
            Array.Copy(state, cut, length);
            string end = End(() => Instance.FromState(cut, module, null, null));
            Check(end == "Malformed" || end == "Trap", "a state cut at " + length + ": " + end);
        }
        var random = new Random(5);
        var ends = new SortedDictionary<string, int>();
        for (int i = 0; i < rounds; i++)
        {
            var bad = (byte[])state.Clone();
            for (int k = random.Next(1, 4); k > 0; k--)
                if (random.Next(2) == 0)
                    bad[random.Next(20, bad.Length)] = (byte)random.Next(256);
                else
                    BitConverter
                        .GetBytes(
                            new[] { -1, int.MaxValue, int.MinValue, 1, 0, 16384, 0x7FFFC000, state.Length }[
                                random.Next(8)
                            ]
                        )
                        .CopyTo(bad, random.Next(5, bad.Length / 4) * 4);
            string end = End(() =>
            {
                var x = Instance.FromState(
                    bad,
                    module,
                    null,
                    new Store(new Limits { Fuel = 100000, Bytes = 10 << 20 })
                );
                for (int k = 0; k < 8; k++)
                    End(() => x.Call("call", k));
                x.Call("put", 0, 1);
                x.Call("held");
                x.Call("count");
            });
            ends.TryGetValue(end, out int n);
            ends[end] = n + 1;
            if (end != "" && end != "Malformed" && end != "Trap" && end != "Limit")
                Check(false, "a damaged state ends with " + end);
        }
        Check(ends.ContainsKey("") && ends.ContainsKey("Malformed"), "damaged states end in both ways");

        // One that is refused changes nothing, wherever it is wrong. The number behind what says of which module it is, the last one for an object of the game, only ever goes up.
        one.Call("put", 8, 77);
        one.Call("drop");
        one.Call("count");
        byte[] now = one.Save();
        long used = one.Store.BytesUsed;
        for (int i = 0; i < rounds; i++)
        {
            var bad = (byte[])state.Clone();
            if (i % 3 == 0)
                Array.Resize(ref bad, random.Next(bad.Length));
            else
                BitConverter
                    .GetBytes(random.Next(2) == 0 ? -1 : random.Next(200000))
                    .CopyTo(bad, random.Next(6, bad.Length / 4) * 4);
            string end = End(() => one.Restore(bad));
            if (end == "")
                one.Restore(now);
            else if (!one.Save().AsSpan().SequenceEqual(now))
                Check(false, "half a state is there after " + end + ", " + i);
            if (one.Store.BytesUsed != used)
                Check(
                    false,
                    "a state that ends with \"" + end + "\" leaves " + (one.Store.BytesUsed - used) + " bytes"
                );
        }
        // A page more and three places in the table, and not a byte less.
        var few = new Limits { Bytes = 1 << 20 };
        var little = new Instance(module, null, new Store(few));
        little.Call("put", 8, 78);
        byte[] small = little.Save();
        few.Bytes = little.Store.BytesUsed + 65536 + 12 - 1;
        Check(
            End(() => little.Restore(state)) == "Limit" && little.Save().AsSpan().SequenceEqual(small),
            "a state without room changes nothing"
        );
        few.Bytes++;
        string fits = End(() => little.Restore(state));
        few.Bytes += 10000;
        Same(fits + little.Call("get", 70000), "5", "a state with just enough room");
    }

    // ---- what a module shares with others

    // Another module has these, and a function for each: a memory of 1 to 10 pages, a table of 2 to 20, a number that never changes and one that does.
    static readonly byte[] Lends = new Build()
        .Add(4, 0x70, 1, 2, 20)
        .Add(5, 1, 1, 10)
        .Add(6, 0x7F, 0, 0x41, 7, 0x0B)
        .Add(6, 0x7F, 1, 0x41, 3, 0x0B)
        .Export("table", 1, 0)
        .Export("memory", 2, 0)
        .Export("fixed", 3, 0)
        .Export("number", 3, 1)
        .Bytes();

    // grow(pages), put(at, x), get(at) over a memory that it imports. It has a page and a table of its own beside it.
    static Module Borrows()
    {
        return new Module(
            new Build()
                .Type("i", "i")
                .Type("ii", "")
                .Add(2, "a", "memory", 2, 0, 1)
                .Add(4, 0x70, 0, 3)
                .Function(0, null, 0x20, 0, 0x40, 0)
                .Function(1, null, 0x20, 0, 0x20, 1, 0x36, 2, 0)
                .Function(0, null, 0x20, 0, 0x28, 2, 0)
                .Add(11, 0, 0x41, 16, 0x0B, 4, 9, 0, 0, 0)
                .Export("grow", 0, 0)
                .Export("put", 0, 1)
                .Export("get", 0, 2)
                .Bytes()
        );
    }

    static void Shared()
    {
        var store = new Store();
        var lends = new Instance(new Module(Lends), null, store);
        var memory = (Memory)lends.Export("memory");
        var user = Borrows();
        // Its state would be that of the other module too.
        var one = new Instance(user, new Imports().Add("a", lends), store);
        Same(End(() => one.Save()), "InvalidOperationException", "a state with the memory of another module");
        foreach (string name in new[] { "table", "number", "fixed" })
        {
            var build = new Build();
            if (name == "table")
                build.Add(2, "a", name, 1, 0x70, 0, 2);
            else
                build.Add(2, "a", name, 3, 0x7F, name == "number" ? 1 : 0);
            var other = new Instance(new Module(build.Bytes()), new Imports().Add("a", lends), store);
            Same(
                End(() => other.Restore(other.Save())),
                name == "fixed" ? "" : "InvalidOperationException",
                "a state with the " + name + " of another module"
            );
        }
        // What the game made for it alone is its own.
        var alone = new Store();
        var made = new Memory(alone, 1, 10);
        var its = new Instance(user, new Imports().Add("a", "memory", made), alone);
        its.Call("grow", 1);
        its.Call("put", 70000, 5);
        byte[] state = its.Save();
        its.Call("grow", 1);
        its.Call("put", 70000, 6);
        long used = alone.BytesUsed;
        its.Restore(state);
        used -= alone.BytesUsed;
        Same(
            its.Call("get", 70000) + " " + made.Pages + " " + used,
            "5 2 65536",
            "a state with the memory that the game made"
        );
        // An honest state, such as one from a time when nobody shared: not over the memory of the other module.
        memory.WriteInt(8, 1234);
        Same(
            End(() => one.Restore(state)) + " " + memory.ReadInt(8) + " " + memory.Pages,
            "InvalidOperationException 1234 1",
            "a state over the memory of another module"
        );
        // From the second module on it is the memory of both.
        var second = new Instance(user, new Imports().Add("a", "memory", made), alone);
        Same(
            End(() => its.Save()) + End(() => second.Restore(state)) + made.ReadInt(70000),
            "InvalidOperationExceptionInvalidOperationException5",
            "a state with a memory that the game gave to two"
        );
        // Whoever made it saves it, whoever uses it.
        memory.WriteInt(8, 1);
        byte[] whole = lends.Save();
        memory.WriteInt(8, 2);
        lends.Restore(whole);
        Same(memory.ReadInt(8) + "", "1", "a state of the module that lends its memory");
#if WASM_NO_SAVED_START
    }
#else

        string folder = Path.Combine(Path.GetTempPath(), "shared-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            SharedStarts(user, folder);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // Starts in a store that has others, over and over with the same file.
    static void SharedStarts(Module user, string folder)
    {
        // pages: what others take of the 16 pages of the store. again: whether what uses the state refuses it. asks: whether a call of another module waits.
        Func<string, int, bool, bool, string> start = (name, pages, refuses, asks) =>
        {
            var store = new Store(new Limits { Bytes = 1 << 20 });
            var memory = new Memory(store, 1, 10);
            // What the game put there before the module began is there for each start.
            memory.WriteInt(4, 44);
            if (pages > 0)
                new Memory(store, pages);
#if !WASM_NO_PAUSE
            if (asks)
            {
                var waits = new Module(
                    new Build()
                        .Type("", "i")
                        .Add(2, "h", "f", 0, 0)
                        .Function(0, null, 0x10, 0)
                        .Export("f", 0, 1)
                        .Bytes()
                );
                new Instance(waits, new Imports().Add("h", "f", ":i", c =>
                    {
                        c.Later();
                        return 0;
                    }), store).Begin("f").Run(1000);
            }
#endif
            long before = store.BytesUsed;
            var saved = new SavedStart(Path.Combine(folder, name), 1);
            Instance one = saved.Start(
                user,
                new Imports().Add("a", "memory", memory),
                () => store,
                x =>
                {
                    x.Call("grow", 6);
                    x.Call("put", 8, 5);
                },
                x =>
                {
                    x.Call("put", 12, 6);
                    if (refuses)
                        throw new WasmTrap(TrapKind.Unlinkable, "of another game");
                }
            );
            return saved.WasRestored
                + " "
                + (saved.SaveError?.GetType().Name ?? "saved")
                + " "
                + memory.Pages
                + " "
                + one.Call("get", 4)
                + " "
                + one.Call("get", 8)
                + " "
                + one.Call("get", 12)
                + " "
                + one.Call("get", 16)
                + " "
                + (store.BytesUsed - before);
        };
        Func<string, string> but = said => said.Substring(0, said.LastIndexOf(' '));
        // Whatever is with the file, the module begins as without one, and takes as much.
        string fresh = start("a", 0, false, false),
            tight = start("none", 10, false, false);
        Same(but(fresh), "False saved 7 44 5 0 9", "a first start with the game's memory");
        Same(but(tight), "False saved 1 44 5 0 9", "one with too little room to grow");
        Same(but(start("a", 0, false, false)), "True saved 7 44 5 6 9", "a second start with the game's memory");
        Same(start("a", 10, false, false), tight, "a good file and too little room for it");
        Same(but(start("a", 10, false, false)), "True saved 1 44 5 6 9", "and the next one, with what that left");
        foreach (string one in Directory.GetFiles(folder))
            File.Delete(one);
        start("a", 0, false, false);
        Same(but(start("a", 0, true, false)), but(fresh), "a state that its user refuses, in a store with others");
#if !WASM_NO_PAUSE
        Same(
            but(start("a", 0, false, true)),
            "False InvalidOperationException 7 44 5 0 9",
            "a start while a call of another module waits"
        );
#endif
        // Only the file may be too much for the device. What the game throws while it takes the state is its own.
        var simple = new Module(new Build().Type("", "i").Function(0, null, 0x41, 1).Export("f", 0, 0).Bytes());
        var own = new SavedStart(Path.Combine(folder, "own"), 1);
        own.Start(simple, null, () => new Store(), x => { });
        Same(
            End(() => own.Start(simple, null, () => new Store(), x => { }, x => throw new OutOfMemoryException())),
            "OutOfMemoryException",
            "an exception of the game behind a good file"
        );
        // An object of the game stands in a variable that it made for the module. No state has it, and the module finds it there.
        var wants = new Module(
            new Build()
                .Type("", "e")
                .Add(2, "a", "thing", 3, 0x6F, 1)
                .Function(0, null, 0x23, 0)
                .Export("thing", 0, 0)
                .Bytes()
        );
        string things = "";
#if !WASM_NO_GC || !WASM_NO_LOWERED && !WASM_NO_PIECES
        foreach (object thing in new object[] { null, "a sword", null })
        {
            var place = new Store();
            var saved = new SavedStart(Path.Combine(folder, "thing"), 1);
            Instance one = saved.Start(
                wants,
                new Imports().Add("a", "thing", new Global(place, 'e', place.Reference(thing), true)),
                () => place,
                x => { },
                x => { }
            );
            things += (place.Object(one.Call("thing")) ?? "nothing") + " " + saved.WasRestored + ", ";
        }
        Same(things, "nothing False, a sword False, nothing True, ", "an object that the game gives before the start");
#endif
        // A module that begins with 6 pages of its own and had 12 on that day, beside 5 of others: 17 are too many, and so are 6 of an instance that is gone and 6 more.
        var large = new Module(
            new Build().Type("i", "i").Add(5, 0, 6).Function(0, null, 0x20, 0, 0x40, 0).Export("grow", 0, 0).Bytes()
        );
        string sizes = "";
        foreach (int others in new[] { 0, 5, 0 })
        {
            var place = new Store(new Limits { Bytes = 1 << 20 });
            if (others > 0)
                new Memory(place, others);
            var saved = new SavedStart(Path.Combine(folder, "large"), 1);
            sizes +=
                saved.Start(large, null, () => place, x => x.Call("grow", 6)).Memory.Pages
                + " "
                + saved.WasRestored
                + ", ";
        }
        Same(sizes, "12 False, 6 False, 6 True, ", "a store with room for one of the two instances");
        // The game lends the memory of another module today, and made one for it on the day of the file.
        var its = new Store();
        var lends = new Instance(new Module(Lends), null, its);
        ((Memory)lends.Export("memory")).WriteInt(4, 45);
        for (int i = 0; i < 2; i++)
        {
            var saved = new SavedStart(Path.Combine(folder, "a"), 1);
            string end = End(() =>
                saved.Start(user, new Imports().Add("a", lends), () => its, x => x.Call("put", 8, 5))
            );
            Same(
                end
                    + saved.WasRestored
                    + saved.SaveError?.GetType().Name
                    + ((Memory)lends.Export("memory")).ReadInt(4)
                    + Directory.GetFiles(folder, "a.*").Length,
                "FalseInvalidOperationException451",
                "a start with the memory of another module, " + i
            );
        }
    }
#endif
#endif

    // ---- a plugin in Rust

    static void Plugin()
    {
        var said = new List<string>();
        var imports = new Imports()
            .Add("game", "say", "ii:", c =>
            {
                said.Add(c.Text(0));
                return 0;
            })
            .Add("game", "random", "i:i", c => c.Int(0) / 2);
        var plugin = new Instance(new Module(Bytes("plugin.wasm")), imports);
        Func<string, int, long> score = (name, points) =>
        {
            byte[] text = Encoding.UTF8.GetBytes(name);
            int at = (int)plugin.Call("room", text.Length);
            plugin.Memory.Write(at, text);
            return plugin.Call("score", at, text.Length, points);
        };
        score("Ada", 10);
#if !WASM_NO_SNAPSHOTS
        byte[] state = plugin.Save();
#endif
        score("Grüße", 20);
        Same(string.Join("|", said), "Ada 15|Grüße 25, Ada 15", "what the plugin says");
        Same(Bits.Double(plugin.Call("mean", Bits.Of(1.5f), Bits.Of(2.0))).ToString("R"), "1.75", "float and double");
#if !WASM_NO_SNAPSHOTS
        plugin.Restore(state);
        Same(score("Bob", 1) + " " + said[2], "2 Ada 15, Bob 6", "after going back");
#endif
    }

    // ---- WASI

#if !WASM_NO_WASI
    static void Program_()
    {
        var module = new Module(Bytes("hello.wasm"));
        Func<string[], string> run = arguments =>
        {
            var outputs = new MemoryStream[] { null, new MemoryStream(), new MemoryStream() };
            byte[] input = Encoding.UTF8.GetBytes("a b a\nc b\na é");
            int at = 0;
            var wasi = new Wasi
            {
                Arguments = arguments,
                Environment = new[] { "LANG=tr", "OTHER=1" },
                Now = () => 1700000000123456789,
                Write = (stream, bytes) => outputs[stream].Write(bytes, 0, bytes.Length),
                Read = most =>
                {
                    var r = new byte[Math.Min(Math.Min(most, 3), input.Length - at)];
                    Array.Copy(input, at, r, 0, r.Length);
                    at += r.Length;
                    return r;
                },
            };
            int code = -1;
            string end = End(() => code = Wasi.Run(new Instance(module, wasi.AddTo(new Imports(), module))));
            return Encoding.UTF8.GetString(outputs[1].ToArray())
                + "+"
                + Encoding.UTF8.GetString(outputs[2].ToArray())
                + "+"
                + code
                + end;
        };
        Same(
            run(new[] { "hello", "wörld" }),
            "hello wörld, LANG = tr\n[(\"a\", 3), (\"b\", 2), (\"c\", 1), (\"é\", 1)]\nnow 1700000000123\nfile: true\n+an error 1.414\n+7",
            "a program in Rust"
        );
        string panics = run(new[] { "hello", "x", "y" });
        Check(panics.Contains("asked to") && panics.EndsWith("-1Trap"), "one that panics: " + panics);
    }

    static readonly string[] wasiCalls =
    {
        "args_sizes_get ii",
        "args_get ii",
        "environ_sizes_get ii",
        "environ_get ii",
        "clock_res_get ii",
        "clock_time_get ili",
        "random_get ii",
        "sched_yield ",
        "fd_write iiii",
        "fd_read iiii",
        "fd_close i",
        "fd_prestat_get ii",
        "fd_prestat_dir_name iii",
        "fd_fdstat_get ii",
        "fd_seek ilii",
        "fd_tell ii",
        "fd_pread iiili",
        "fd_pwrite iiili",
        "path_open iiiiillii",
        "proc_exit i",
    };

    // Each function of WASI with every mix of edge values: an answer or a WasmTrap, no matter where the module points, and never more than its limits.
    static void Hostile()
    {
        var b = new Build();
        for (int i = 0; i < wasiCalls.Length; i++)
            b.Type(wasiCalls[i].Split(' ')[1], i == wasiCalls.Length - 1 ? "" : "i")
                .Add(2, "wasi_snapshot_preview1", wasiCalls[i].Split(' ')[0], 0, i);
        b.Add(5, 1, 1, 1).Export("memory", 2, 0);
        for (int i = 0; i < wasiCalls.Length; i++)
        {
            string takes = wasiCalls[i].Split(' ')[1];
            var code = new byte[takes.Length * 2 + 2];
            for (int k = 0; k < takes.Length; k++)
            {
                code[k * 2] = 0x20;
                code[k * 2 + 1] = (byte)k;
            }
            code[takes.Length * 2] = 0x10;
            code[takes.Length * 2 + 1] = (byte)i;
            b.Function(i, null, code).Export(wasiCalls[i].Split(' ')[0], 0, i + wasiCalls.Length);
        }
        var module = new Module(b.Bytes());
        long written = 0;
        var wasi = new Wasi
        {
            Environment = new[] { "A=b" },
            Write = (s, x) => written += x.Length,
            Read = most => new byte[Math.Min(most, 100)],
        };
        var one = new Instance(module, wasi.AddTo(new Imports(), module), new Store(new Limits { Fuel = 1000000 }));
        // Lists of buffers at 1,000: 100 with the whole memory, and one that points outside.
        Action<int, int> word = (at, x) => one.Memory.Write(at, BitConverter.GetBytes(x));
        for (int i = 0; i < 100; i++)
        {
            word(1000 + i * 8, 0);
            word(1004 + i * 8, 65536);
        }
        word(1800, 65530);
        word(1804, 7);
        long[] edges = { 0, 1, 2, 1000, 1800, 65532, 65535, 65536, 0x7FFFFFFF, -1, -2147483648 };
        var random = new Random(9);
        foreach (string call in wasiCalls)
        {
            string name = call.Split(' ')[0],
                takes = call.Split(' ')[1];
            Function f = one.Function(name);
            var ends = new SortedDictionary<string, int>();
            for (int i = 0; i < 4000; i++)
            {
                var x = new long[takes.Length];
                for (int k = 0; k < x.Length; k++)
                    x[k] = edges[random.Next(edges.Length)];
                string end = End(() =>
                {
                    long r = f.Call(x);
                    if (r < 0 || r > 76)
                        throw new Exception("result " + r);
                });
                ends.TryGetValue(end, out int n);
                ends[end] = n + 1;
                // It may have written over the lists.
                if (i % 20 == 0)
                    for (int k = 0; k < 100; k++)
                    {
                        word(1000 + k * 8, 0);
                        word(1004 + k * 8, 65536);
                    }
            }
            foreach (string end in ends.Keys)
                Check(
                    end == "" || end == "Trap" || end == "Limit" || end == "Exit" && name == "proc_exit",
                    name + " ends with " + end
                );
        }
        Check(written > 0, "something was written");
        for (int k = 0; k < 100; k++)
        {
            word(1000 + k * 8, 0);
            word(1004 + k * 8, 65536);
        }
        written = 0;
        Same(
            End(() => one.Call("fd_write", 1, 1000, 100, 0)) + " " + (written < 1100000),
            "Limit True",
            "a hundred times the whole memory costs fuel"
        );
        Same(End(() => one.Call("fd_write", 1, 0, -1, 0)), "Trap", "a negative count is a very large one");
        Same(
            End(() => one.Call("random_get", 0, 65536)) + (one.Store.Fuel < 1000000 - 65536),
            "True",
            "random bytes, and what they cost"
        );
        Check(one.Memory.Read(0, 65536).ToArray().AsSpan().IndexOf(new byte[12]) < 0, "random bytes are not 0");
        Same(End(() => one.Call("random_get", 0, 65537)), "Trap", "random bytes outside");
        var other = new Module(new Build().Type("", "i").Add(2, "wasi_snapshot_preview1", "fd_write", 0, 0).Bytes());
        Same(
            End(() => new Instance(other, new Wasi().AddTo(new Imports(), other))),
            "Unlinkable",
            "a function of WASI with another type"
        );
        Same(
            new Instance(
                module,
                new Wasi().AddTo(new Imports().Add("wasi_snapshot_preview1", "sched_yield", ":i", c => 5), module)
            ).Call("sched_yield") + "",
            "5",
            "a function of the game in the place of WASI's"
        );
        // The answers by the numbers of the standard: 8 no such stream, 28 a wrong argument, 58 not supported.
        Same(
            one.Call("fd_write", 3, 0, 0, 0)
                + " "
                + one.Call("fd_read", 1, 0, 0, 0)
                + " "
                + one.Call("fd_fdstat_get", 3, 0)
                + " "
                + one.Call("fd_prestat_get", 3, 0)
                + " "
                + one.Call("clock_time_get", 4, 0, 0)
                + " "
                + one.Call("path_open", 0, 0, 0, 0, 0, 0, 0, 0, 0),
            "8 8 8 8 28 58",
            "answers"
        );
        // Zig 0.17 writes with fd_pwrite first, and with fd_write only when that says 70: a stream has no places.
        Same(
            one.Call("fd_pwrite", 1, 0, 0, 0, 0)
                + " "
                + one.Call("fd_pread", 0, 0, 0, 0, 0)
                + " "
                + one.Call("fd_seek", 2, 0, 0, 0)
                + " "
                + one.Call("fd_tell", 2, 0)
                + " "
                + one.Call("fd_seek", 3, 0, 0, 0),
            "70 70 70 70 8",
            "a stream has no places"
        );
        Func<int, int> number = at => one.Memory.ReadInt(at);
        one.Call("environ_sizes_get", 0, 4);
        one.Call("environ_get", 8, 100);
        Same(
            number(0) + " " + number(4) + " " + number(8) + " " + one.Memory.Text(100, 4),
            "1 4 100 A=b\0",
            "the environment"
        );
        one.Call("fd_fdstat_get", 1, 200);
        Same(
            number(200) + " " + number(208) + " " + number(212) + " " + number(216) + " " + number(220),
            "2 66 0 0 0",
            "what is known of a stream"
        );
        // Read gives more than it was asked for.
        var greedy = new Wasi { Read = most => new byte[] { 1, 2, 3, 4 } };
        var reader = new Instance(module, greedy.AddTo(new Imports(), module));
        reader.Memory.Write(0, BitConverter.GetBytes(100));
        reader.Memory.Write(4, BitConverter.GetBytes(2));
        reader.Call("fd_read", 0, 0, 1, 8);
        Same(reader.Memory[8] + " " + reader.Memory[101] + " " + reader.Memory[102], "2 2 0", "too much to read");
#if !UNITY_5_3_OR_NEWER
        // It has no Write: who starts a program and forgets it hears so, once.
        var heard = new StringWriter();
        TextWriter errors = Console.Error;
        Console.SetError(heard);
        reader.Call("fd_write", 1, 0, 1, 8);
        reader.Call("fd_write", 1, 0, 1, 8);
        Console.SetError(errors);
        Same(
            heard.ToString().Trim(),
            "PocketWasm: the program prints, and nobody listens. Set Write, to (stream, bytes) => { } when that is right",
            "a program that nobody listens to"
        );
#endif
    }
#endif

    // ---- the loader

    static byte[] Hex(string s)
    {
        if (s == "-")
            return new byte[0];
        var r = new byte[s.Length / 2];
        for (int i = 0; i < r.Length; i++)
            r[i] = byte.Parse(s.Substring(i * 2, 2), NumberStyles.HexNumber);
        return r;
    }

#if !WASM_NO_LOADER
    static void Signatures()
    {
        double most = 0;
        int good = 0,
            bad = 0;
        foreach (string line in File.ReadAllLines(Path.Combine(folder, "signatures.txt")))
        {
            string[] p = line.Split(' ');
            byte[] data = Hex(p[2]),
                longer = new byte[data.Length + 5],
                signature = Hex(p[1]);
            data.CopyTo(longer, 0);
            var w = Stopwatch.StartNew();
            bool ok = Ed25519.Check(Hex(p[0]), signature, longer, data.Length);
            most = Math.Max(most, w.Elapsed.TotalMilliseconds);
            Check(ok == (p[3] == "1"), "signature " + line);
            if (ok)
                good++;
            else
                bad++;
        }
        Check(good > 200 && bad > 200, "both kinds: " + good + " and " + bad);
        Console.WriteLine(
            good + " good and " + bad + " bad signatures, the slowest check took " + most.ToString("F1") + " ms"
        );
    }

    // The name with the version of a module that a loader with the check Every found. A core without traces keeps no names: there Every, which takes each file too, was asked about the one that was found last.
#if WASM_NO_TRACES
    static int askedLast;
    static readonly FileCheck Every = (name, version, file) => (askedLast = version) >= 0;

    static string NameOf(Module found)
    {
        return found == null ? null : "plugin " + askedLast;
    }
#else
    static readonly FileCheck Every = null;

    static string NameOf(Module found)
    {
        return found?.Name;
    }
#endif

    static void Loading()
    {
        byte[] key = Convert.FromBase64String(File.ReadAllText(Path.Combine(folder, "key.txt")));
        Check(!Ed25519.Check(new byte[32], new byte[64], new byte[0], 0), "a forgotten key");
        string cache = Path.Combine(folder, "cache-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(cache);
        FileCheck signed = Signature.Of(key);
        var loader = new Loader(cache, signed);
        byte[] good = Bytes("good.wasm"),
            newer = Bytes("signed-twice.wasm");
        Check(loader.Find("plugin") == null, "nothing there yet");
        string says = "";
        try
        {
            new Loader(cache + "-no", signed).Keep("plugin", 5, good);
        }
        catch (DirectoryNotFoundException e)
        {
            says = e.Message;
        }
#if ENABLE_IL2CPP
        // In a game it is the message of .NET.
        Check(says.Contains(cache + "-no/plugin"), "no folder: " + says);
#else
        Check(says == "make the folder first: there is none for " + cache + "-no/plugin", "no folder: " + says);
#endif
        Check(loader.Keep("plugin", 5, good) != null && Directory.GetFiles(cache).Length == 1, "kept");
        Check(
            loader.Find("plugin", 5) != null && new Loader(cache, signed).Find("plugin").ExportNames.Length > 0,
            "found again"
        );
        Check(loader.Find("plugin", 6) == null, "a newer one is wanted");
        Check(loader.Find("another") == null, "another name");
        foreach (
            string name in new[]
            {
                "unsigned",
                "other-key",
                "other-name",
                "changed",
                "longer",
                "shorter",
                "moved",
                "theirs",
            }
        )
            Same(End(() => loader.Keep("plugin", 5, Bytes(name + ".wasm"))), "Malformed", name);
        Same(End(() => loader.Keep("plugin", 6, good)), "Malformed", "version 5 as version 6");
        Same(
            Signature.VersionOf(good)
                + " "
                + Signature.VersionOf(newer)
                + " "
                + Signature.VersionOf(Bytes("unsigned.wasm"))
                + " "
                + Signature.VersionOf(new byte[3])
                + " "
                + Signature.VersionOf(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 99, 5 }),
            "5 6 -1 -1 -1",
            "the version in a file"
        );
        Func<string, string> why = name =>
        {
            try
            {
                loader.Read("plugin", 5, Bytes(name + ".wasm"));
                return "";
            }
            catch (WasmTrap e)
            {
                return e.Message;
            }
        };
        Same(
            why("unsigned") + ", " + why("other-key") + ", " + why("other-name") + ", " + why("signed-twice"),
            "the module is not signed, the signature is wrong, the module is signed for another name, the module is signed for version 6",
            "why not"
        );
        Check(loader.Find("plugin", 5) != null, "the kept one is still there");
        byte[] five = File.ReadAllBytes(Directory.GetFiles(cache)[0]);
        loader.Keep("plugin", 6, newer);
        Check(loader.Find("plugin", 6) != null && Directory.GetFiles(cache).Length == 2, "a newer one, beside it");
        byte[] six = File.ReadAllBytes(Path.Combine(cache, "plugin.1"));
        Check(loader.Find("az-09") == null, "a name may have a, z, 0, 9 and -");
        Same(
            End(() => Signature.Of(null)) + End(() => Signature.Of(new byte[31])) + End(() => new Loader(null, signed)),
            "ArgumentExceptionArgumentExceptionArgumentNullException",
            "without a key or a folder"
        );
        foreach (string name in new[] { "../plugin", "A", "a.b", "a/b", "ü", "`", "{", ":" })
            Same(End(() => loader.Find(name)), "ArgumentException", "the name " + name);
        for (int length = 0; length < 200; length++)
        {
            var cut = new byte[length];
            Array.Copy(good, good.Length - length, cut, 0, length);
            Same(End(() => loader.Read("plugin", 5, cut)), "Malformed", "the last " + length + " bytes");
        }

        // The game ends at any time: whatever stands in the two places, the newest whole one is found, and the next Keep repairs the rest. Which version of the two places?
        string first = Path.Combine(cache, "plugin.0"),
            second = Path.Combine(cache, "plugin.1");
        int asked = 0;
        var open = new Loader(cache, (name, version, file) =>
        {
            asked = version;
            return file.Length + 20 == (version == 5 ? five : six).Length;
        });
        byte[] half = new byte[six.Length / 2],
            zeros = new byte[six.Length],
            end = (byte[])six.Clone(),
            oneByte = (byte[])six.Clone();
        Array.Copy(six, half, half.Length);
        Array.Clear(end, six.Length - 8, 8);
        oneByte[100] ^= 1;
        foreach (
            var (a, b, want) in new (byte[], byte[], int)[]
            {
                (five, null, 5),
                (null, five, 5),
                (five, six, 6),
                (six, five, 6),
                (five, half, 5),
                (half, five, 5),
                (five, zeros, 5),
                (zeros, five, 5),
                (five, end, 5),
                (five, oneByte, 5),
                (oneByte, five, 5),
                (five, new byte[0], 5),
                (half, zeros, 0),
                (null, null, 0),
                (new byte[7], new byte[8], 0),
            }
        )
        foreach (Loader one in new[] { open, loader })
        {
            foreach (var (path, bytes) in new[] { (first, a), (second, b) })
                if (bytes == null)
                    File.Delete(path);
                else
                    File.WriteAllBytes(path, bytes);
            asked = 0;
            Module found = one.Find("plugin");
            Check(
                found != null == want > 0 && (one != open || asked == want),
                "places with "
                    + (a == null ? -1 : a.Length)
                    + " and "
                    + (b == null ? -1 : b.Length)
                    + ": "
                    + asked
                    + ", want "
                    + want
            );
            // While Keep writes, the good one stays.
            string good_ = a == (want == 5 ? five : six) ? first : second;
            if (want > 0)
            {
                byte[] was = File.ReadAllBytes(good_);
                one.Keep("plugin", want == 5 ? 6 : 5, want == 5 ? newer : good, want == 5 ? 6 : 5);
                // The older one stays too, and one above the highest version that the game wants goes.
                Same(
                    File.Exists(good_) + " " + Directory.GetFiles(cache).Length,
                    want == 5 ? "True 2" : "False 1",
                    "a new one goes to the other place"
                );
            }
        }
        // The newer one is whole, and the game takes it no longer.
        File.WriteAllBytes(first, five);
        File.WriteAllBytes(second, six);
        Check(
            new Loader(cache, (name, version, file) => version == 5).Find("plugin") != null
                && new Loader(cache, (name, version, file) => false).Find("plugin") == null,
            "the game says no"
        );
        Check(new Loader(cache, null).Find("plugin", 6) != null, "without a check");
        // The slower of two downloads is the older one. And a team that takes 6 back asks for 5 and nothing newer.
        string own = cache + "-own";
        Directory.CreateDirectory(own);
        var plain = new Loader(own, Every);
        plain.Keep("plugin", 6, newer);
        plain.Keep("plugin", 5, good);
        Same(NameOf(plain.Find("plugin")), "plugin 6", "an older one leaves the newer one");
        Check(plain.Find("plugin", 5, 5) == null, "not the newer one, when the game says so");
        plain.Keep("plugin", 5, good, 5);
        Same(NameOf(plain.Find("plugin")), "plugin 5", "the way back to an older one");
        Same(NameOf(plain.Find("plugin", 5, 5)), "plugin 5", "that one");

        // The newer one is whole and the game takes it no longer: the next one goes over it, and not over the good one.
        File.WriteAllBytes(first, five);
        File.WriteAllBytes(second, six);
        string during = null;
        var picky = new Loader(cache, (name, version, file) => version != 6);
        using (new FileStream(second, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Check(
                new Loader(cache, signed).Find("plugin", 5) != null,
                "one that another program has open counts as none"
            );
            during = End(() => picky.Keep("plugin", 7, good));
        }
        Same(
            during + File.Exists(first) + File.Exists(second),
            "IOExceptionTrueTrue",
            "the place of the refused one is taken, and the good one stays"
        );
        // The write that failed took the refused one away. Here it is again.
        File.WriteAllBytes(second, six);
        picky.Keep("plugin", 7, good);
#if !WASM_NO_TRACES
        Same(
            picky.Find("plugin")?.Name + ", " + picky.Find("plugin", 0, 6)?.Name,
            "plugin 7, plugin 5",
            "a new one goes over the refused one, and the good one stays"
        );
#endif
        File.WriteAllBytes(first, six);
        File.Delete(second);
        picky.Keep("plugin", 5, good);
#if !WASM_NO_TRACES
        Same(picky.Find("plugin")?.Name, "plugin 5", "a refused newer one keeps no older one out");
#endif
        // A newer one that does not start: the one before is still there. The next one goes over the older of the two.
        string two = cache + "-two";
        Directory.CreateDirectory(two);
        var both = new Loader(two, Every);
        Func<string> which = () =>
            NameOf(both.Find("plugin"))
            + ", "
            + NameOf(both.Find("plugin", 0, 6))
            + ", "
            + NameOf(both.Find("plugin", 0, 5));
        both.Keep("plugin", 5, good);
        both.Keep("plugin", 6, good);
        Same(which(), "plugin 6, plugin 6, plugin 5", "the version before stays");
        both.Keep("plugin", 7, good);
        Same(which(), "plugin 7, plugin 6, ", "and not the one before that");
        both.Keep("plugin", 7, good);
        Same(which(), "plugin 7, plugin 6, ", "the same file once more leaves the version before");
        both.Keep("plugin", 7, newer);
        Same(which() + Directory.GetFiles(two).Length, "plugin 7, , 1", "the same number again is another file");
        // With a section of a name behind it.
        byte[] longer = new byte[good.Length + 4];
        good.CopyTo(longer, 0);
        new byte[] { 0, 2, 1, 120 }.CopyTo(longer, good.Length);
        both.Keep("plugin", 7, longer);
        Same(which() + Directory.GetFiles(two).Length, "plugin 7, , 1", "a longer file under the same number");
        Same(
            End(() => loader.Find("nul")) + End(() => loader.Find("com1")) + End(() => loader.Find("comb")),
            "ArgumentExceptionArgumentException",
            "names that Windows keeps for devices"
        );
        // Two threads that keep at once: one file stays.
        var race = new Loader(cache, null);
        int gone = 0;
        for (int round = 0; round < 80; round++)
        {
            int number = 10 + 2 * round; // both are new, for who keeps the same file once more writes nothing and meets nobody
            string failed = "";
            var threads = new System.Threading.Thread[2];
            for (int i = 0; i < 2; i++)
            {
                int k = i;
                threads[i] = new System.Threading.Thread(() =>
                {
                    string end = End(() => race.Keep("race", number + k, good));
                    if (end != "")
                        failed = end;
                });
                threads[i].Start();
            }
            foreach (var one in threads)
                one.Join();
            if (failed != "" || race.Find("race", number) == null)
                gone++;
        }
        Same(gone + "", "0", "two threads that keep at once");

        loader.Keep("plugin", 6, newer);

#if !WASM_NO_VALIDATOR
        // A module that is signed and wrong: the validator still looks, unless the game says no.
        Same(End(() => loader.Read("wrong", 1, Bytes("wrong.wasm"))), "Invalid", "a wrong module that is signed");
        loader.Validate = false;
        Check(loader.Read("wrong", 1, Bytes("wrong.wasm")) != null, "without the validator");
        // What was kept without the validator is checked by a loader that has it.
        loader.Keep("wrong", 1, Bytes("wrong.wasm"));
        Check(
            loader.Find("wrong") != null && new Loader(cache, signed).Find("wrong") == null,
            "a module that nobody checked is checked when it is found"
        );
        Check(
            (BitConverter.ToInt32(five, five.Length - 8) & ~1) != 0
                && BitConverter.ToInt32(
                    File.ReadAllBytes(Path.Combine(cache, "wrong.0")),
                    8 + Bytes("wrong.wasm").Length + 4
                ) == 0,
            "the mark of a checked module"
        );
#endif
        int mark = BitConverter.ToInt32(five, five.Length - 8);
        // The battery dies while a plugin is kept, and the disk has the first blocks. The plugin was made so that this part is a module of its own and ends like a whole kept file, checked by the validator: its last section but one ends 12 bytes before the block does,
        // and the last one begins with 0 and its length, which are the version, then the mark and the sum.
        int block = (good.Length / 4096 + 2) * 4096;
        var shaped = new byte[block + 3000];
        good.CopyTo(shaped, 0);
        int from = good.Length,
            edge = block - 8 - 12;
        Action<int, int> section = (at, length) =>
        {
            shaped[at + 1] = (byte)(length & 127 | 128);
            shaped[at + 2] = (byte)(length >> 7 & 127 | 128);
            shaped[at + 3] = (byte)(length >> 14);
        };
        section(from, edge - from - 4);
        section(edge, shaped.Length - edge - 4);
        // The mark, as any plugin can know it. It begins with 0: a name without letters.
        BitConverter.GetBytes(mark).CopyTo(shaped, edge + 4);
        var start = new byte[block];
        BitConverter.GetBytes(0x314B4357).CopyTo(start, 0);
        BitConverter.GetBytes(shaped.Length + 20).CopyTo(start, 4);
        Array.Copy(shaped, 0, start, 8, block - 8);
        BitConverter.GetBytes(Reader_Sum(start)).CopyTo(shaped, edge + 8);
        var any = new Loader(cache, null);
        Check(any.Keep("torn", 1, shaped) != null && any.Find("torn") != null, "a plugin that was shaped");
        string torn = Path.Combine(cache, File.Exists(Path.Combine(cache, "torn.0")) ? "torn.0" : "torn.1");
        byte[] all = File.ReadAllBytes(torn);
        Array.Resize(ref all, block);
        Check(
            BitConverter.ToInt32(all, block - 8) == mark && BitConverter.ToInt32(all, block - 4) == Reader_Sum(all),
            "its first blocks end like a whole file"
        );
        File.WriteAllBytes(torn, all);
        Check(any.Find("torn") == null, "the first blocks of a plugin are no plugin");
        // Files of another form, whole and with a right sum: the one before the first release, without a sign and a length, and one with another sign.
        for (int form = 0; form < 2; form++)
        {
            int head = form * 8;
            var kept = new byte[head + good.Length + 12];
            if (form == 1)
            {
                BitConverter.GetBytes(0x324B4357).CopyTo(kept, 0);
                BitConverter.GetBytes(kept.Length).CopyTo(kept, 4);
            }
            good.CopyTo(kept, head);
            BitConverter.GetBytes(9).CopyTo(kept, head + good.Length);
            BitConverter.GetBytes(mark).CopyTo(kept, head + good.Length + 4);
            BitConverter.GetBytes(Reader_Sum(kept)).CopyTo(kept, head + good.Length + 8);
            File.WriteAllBytes(Path.Combine(cache, "old.0"), kept);
            Check(new Loader(cache, null).Find("old", 9) == null, "a kept file of another form, " + form);
        }
    }
#endif

#if !WASM_NO_SAVED_START
    // ---- saved starts

    static void SavedStarts()
    {
        string cache = Path.Combine(folder, "starts-" + Guid.NewGuid().ToString("N")),
            path = Path.Combine(cache, "plugin");
        Directory.CreateDirectory(cache);
        var module = new Module(State().Bytes());
        int firsts = 0,
            stores = 0;
        // What it does shows whether the first part ran, and how often one went on: count() gives 7 both ways.
        Func<SavedStart, Module, Instance> go = (s, m) =>
            s.Start(
                m,
                null,
                () =>
                {
                    stores++;
                    return new Store(new Limits { Bytes = 1 << 20 });
                },
                x =>
                {
                    firsts++;
                    x.Call("count");
                    x.Call("put", 8, 5);
                }
            );
        Func<SavedStart, Module, string> run = (s, m) =>
        {
            firsts = stores = 0;
            Instance x = go(s, m);
            return x.Call("count")
                + " "
                + x.Call("get", 8)
                + " "
                + firsts
                + " "
                + s.WasRestored
                + " "
                + (s.SaveError == null ? "" : s.SaveError.GetType().Name)
                + Directory.GetFiles(cache).Length;
        };
        const string anew = "7 5 1 False 1",
            on = "7 5 0 True 1";
        var one = new SavedStart(path, 3);
        Same(run(one, module), anew, "the first start");
        Same(run(one, module) + stores, on + "1", "the second");
        // What uses the instance can refuse a state, and the start begins anew.
        string looks = "";
        var asks = new SavedStart(path + "-asks", 3);
        for (int i = 0; i < 3; i++)
        {
            int time = i;
            asks.Start(
                module,
                null,
                () => new Store(),
                x => looks += "first ",
                x =>
                {
                    looks += "again ";
                    if (time == 1)
                        throw new WasmTrap(TrapKind.Unlinkable, "of another game");
                }
            );
            looks += asks.WasRestored + " ";
        }
        Same(looks, "first False again first False again True ", "a state that its user refuses");
        foreach (string left in Directory.GetFiles(cache, "plugin-asks*"))
            File.Delete(left);
        Same(run(new SavedStart(path, 3), new Module(State().Bytes())), on, "after the game was closed");
        byte[] good = File.ReadAllBytes(Directory.GetFiles(cache)[0]);
        Same(run(new SavedStart(path, 4), module) + run(new SavedStart(path, 4), module), anew + on, "a newer version");
        Same(run(one, module), anew, "an older version");
        byte[] changed = State().Bytes();
        for (int i = 0; i < changed.Length - 2; i++)
            if (changed[i] == 0x41 && changed[i + 1] == 0xCD)
                changed[i + 1]++;
        var other = new Module(changed);
        Same(run(one, other) + run(one, other), anew + on, "a changed module");
        Same(run(one, module) + stores, anew + "2", "and back: another store after the wrong file");

        // Whatever stands in the two places.
        string first = path + ".0",
            second = path + ".1";
        Action<byte[], byte[]> put = (a, b) =>
        {
            foreach (var (to, bytes) in new[] { (first, a), (second, b) })
                if (bytes == null)
                    File.Delete(to);
                else
                    File.WriteAllBytes(to, bytes);
        };
        for (int length = 0; length < good.Length; length++)
        {
            byte[] cut = new byte[length],
                full = new byte[good.Length],
                flipped = (byte[])good.Clone();
            Array.Copy(good, cut, length);
            Array.Copy(good, full, length);
            flipped[length] ^= 1;
            foreach (byte[] bad in new[] { cut, full, flipped })
            {
                if (bad == full && good[good.Length - 1] == 0 && length == good.Length - 1)
                    continue; // the same file
                put(bad, null);
                string got = run(one, module);
                if (got != anew)
                    Same(got, anew, "a file that is wrong from byte " + length + " on");
            }
        }
        put(new byte[good.Length], good);
        Same(run(one, module).Substring(0, 11), on.Substring(0, 11), "a wrong one and a good one");
        put(good, new byte[3]);
        Same(run(one, module).Substring(0, 11), on.Substring(0, 11), "a good one and a wrong one");
        put(null, null);
        Same(run(one, module), anew, "files that are gone");

        // Somebody changes the file and knows the sum: it goes on, or begins anew, and never more than that.
        var random = new Random(5);
        int went = 0;
        for (int i = 0; i < rounds / 10; i++)
        {
            byte[] bad = (byte[])good.Clone();
            for (int k = random.Next(4); k >= 0; k--)
                bad[random.Next(bad.Length - 8)] = (byte)random.Next(256);
            BitConverter.GetBytes(Reader_Sum(bad)).CopyTo(bad, bad.Length - 4);
            put(bad, null);
            string end = End(() =>
            {
                if (go(one, module).Memory.Pages > 16)
                    throw new Exception("too much memory");
            });
            if (one.WasRestored)
                went++;
            if (end != "")
                Check(false, "a changed state with the right sum: " + end);
        }
        Check(went > 0 && went < rounds / 10, "some go on and some do not: " + went);

        // What fails.
        put(null, null);
        Same(
            End(() => one.Start(module, null, () => new Store(), x => throw new FormatException()))
                + Directory.GetFiles(cache).Length,
            "FormatException0",
            "an exception of the first part"
        );
        Same(
            End(() => one.Start(module, null, () => new Store(), x => x.Call("call", 0)))
                + Directory.GetFiles(cache).Length,
            "Trap0",
            "a trap in the first part"
        );
        Same(
            run(new SavedStart(Path.Combine(cache, "none", "plugin"), 1), module),
            "7 5 1 False DirectoryNotFoundException0",
            "a folder that is not there"
        );
        var outside = new Module(
            new Build().Type("", "i").Add(4, 0x70, 1, 1, 9).Function(0, null, 0x41, 7).Export("t", 1, 0).Bytes()
        );
        byte[] puts = new Build()
            .Type("", "i")
            .Add(9, 3, 0, 1, 0)
            .Add(2, "e", "t", 1, 0x70, 0, 1)
            .Function(0, null, 0x41, 7)
            .Function(0, null, 0x41, 0, 0xD2, 0, 0x26, 0, 0x41, 1)
            .Export("put", 0, 1)
            .Bytes();
        Instance refers = one.Start(
            outside,
            null,
            () => new Store(),
            x => new Instance(new Module(puts), new Imports().Add("e", "t", x.Export("t")), x.Store).Call("put")
        );
        Same(
            one.SaveError?.GetType().Name + ((Table)refers.Export("t"))[0].Call(),
            "InvalidOperationException7",
            "a state that cannot be saved"
        );
        Same(End(() => new SavedStart(null, 1)), "ArgumentNullException", "no path");
        Prepared(Path.Combine(cache, "ahead"), module);
    }

    // What is ready goes to the start that it was made for, and to no other.
    static void Prepared(string path, Module module)
    {
        var mine = new Imports();
        Func<Store> store = () => new Store();
        Func<SavedStart> ready = () =>
        {
            var s = new SavedStart(path, 1);
            s.Preload(module, mine, store);
            return s;
        };
        ready().Start(module, mine, store, x => x.Call("count"));
        SavedStart one = ready();
        Instance goes = one.Restore(module, mine, () => throw new InvalidOperationException("it was ready"));
        Same((goes != null) + " " + one.WasRestored, "True True", "what was ready");
        Same((one.Restore(module, mine, store) == goes) + "", "False", "it is for one start");
        // The file is of the first module, so another one finds nothing there.
        var other = new Module(new Build().Type("", "i").Function(0, null, 0x41, 3).Export("other", 0, 0).Bytes());
        one = ready();
        Same(
            (one.Restore(other, mine, store) == null) + " " + one.WasRestored,
            "True False",
            "ready for another module"
        );
        Same(ready().Start(other, mine, store, x => { }).Call("other") + "", "3", "the other module starts");
        ready().Start(module, mine, store, x => x.Call("count"));
        // Other imports: they, and not those of before, are what the module gets.
        var asks = new Module(
            new Build().Type("", "i").Add(2, "a", "f", 0, 0).Function(0, null, 0x10, 0).Export("g", 0, 1).Bytes()
        );
        Imports before = new Imports().Add("a", "f", ":i", c => 1),
            after = new Imports().Add("a", "f", ":i", c => 2);
        var s2 = new SavedStart(path + "-asks", 1);
        s2.Start(asks, before, store, x => { });
        s2.Preload(asks, before, store);
        Same(s2.Restore(asks, after, store).Call("g") + " " + s2.WasRestored, "2 True", "ready with other imports");
        s2.Preload(asks, before, store);
        s2.Preload(asks, after, store);
        Same(s2.Restore(asks, after, store).Call("g") + "", "2", "ready twice, and the last one counts");
        // Refused: the start begins anew, once.
        s2.Preload(asks, after, store);
        int looks = 0;
        Instance no = s2.Restore(asks, after, store, x =>
        {
            looks++;
            throw new WasmTrap(TrapKind.Unlinkable, "of another game");
        });
        Same((no == null) + " " + looks + " " + s2.WasRestored, "True 1 False", "ready, and refused");
    }
#endif

    // As Reader.Sum of the core, over all but the last four bytes.
    static int Reader_Sum(byte[] b)
    {
        int h = b.Length - 4;
        for (int i = 0; i < b.Length - 4; i++)
            h = (h ^ b[i]) * 0x01000193;
        return h;
    }

#if !WASM_NO_WASI && !WASM_NO_SNAPSHOTS
    // ---- QuickJS

    static double Eval(Instance js, string s)
    {
        byte[] u = Encoding.UTF8.GetBytes(s + "\0");
        int m = (int)js.Call("wasm_malloc", u.Length);
        js.Memory.Write(m, u);
        return Bits.Double(js.Call("qjs_get_float64", js.Call("qjs_eval", m, u.Length - 1, m + u.Length - 1, 0)));
    }

    static void QuickJs()
    {
        var w = Stopwatch.StartNew();
        var module = new Module(Bytes("quickjs.wasm"));
        double read = w.Elapsed.TotalMilliseconds;
        w.Restart();
        var unchecked_ = new Module(Bytes("quickjs.wasm"), false);
        double fast = w.Elapsed.TotalMilliseconds;
        w.Restart();
        var wasi = new Wasi();
        Func<Imports> imports = () => new Imports { MissingFunctionsTrap = true };
        var one = new Instance(module, wasi.AddTo(imports(), module));
        one.Call("_initialize");
        one.Call("qjs_init");
        double start = w.Elapsed.TotalMilliseconds;
        Eval(one, "var counter = 40, words = ['a', 'b'], f = n => n < 2 ? n : f(n - 1) + f(n - 2); 0");
        Eval(one, "f(10)");
        w.Restart();
        byte[] state = one.Save();
        double save = w.Elapsed.TotalMilliseconds;
        w.Restart();
        var two = Instance.FromState(state, module, wasi.AddTo(imports(), module), null);
        double again = w.Elapsed.TotalMilliseconds;
        w.Restart();
        double first = Eval(two, "f(12) + ++counter + words.length");
        double call = w.Elapsed.TotalMilliseconds;
        Same(
            first + " " + Eval(one, "++counter") + " " + Eval(two, "++counter"),
            "187 41 42",
            "QuickJS from a snapshot"
        );
#if !WASM_NO_SAVED_START
        // The game's own library belongs to the first start. So does the seed of Math.random: each start draws the same numbers, until the game gives another function.
        var library = new SavedStart(Path.Combine(folder, "quickjs-" + Guid.NewGuid().ToString("N")), 1);
        int loaded = 0;
        Func<Instance> game = () =>
            library.Start(
                module,
                wasi.AddTo(imports(), module),
                () => new Store(),
                x =>
                {
                    loaded++;
                    x.Call("_initialize");
                    x.Call("qjs_init");
                    Eval(x, "class Hero { constructor() { this.gold = 5; } } var heroes = [new Hero(), new Hero()]; 0");
                }
            );
        Instance day1 = game(),
            day2 = game(),
            day3 = game();
        Same(
            Eval(day1, "heroes.length + heroes[1].gold + new Hero().gold")
                + " "
                + Eval(day2, "heroes.length + heroes[1].gold + new Hero().gold")
                + " "
                + loaded
                + library.WasRestored,
            "12 12 1True",
            "QuickJS with a library from a saved start"
        );
        Check(
            Eval(day2, "Math.random()") == Eval(day3, "Math.random()"),
            "two starts from one state draw the same random numbers"
        );
#endif
        // Translated ahead of time, in slices.
        var ready = Instance.FromState(state, module, wasi.AddTo(imports(), module), null);
        int slices = 1;
        w.Restart();
        while (!ready.WarmUp(0.3))
            slices++;
        double prepared = w.Elapsed.TotalMilliseconds;
        w.Restart();
        double afterwards = Eval(ready, "f(12) + ++counter + words.length");
        Check(
            afterwards == 187 && slices > 3 && ready.WarmUp(),
            "QuickJS after Prepare: " + afterwards + ", " + slices + " slices"
        );
        Console.WriteLine(
            "all functions translated in "
                + prepared.ToString("F1")
                + " ms, then the first script "
                + w.Elapsed.TotalMilliseconds.ToString("F1")
                + " ms, "
                + ready.Store.BytesUsed / 1024
                + " KB counted, without "
                + two.Store.BytesUsed / 1024
        );
        // What it takes after a large event, and how that comes back.
        Func<Instance, string> takes = i => (i.Memory.BytesHeld / 1024) + " of " + (i.Memory.Size / 1024) + " KB";
        var large = Instance.FromState(state, module, wasi.AddTo(imports(), module), null);
        string atStart = takes(large);
        Eval(
            large,
            "var big = []; for (let i = 0; i < 100000; i++) big.push({ id: i, name: 'item ' + i }); big.length"
        );
        string atMost = takes(large);
        Eval(large, "big = null; 0");
        large.Call("qjs_run_gc");
        string freed = takes(large);
        large.Restore(state);
        Console.WriteLine(
            "memory: started "
                + atStart
                + ", with 100,000 objects "
                + atMost
                + ", freed "
                + freed
                + ", after Restore "
                + takes(large)
        );
        Check(large.Memory.Size == one.Memory.Size && Eval(large, "counter") == 40, "a state after a large event");
        LetGo(module, state);
#if !WASM_NO_PAUSE
        Frames(module, state);
#endif
        Console.WriteLine(
            "read "
                + read.ToString("F1")
                + " ms (without validator "
                + fast.ToString("F1")
                + "), start "
                + start.ToString("F1")
                + ", save "
                + save.ToString("F1")
                + " ("
                + state.Length
                + " bytes), start from it "
                + again.ToString("F1")
                + ", first script "
                + call.ToString("F1")
                + " ms"
        );
    }

    // What a game drops is gone: nothing in the core or in the module remembers an instance. Each of these holds 400 KB and more.
    static void LetGo(Module module, byte[] state)
    {
        var w = Stopwatch.StartNew();
        long after100 = 0,
            after = 0;
        int rounds = Program.rounds < 20000 ? 200 : 1000;
        for (int i = 0; i < rounds; i++)
        {
            OneOfMany(module, state, i);
            if (i == 99)
                after100 = GC.GetTotalMemory(true);
        }
        after = GC.GetTotalMemory(true);
        Console.WriteLine(
            rounds
                + " instances of QuickJS opened and dropped: "
                + after100 / 1024
                + " KB after 100, "
                + after / 1024
                + " KB after all, "
                + w.ElapsedMilliseconds
                + " ms"
        );
        Check(after - after100 < 8 << 20, "instances that were dropped: " + (after - after100) / 1024 + " KB more");
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void OneOfMany(Module module, byte[] state, int i)
    {
        // The function of the game holds the instance, and the instance the function.
        Instance js = null;
        var imports = new Imports { MissingFunctionsTrap = true };
        js = Instance.FromState(
            state,
            module,
            new Wasi { Write = (stream, bytes) => js.Memory.Read(0, 1) }.AddTo(imports, module),
            new Store(new Limits { Fuel = i % 4 == 1 ? 20000 : 1L << 40 })
        );
        // Some end in the middle of their work: out of fuel, or paused and never finished.
        if (i % 4 == 1)
            End(() => Eval(js, "f(20)"));
#if !WASM_NO_PAUSE
        else if (i % 4 == 2)
            js.Begin("qjs_run_gc").Run(100);
#endif
        else
            Eval(js, "f(5)");
    }

#if !WASM_NO_PAUSE
    // Scripts that take many frames, and C# functions whose result comes in a later one. For the script both are plain calls.
    static void Frames(Module module, byte[] state)
    {
        Pending later = null;
        double asked = 0;
        Instance js = null;
        var imports = new Imports { MissingFunctionsTrap = true }.Add("env", "host_call", null, c =>
        {
            asked = Bits.Double(js.Call("qjs_get_float64", c.Memory.ReadInt(c.Int(4))));
            later = c.Later();
            return 0;
        });
        new Wasi().AddTo(imports, module);
        js = Instance.FromState(state, module, imports, null);
        Func<string, int> put = s =>
        {
            byte[] u = Encoding.UTF8.GetBytes(s + "\0");
            int at = (int)js.Call("wasm_malloc", u.Length);
            js.Memory.Write(at, u);
            return at;
        };
        int name = put("ask");
        js.Call("qjs_set_prop_string", js.Call("qjs_get_global"), name, js.Call("qjs_new_host_function", name, 3, 0));
        Func<string, Execution> begin = s => js.Begin("qjs_eval", put(s), s.Length, put("a.js"), 0);
        Func<Execution, double> number = e => Bits.Double(js.Call("qjs_get_float64", e.Result));

        // The same script in one go and in frames, with a script of another instance between two of them: in the same one it could come in the middle of malloc.
        Instance beside = Instance.FromState(state, module, imports, null);
        const string work =
            "var l = []; for (let i = 0; i < 20000; i++) l.push((i * 7919) % 10007); l.sort((a, b) => a - b); l.map(x => x * 2).filter(x => x % 3 == 0).reduce((a, b) => a + b, 0) + JSON.stringify(l).length";
        double want = number(Done(begin(work), 1000000000));
        Execution x = begin("{" + work.Replace("var l", "let l") + "}");
        int frames = 0;
        double longest = 0,
            others = 0;
        for (; ; )
        {
            var w = Stopwatch.StartNew();
            bool done = x.RunFor(2);
            longest = Math.Max(longest, w.Elapsed.TotalMilliseconds);
            if (done)
                break;
            frames++;
            others += Eval(beside, "counter + " + frames);
        }
        Check(
            number(x) == want && want > 0 && frames > 2 && others == frames * 40.0 + frames * (frames + 1.0) / 2,
            "a script in " + frames + " frames: " + number(x) + ", want " + want + ", others " + others
        );
        // Small steps stop in many more places.
        x = begin("{" + work.Replace("var l", "let l").Replace("20000", "300") + "}");
        int stops = 1;
        while (!x.Run(50))
            stops++;
        Same(
            number(x) + " " + (stops > 1000),
            number(Done(begin("{" + work.Replace("var l", "let l").Replace("20000", "300") + "}"), 1000000000))
                + " True",
            "a script in " + stops + " runs"
        );

        x = begin(
            "function twice(n) { try { return ask(n) + ask(n + 1) } catch (e) { return -1 } } [10, 20].map(twice).join(' ') == '42 82' ? counter : 0"
        );
        int asks = 0;
        while (!x.Run(1000))
        {
            if (!x.IsWaiting)
                continue;
            asks++;
            // While the script waits, the game can run others and make the result with functions of the same instance.
            Check(Eval(js, "counter") == 40, "a script while another one waits");
            later.Done(js.Call("qjs_new_number", Bits.Of(asked * 2)));
        }
        Check(asks == 4 && number(x) == 40, "a script that asked " + asks + " times: " + number(x));
        x = begin("for (;;) ;");
        for (int i = 0; i < 100; i++)
            x.Run(10000);
        string busy = "";
        try
        {
            Eval(js, "counter");
        }
        catch (InvalidOperationException e)
        {
            busy = e.Message;
        }
        Check(!x.IsDone && busy.StartsWith("a paused call stands in the middle"), "a script without end: " + busy);
        x.Stop();
        js.Restore(state);
        Check(Eval(js, "counter") == 40, "after it was given up");
        Console.WriteLine("a script in " + frames + " frames of 2 ms, the longest took " + longest.ToString("F1"));
    }

    static Execution Done(Execution x, long steps)
    {
        while (!x.Run(steps)) { }
        return x;
    }
#endif

    // ---- Lua

    sealed class LongJump : Exception { }

    // Lua 5.4 as Emscripten builds it: an error in Lua jumps back to the last pcall, and the module needs C# for that. invoke_vii calls a function of its table and catches, _emscripten_throw_longjmp throws.
    // So each pcall inside of a pcall is C# and the module calling each other once more: Limits.Nesting.
    static void Lua()
    {
        var module = new Module(Bytes("lua.wasm"));
        Instance lua = null;
        var imports = new Imports { MissingFunctionsTrap = true };
        imports
            .Add("env", "_emscripten_throw_longjmp", null, c => throw new LongJump())
            .Add("env", "invoke_vii", null, c =>
            {
                long stack = lua.Call("stackSave");
                try
                {
                    ((Table)lua.Export("__indirect_function_table"))[c.Int(0)].Call(c.Int(1), c.Int(2));
                }
                catch (LongJump)
                {
                    lua.Call("stackRestore", stack);
                    lua.Call("setThrew", 1, 0);
                }
                return 0;
            });
        new Wasi().AddTo(imports, module);
        foreach (string name in module.ImportNames)
            if (name == "emscripten_date_now")
                imports.Add("env", name, null, c => Bits.Of(0.0));
        lua = new Instance(module, imports);
        lua.Call("__wasm_call_ctors");
        long state = lua.Call("luaL_newstate");
        lua.Call("luaL_openlibs", state);
        Func<string, string> run = code =>
        {
            byte[] b = Encoding.UTF8.GetBytes(code + "\0");
            int at = (int)lua.Call("malloc", b.Length);
            lua.Memory.Write(at, b);
            if (lua.Call("luaL_loadstring", state, at) == 0)
                lua.Call("lua_pcallk", state, 0, 1, 0, 0, 0);
            long text = lua.Call("lua_tolstring", state, -1, 0);
            int length = 0;
            while (lua.Memory[(int)text + length] != 0)
                length++;
            string r = lua.Memory.Text((int)text, length);
            lua.Call("lua_settop", state, 0);
            lua.Call("free", at);
            return r;
        };
        Same(
            run(
                "local t = {} for i = 1, 100 do t[i] = i * i end return #t .. ' ' .. t[10] .. ' ' .. string.format('%5.2f', 2 ^ 0.5)"
            ),
            "100 100  1.41",
            "Lua"
        );
        Same(
            run("local ok, e = pcall(function() error('own') end) return tostring(ok) .. ' ' .. e"),
            "false [string \"local ok, e = pcall(function() error('own') e...\"]:1: own",
            "an error that Lua catches"
        );
        Same(
            run("return nothing.at"),
            "[string \"return nothing.at\"]:1: attempt to index a nil value (global 'nothing')",
            "one that it does not"
        );
        Same(
            run(
                "local co = coroutine.wrap(function() for i = 1, 3 do coroutine.yield(i) end end) return co() + co() + co()"
            ),
            "6",
            "a coroutine"
        );
        Same(
            run(
                "local function deep(n) if n == 0 then return 0 end local ok, v = pcall(deep, n - 1) return ok and v + 1 or v end return deep(150)"
            ),
            "150",
            "150 pcalls inside each other"
        );
        string more = run(
            "local function deep(n) if n == 0 then return 0 end local ok, v = pcall(deep, n - 1) return ok and type(v) == 'number' and v + 1 or v end return deep(300)"
        );
        Check(more.Contains("overflow"), "Lua itself allows 200: " + more);
    }
#endif
}
