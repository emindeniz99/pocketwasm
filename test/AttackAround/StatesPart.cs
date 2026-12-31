// Saved states: damaged ones, exchanged ones, with references to C#, and starts that are saved in a file.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using PocketWasm;

static class StatesPart
{
    static Module module,
        other;

    static Limits Few()
    {
        return new Limits { Fuel = 3000000, Bytes = 4 << 20 };
    }

    static Imports With(Store store, Imports to = null)
    {
        // The game made the table and the variable for this module alone. Those of the neighbour are in no state: see Others.
        return (to ?? new Imports())
            .Add("game", "add", "ii:i", c => c.Int(0) + c.Int(1))
            .Add("other", "shared", new Table(store, 'r', 2, 6))
            .Add("other", "common", new Global(store, 'i', 0, true));
    }

    static Instance Neighbour(Store store)
    {
        var i = new Instance(other, null, store);
        i.Call("begin");
        return i;
    }

    public static void All(Tests t, string modules, int seed, int count)
    {
        Func<string, Module> read = n => new Module(File.ReadAllBytes(Path.Combine(modules, n + ".wasm")));
        module = read("state");
        other = read("other");
        Damaged(t, seed, count);
        Right(t);
        Objects(t, read("objects"));
#if SAVED_START
        Starts(t, seed);
#endif
    }

    // States at different points of the module's life.
    static List<byte[]> States()
    {
        var all = new List<byte[]>();
        var store = new Store(Few());
        Instance n = Neighbour(store);
        var i = new Instance(module, With(store), store);
        all.Add(i.Save());
        i.Call("change", 3);
        all.Add(i.Save());
        i.Call("init", 1);
        i.Call("change", 4);
        all.Add(i.Save());
        i.Call("drop");
        all.Add(i.Save());
        return all;
    }

    static readonly int[] edges =
    {
        0,
        1,
        -1,
        2,
        3,
        4,
        7,
        8,
        16,
        255,
        16384,
        32768,
        65536,
        int.MaxValue,
        int.MinValue,
        int.MinValue + 2,
        0x7FFFFFFE,
        1 << 29,
        1 << 30,
        100000,
    };

    static void Damaged(Tests t, int seed, int count)
    {
        List<byte[]> states = States();
        var random = new Random(seed);
        string bad = null,
            slow = null,
            touched = null,
            much = null,
            after = null;
        int went = 0,
            refused = 0;
        string want = null;
        for (int k = 0; k < count; k++)
        {
            byte[] state = (byte[])states[random.Next(states.Count)].Clone();
            // Most of the damage where the numbers of variables, tables and segments stand; the rest anywhere.
            switch (random.Next(6))
            {
                case 0:
                    for (int n = random.Next(1, 6); n > 0; n--)
                        state[random.Next(state.Length)] = (byte)random.Next(256);
                    break;
                case 1:
                    Array.Resize(ref state, random.Next(state.Length));
                    break;
                case 2:
                    byte[] b = states[random.Next(states.Count)];
                    int from = random.Next(Math.Min(b.Length, state.Length));
                    Array.Copy(b, from, state, from, Math.Min(b.Length, state.Length) - from);
                    break;
                default:
                    for (int n = random.Next(1, 4); n > 0; n--)
                        BitConverter
                            .GetBytes(random.Next(3) == 0 ? random.Next(-8, 40) : edges[random.Next(edges.Length)])
                            .CopyTo(
                                state,
                                8
                                    + random.Next(
                                        random.Next(4) == 0 ? state.Length / 4 - 2 : Math.Min(70, state.Length / 4 - 2)
                                    ) * 4
                            );
                    break;
            }
            var store = new Store(Few());
            Instance neighbour = Neighbour(store);
            Imports imports = With(store);
            string mine = neighbour.Call("mine") + "";
            var clock = Stopwatch.StartNew();
            Instance i = null;
            string end = Tests.End(() =>
            {
                if ((k & 1) == 0)
                    i = Instance.FromState(state, module, imports, store);
                else
                {
                    i = new Instance(module, imports, store);
                    i.Restore(state);
                }
            });
            if (end == "")
                went++;
            else
                refused++;
            if (!Tests.IsTrap(end))
                bad = bad ?? "state " + k + ": " + end;
            // A new instance is what the text asks for after a refusal. This one is used all the same: nothing may break C# or a neighbour.
            if (i != null)
                foreach (
                    string name in new[]
                    {
                        "change",
                        "call",
                        "typed",
                        "global",
                        "shared",
                        "init",
                        "sum",
                        "drop",
                        "change",
                    }
                )
                {
                    end = Tests.End(() =>
                    {
                        if (name == "drop")
                            i.Call(name);
                        else
                            i.Call(name, random.Next(8));
                    });
                    if (!Tests.IsTrap(end))
                        bad = bad ?? "state " + k + ", " + name + ": " + end;
                }
            if (i != null)
            {
                end = Tests.End(() => i.Save());
                if (!Tests.IsTrap(end))
                    bad = bad ?? "state " + k + ", save: " + end;
            }
            if (clock.ElapsedMilliseconds > 2000)
                slow = slow ?? "state " + k + ": " + clock.ElapsedMilliseconds + " ms";
            if (store.BytesUsed > 4 << 20)
                much = much ?? "state " + k + ": " + store.BytesUsed + " bytes";
            end = Tests.End(() => mine = neighbour.Call("mine") + "");
            want = want ?? mine;
            if (end != "" || mine != want)
                touched = touched ?? "state " + k + ": " + end + mine + " and not " + want;
            // A good state after the damaged one, in the same store.
            end = Tests.End(() =>
            {
                var fresh = Instance.FromState(states[1], module, With(store), store);
                if (fresh.Call("global", 3) != 15)
                    throw new Exception("a wrong value: " + fresh.Call("global", 3));
            });
            if (
                end != ""
                && !(end == "WasmTrap Limit" && store.BytesUsed > 3 << 20)
                && ((Table)neighbour.Export("shared")).Length >= 2
            )
                after = after ?? "state " + k + ": " + end;
        }
        t.Same("damaged states end in a WasmTrap", bad, "");
        t.Same("damaged states take no time", slow, "");
        t.Same("damaged states and the limit", much, "");
        t.Same("damaged states and a neighbour", touched, "");
        t.Same("a good state after a damaged one", after, "");
        t.Note(count + " damaged states: " + went + " went on, " + refused + " were refused");
    }

    static void Right(Tests t)
    {
        var store = new Store(Few());
        Instance n = Neighbour(store);
        var i = new Instance(module, With(store), store);
        i.Call("change", 3);
        byte[] state = i.Save();
        long sum = i.Call("sum", 0);
        i.Call("change", 5);
        i.Call("drop");
        i.Restore(state);
        t.Same("there and back", i.Call("sum", 0), sum);
        t.Same("a state twice", i.Save().SequenceEqual(state), true);
        t.Same("a state of another module", Tests.End(() => n.Restore(state)), "WasmTrap Malformed");
        t.Same("an empty state", Tests.End(() => i.Restore(new byte[0])), "WasmTrap Malformed");
        // The length of the shared table stands behind the three numbers at the start, the ten variables of the module and the one of the neighbour, one of them twice as wide. No module can make a table or a memory smaller, so a state that does is damaged.
        byte[] less = (byte[])state.Clone();
        int at = 12 + 12 * 8;
        t.Same("where the length of the shared table stands", BitConverter.ToInt32(less, at), 2);
        BitConverter.GetBytes(1).CopyTo(less, at);
        less = less.Take(at + 8).Concat(less.Skip(at + 12)).ToArray();
        var s3 = new Store(Few());
        Instance n3 = Neighbour(s3);
        t.Same(
            "a state with less than the smallest table",
            Tests.End(() => Instance.FromState(less, module, With(s3), s3)) + " " + ((Table)n3.Export("shared")).Length,
            "WasmTrap Malformed 2"
        );
        string bad = "";
        for (int k = 0; k < state.Length; k += k < 400 ? 1 : 37)
        {
            string end = Tests.End(() => i.Restore(state.Take(k).ToArray()));
            if (end != "WasmTrap Malformed")
                bad += k + ": " + end + " ";
        }
        t.Same("a state that is cut off", bad, "");
        i.Restore(state);
        // An object of C#: its number means nothing after a new start, so the state must not be made.
        ((Global)i.Export("thing")).Value = store.Reference("an object");
        t.Same("a reference to an object of C#", Tests.End(() => i.Save()).Split(':')[0], "InvalidOperationException");
        ((Global)i.Export("thing")).Value = 0;
        // Inside a call.
        string inside = null;
        Instance self = null;
        var s2 = new Store(Few());
        Instance n2 = Neighbour(s2);
        self = new Instance(
            module,
            new Imports()
                .Add("game", "add", "ii:i", c =>
                {
                    inside =
                        Tests.End(() => self.Save()).Split(':')[0]
                        + " "
                        + Tests.End(() => self.Restore(state)).Split(':')[0];
                    return 1;
                })
                .Add("other", n2),
            s2
        );
        self.Call("change", 1);
        t.Same("while it runs", inside, "InvalidOperationException InvalidOperationException");
        // Many times in one store: nothing may pile up.
        string many = "";
        for (int k = 0; k < 3000 && many == ""; k++)
            many = Tests.End(() => i.Restore(state));
        t.Same("3000 times back", many, "");
    }

    static void Objects(Tests t, Module objects)
    {
        var store = new Store(Few());
        var i = new Instance(objects, null, store);
        byte[] state = i.Save();
        i.Call("drop");
        i.Restore(state);
        t.Same("a segment with objects comes back", i.Call("first"), 5);
        i.Call("drop");
        t.Same("an endless call", Tests.End(() => i.Call("forever")), "WasmTrap Limit");
        // What the sample for QuickJS does after a script that took too much time.
        t.Same("back after a call without fuel", Tests.End(() => i.Restore(state)), "");
        var little = new Limits { Fuel = 2000, Bytes = 4 << 20 };
        var s2 = new Store(little);
        i = new Instance(objects, null, s2);
        string end = "";
        for (int n = 0; n < 6000 && end == ""; n++)
        {
            i.Call("drop");
            Tests.End(() => i.Call("forever"));
            end = Tests.End(() => i.Restore(state));
        }
        t.Same("back after a call without fuel, when the heap has to grow", end, "");
        store = new Store(Few());
        i = new Instance(objects, null, store);
        string many = "";
        int k = 0;
        for (; k < 300000 && many == ""; k++)
        {
            many = Tests.End(() => i.Call("drop"));
            if (many == "")
                many = Tests.End(() => i.Restore(state));
        }
        t.Same("a segment with objects 300,000 times back", many == "" ? "" : many + " at " + k, "");
    }

#if SAVED_START
    static void Starts(Tests t, int seed)
    {
        string folder = Path.Combine(Path.GetTempPath(), "around-" + Guid.NewGuid().ToString("N")),
            path = Path.Combine(folder, "state");
        Directory.CreateDirectory(folder);
        int firsts = 0;
        Store store = null;
        Instance neighbour = null;
        long sum = 0;
        string error = null;
        bool was = false;
        Exception not = null;
        Action<string, int, Limits> go = (p, version, limits) =>
        {
            // The neighbour lives in the same store, so the imports come with the store.
            var imports = new Imports();
            var saved = new SavedStart(p, version);
            error = Tests.End(() =>
            {
                Instance i = saved.Start(
                    module,
                    imports,
                    () =>
                    {
                        store = new Store(limits ?? Few());
                        neighbour = Neighbour(store);
                        With(store, imports);
                        return store;
                    },
                    x =>
                    {
                        firsts++;
                        x.Call("change", 3);
                    }
                );
                sum = i.Call("sum", 0);
            });
            was = saved.WasRestored;
            not = saved.SaveError;
        };
        go(path, 1, null);
        long right = sum;
        t.Same("the first start", error + was + not + firsts, "False1");
        go(path, 1, null);
        t.Same("the second start", error + was + (sum == right) + firsts, "TrueTrue1");
        byte[] file = File.ReadAllBytes(path + ".0");
        var random = new Random(seed);
        string bad = "",
            without = "";
        int wents = 0;
        for (int k = 0; k < 3000; k++)
        {
            byte[] b = (byte[])file.Clone();
            bool sumIsRight = (k & 1) == 0;
            if (k % 5 == 0)
                Array.Resize(ref b, random.Next(b.Length));
            for (int n = random.Next(1, 4); n > 0 && b.Length > 8; n--)
                if (random.Next(2) == 0)
                    b[random.Next(b.Length)] ^= (byte)random.Next(1, 256);
                else
                    BitConverter
                        .GetBytes(edges[random.Next(edges.Length)])
                        .CopyTo(b, random.Next(Math.Min(b.Length / 4 - 1, 70)) * 4);
            if (sumIsRight && b.Length > 8)
            {
                BitConverter.GetBytes(1).CopyTo(b, b.Length - 8);
                BitConverter.GetBytes(Reader.Sum(b, b.Length - 4)).CopyTo(b, b.Length - 4);
            }
            foreach (string f in Directory.GetFiles(folder))
                File.Delete(f);
            File.WriteAllBytes(path + "." + (k >> 1 & 1), b);
            go(path, 1, null);
            if (was)
                wents++;
            if (!Tests.IsTrap(error))
                bad = error;
            if (!sumIsRight && !b.SequenceEqual(file) && (was || sum != right || error != ""))
                without = "file " + k + ": " + was + error;
            string mine = Tests.End(() => neighbour.Call("mine"));
            if (mine != "")
                bad = "neighbour: " + mine;
        }
        t.Same("damaged files of a start", bad, "");
        t.Same("a damaged file with a wrong sum", without, "");
        t.Note(wents + " of 1500 damaged files with a right sum went on");
        foreach (string f in Directory.GetFiles(folder))
            File.Delete(f);
        go(path, 1, null);
        firsts = 0;
        using (new FileStream(path + ".0", FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            go(path, 1, null);
            t.Same("a file that another program has open", error + was + firsts, "False1");
        }
        go(path, 2, null);
        t.Same("another version", error + was, "False");
        go(path, 2, null);
        t.Same("and again", error + was, "True");
        go(Path.Combine(folder, "none", "state"), 1, null);
        t.Same("no folder", error + was + (not != null), "FalseTrue");
        go("/sys/state", 1, null);
        t.Same("no rights", error + was + (not != null), "FalseTrue");
        // What two starts at once leave is whole or not there.
        string two = "";
        for (int k = 0; k < 300; k++)
        {
            foreach (string f in Directory.GetFiles(folder))
                File.Delete(f);
            var threads = new System.Threading.Thread[2];
            for (int n = 0; n < 2; n++)
                (
                    threads[n] = new System.Threading.Thread(() =>
                    {
                        string end = Tests.End(() =>
                            new SavedStart(path, 3).Start(other, null, () => new Store(Few()), x => x.Call("begin"))
                        );
                        if (end != "")
                            two = end;
                    })
                ).Start();
            foreach (var x in threads)
                x.Join();
        }
        t.Same("two starts at once", two, "");
    }
#endif
}
