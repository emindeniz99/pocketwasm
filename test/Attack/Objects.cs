// Garbage collection and typed references: attack objects FOLDER [KNOWN]. FOLDER has the modules of programs/objects.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PocketWasm;
using static Build;

static class Objects
{
    public static void All(string folder, Tests t)
    {
#if !WASM_NO_GC
        Func<string, Module> read = name => new Module(File.ReadAllBytes(Path.Combine(folder, name + ".wasm")));
        Thieves(t, read);
        Store_(t, read);
        Types(t, read);
#if !WASM_NO_SNAPSHOTS
        Typed(t, read);
#endif
        Shared(t, read);
#endif
    }

#if !WASM_NO_GC
    static readonly byte[] none = null;

    // ---- C# carries an object from one module to another, which says that it is of another type

    static void Thieves(Tests t, Func<string, Module> read)
    {
        var store = new Store();
        Instance victim = new Instance(read("victim"), null, store),
            thief = new Instance(read("thief"), null, store);
        long r = victim.Call("make");
        string end = Misbehave.End(() =>
        {
            long at = thief.Call("look", r, 4242);
            if (at > 0)
                throw new Exception("found the secret in field " + at);
        });
        long found = 0;
        try
        {
            found = thief.Call("look", r, 4242);
        }
        catch (Exception) { }
        t.Check(
            "argument-of-another-type-is-read",
            end != "returned" && found == 0,
            "ends with " + end + ", the number of another object is found at field " + found
        );
        Misbehave.End(() => thief.Call("change", r));
        t.Same("argument-of-another-type-is-written", victim.Call("secret") + "", "4242");
        string kind = Misbehave.End(() => thief.Call("takes", r));
        t.Check("argument-that-is-no-array", kind != "returned", "a structure is taken as an array with a length");
        t.Check(
            "argument-null-for-a-type-without-null",
            Misbehave.End(() => thief.Call("takes", 0)) != "returned",
            "null is taken"
        );
    }

    // ---- what a store does between calls

    static void Store_(Tests t, Func<string, Module> read)
    {
        Module shares = read("shares");
        // A game gives a module one of its objects in each frame.
        var store = new Store(new Limits { Bytes = 4 << 20 });
        var one = new Instance(shares, null, store);
        var mine = new object();
        int calls = 0;
        string end = Misbehave.End(() =>
        {
            for (; calls < 400000; calls++)
                one.Call("nothing", store.Reference(mine));
        });
        t.Check(
            "a reference of C# for each call",
            end == "returned",
            end + " after " + calls + " calls that keep nothing"
        );

        // After a call that ran out of fuel.
        store = new Store(new Limits { Fuel = 100000 });
        one = new Instance(shares, null, store);
        Misbehave.End(() => one.Call("endless"));
        t.Same("collect after a call without fuel", Misbehave.End(() => store.Collect()), "returned");
        t.Same(
            "a new instance after a call without fuel",
            Misbehave.End(() => new Instance(shares, null, store)),
            "returned"
        );
        store = new Store(new Limits { Fuel = 100000 });
        one = new Instance(shares, null, store);
        one.Call("waste", 10);
        int times = 0;
        string again = Misbehave.End(() =>
        {
            for (; times < 10000; times++)
                store.Collect();
        });
        t.Check("collect in each frame", again == "returned", again + " after " + times + " times without a call");
    }

    // ---- types

    static void Types(Tests t, Func<string, Module> read)
    {
        // A thief with so many types that the number of $big in the store is that of the victim's $small plus 2^20. Its $holder looks like the victim's then, and a cast takes one for the other.
        var store = new Store(new Limits { Bytes = 1L << 30 });
        var victim = new Instance(read("victim"), null, store);
        victim.Call("make");
        var b = new Build();
        int known = 3 + 1; // The victim's types: $small 0, $holder 1 and those of its two kinds of functions.
        byte[] letters = { 0x7F, 0x7E, 0x7D, 0x7C, 0x7B, 0x70, 0x6F, 0x69 };
        int fill = (1 << 20) - known;
        for (int i = 0; i < fill; i++)
        {
            var p = new byte[7];
            for (int k = 0, x = i; k < 7; k++, x >>= 3)
                p[k] = letters[x & 7];
            b.Add(1, 0x60, 7, p, 0);
        }
        b.Add(1, 0x5F, 12, Repeat(12, I32, 1)); // $big
        b.Add(1, 0x5F, 1, 0x63, S(fill), 1); // $holder of a $big
        b.Add(1, 0x60, 0, 1, 0x6E);
        b.Add(1, 0x60, 1, I32, 1, I32);
        b.Add(2, "v", "holder", 0, U(fill + 2));
        b.Function(fill + 3, none, 0x10, 0, 0xFB, 22, S(fill + 1), 0xFB, 2, U(fill + 1), 0, 0xFB, 2, U(fill), 4)
            .Export("f", 0, 1);
        byte[] file = b.Bytes();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        long got = 0;
        string end = Misbehave.End(() =>
        {
            var thief = new Instance(
                new Module(file, true, 1 << 30), // a million types count some 400 MB
                new Imports().Add("v", "holder", victim.Export("holder")),
                store
            );
            got = thief.Call("f", 0);
        });
        t.Note(
            "  a file of "
                + (file.Length >> 20)
                + " MB with "
                + (fill + 4)
                + " types: "
                + watch.ElapsedMilliseconds
                + " ms, "
                + store.BytesUsed / 1024
                + " KB counted, ends with "
                + end
        );
        t.Check(
            "types that differ by 2^20",
            end == "Trap",
            "a cast to a type that the object is not of: " + end + ", and reads " + got + " from another object"
        );
    }

#if !WASM_NO_SNAPSHOTS
    static void Typed(Tests t, Func<string, Module> read)
    {
        // A damaged state that puts a function of another type into a variable: call_ref does not look at the type.
        Module m = read("typed");
        var one = new Instance(m);
        byte[] state = one.Save();
        string bad = "";
        for (int at = 20; at < state.Length; at++)
        for (int x = 0; x < 5; x++)
        {
            var changed = (byte[])state.Clone();
            changed[at] = (byte)x;
            Instance i = null;
            long got = 0;
            string end = Misbehave.End(() =>
            {
                i = Instance.FromState(changed, m);
                got = i.Call("call", 5);
            });
            if (end == "returned" && got != 6)
                bad += "byte " + at + " = " + x + " gives " + got + "; ";
            else if (end != "returned" && end != "Malformed" && end != "Trap" && end != "Limit")
                bad += "byte " + at + " = " + x + ": " + end + "; ";
        }
        t.Same("a state with a function of another type", bad, "");
    }
#endif

    // ---- objects that C# and a module share, against a model of them in C#

    sealed class Node
    {
        public int X;
        public object C;
        public Node Next,
            More;
        public int Slot = -1;
    }

    static void Shared(Tests t, Func<string, Module> read)
    {
        var random = new Random(3);
        string bad = "";
        int full = 0;
        for (int round = 0; round < 60 && bad == ""; round++)
        {
            // In every second round there is so little memory that calls end at the limit, some of them in the middle of a collection. What the model knows has to be there afterwards.
            var store = new Store(new Limits { Bytes = round % 2 == 0 ? 1 << 20 : 80000 + round * 3000 });
            var one = new Instance(read("shares"), null, store);
            var held = new List<KeyValuePair<Held, Node>>();
            var table = new Node[64];
            Func<Node, long, string> same = null;
            int depth = 0;
            same = (n, r) =>
            {
                if (n == null)
                    return r == 0 ? null : "something instead of null";
                if (r == 0)
                    return "null instead of " + n.X;
                if (one.Call("x", r) != n.X)
                    return one.Call("x", r) + " instead of " + n.X;
                if (store.Object(one.Call("c", r)) != n.C)
                    return "another object of C# in " + n.X;
                if (depth > 6)
                    return null;
                depth++;
                string s = same(n.Next, one.Call("next", r)) ?? same(n.More, one.Call("more", r));
                depth--;
                return s;
            };
            for (int step = 0; step < 1500 && bad == ""; step++)
            {
                try
                {
                    switch (random.Next(8))
                    {
                        case 0:
                        case 1:
                            {
                                var c = random.Next(2) == 0 ? new object() : null;
                                int x = random.Next(1000);
                                var other =
                                    held.Count > 0
                                        ? held[random.Next(held.Count)]
                                        : new KeyValuePair<Held, Node>(null, null);
                                var n = new Node
                                {
                                    X = x,
                                    C = c,
                                    Next = table[x & 63],
                                    More = other.Value,
                                };
                                held.Add(
                                    new KeyValuePair<Held, Node>(
                                        store.Hold(
                                            one.Call(
                                                "make",
                                                x,
                                                store.Reference(c),
                                                other.Key == null ? 0 : other.Key.Reference
                                            )
                                        ),
                                        n
                                    )
                                );
                            }
                            break;
                        case 2:
                            if (held.Count > 0)
                            {
                                int i = random.Next(held.Count),
                                    s = random.Next(64);
                                one.Call("put", s, held[i].Key.Reference);
                                table[s] = held[i].Value;
                            }
                            break;
                        case 3:
                            if (held.Count > 5)
                                held.RemoveAt(random.Next(held.Count));
                            break;
                        case 4:
                            one.Call("waste", random.Next(20000));
                            break;
                        case 5:
                            store.Collect();
                            break;
                        case 6:
                            if (held.Count > 1)
                            {
                                int i = random.Next(held.Count),
                                    k = random.Next(held.Count);
                                one.Call("link", held[i].Key.Reference, held[k].Key.Reference);
                                held[i].Value.Next = held[k].Value;
                            }
                            break;
                        default:
                            {
                                int s = random.Next(64);
                                bad = same(table[s], one.Call("get", s)) ?? "";
                                if (bad == "" && held.Count > 0)
                                {
                                    int i = random.Next(held.Count);
                                    bad = same(held[i].Value, held[i].Key.Reference) ?? "";
                                }
                                if (random.Next(20) == 0)
                                    GC.Collect();
                            }
                            break;
                    }
                }
                catch (WasmTrap e)
                {
                    if (e.Kind != TrapKind.Limit)
                        bad = e.ToString();
                    else
                    {
                        full++;
                        held.RemoveRange(0, held.Count / 2);
                    }
                }
                catch (Exception e)
                {
                    bad = e.ToString();
                }
                if (store.BytesUsed > 1 << 20)
                    bad = "more memory than the limit";
            }
            if (bad != "")
                bad = "round " + round + ": " + bad;
        }
        t.Same("objects that C# and a module share", bad, "");
        t.Note("  " + full + " calls ended at the limit of the memory in between");
    }
#endif
}
