// The parts that came after the first attacks: joined modules, Link, memory in pieces with several memories and pages of one byte, files for WASI.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using PocketWasm;
using static Build;

static class New
{
    static Module system;

    // plugins/files/files.wasm, or the file that FILES_WASM names.
    public static Module FileSystem([System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        return system = system
            ?? new Module(
                File.ReadAllBytes(
                    System.Environment.GetEnvironmentVariable("FILES_WASM")
                        ?? Path.Combine(Path.GetDirectoryName(here), "../../plugins/files/files.wasm")
                )
            );
    }

    static readonly byte[] none = null;

    public static void All(Tests t)
    {
#if !WASM_NO_JOIN && !WASM_NO_PAUSE
        Joining(t);
        Many(t);
        Own(t);
#endif
        Missing(t);
#if WASM_ATOMICS && !WASM_NO_PAUSE
        Waits(t);
#endif
#if WASM_PROPOSALS
        NoImports(t);
#endif
        Linking(t);
        Lengths(t);
        Preparing(t);
#if !WASM_NO_MEMORIES
        Model(t);
#endif
#if !WASM_NO_SERVICES
        Programs_(t);
        Files_(t);
#endif
    }

    // Without the validator a function shows what is wrong with it at its first call.
#if WASM_NO_VALIDATOR
    const bool NotChecked = true;
#else
    const bool NotChecked = false;
#endif

    // A module that needs a part which a build does not have is refused, with the name of the define, whatever else that build lacks. If the module only did something else, nobody would know why.
    static void Missing(Tests t)
    {
        Action<string, string, Build> refuses = (name, define, module) =>
        {
            string got;
            try
            {
                var one = new Instance(new Module(module.Bytes()), null, new Store());
                got = one.Memory == null ? "it runs" : "it runs, and the first memory begins with " + one.Memory[0];
            }
            catch (WasmTrap e)
            {
                got = e.Kind + " " + e.Message;
            }
            t.Same(
                name + " with " + define + (NotChecked ? " and no validator" : ""),
                got,
                "Malformed the module needs a part that " + define + " took out of this build"
            );
        };
#if WASM_NO_MEMORIES
        refuses(
            "data for a second memory",
            "WASM_NO_MEMORIES",
            new Build().Add(5, 0, 1).Add(5, 0, 1).Add(11, 2, 1, 0x41, 0, 0x0B, 1, 120)
        );
#endif
#if WASM_NO_GC
        refuses(
            "extern.convert_any in a constant",
            "WASM_NO_GC",
            new Build().Add(6, 0x6F, 0, 0x41, 5, 0xFB, 0x1C, 0xFB, 0x1B, 0x0B)
        );
        refuses("ref.i31 in a constant", "WASM_NO_GC", new Build().Add(6, 0x6C, 0, 0x41, 5, 0xFB, 0x1C, 0x0B));
#endif
#if WASM_NO_SIMD
        refuses("a vector in a constant", "WASM_NO_SIMD", new Build().Add(6, 0x7B, 0, 0xFD, 12, new byte[16], 0x0B));
#endif
    }

#if !WASM_NO_JOIN && !WASM_NO_PAUSE
    // ---- Joiner.cs

    // call(i): function i of the table, () -> i32. join and leave are those of the core.
    static Module Caller()
    {
        return new Module(
            new Build()
                .Type("ii", "i")
                .Type("i", "")
                .Type("", "i")
                .Type("i", "i")
                .Add(2, "wasm", "join", 0, 0)
                .Add(2, "wasm", "leave", 0, 3)
                .Add(4, Func, 0, 20)
                .Add(5, 0, 2)
                .Function(3, none, 0x20, 0, 0x11, 2, 0)
                .Function(2, none, 0x41, 11)
                .Function(2, none, 0x41, 22)
                .Function(2, none, 0x41, 33)
                // often(n): joins the module at 1000 with the length n and lets go of it, for ever.
                .Function(1, none, 0x03, 0x40, 0x41, S(1000), 0x20, 0, 0x10, 0, 0x10, 1, 0x1A, 0x0C, 0, 0x0B)
                .Function(0, none, 0x20, 0, 0x20, 1, 0x10, 0)
                .Function(1, none, 0x20, 0, 0x10, 1, 0x1A)
                .Export("join", 0, 7)
                .Export("leave", 0, 8)
                .Export("call", 0, 2)
                .Export("a", 0, 3)
                .Export("b", 0, 4)
                .Export("c", 0, 5)
                .Export("often", 0, 6)
                .Export("t", 1, 0)
                .Export("m", 2, 0)
                .Bytes()
        );
    }

    // A module whose function stands at a place of the table, counts n down and gives a number.
    static byte[] Counts(int place, int n, int gives)
    {
        return new Build()
            .Type("", "i")
            .Add(2, "env", "table", 1, Func, 0, 1)
            .Function(
                0,
                new byte[] { 1, 1, I32 },
                0x41,
                S(n),
                0x21,
                0,
                0x03,
                0x40,
                0x20,
                0,
                0x41,
                1,
                0x6B,
                0x22,
                0,
                0x0D,
                0,
                0x0B,
                0x41,
                S(gives)
            )
            .Add(9, 0, 0x41, S(place), 0x0B, 1, 0)
            .Bytes();
    }

    static void Joining(Tests t)
    {
        Module module = Caller();
        Func<Instance, byte[], long> join = (to, m) =>
        {
            to.Memory.Write(1000, m);
            return to.Call("join", 1000, m.Length);
        };

        // One joiner for the modules of two stores. In the first one a joined function is paused while its module is to go.
        var joiner = new Joiner();
        Instance one = new Instance(module, joiner.AddTo(new Imports()), new Store()),
            two = new Instance(module, joiner.AddTo(new Imports()), new Store());
        string got = Misbehave.End(() =>
        {
            long id = join(one, Counts(1, 1000, 5));
            one.Store.AnyOrder = true;
            Execution x = one.Begin("call", 1);
            x.Run(50);
            one.Call("leave", id);
            long before = two.Store.BytesUsed;
            join(two, Counts(1, 10, 6));
            string b = two.Call("a") + " " + two.Call("b") + " " + two.Call("c") + " " + two.Call("call", 1);
            while (!x.Run(100)) { }
            if (b + " " + x.Result != "11 22 33 6 5")
                throw new Exception(b + " " + x.Result);
        });
        t.Same("one joiner for two stores", got, "returned");

        // A module that joins and lets go for ever takes no more memory than its limit, and what counts comes back.
        var limits = new Limits { Bytes = 4 << 20, Fuel = 200000000 };
        one = new Instance(module, new Joiner().AddTo(new Imports()), new Store(limits));
        byte[] small = Counts(1, 10, 6);
        one.Memory.Write(1000, small);
        join(one, small);
        one.Call("leave", 1);
        long used = one.Store.BytesUsed;
        string end = "";
        var w = Stopwatch.StartNew();
        long kept = Misbehave.Kept(
            () =>
            {
                end = Misbehave.End(() => one.Call("often", small.Length));
                return one;
            },
            out _
        );
        t.Note(
            "  joined and let go for "
                + w.ElapsedMilliseconds
                + " ms: "
                + end
                + ", counts "
                + (one.Store.BytesUsed - used)
                + " bytes more, keeps "
                + (kept >> 10)
                + " KB more"
        );
        t.Check(
            "a module that joins for ever",
            end == "Limit" && one.Store.BytesUsed - used < 2000 && kept < 1 << 20 && w.ElapsedMilliseconds < 10000,
            end + ", counts " + (one.Store.BytesUsed - used) + ", keeps " + kept + ", " + w.ElapsedMilliseconds + " ms"
        );
    }

    // What a joined module has of its own comes back when it goes. The types stay, for many modules have the same ones, and they count, or the memory of the game would grow without a limit.
    static void Own(Tests t)
    {
        var parts = new Dictionary<string, Func<int, byte[]>>
        {
            { "a memory", i => new Build().Type("", "").Function(0, none).Add(5, 0, 10).Bytes() },
            { "a table", i => new Build().Type("", "").Function(0, none).Add(4, Func, 0, S(5000)).Bytes() },
            {
                "globals",
                i =>
                {
                    var b = new Build();
                    for (int k = 0; k < 500; k++)
                        b.Add(6, I32, 0, 0x41, 1, 0x0B);
                    return b.Bytes();
                }
            },
            {
                "types",
                i =>
                {
                    var b = new Build();
                    for (int k = 0; k < 20; k++)
                    {
                        byte[] p = new byte[20];
                        for (int x = 0; x < 20; x++)
                            p[x] = (i * 20 + k >> x & 1) != 0 ? I32 : I64;
                        b.Add(1, 0x60, 20, p, 0);
                    }
                    return b.Bytes();
                }
            },
            // An import that is not there: it is refused, and what it brought must not stay without being counted.
            {
                "types, refused",
                i =>
                {
                    var b = new Build();
                    for (int k = 0; k < 20; k++)
                    {
                        byte[] p = new byte[20];
                        for (int x = 0; x < 20; x++)
                            p[x] = (i * 20 + k >> x & 1) != 0 ? I32 : I64;
                        b.Add(1, 0x60, 20, p, 0);
                    }
                    return b.Add(2, "no", "thing", 0, 0).Bytes();
                }
            },
#if !WASM_NO_EXCEPTIONS
            { "tags", i => new Build().Type("i", "").Add(13, 0, 0).Bytes() },
#endif
            {
                "data",
                i =>
                {
                    var data = new byte[3000];
                    return new Build().Add(11, 1, U(3000), data).Bytes();
                }
            },
        };
        foreach (var part in parts)
        {
            var one = new Instance(
                Caller(),
                new Joiner().AddTo(new Imports()),
                new Store(new Limits { Bytes = 200 << 20 })
            );
            long before = one.Store.BytesUsed,
                stays = 0;
            int done = 0;
            string end = "";
            long kept = Misbehave.Kept(
                () =>
                {
                    end = Misbehave.End(() =>
                    {
                        for (; done < 300; done++)
                        {
                            byte[] m = part.Value(done);
                            one.Memory.Write(1000, m);
                            long id = one.Call("join", 1000, m.Length);
                            if (id > 0)
                                one.Call("leave", id);
                            else if (part.Key != "types, refused")
                                throw new Exception("refused");
                        }
                    });
                    return one;
                },
                out _
            );
            stays = one.Store.BytesUsed - before;
            t.Note(
                "  joined with "
                    + part.Key
                    + ": "
                    + end
                    + " after "
                    + done
                    + ", counts "
                    + (stays >> 10)
                    + " KB more, keeps "
                    + (kept >> 10)
                    + " KB more"
            );
            t.Check(
                "what a joined module leaves behind: " + part.Key,
                (end == "returned" || end == "Limit")
                    && kept < stays * 2 + (1 << 20)
                    && (part.Key[0] == 't' && part.Key[1] == 'y' || stays < 2000),
                end + " after " + done + ", counts " + stays + ", keeps " + kept
            );
        }
    }

#if WASM_PROPOSALS
    // One type for many imports, and then no import: the type stands for nothing, so nothing asks whether it exists. So the reference interpreter and wasm-tools have it.
    static void NoImports(Tests t)
    {
        byte[] m = new Build().Add(2, "m", "", 0x7E, 0, 5, 0).Bytes();
        string got;
        try
        {
            got = new Module(m).ImportNames.Length + " names";
        }
        catch (WasmTrap e)
        {
            got = e.Kind + " " + e.Message;
        }
        t.Same("a compact group of no imports with an unknown type", got, "0 names");
    }
#endif

#if WASM_ATOMICS && !WASM_NO_PAUSE
    sealed class Waiter
    {
        public Execution One;
        public int At,
            Left;
        public long Until,
            Time;

        // What the wait gives, or -1 while it waits; and the sum of the waits before it.
        public int Gives,
            Sum;
    }

    // Calls that wait in shared memory, and what wakes them, against a model of it: notify wakes those first that have waited longest, time ends a wait, and the calls go on in any order.
    static void Waits(Tests t)
    {
        long now = 1000;
        var store = new Store { Now = () => now };
        // wait(at, expected, time, times) waits as often as times says and gives the sum of 1 + 3 * what each gave. notify(at, count).
        var module = new Module(
            new Build()
                .Type("iili", "i")
                .Type("ii", "i")
                .Add(5, 3, 1, 1)
                .Function(
                    0,
                    new byte[] { 1, 1, I32 },
                    new object[]
                    {
                        0x03,
                        0x40,
                        0x20,
                        4,
                        0x41,
                        1,
                        0x6A,
                        0x20,
                        0,
                        0x20,
                        1,
                        0x20,
                        2,
                        0xFE,
                        1,
                        2,
                        4,
                        0x41,
                        3,
                        0x6C,
                        0x6A,
                        0x21,
                        4,
                        0x20,
                        3,
                        0x41,
                        1,
                        0x6B,
                        0x22,
                        3,
                        0x0D,
                        0,
                        0x0B,
                        0x20,
                        4,
                    }
                )
                .Function(1, null, 0x20, 0, 0x20, 1, 0xFE, 0, 2, 4)
                .Export("wait", 0, 0)
                .Export("notify", 0, 1)
                .Export("m", 2, 0)
                .Bytes()
        );
        // Those that wait are woken in any order.
        store.AnyOrder = true;
        var one = new Instance(module, null, store);
        var memory = (Memory)one.Export("m");
        var random = new Random(5);
        var all = new List<Waiter>();
        string bad = "";
        int woken = 0,
            late = 0,
            done = 0,
            stopped = 0,
            most = 0;
        Action expire = () =>
        {
            foreach (Waiter w in all)
                if (w.Gives < 0 && w.Until <= now)
                {
                    w.Gives = 2;
                    late++;
                }
        };
        for (int step = 0; step < 100000 && bad == ""; step++)
        {
            int what = random.Next(100),
                at = random.Next(3) * 4;
            if (what < 30 && all.Count < 40)
            {
                long time = random.Next(3) == 0 ? -1 - random.Next(5) : 1 + random.Next(300);
                int times = 1 + random.Next(3);
                Execution x = one.Begin("wait", at, 0, time, times);
                if (x.Run(1000) || !x.IsWaiting)
                    bad = "a call that should wait does not";
                all.Add(
                    new Waiter
                    {
                        One = x,
                        At = at,
                        Left = times,
                        Time = time,
                        Until = time < 0 ? long.MaxValue : now + time,
                        Gives = -1,
                    }
                );
                most = Math.Max(most, all.Count);
            }
            else if (what < 55)
            {
                int count = random.Next(5) - 1,
                    want = 0;
                expire();
                foreach (Waiter w in all)
                    if (w.Gives < 0 && w.At == at && (count < 0 || want < count))
                    {
                        w.Gives = 0;
                        want++;
                    }
                long got = random.Next(2) == 0 ? one.Call("notify", at, count) : store.Notify(memory, at + 4, count);
                woken += want;
                if (got != want)
                    bad = "notify of " + count + " woke " + got + ", want " + want;
            }
            else if (what < 65)
                now += random.Next(120);
            else if (what < 68 && all.Count > 0)
            {
                int k = random.Next(all.Count);
                all[k].One.Stop();
                stopped++;
                all.RemoveAt(k);
            }
            else if (all.Count > 0)
            {
                int k = random.Next(all.Count);
                Waiter w = all[k];
                expire();
                bool ended = w.One.Run(1000);
                if (w.Gives < 0)
                {
                    if (ended)
                        bad = "a call went on that had to stand still";
                }
                else
                {
                    w.Sum += 1 + 3 * w.Gives;
                    if (--w.Left == 0)
                    {
                        if (!ended || w.One.Result != w.Sum)
                            bad = "a call gives " + (ended ? w.One.Result + "" : "nothing") + ", want " + w.Sum;
                        all.RemoveAt(k);
                        done++;
                    }
                    else
                    {
                        // It waits again, behind all others.
                        all.RemoveAt(k);
                        all.Add(w);
                        w.Gives = -1;
                        w.Until = w.Time < 0 ? long.MaxValue : now + w.Time;
                        if (ended || !w.One.IsWaiting)
                            bad = "a call that should wait again does not";
                    }
                }
            }
        }
        t.Same("waiting and waking against a model", bad, "");
        t.Note(
            "  "
                + done
                + " calls came to their end, "
                + woken
                + " waits were woken, "
                + late
                + " ran out of time, "
                + stopped
                + " calls were stopped, up to "
                + most
                + " waited at once"
        );
    }
#endif

    // Modules that come and go at random, some of them damaged, while calls into them are paused. A list says what each place of the table answers.
    static void Many(Tests t)
    {
        var random = new Random(5);
        string bad = "";
        int joined = 0,
            left = 0,
            gone = 0,
            held = 0,
            broken = 0;
        var limits = new Limits();
        var one = new Instance(Caller(), new Joiner().AddTo(new Imports()), new Store(limits) { AnyOrder = true });
        Func<byte[], long> join = m =>
        {
            one.Memory.Write(1000, m);
            return one.Call("join", 1000, m.Length);
        };
        // Once each, so that what stays the first time is there: the places of functions, the list of modules.
        var first = new List<long>();
        for (int i = 0; i < 24; i++)
            first.Add(join(Counts(1, 1, 1)));
        foreach (long id in first)
            one.Call("leave", id);
        long before = one.Store.BytesUsed;
        // For each place of the table the module that filled it last, and its number.
        var given = new HashSet<long>();
        var from = new long[20];
        var says = new int[20];
        var live = new Dictionary<long, byte[]>();
        var paused = new Stack<Execution>();
        var ofPaused = new Stack<int>();
        for (int i = 0; i < 30000 && bad == ""; i++)
        {
            switch (random.Next(6))
            {
                case 0:
                case 1:
                    {
                        if (live.Count > 15)
                            break;
                        int place = random.Next(1, 20),
                            gives = random.Next(1 << 20);
                        byte[] m = Counts(place, random.Next(1, 30), gives);
                        bool damaged = random.Next(3) == 0;
                        // Damaged ones change the table too, so what they fill is not known. They go to a store of their own.
                        if (damaged)
                        {
                            for (int k = random.Next(1, 4); k > 0; k--)
                                m[random.Next(8, m.Length)] = (byte)random.Next(random.Next(2) == 0 ? 256 : 32);
                            var other = new Instance(
                                Caller(),
                                new Joiner().AddTo(new Imports()),
                                new Store(new Limits { Fuel = 3000000, Bytes = 1 << 20 })
                            );
                            long number = 0;
                            string end = Misbehave.End(() =>
                            {
                                other.Memory.Write(1000, m);
                                number = other.Call("join", 1000, m.Length);
                            });
                            if (
                                end != "returned"
                                && end != "Limit"
                                && end != "Trap"
                                && !(NotChecked && end == "Engine")
                            )
                                bad = "a damaged module: " + end + " " + Convert.ToBase64String(m);
                            if (end == "returned" && number < 0)
                                broken++;
                            for (int k = 1; k < 20; k++)
                            {
                                end = Misbehave.End(() => other.Call("call", k));
                                if (
                                    end != "returned"
                                    && end != "Limit"
                                    && end != "Trap"
                                    && !(NotChecked && (end == "Malformed" || end == "Invalid" || end == "Engine"))
                                )
                                    bad = "a function of a damaged module: " + end + " " + Convert.ToBase64String(m);
                            }
                            if (other.Call("a") + other.Call("b") + other.Call("c") != 66)
                                bad = "a damaged module changes others: " + Convert.ToBase64String(m);
                            break;
                        }
                        long id = join(m);
                        if (id < 0)
                        {
                            bad = "refused";
                            break;
                        }
                        if (live.ContainsKey(id))
                            bad = "the number " + id + " twice";
                        live[id] = m;
                        from[place] = id;
                        says[place] = gives;
                        given.Add(gives);
                        joined++;
                    }
                    break;
                case 2:
                    {
                        if (live.Count == 0)
                            break;
                        long id = new List<long>(live.Keys)[random.Next(live.Count)];
                        one.Call("leave", id);
                        live.Remove(id);
                        left++;
                        for (int k = 0; k < 20; k++)
                            if (from[k] == id)
                                from[k] = -1;
                        string twice = Misbehave.End(() => one.Call("leave", id));
                        if (twice != "Trap")
                            bad = "leaves twice: " + twice;
                    }
                    break;
                case 3:
                    {
                        int k = random.Next(1, 20);
                        // It may answer for another module of the same type that got the number, and never for something else.
                        long r = 0;
                        string end = Misbehave.End(() => r = one.Call("call", k));
                        if (
                            from[k] > 0
                                ? end != "returned" || r != says[k]
                                : end != "Trap" && !(from[k] == -1 && end == "returned" && given.Contains(r))
                        )
                            bad = "place " + k + ": " + end + " " + r + ", want " + says[k] + ", module " + from[k];
                        if (from[k] == -1)
                            gone++;
                    }
                    break;
                case 4:
                    {
                        int k = random.Next(1, 20);
                        if (from[k] <= 0 || paused.Count > 4)
                            break;
                        // So many steps that it is inside of the function: before that the place of the table counts.
                        Execution x = one.Begin("call", k);
                        if (!x.Run(4 + random.Next(20)))
                        {
                            paused.Push(x);
                            ofPaused.Push(says[k]);
                            held++;
                        }
                        else if (x.Result != says[k])
                            bad = "a call at once: " + x.Result;
                    }
                    break;
                default:
                    if (paused.Count == 0)
                        break;

                    // Its module may be gone by now. It ends as if nothing was.
                    {
                        Execution x = paused.Pop();
                        int want = ofPaused.Pop();
                        if (random.Next(5) == 0)
                        {
                            x.Stop();
                            break;
                        }
                        while (!x.Run(7)) { }
                        if (x.Result != want)
                            bad = "a paused call gives " + x.Result + ", want " + want;
                    }
                    break;
            }
            if (bad != "")
                bad = "step " + i + ", " + bad;
        }
        while (paused.Count > 0)
            paused.Pop().Stop();
        foreach (long id in live.Keys)
            one.Call("leave", id);
        first.Clear();
        first.Add(join(Counts(1, 1, 1)));
        one.Call("leave", first[0]);
        if (bad == "" && one.Store.BytesUsed - before > 20000)
            bad = "counts " + (one.Store.BytesUsed - before) + " bytes more when all are gone";
        t.Same("modules that come and go", bad, "");
        t.Note(
            "  "
                + joined
                + " modules joined and "
                + left
                + " left, "
                + held
                + " calls paused, "
                + gone
                + " calls of functions that were gone; "
                + broken
                + " damaged modules refused; "
                + (one.Store.BytesUsed - before)
                + " bytes more at the end"
        );
    }
#endif

    // A function that needs more registers than there are cannot be translated. The others can.
    static void Preparing(Tests t)
    {
        var many = new List<object>();
        for (int i = 0; i < 6000; i++)
        {
            many.Add(0x41);
            many.Add(0);
        }
        for (int i = 0; i < 6000; i++)
            many.Add(0x1A);
        var one = new Instance(
            new Module(
                new Build().Type().Function(0, none, many.ToArray()).Function(0, none).Export("f", 0, 1).Bytes()
            ),
            null,
            new Store(new Limits { Registers = 2000 })
        );
        string first = Misbehave.End(() => one.WarmUp()),
            second = Misbehave.End(() =>
            {
                if (!one.WarmUp())
                    throw new Exception("not done");
            });
        t.Same("Prepare goes on behind a function that it cannot translate", first + ", " + second, "Limit, returned");
    }

    // ---- Instance.Link

    static void Linking(Tests t)
    {
        byte[] gives2 = new Build().Type("", "i").Function(0, none, 0x41, 2).Export("say", 0, 0).Bytes(),
            gives3 = new Build().Type("", "i").Function(0, none, 0x41, 3).Export("say", 0, 0).Bytes();
        // ask: what the import says. It exports the import again.
        Func<string, Module> asks = from => new Module(
            new Build()
                .Type("", "i")
                .Add(2, from, "say", 0, 0)
                .Function(0, none, 0x10, 0)
                .Export("say", 0, 0)
                .Export("ask", 0, 1)
                .Bytes()
        );
        var store = new Store();
        var game = new Instance(asks("game"), new Imports().Add("game", "say", ":i", c => 1), store);
        var plugin = new Instance(asks("m"), new Imports().Add("m", game), store);
        plugin.Link("m", new Instance(new Module(gives2), null, store));
        t.Same("Link leaves other instances alone", plugin.Call("ask") + " " + game.Call("ask"), "2 1");
        foreach (bool before in new[] { false, true })
        {
            store = new Store();
            plugin = new Instance(
                asks("m"),
                new Imports().Add("m", new Instance(new Module(gives3), null, store)),
                store
            );
            if (before)
                plugin.Call("ask");
            plugin.Link("m", new Instance(new Module(gives2), null, store));
            t.Same(
                "Link in the place of a function of a module" + (before ? ", after a call" : ""),
                plugin.Call("ask") + "",
                "2"
            );
        }
    }

    // ---- operations on vectors, against what vectors.mjs found in V8

    static ulong Clean(int kind, ulong x)
    {
        if (kind == 2)
            return (x & 0x7FFFFFFFFFFFFFFF) > 0x7FF0000000000000 ? 0x7FF8000000000000 : x;
        if (kind == 0)
            return x;
        ulong low = x & 0xFFFFFFFF,
            high = x >> 32;
        return ((high & 0x7FFFFFFF) > 0x7F800000 ? 0x7FC00000 : high) << 32
            | ((low & 0x7FFFFFFF) > 0x7F800000 ? 0x7FC00000 : low);
    }

    public static int Vectors(string file)
    {
        int wrong = 0,
            all = 0;
#if !WASM_NO_SIMD
        string[] lines = File.ReadAllLines(file);
        string[] head = lines[0].Split(' '),
            texts = head[1].Split(',');
        int count = int.Parse(head[0]);
        var halves = new ulong[texts.Length];
        for (int i = 0; i < halves.Length; i++)
            halves[i] = ulong.Parse(texts[i]);
        var a = new long[6];
        var r = new long[2];
        for (int n = 1; n < lines.Length; n++)
        {
            string[] p = lines[n].Split(' ');
            int op = int.Parse(p[0]),
                kind = int.Parse(p[2]);
            all++;
            Function f = new Instance(new Module(Convert.FromBase64String(p[3]))).Function("f");
            ulong s = unchecked((ulong)op * 0x9E3779B97F4A7C15) | 1,
                h = 17;
            Func<ulong> next = () =>
            {
                s ^= s << 13;
                s ^= s >> 7;
                s ^= s << 17;
                return s;
            };
            for (int i = 0; i < count; i++)
            {
                for (int k = 0; k < 6; k++)
                {
                    ulong x = next();
                    a[k] = (long)(x % 3 != 0 ? halves[(int)(x >> 8 & 0xFFFF) % halves.Length] : next());
                }
                f.Call(a, r);
                for (int k = 0; k < 2; k++)
                    h = unchecked((h ^ Clean(kind, (ulong)r[k])) * 0x100000001B3 + 7);
            }
            if (h.ToString() != p[4])
            {
                wrong++;
                Console.WriteLine("DIFFERS operation " + op + " " + p[1]);
            }
        }
#endif
        Console.WriteLine(all + " operations on vectors, " + wrong + " differ");
        return wrong > 0 || all == 0 ? 1 : 0;
    }

    // ---- lengths of 2^31 and more

    static void Lengths(Tests t)
    {
#if !WASM_NO_PIECES
        // The memory has 4 GB, of which nothing is there.
        string bad = "";
        foreach (string what in new[] { "bytes", "text", "read", "write" })
        foreach (uint length in new[] { 1U << 31, (1U << 31) + 5, uint.MaxValue - 65536, uint.MaxValue })
        foreach (int at in new[] { 0, 7 })
        {
            HostFunction f = c =>
            {
                if (what == "bytes")
                    c.Bytes(0);
                else if (what == "text")
                    c.Text(0);
                else if (what == "read")
                    c.Memory.Read(c.Int(0), c.Int(1));
                else
                    c.Memory.Write(c.Int(1), new byte[70000]);
                return 0;
            };
            var module = new Module(
                new Build()
                    .Type("ii")
                    .Type()
                    .Add(2, "e", "h", 0, 0)
                    .Add(5, 0, U(65536))
                    .Function(1, none, 0x41, at, 0x41, S((int)length), 0x10, 0)
                    .Export("f", 0, 1)
                    .Bytes()
            );
            string end = Misbehave.End(() =>
                new Instance(
                    module,
                    new Imports().Add("e", "h", "ii:", f),
                    new Store(new Limits { Bytes = 1L << 33 })
                ).Call("f")
            );
            if (end != "Trap" && end != "Limit" && end != "returned")
                bad += what + " " + length + ": " + end + "; ";
        }
        t.Same("a length above 2^31 in a memory of 4 GB", bad.Length > 300 ? bad.Substring(0, 300) : bad, "");
#endif
    }

#if !WASM_NO_MEMORIES
    // ---- memories against arrays of bytes

    static void Model(Tests t)
    {
        // Memory 0 has pages of 64 KB, 1 the same with addresses of 64 bits, 2 pages of one byte. For each one: load and store of each width, fill, discard, grow, size; and copies between each two.
        var b = new Build()
            .Type("i", "l")
            .Type("il")
            .Type("iii")
            .Type("ii")
            .Type("i", "i")
            .Add(5, 1, 3, 8)
            .Add(5, 5, 3, 8)
            .Add(5, 9, U(150001), U(300000), 0)
            .Add(12, 1)
            .Add(11, 1, U(200), Repeat(20, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10));
        int n = 0;
        Action<string, int, object[]> f = (name, type, code) =>
        {
            b.Function(type, none, code).Export(name, 0, n++);
        };
        int[] sizes = { 1, 2, 4, 8 };
        int[] loads =  { 0x31, 0x33, 0x35, 0x29 },
            stores =  { 0x3C, 0x3D, 0x3E, 0x37 };
        for (int m = 0; m < 3; m++)
        {
            byte[] at = m == 1 ? Join(0x20, 0, 0xAD) : Join(0x20, 0),
                size = m == 1 ? Join(0x20, 2, 0xAD) : Join(0x20, 2),
                two = m == 1 ? Join(0x20, 1, 0xAD) : Join(0x20, 1);
            for (int k = 0; k < 4; k++)
            {
                f("load" + k + m, 0, new object[] { at, loads[k], 64, m, 0 });
                f("store" + k + m, 1, new object[] { at, 0x20, 1, stores[k], 64, m, 0 });
                f("offset" + k + m, 0, new object[] { at, 0x42, 0, 0x1A, loads[k], 64, m, U(65530) });
#if !WASM_NO_SIMD
                // A lane of a vector: 7, 6, 5 for 1, 2, 4 bytes ... the lane is the last one.
                f("lane" + k + m, 1, new object[] { at, 0x20, 1, 0xFD, 18, 0xFD, 88 + k, 64, m, 0, 0 });
                f("into" + k + m, 0, new object[] { at, 0x42, 0, 0xFD, 18, 0xFD, 84 + k, 64, m, 0, 0, 0xFD, 29, 0 });
#endif
            }
#if !WASM_NO_SIMD
            f("vlow" + m, 0, new object[] { at, 0xFD, 0, 64, m, 0, 0xFD, 29, 0 });
            f("vhigh" + m, 0, new object[] { at, 0xFD, 0, 64, m, 0, 0xFD, 29, 1 });
            f("vset" + m, 1, new object[] { at, 0x20, 1, 0xFD, 18, 0xFD, 11, 64, m, 0 });
#endif
            f("fill" + m, 2, new object[] { at, 0x20, 1, size, 0xFC, 11, m });
            f("init" + m, 2, new object[] { at, 0x20, 1, 0x20, 2, 0xFC, 8, 0, m });
            f("discard" + m, 3, new object[] { at, two, 0xFC, 18, m });
            f("grow" + m, 4, new object[] { at, 0x40, m, m == 1 ? new byte[] { 0xA7 } : new byte[0] });
            for (int k = 0; k < 3; k++)
            {
                byte[] from = k == 1 ? Join(0x20, 1, 0xAD) : Join(0x20, 1),
                    many = m == 1 && k == 1 ? Join(0x20, 2, 0xAD) : Join(0x20, 2);
                f("copy" + m + k, 2, new object[] { at, from, many, 0xFC, 10, m, k });
            }
            b.Export("m" + m, 2, m);
        }
        var one = Misbehave.Make(b.Bytes());
        var random = new Random(11);
        var model = new List<byte[]> { new byte[3 << 16], new byte[3 << 16], new byte[150001] };
        var memories = new[] { (Memory)one.Export("m0"), (Memory)one.Export("m1"), (Memory)one.Export("m2") };
        var data = new byte[200];
        for (int i = 0; i < 200; i++)
            data[i] = (byte)(i % 10 + 1);
        // Places near the edges of pieces and of the memory.
        Func<int, int> place = m =>
        {
            int r = random.Next(20);
            long x =
                r < 14 ? random.Next(0, 6) * 65536L + random.Next(-20, 20)
                : r < 18 ? model[m].Length + random.Next(-20, 20)
                : random.Next(0, model[m].Length);
            return (int)(x < 0 ? x + 40 : x);
        };
        Func<int> length = () =>
        {
            int r = random.Next(10);
            return r < 5 ? random.Next(0, 40)
                : r < 8 ? 65536 * random.Next(1, 3) + random.Next(-3, 3)
                : random.Next(0, 200000);
        };
        string bad = "";
        int traps = 0;
        var said = new Dictionary<string, int>();
        const int rounds = 60000;
        for (int i = 0; i < rounds && bad == ""; i++)
        {
            int m = random.Next(3),
                what = random.Next(16),
                at = place(m),
                k = random.Next(4),
                size = sizes[k];
            long x = (long)random.Next() << 33 ^ random.Next(),
                got = 0,
                want = 0;
            byte[] now = model[m];
            string name = null;
            bool fits;
            long[] a;
            Action change = () => { };
            Func<int, int, long> read = (p, s) =>
            {
                long r = 0;
                for (int j = s - 1; j >= 0; j--)
                    r = r << 8 | now[p + j];
                return r;
            };
            Action<int, int, long> write = (p, s, value) =>
            {
                for (int j = 0; j < s; j++)
                    now[p + j] = (byte)(value >> j * 8);
            };
            switch (what)
            {
                case 0:
                case 1:
                    name = "load" + k + m;
                    a = new long[] { at };
                    fits = at + size <= now.Length;
                    if (fits)
                        want = read(at, size);
                    break;
                case 2:
                case 3:
                    name = "store" + k + m;
                    a = new long[] { at, x };
                    fits = at + size <= now.Length;
                    change = () => write(at, size, x);
                    break;
                case 4:
                    name = "offset" + k + m;
                    a = new long[] { at };
                    fits = at + 65530 + size <= now.Length;
                    if (fits)
                        want = read(at + 65530, size);
                    break;
#if !WASM_NO_SIMD
                case 5:
                    name = "lane" + k + m;
                    a = new long[] { at, x };
                    fits = at + size <= now.Length;
                    change = () => write(at, size, x);
                    break;
                case 6:
                    name = "into" + k + m;
                    a = new long[] { at };
                    fits = at + size <= now.Length;
                    if (fits)
                        want = read(at, size);
                    break;
                case 7:
                    name = "vlow" + m;
                    a = new long[] { at };
                    fits = at + 16 <= now.Length;
                    if (fits)
                        want = read(at, 8);
                    break;
                case 8:
                    name = "vhigh" + m;
                    a = new long[] { at };
                    fits = at + 16 <= now.Length;
                    if (fits)
                        want = read(at + 8, 8);
                    break;
                case 9:
                    name = "vset" + m;
                    a = new long[] { at, x };
                    fits = at + 16 <= now.Length;
                    change = () =>
                    {
                        write(at, 8, x);
                        write(at + 8, 8, x);
                    };
                    break;
#endif
                case 10:
                    {
                        int s = length(),
                            value = random.Next(2) * random.Next(256);
                        name = "fill" + m;
                        a = new long[] { at, value, s };
                        fits = (long)at + s <= now.Length;
                        change = () =>
                        {
                            for (int j = 0; j < s; j++)
                                now[at + j] = (byte)value;
                        };
                    }
                    break;
                case 11:
                    {
                        int s = random.Next(0, 210),
                            from = random.Next(0, 210);
                        name = "init" + m;
                        a = new long[] { at, from, s };
                        fits = (long)at + s <= now.Length && from + s <= 200;
                        change = () => Array.Copy(data, from, now, at, s);
                    }
                    break;
                case 12:
                    {
                        int s = random.Next(3) << 16,
                            p = m == 2 ? at : at >> 16 << 16;
                        if (m == 2)
                            s = length();
                        name = "discard" + m;
                        a = new long[] { p, s };
                        fits = (long)p + s <= now.Length;
                        change = () => Array.Clear(now, p, s);
                    }
                    break;
                case 13:
                    if (random.Next(40) > 0)
                        continue;

                    {
                        int by = m == 2 ? random.Next(20000) : random.Next(2);
                        name = "grow" + m;
                        a = new long[] { by };
                        fits = true;
                        int page = m == 2 ? 1 : 65536;
                        long most = m == 2 ? 300000 : 8 << 16;
                        want = now.Length / page;
                        if (now.Length + (long)by * page > most)
                            want = -1;
                        else
                            change = () =>
                            {
                                Array.Resize(ref now, now.Length + by * page);
                                model[m] = now;
                            };
                    }
                    break;
                default:
                    {
                        int other = random.Next(3),
                            s = length(),
                            from = place(other);
                        if (random.Next(2) == 0 && other == m)
                            from = Math.Max(0, at + random.Next(-70, 70));
                        byte[] source = model[other];
                        name = "copy" + m + other;
                        a = new long[] { at, from, s };
                        fits = (long)at + s <= now.Length && (long)from + s <= source.Length;
                        change = () => Array.Copy(source, from, now, at, s);
                    }
                    break;
            }
            string end = Misbehave.End(() => got = one.Call(name, a));
            said[name.Substring(0, name.Length - 1)] = 1;
            if (fits)
                change();
            else
                traps++;
            if (end != (fits ? "returned" : "Trap") || got != want)
                bad =
                    "round "
                    + i
                    + ", "
                    + name
                    + "("
                    + string.Join(", ", a)
                    + "): "
                    + end
                    + " "
                    + got
                    + ", want "
                    + (fits ? "returned " + want : "Trap");
            // All bytes now and then, through C# too.
            if (bad == "" && i % 60 == 0)
                for (int j = 0; j < 3 && bad == ""; j++)
                {
                    if (memories[j].Size != model[j].Length)
                    {
                        bad =
                            "round "
                            + i
                            + ": memory "
                            + j
                            + " has "
                            + memories[j].Size
                            + " bytes, want "
                            + model[j].Length;
                        break;
                    }
                    ReadOnlySpan<byte> all = memories[j].Read(0, model[j].Length);
                    if (!all.SequenceEqual(model[j]))
                    {
                        int d = 0;
                        while (all[d] == model[j][d])
                            d++;
                        bad =
                            "round "
                            + i
                            + ", after "
                            + name
                            + "("
                            + string.Join(", ", a)
                            + "): byte "
                            + d
                            + " of memory "
                            + j
                            + " is "
                            + all[d]
                            + ", want "
                            + model[j][d];
                    }
                }
        }
        t.Same("memories against arrays", bad, "");
        t.Note("  " + rounds + " operations on three memories, " + traps + " of them did not fit");
#if !WASM_NO_SNAPSHOTS
        // The state goes into another instance.
        byte[] state = one.Save();
        var next = Instance.FromState(state, one.Module);
        bool same = true;
        for (int j = 0; j < 3; j++)
            same &= ((Memory)next.Export("m" + j)).Read(0, model[j].Length).SequenceEqual(model[j]);
        t.Check("a state of three memories", same, "other bytes");
#endif
    }
#endif

#if !WASM_NO_SERVICES
    // ---- the files of a program against a model of them: what is open, what was removed while it is open, names that go up and down

    sealed class Entry
    {
        public bool IsFolder;
        public Entry Parent;
        public string Name;
        public Dictionary<string, Entry> Names = new Dictionary<string, Entry>();
        public byte[] Bytes = new byte[0];
    }

    sealed class Handle
    {
        public Entry Of;
        public long Place;
        public bool Reads,
            Writes;
    }

    // 0: found, or not there and a place for it (parent). Otherwise an error.
    static bool Walk(Entry from, string path, out Entry parent, out string name, out Entry found, out bool folder)
    {
        parent = from;
        name = null;
        found = null;
        folder = false;
        if (path == "" || path[0] == '/' || from.Parent == null && from.Name != "")
            return false;
        int depth = 0;
        foreach (string part in path.Split('/'))
        {
            folder = part == "" || part == "." || part == "..";
            if (part == "" || part == ".")
                continue;
            if (name != null)
            {
                if (!parent.Names.TryGetValue(name, out Entry next) || !next.IsFolder)
                    return false;
                parent = next;
                name = null;
                depth++;
            }
            if (part == "..")
            {
                if (depth-- == 0)
                    return false;
                parent = parent.Parent;
            }
            else
                name = part;
        }
        found =
            name == null ? parent
            : parent.Names.TryGetValue(name, out Entry e) ? e
            : null;
        return true;
    }

    // With 1024 for each name, and what is removed and still open.
    // A file counts in blocks of 4,096 bytes, and each file and folder 2,048 for its name.
    static long Blocks(long size)
    {
        return (size + 4095) / 4096 * 4096;
    }

    static long Used(Entry root, Dictionary<int, Handle> open)
    {
        long all = -2048;
        var todo = new Stack<Entry>();
        todo.Push(root);
        var gone = new HashSet<Entry>();
        foreach (Handle h in open.Values)
            if (h.Of.Parent == null && h.Of != root && !h.Of.IsFolder && gone.Add(h.Of))
                todo.Push(h.Of);
        while (todo.Count > 0)
        {
            Entry e = todo.Pop();
            all += 2048 + Blocks(e.Bytes.Length);
            foreach (Entry x in e.Names.Values)
                todo.Push(x);
        }
        return all;
    }

    static void All_(Entry e, string before, SortedDictionary<string, byte[]> into)
    {
        foreach (var one in e.Names)
            if (one.Value.IsFolder)
                All_(one.Value, before + one.Key + "/", into);
            else
                into[before + one.Key] = one.Value.Bytes;
    }

    static void Programs_(Tests t)
    {
        string folder = Path.Combine(Path.GetTempPath(), "attack-model-" + Guid.NewGuid().ToString("N")),
            copy = folder + "-copy";
        Directory.CreateDirectory(folder);
        var random = new Random(21);
        string bad = "";
        int worked = 0,
            refused = 0,
            opened = 0;
        try
        {
            string[][] functions =
            {
                new[] { "open", "iiii:i" },
                new[] { "close", "ii:i" },
                new[] { "move", "iiiil:i" },
                new[] { "seek", "ili:l" },
                new[] { "size", "il:l" },
                new[] { "change", "iiiiiii:i" },
                new[] { "entry", "iiii:i" },
                new[] { "info", "iiii:i" },
            };
            var b = new Build();
            int n = functions.Length;
            for (int i = 0; i < n; i++)
            {
                string[] p = functions[i][1].Split(':');
                b.Type(p[0], p[1]);
                b.Add(2, "app", functions[i][0], 0, i);
            }
            for (int i = 0; i < n; i++)
            {
                var code = new List<object>();
                for (int k = 0; k < functions[i][1].IndexOf(':'); k++)
                {
                    code.Add(0x20);
                    code.Add(k);
                }
                code.Add(0x10);
                code.Add(i);
                b.Function(i, none, code.ToArray()).Export(functions[i][0], 0, n + i);
            }
            var module = new Module(b.Add(5, 0, 4).Export("m", 2, 0).Bytes());
            const long most = 90000;
            Services services = null;
            Instance one = null;
            Action start = () =>
            {
                services?.Close();
                services = new Services
                {
                    Files = FileSystem(),
                    Folder = folder,
                    MaxBytes = most,
                };
                one = new Instance(module, services.AddTo(new Imports()), new Store());
            };
            start();
            var root = new Entry { IsFolder = true, Name = "" };
            var open = new Dictionary<int, Handle>
            {
                {
                    3,
                    new Handle { Of = root }
                },
            };
            string[] parts = { "a", "b", "c", "..", ".", "", "d\u0130\u0131", "A" };
            Func<string> path = () =>
            {
                var s = new List<string>();
                for (int k = random.Next(1, 5); k > 0; k--)
                    s.Add(parts[random.Next(random.Next(3) == 0 ? parts.Length : 3)]);
                return string.Join("/", s);
            };
            Func<int, string, int> put = (at, text) =>
            {
                byte[] x = Encoding.UTF8.GetBytes(text);
                one.Memory.Write(at, x);
                return x.Length;
            };
            for (int i = 0; i < 20000 && bad == ""; i++)
            {
                var numbers = new List<int>(open.Keys);
                int f = numbers[random.Next(numbers.Count)];
                Handle h = open[f];
                string what = "";
                long got = 0,
                    want = 0;
                bool any = false;
                switch (random.Next(12))
                {
                    case 0:
                    case 1:
                    case 2:
                        {
                            int dir = random.Next(4) == 0 ? f : 3,
                                how = random.Next(64) & (random.Next(3) > 0 ? ~2 : ~0) | (random.Next(2) == 0 ? 49 : 0);
                            string name = path();
                            Entry d = open[dir].Of;
                            what = "open(" + dir + ", " + name + ", " + how + ")";
                            got = one.Call("open", dir, 100, put(100, name), how);
                            bool good =
                                d.IsFolder
                                && Walk(d, name, out Entry parent, out string last, out Entry e, out bool isFolder)
                                    | false;
                            parent = null;
                            last = null;
                            e = null;
                            isFolder = false;
                            if (d.IsFolder)
                                good = Walk(d, name, out parent, out last, out e, out isFolder);
                            if (good && open.Count + 2 >= 60)
                                good = false;
                            if (good)
                                good = e != null ? (how & 5) != 5 : (how & 1) != 0;
                            if (good && (isFolder || (how & 2) != 0) && (e == null || !e.IsFolder))
                                good = false;
                            if (good && e != null && e.IsFolder && (how & 41) != 0)
                                good = false;
                            // To empty it takes the right to write.
                            if (good && (how & 40) == 8)
                                good = false;
                            want = good ? 1 : -1;
                            any = true;
                            // No room is another reason.
                            if (good && got == -51 && e == null)
                            {
                                if (Used(root, open) + 2048 <= most)
                                    bad = "no room at " + Used(root, open) + " bytes: " + what;
                                want = -1;
                                break;
                            }
                            if (good && got >= 0)
                            {
                                if (e == null)
                                {
                                    e = new Entry { Parent = parent, Name = last };
                                    parent.Names.Add(last, e);
                                }
                                if (!e.IsFolder && (how & 8) != 0)
                                    e.Bytes = new byte[0];
                                open[(int)got] = new Handle
                                {
                                    Of = e,
                                    Reads = !e.IsFolder && (how & 16) != 0,
                                    Writes = !e.IsFolder && (how & 32) != 0,
                                };
                                opened++;
                            }
                        }
                        break;
                    case 3:
                        if (f == 3)
                            continue;
                        what = "close(" + f + ")";
                        got = one.Call("close", f, -1);
                        open.Remove(f);
                        break;
                    case 4:
                    case 5:
                    case 6:
                        {
                            bool write = random.Next(2) == 0;
                            int length = random.Next(3) == 0 ? random.Next(9000) : random.Next(50);
                            long at =
                                random.Next(3) == 0 ? -1
                                : random.Next(4) == 0 ? -2
                                : random.Next(12000);
                            what = "move(" + f + ", " + length + ", " + write + ", " + at + ")";
                            var data = new byte[length];
                            random.NextBytes(data);
                            if (write)
                                one.Memory.Write(5000, data);
                            got = one.Call("move", f, 5000, length, write ? 1 : 0, at);
                            if (h.Of.IsFolder || !(write ? h.Writes : h.Reads))
                            {
                                want = -1;
                                any = true;
                                break;
                            }
                            long from =
                                at == -1 ? h.Place
                                : at == -2 ? h.Of.Bytes.Length
                                : at;
                            if (write)
                            {
                                if (got == -51)
                                {
                                    if (Used(root, open) + Blocks(from + length) - Blocks(h.Of.Bytes.Length) <= most)
                                        bad = "no room at " + Used(root, open) + " bytes: " + what;
                                    want = got;
                                    break;
                                }
                                want = length;
                                if (length > 0 && from + length > h.Of.Bytes.Length)
                                    Array.Resize(ref h.Of.Bytes, (int)(from + length));
                                data.CopyTo(h.Of.Bytes, length > 0 ? (int)from : 0);
                            }
                            else
                            {
                                want = Math.Max(0, Math.Min(length, h.Of.Bytes.Length - from));
                                if (
                                    got == want
                                    && !one
                                        .Memory.Read(5000, (int)want)
                                        .SequenceEqual(
                                            new ReadOnlySpan<byte>(h.Of.Bytes, want > 0 ? (int)from : 0, (int)want)
                                        )
                                )
                                    bad = what + ": other bytes";
                            }
                            if (at < 0)
                                h.Place = from + want;
                        }
                        break;
                    case 7:
                        {
                            int by = random.Next(3);
                            long to = random.Next(-3000, 9000);
                            what = "seek(" + f + ", " + to + ", " + by + ")";
                            got = one.Call("seek", f, to, by);
                            any = h.Of.IsFolder;
                            if (any)
                            {
                                want = -1;
                                break;
                            }
                            want =
                                to
                                + (
                                    by == 0 ? 0
                                    : by == 1 ? h.Place
                                    : h.Of.Bytes.Length
                                );
                            if (want < 0)
                            {
                                want = -1;
                                any = true;
                            }
                            else
                                h.Place = want;
                        }
                        break;
                    case 8:
                        {
                            long to = random.Next(-1, 9000);
                            what = "size(" + f + ", " + to + ")";
                            got = one.Call("size", f, to);
                            any = h.Of.IsFolder || to >= 0 && !h.Writes;
                            if (any)
                            {
                                want = -1;
                                break;
                            }
                            if (got == -51)
                            {
                                if (Used(root, open) + Blocks(to) - Blocks(h.Of.Bytes.Length) <= most)
                                    bad = "no room at " + Used(root, open) + " bytes: " + what;
                                want = got;
                                break;
                            }
                            want = to < 0 ? h.Of.Bytes.Length : to;
                            if (to >= 0)
                                Array.Resize(ref h.Of.Bytes, (int)to);
                        }
                        break;
                    case 9:
                    case 10:
                        {
                            int kind = random.Next(4);
                            string x = path(),
                                y = path();
                            Entry d = open[3].Of;
                            what = "change(" + kind + ", " + x + ", " + y + ")";
                            int m = put(100, x),
                                l = put(600, y);
                            got = one.Call("change", kind, 3, 100, m, 3, 600, l);
                            any = true;
                            want = -1;
                            if (
                                !Walk(d, x, out Entry parent, out string last, out Entry e, out bool isFolder)
                                || last == null
                                // As in POSIX nobody makes, removes or names a folder through its own point.
                                || Regex.IsMatch(x, "(^|/)\\./*$")
                                || kind == 3 && Regex.IsMatch(y, "(^|/)\\./*$")
                            )
                                break;
                            if (kind == 1)
                            {
                                if (e == null)
                                {
                                    if (got == -51)
                                        break;
                                    want = 1;
                                    parent.Names.Add(
                                        last,
                                        new Entry
                                        {
                                            IsFolder = true,
                                            Parent = parent,
                                            Name = last,
                                        }
                                    );
                                }
                            }
                            else if (e == null) { }
                            else if (kind == 0)
                            {
                                if (!e.IsFolder && !isFolder)
                                {
                                    want = 1;
                                    parent.Names.Remove(last);
                                    e.Parent = null;
                                }
                            }
                            else if (kind == 2)
                            {
                                if (e.IsFolder && e.Names.Count == 0)
                                {
                                    want = 1;
                                    parent.Names.Remove(last);
                                    e.Parent = null;
                                }
                            }
                            else if (e.IsFolder || !isFolder)
                            {
                                if (
                                    !Walk(d, y, out Entry to, out string next, out Entry other, out isFolder)
                                    || isFolder && !e.IsFolder
                                )
                                    break;
                                if (other == e)
                                {
                                    want = 1;
                                    break;
                                }
                                if (next == null)
                                    break;
                                bool inside = false;
                                for (Entry up = to; up != null; up = up.Parent)
                                    inside |= up == e;
                                if (inside || other != null && (other.IsFolder != e.IsFolder || other.Names.Count > 0))
                                    break;
                                want = 1;
                                if (other != null)
                                {
                                    to.Names.Remove(next);
                                    other.Parent = null;
                                }
                                parent.Names.Remove(last);
                                e.Parent = to;
                                e.Name = next;
                                to.Names.Add(next, e);
                            }
                        }
                        break;
                    default:
                        {
                            what = "entry(" + f + ")";
                            if (!h.Of.IsFolder)
                            {
                                got = one.Call("entry", f, 0, 9000, 500);
                                want = -1;
                                any = true;
                                break;
                            }
                            var seen = new SortedSet<string>(StringComparer.Ordinal);
                            for (int k = 0; ; k++)
                            {
                                long size = one.Call("entry", f, k, 9000, 500);
                                if (size < 0)
                                    break;
                                if (k > 1)
                                    seen.Add(one.Memory.Text(9024, one.Memory.ReadInt(9016)));
                            }
                            var names = new SortedSet<string>(h.Of.Names.Keys, StringComparer.Ordinal);
                            if (!seen.SetEquals(names))
                                bad = what + ": " + string.Join(",", seen) + ", want " + string.Join(",", names);
                        }
                        break;
                }
                if (bad == "" && (any ? got >= 0 != want >= 0 : got != want))
                    bad =
                        "step "
                        + i
                        + ", "
                        + what
                        + ": "
                        + got
                        + ", want "
                        + (
                            any
                                ? want >= 0
                                    ? "it works"
                                    : "an error"
                                : want + ""
                        );
                if (bad == "" && Used(root, open) > most)
                    bad = "step " + i + ", " + what + ": " + Used(root, open) + " bytes, more than the limit";
                if (got >= 0)
                    worked++;
                else
                    refused++;
                if (bad == "" && i % 200 == 199)
                {
                    // The game goes to the background and ends there without a word: what is on the disk goes to another folder.
                    services.Flush();
                    Directory.CreateDirectory(copy);
                    foreach (string x in Directory.GetFiles(folder))
                        File.WriteAllBytes(Path.Combine(copy, Path.GetFileName(x)), Raw.Read(x));
                    var again = new Services
                    {
                        Files = FileSystem(),
                        Folder = copy,
                        MaxBytes = most,
                    };
                    var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
                    All_(root, "", files);
                    if (
                        string.Join("|", again.FileNames().OrderBy(x => x, StringComparer.Ordinal))
                        != string.Join("|", files.Keys)
                    )
                        bad =
                            "step "
                            + i
                            + ", after an end: "
                            + string.Join("|", again.FileNames().OrderBy(x => x, StringComparer.Ordinal))
                            + ", want "
                            + string.Join("|", files.Keys);
                    else
                        foreach (var x in files)
                            if (!new ReadOnlySpan<byte>(again.ReadFile(x.Key)).SequenceEqual(x.Value))
                                bad = "step " + i + ", after an end: other bytes in " + x.Key;
                    again.Close();
                    // Blocks of files that went are used again.
                    long size = 0;
                    foreach (string x in Directory.GetFiles(copy))
                        size += new FileInfo(x).Length;
                    if (bad == "" && (Directory.GetFiles(copy).Length != 3 || size > most + 80000))
                        bad =
                            "step "
                            + i
                            + ": "
                            + Directory.GetFiles(copy).Length
                            + " files with "
                            + size
                            + " bytes on the disk";
                    Directory.Delete(copy, true);
                }
                if (i % 1000 == 999)
                {
                    start();
                    open.Clear();
                    open[3] = new Handle { Of = root };
                }
            }
            services.Close();
            t.Same("files against a model", bad, "");
            t.Note(
                "  " + worked + " operations on files worked, " + refused + " were refused, " + opened + " files opened"
            );
        }
        finally
        {
            Directory.Delete(folder, true);
            if (Directory.Exists(copy))
                Directory.Delete(copy, true);
        }
    }

    // Each function of a plugin such as plugins/wasi with numbers at random: attack plugin FILE. Nothing but what the module can catch or a trap comes out, and nothing outside of the folder changes.
    public static int Plugin(string file, int calls)
    {
        var plugin = new Module(File.ReadAllBytes(file));
        var random = new Random(9);
        string root = Path.Combine(Path.GetTempPath(), "attack-plugin-" + Guid.NewGuid().ToString("N")),
            folder = Path.Combine(root, "inside");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(root, "secret"), "outside");
        var b = new Build();
        var names = new List<string>();
        var types = new List<string>();
        var store = new Store();
        var missing = new Imports().Add(
            "env",
            "memory",
            new Instance(new Module(new Build().Add(5, 0, 1).Export("m", 2, 0).Bytes()), null, store).Export("m")
        );
        missing.MissingFunctionsTrap = true;
        var first = new Instance(plugin, missing, store);
        foreach (string name in plugin.ExportNames)
        {
            if (!(first.Export(name) is Function f))
                continue;
            string[] of = f.Signature.Split(':');
            b.Type(of[0], of[1]).Add(2, "wasi_snapshot_preview1", name, 0, names.Count);
            names.Add(name);
            types.Add(of[0]);
        }
        for (int i = 0; i < names.Count; i++)
        {
            var code = new List<object>();
            for (int k = 0; k < types[i].Length; k++)
            {
                code.Add(0x20);
                code.Add(k);
            }
            code.Add(0x10);
            code.Add(i);
            b.Function(i, none, code.ToArray()).Export("f" + i, 0, names.Count + i);
        }
        var program = new Module(b.Add(5, 0, 4).Export("memory", 2, 0).Bytes());
        var ends = new SortedDictionary<string, int>();
        string bad = "";
        int worked = 0;
        try
        {
            for (int round = 0; round < calls / 2000 && bad == ""; round++)
            {
                var services = new Services
                {
                    Files = FileSystem(),
                    Folder = folder,
                    MaxBytes = 1 << 20,
                };
                Instance one = services.Start(
                    program,
                    plugin,
                    "wasi_snapshot_preview1",
                    new Limits { Fuel = 20000000 }
                );
                string[] paths =
                {
                    "a",
                    "b",
                    "a/b",
                    "../secret",
                    "/secret",
                    "a/../../secret",
                    ".",
                    "..",
                    "",
                    "a/",
                    "\0",
                    "c",
                    "a/b/c",
                    "index",
                    "....//x",
                };
                int at = 1024;
                var places = new List<int>();
                foreach (string x in paths)
                {
                    byte[] t = Encoding.UTF8.GetBytes(x);
                    one.Memory.Write(at, t);
                    places.Add(at);
                    places.Add(t.Length);
                    at += 64;
                }
                // Two lists of parts for reading and writing.
                for (int k = 0; k < 40; k++)
                    one.Memory.Write(
                        4096 + k * 4,
                        BitConverter.GetBytes((k & 1) == 0 ? 8192 + k * 100 : random.Next(3000))
                    );
                for (int i = 0; i < 2000 && bad == ""; i++)
                {
                    int f = random.Next(names.Count);
                    if (names[f] == "proc_exit" && random.Next(20) > 0)
                        continue;
                    var a = new long[types[f].Length];
                    int path = random.Next(paths.Length) * 2,
                        second = random.Next(paths.Length) * 2,
                        seen = 0;
                    bool wild = random.Next(4) == 0;
                    for (int k = 0; k < a.Length; k++)
                    {
                        if (wild)
                        {
                            a[k] = random.Next(4) switch
                            {
                                0 => random.Next(70000),
                                1 => (long)random.Next() << 32 ^ random.Next(),
                                2 => -random.Next(100),
                                _ => random.Next(8),
                            };
                            if (types[f][k] == 'i')
                                a[k] = (int)a[k];
                            continue;
                        }
                        bool named = names[f].StartsWith("path_");
                        if (k == 0)
                            a[k] = random.Next(5) > 0 ? 3 + random.Next(6) : random.Next(3);
                        else if (
                            named
                            && k > 0
                            && seen < 2
                            && random.Next(3) > 0
                            && k + 1 < a.Length
                            && types[f].Substring(k, 2) == "ii"
                        )
                        {
                            a[k] = places[seen == 0 ? path : second];
                            a[k + 1] = places[(seen == 0 ? path : second) + 1];
                            k++;
                            seen++;
                        }
                        else
                            a[k] =
                                types[f][k] == 'l'
                                    ? random.Next(3) == 0
                                        ? -1
                                        : random.Next(3000)
                                    : random.Next(3) == 0
                                        ? 4096
                                        : random.Next(3) == 0
                                            ? 20000 + random.Next(1000) * 8
                                            : random.Next(10);
                    }
                    long r = -1;
                    string end = Misbehave.End(() => r = one.Call("f" + f, a));
                    string how =
                        end == "returned"
                            ? r == 0
                                ? "0"
                                : "an error"
                            : end;
                    ends.TryGetValue(how, out int n);
                    ends[how] = n + 1;
                    if (r == 0)
                        worked++;
                    if (end != "returned" && end != "Trap" && end != "Exit" && end != "Limit")
                        bad = names[f] + "(" + string.Join(", ", a) + "): " + end;
                }
                services.Close();
                if (
                    Directory.GetFileSystemEntries(root).Length != 2
                    || File.ReadAllText(Path.Combine(root, "secret")) != "outside"
                )
                    bad = "something outside of the folder changed";
                if (round % 10 == 9)
                    foreach (string x in Directory.GetFiles(folder))
                        File.Delete(x);
            }
        }
        finally
        {
            Directory.Delete(root, true);
        }
        foreach (var one in ends)
            Console.Write(one.Key + ": " + one.Value + ", ");
        Console.WriteLine(names.Count + " functions" + (bad == "" ? "" : "\nWRONG " + bad));
        return bad == "" && worked > 0 ? 0 : 1;
    }

    // ---- Services.cs and plugins/files

    static void Files_(Tests t)
    {
        var between = new Module(new Build().Type().Function(0, none).Bytes());
        t.Same(
            "a program without a memory",
            Misbehave.End(() =>
                new Services { Files = FileSystem() }.Start(
                    new Module(new Build().Type().Function(0, none).Export("_start", 0, 0).Bytes()),
                    between
                )
            ),
            "Unlinkable"
        );

        string folder = Path.Combine(Path.GetTempPath(), "attack-files-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var services = new Services { Files = FileSystem(), Folder = folder };
            var b = new Build().Type("iiii", "i").Type("iiii", "").Type("", "");
            b.Add(2, "app", "open", 0, 0).Add(2, "app", "info", 0, 0).Add(5, 0, 1);
            // ask(folder, path, length, to): info, for ever.
            b.Function(1, none, 0x03, 0x40, 0x20, 0, 0x20, 1, 0x20, 2, 0x20, 3, 0x10, 1, 0x1A, 0x0C, 0, 0x0B)
                .Function(0, none, 0x20, 0, 0x20, 1, 0x20, 2, 0x20, 3, 0x10, 0)
                .Export("open", 0, 3)
                .Function(0, none, 0x20, 0, 0x20, 1, 0x20, 2, 0x20, 3, 0x10, 1)
                .Export("info", 0, 4)
                .Export("ask", 0, 2)
                .Export("m", 2, 0);
            var limits = new Limits();
            var one = new Instance(new Module(b.Bytes()), services.AddTo(new Imports()), new Store(limits));
            Func<string, int, long> open = (path, how) =>
            {
                byte[] text = Encoding.UTF8.GetBytes(path);
                one.Memory.Write(100, text);
                return one.Call("open", 3, 100, text.Length, how);
            };
            for (int i = 0; i < 4000; i++)
                services.WriteFile("f" + i, new byte[0]);
            services.WriteFile("d/x", new byte[3]);
            // Each part of the path looks through all names. A path has up to 4096 bytes.
            var long_ = new StringBuilder();
            while (long_.Length < 4080)
                long_.Append("d/../");
            long_.Append("d/x");
            byte[] p = Encoding.UTF8.GetBytes(long_.ToString());
            one.Memory.Write(100, p);
            long found = one.Call("info", 3, 100, p.Length, 8000);
            const long fuel = 5000000;
            limits.Fuel = fuel;
            var w = Stopwatch.StartNew();
            string end = Misbehave.End(() => one.Call("ask", 3, 100, p.Length, 8000));
            double ns = w.Elapsed.TotalMilliseconds * 1e6 / fuel;
            t.Check(
                "step: a long path",
                end == "Limit" && found == 0 && ns < 25 * Misbehave.Slower,
                end
                    + " "
                    + found
                    + ", "
                    + ns.ToString("0.0")
                    + " ns with 4000 files, so ten billion steps are "
                    + (int)(ns * 10)
                    + " s"
            );
            services.Close();

            // The same for the others, one round after the other for ever. What takes time has to cost steps.
            services = new Services
            {
                Files = FileSystem(),
                Folder = folder,
                MaxBytes = 1L << 30,
            };
            var types = new Dictionary<string, string>
            {
                { "random", "ii:" },
                { "move", "iiiil:i" },
                { "open", "iiii:i" },
                { "close", "ii:i" },
                { "change", "iiiiiii:i" },
                { "size", "il:l" },
                { "entry", "iiii:i" },
                { "times", "iiill:i" },
                { "text", "iiii:i" },
                { "seek", "ili:l" },
            };
            b = new Build();
            var numbers = new Dictionary<string, int>();
            foreach (var one_ in types)
            {
                b.Type(one_.Value.Split(':')[0], one_.Value.Split(':')[1]);
                numbers[one_.Key] = numbers.Count;
            }
            b.Type();
            foreach (var one_ in numbers)
                b.Add(2, "app", one_.Key, 0, one_.Value);
            Func<string, long[], object[]> call = (name, a) =>
            {
                var code = new List<object>();
                for (int i = 0; i < a.Length; i++)
                {
                    code.Add(types[name][i] == 'l' ? 0x42 : 0x41);
                    code.Add(S(a[i]));
                }
                code.Add(0x10);
                code.Add(numbers[name]);
                if (!types[name].EndsWith(":"))
                    code.Add(0x1A);
                return code.ToArray();
            };
            // f500 is at 100, d/new at 200, d/two at 300. An open file has the number 4.
            var rounds = new List<KeyValuePair<string, object[][]>>();
            Action<string, object[][]> round = (name, calls) =>
                rounds.Add(new KeyValuePair<string, object[][]>(name, calls));
            round("random numbers", new[] { call("random", new long[] { 1000, 6 }) });
            round("many random numbers", new[] { call("random", new long[] { 1000, 60000 }) });
            round(
                "writes one byte",
                new[] { call("open", new long[] { 3, 100, 4, 49 }), call("move", new long[] { 4, 1000, 1, 1, 0 }) }
            );
            round(
                "writes 60 KB",
                new[] { call("open", new long[] { 3, 100, 4, 49 }), call("move", new long[] { 4, 1000, 60000, 1, 0 }) }
            );
            round(
                "reads 60 KB far behind the end",
                new[]
                {
                    call("open", new long[] { 3, 100, 4, 49 }),
                    call("move", new long[] { 4, 1000, 60000, 0, 1 << 20 }),
                }
            );
            round(
                "opens and closes",
                new[] { call("open", new long[] { 3, 100, 4, 49 }), call("close", new long[] { 4, -1 }) }
            );
            round(
                "makes a file and removes it",
                new[]
                {
                    call("open", new long[] { 3, 200, 5, 49 }),
                    call("close", new long[] { 4, -1 }),
                    call("change", new long[] { 0, 3, 200, 5, 0, 0, 0 }),
                }
            );
            round(
                "makes a folder and removes it",
                new[]
                {
                    call("change", new long[] { 1, 3, 300, 5, 0, 0, 0 }),
                    call("change", new long[] { 2, 3, 300, 5, 0, 0, 0 }),
                }
            );
            round(
                "sizes",
                new[]
                {
                    call("open", new long[] { 3, 100, 4, 49 }),
                    call("size", new long[] { 4, 1 << 28 }),
                    call("size", new long[] { 4, 0 }),
                }
            );
            round("lists a folder", new[] { call("entry", new long[] { 3, 0, 1000, 500 }) });
            round("times", new[] { call("times", new long[] { 3, 100, 4, 5, 5 }) });
            foreach (var x in rounds)
            {
                var code = new List<object> { 0x03, 0x40 };
                foreach (object[] c in x.Value)
                    code.AddRange(c);
                code.AddRange(new object[] { 0x0C, 0, 0x0B });
                b.Function(types.Count, none, code.ToArray());
            }
            for (int i = 0; i < rounds.Count; i++)
                b.Export("r" + i, 0, types.Count + i);
            one = new Instance(
                new Module(b.Add(5, 0, 2).Export("m", 2, 0).Bytes()),
                services.AddTo(new Imports()),
                new Store(limits)
            );
            one.Memory.Write(100, Encoding.UTF8.GetBytes("f500"));
            one.Memory.Write(200, Encoding.UTF8.GetBytes("d/new"));
            one.Memory.Write(300, Encoding.UTF8.GetBytes("d/two"));
            var worst = new Dictionary<string, double>();
            string few = Path.Combine(folder, "few");
            Directory.CreateDirectory(few);
            for (int k = 0; k < rounds.Count * 2; k++)
            {
                int i = k % rounds.Count;
                services.Close();
                services.Folder = k < rounds.Count ? folder : few;
                if (k == rounds.Count)
                {
                    services.WriteFile("f500", new byte[3]);
                    services.WriteFile("d/x", new byte[3]);
                }
                limits.Fuel = 1000000;
                ns = 1e9;
                // The best one of five, for a computer that does other things too.
                for (int again = 0; again < 5; again++)
                {
                    w = Stopwatch.StartNew();
                    end = Misbehave.End(() => one.Call("r" + i));
                    ns = Math.Min(ns, w.Elapsed.TotalMilliseconds * 1e6 / limits.Fuel);
                }
                t.Note(
                    "  "
                        + rounds[i].Key
                        + (k < rounds.Count ? ", 4000 files: " : ", 2 files: ")
                        + ns.ToString("0.0")
                        + " ns a step"
                );
                // Some write the index of all files and wait for the disk, which takes longer when other programs use it: 3 to 20 ns alone, up to 70 beside three others. Before its price was right it was 500 to 800.
                string part =
                    rounds[i].Key.IndexOf("random") >= 0 ? "random numbers"
                    : rounds[i].Key == "times" || rounds[i].Key.StartsWith("makes ") ? "the index of the files"
                    : "other functions for files";
                worst.TryGetValue(part, out double before);
                worst[part] = end != "Limit" ? 1e9 : Math.Max(before, ns);
            }
            // The system makes the random numbers: 10 to 26 ns a step beside other programs. With a step for each byte in place of eight it was 62 to 78.
            foreach (var x in worst)
                t.Check(
                    "step: " + x.Key,
                    x.Value
                        < (
                            x.Key == "the index of the files" ? 100
                            : x.Key == "random numbers" ? 40
                            : 25
                        ) * Misbehave.Slower,
                    x.Value.ToString("0.0") + " ns, so ten billion steps are " + (int)(x.Value * 10) + " s"
                );
            services.Close();
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
#endif
}
