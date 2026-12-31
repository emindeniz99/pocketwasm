// What a reading of each file of src/PocketWasm put into question, line by line.
using System;
using System.Diagnostics;
using System.IO;
using PocketWasm;
using static Build;

static class Lines
{
    static readonly byte[] none = null;

    public static void All(string folder, Tests t)
    {
        Reading(t);
        Large(t);
        Time(t);
        Counted(t);
#if !WASM_NO_GC
        Func<string, Module> read = name => new Module(File.ReadAllBytes(Path.Combine(folder, name + ".wasm")));
        Casts(t, read);
        Heap(t, read);
        Drift(t);
#endif
    }

    // ---- Module.cs, Reader.cs: numbers at the edge

    static void Reading(Tests t)
    {
        t.Same(
            "a start function 2^32 - 1",
            Misbehave.End(() => new Module(new Build().Type().Function(0, none).Add(8, U(uint.MaxValue)).Bytes())),
            "Invalid"
        );
        t.Same(
            "an import of a table with a first value",
            Misbehave.End(() => new Module(new Build().Add(2, "e", "t", 1, 0x40, 0, Func, 0, 1).Bytes())),
            "Malformed"
        );
        // The standard reads an offset as a number of 64 bits for each memory, so it may take ten bytes: 0 here, in six.
        t.Same(
            "an offset in six bytes",
            Misbehave.End(() =>
                new Module(
                    new Build()
                        .Type()
                        .Add(5, 0, 1)
                        .Function(0, none, 0x41, 0, 0x28, 2, 0x80, 0x80, 0x80, 0x80, 0x80, 0, 0x1A)
                        .Bytes()
                )
            ),
            "returned"
        );
        // Too large for an address of 32 bits, which the official tests call invalid (address.wast).
        t.Same(
            "an offset of 2^32",
            Misbehave.End(() =>
                new Module(
                    new Build()
                        .Type()
                        .Add(5, 0, 1)
                        .Function(0, none, 0x41, 0, 0x28, 2, 0x80, 0x80, 0x80, 0x80, 0x10, 0x1A)
                        .Bytes()
                )
            ),
            "Invalid"
        );
        t.Same(
            "an export 2^32 - 1",
            Misbehave.End(() =>
                new Module(new Build().Type().Function(0, none).Add(7, "f", 0, U(uint.MaxValue)).Bytes())
            ),
            "Invalid"
        );
    }

    // ---- more than a gigabyte: sizes near 2^31

    static void Large(Tests t)
    {
        // plant.py gives .NET a limit. To reach it can end the whole program, and not only this test.
        if (System.Environment.GetEnvironmentVariable("DOTNET_GCHeapHardLimit") != null)
        {
            t.Note("  no room for a memory of 1.3 GB");
            return;
        }
        var limits = new Limits { Bytes = 1L << 32 };
        byte[] b = new Build()
            .Type("iii")
            .Type("i", "i")
            .Add(5, 0, U(20000))
            .Function(0, none, 0x20, 0, 0x20, 1, 0x20, 2, 0xFC, 11, 0)
            .Function(0, none, 0x20, 0, 0x20, 1, 0x20, 2, 0xFC, 10, 0, 0)
            .Function(1, none, 0x20, 0, 0x2D, 0, 0)
            .Export("fill", 0, 0)
            .Export("copy", 0, 1)
            .Export("get", 0, 2)
            .Bytes();
        Instance one = null;
        string made = Misbehave.End(() => one = Misbehave.Make(b, null, limits));
        if (one == null)
        {
            t.Note("  no room for a memory of 1.3 GB: " + made);
            return;
        }
        int size = 20000 << 16;
        // In pieces the memory is only asked for here.
        string filled = Misbehave.End(() => one.Call("fill", 0, 7, size));
        if (filled.StartsWith("Limit"))
        {
            t.Note("  no room to fill a memory of 1.3 GB");
            return;
        }
        t.Same("memory.fill of 1.3 GB", filled + " " + one.Call("get", size - 1), "returned 7");
        t.Same("memory.copy of 1.3 GB", Misbehave.End(() => one.Call("copy", 0, 1, size - 1)), "returned");
#if !WASM_NO_SNAPSHOTS
        t.Same(
            "save of 1.3 GB",
            Misbehave.End(() =>
            {
                byte[] s = one.Save();
                if (s.Length < size)
                    throw new InvalidDataException();
            }),
            "returned"
        );
#endif
    }

    // ---- work for a few bytes of the file

    static void Time(Tests t)
    {
#if !WASM_NO_FUNCTION_REFERENCES && !WASM_NO_TAIL_CALLS
        // As for return_call: 1.2 * 10^9 types to compare.
        string end = "";
        long ms = 0;
        ms = Misbehave.Milliseconds(() =>
            end = Misbehave.End(() =>
                new Module(
                    new Build().Type(U(0), Types(1000, I32)).Function(0, none, 0x00, Repeat(1200000, 0x15, 0)).Bytes()
                )
            )
        );
        t.Check("work that is not counted: return_call_ref", end == "Limit", end + " after " + ms + " ms");
#endif
#if !WASM_NO_GC
        // To compile an operation on a structure should not take longer because the structure has more fields.
        Func<int, long> time = fields =>
        {
            var one = Misbehave.Make(
                new Build()
                    .Add(1, 0x5F, U(fields), Repeat(fields, I32, 0))
                    .Type()
                    .Function(1, Join(1, 1, 0x63, 0), Repeat(300000, 0x20, 0, 0xFB, 2, 0, 0, 0x1A))
                    .Export("f", 0, 0)
                    .Bytes()
            );
            return Misbehave.Milliseconds(() => one.Call("f"));
        };
        time(1);
        long few = time(1),
            many = time(10000);
        t.Check(
            "a structure with many fields",
            many < 5 * few + 200,
            "a function of 2 MB: " + few + " ms to compile with 1 field, " + many + " ms with 10,000"
        );
#endif
    }

    // ---- what an instance takes and nobody counts

    static void Counted(Tests t)
    {
        const long limit = 4 << 20;
        var b = new Build().Type();
        var module = new Module(
            Join(
                new Build().Bytes(),
                1,
                Sized(Join(U(1000000), Repeat(1000000, 0x60, 0, 0))),
                9,
                Sized(Join(U(500000), Repeat(500000, 1, 0, 0)))
            )
        );
        string end = "";
        long kept = Misbehave.Kept(
            () =>
            {
                Instance one = null;
                end = Misbehave.End(() => one = new Instance(module, null, new Store(new Limits { Bytes = limit })));
                return one;
            },
            out long counted
        );
        t.Check(
            "memory: types and segments of an instance",
            kept < limit * 2,
            end + ", keeps " + (kept >> 20) + " MB, counts " + (counted >> 10) + " KB, limit " + (limit >> 20) + " MB"
        );
    }

    static byte[] Sized(byte[] body)
    {
        return Join(U(body.Length), body);
    }

#if !WASM_NO_GC
    // ---- Objects.cs, castPlace

    static void Casts(Tests t, Func<string, Module> read)
    {
        var one = new Instance(read("reopened"));
        foreach (string name in new[] { "if", "block" })
        {
            // 0 goes over the jump for the one, 1 for the other: then the object is not of the type and the function gives -1.
            long over = name == "if" ? 1 : 0;
            long got = 0;
            t.Same(
                "reopened-" + name + "-jumps",
                Misbehave.End(() => got = one.Call(name, over)) + " " + got,
                "returned -1"
            );
            got = 0;
            string end = Misbehave.End(() => got = one.Call(name, 1 - over));
            t.Check(
                "a cast behind a block that ended: " + name,
                end == "Trap",
                "an object of another type passes ref.cast, and its fields read as " + got + ": " + end
            );
        }
    }

    // ---- Heap.cs, Snapshot.cs

    static void Heap(Tests t, Func<string, Module> read)
    {
        Module m = read("lines");
        // A number of C# that is no reference. A call refuses it: Store.Known.
        var store = new Store();
        var one = new Instance(m, new Imports().Add("e", "x", new Global(store, 'e', 0)), store);
        one.Call("push", 3);
        one.Call("fill");
        string bad = "";
        for (int x = 2; x < 400; x += 2)
        {
            long got = 0;
            string end = Misbehave.End(() =>
                got = new Instance(m, new Imports().Add("e", "x", new Global(store, 'e', x)), store).Call("number")
            );
            if (end == "returned")
            {
                bad = "the number " + x + " is taken as an object of another instance, and its field reads " + got;
                break;
            }
        }
        t.Same("a number of C# in a global", bad, "");

        var imports = new Func<Store, Imports>(s => new Imports().Add("e", "x", new Global(s, 'e', 0)));
#if !WASM_NO_SNAPSHOTS
        // A damaged state: a whole number of 31 bits in a variable for structures.
        store = new Store();
        byte[] state = new Instance(m, imports(store), store).Save();
        bad = "";
        for (int at = 8; at + 4 <= state.Length && bad == ""; at += 4)
        {
            var changed = (byte[])state.Clone();
            changed[at] = 21;
            long got = 0;
            var fresh = new Store();
            string end = Misbehave.End(() =>
            {
                Instance i = Instance.FromState(changed, m, imports(fresh), fresh);
                i.Call("fill");
                got = i.Call("read");
            });
            if (end == "returned")
                bad =
                    "byte "
                    + at
                    + " = 21, and the field of a structure reads "
                    + got
                    + " out of the middle of an array";
        }
        t.Same("a state with a whole number for a structure", bad, "");
#endif
        // An array that needs a larger heap, with fuel for the array and not for the heap.
        Func<Limits, Store, Instance, long> fit = (limits, s, i) =>
        {
            limits.Fuel = 1000000000;
            Misbehave.End(() => i.Call("push", 100000000));
            i.Call("clear");
            return s.BytesUsed;
        };
        foreach (bool before in new[] { false, true })
        {
            var limits = new Limits { Bytes = 16 << 20, Fuel = 12500 };
            store = new Store(limits);
            one = new Instance(m, imports(store), store);
            string end = "";
            if (before)
                for (int i = 0; i < 100; i++)
                    end = Misbehave.End(() => one.Call("array", 40000));
            long used = store.BytesUsed;
            if (before)
                t.Check(
                    "a heap that does not grow without fuel",
                    used < 1 << 20,
                    "after 100 calls that failed (" + end + ") " + (used >> 10) + " KB count, and nothing is there"
                );
        }
    }

    // ---- Exceptions.cs, Reference: what a collection without fuel leaves uncounted

    static void Drift(Tests t)
    {
#if !WASM_NO_EXCEPTIONS
        // Exceptions of 1000 values that nobody keeps, for ever. A table makes a collection dear, so that the fuel often ends there.
        byte[] drop = Join(0x02, Exn, 0x1F, 0x40, 1, 3, 0, Repeat(1000, 0x42, 1), 0x08, 0, 0x0B, 0x00, 0x0B, 0x1A);
        var limits = new Limits { Bytes = 2 << 20 };
        var one = Misbehave.Make(
            new Build()
                .Type()
                .Type(Types(1000, I64), U(0))
                .Add(13, 0, 1)
                .Add(4, Exn, 0, U(60000))
                .Function(0, none, 0x03, 0x40, drop, 0x0C, 0, 0x0B)
                .Function(0, none)
                .Export("fill", 0, 0)
                .Export("nothing", 0, 1)
                .Bytes(),
            null,
            limits
        );
        var random = new Random(7);
        limits.Fuel = 3000000;
        Misbehave.End(() => one.Call("fill"));
        one.Call("nothing");
        one.Store.Collect();
        long before = one.Store.BytesUsed,
            least = before;
        for (int i = 0; i < 1500; i++)
        {
            limits.Fuel = random.Next(100000, 500000);
            Misbehave.End(() => one.Call("fill"));
            limits.Fuel = 3000000;
            one.Call("nothing");
            one.Store.Collect();
            least = Math.Min(least, one.Store.BytesUsed);
        }
        t.Check(
            "exceptions that were never counted",
            least >= before,
            "after a collection "
                + before
                + " bytes count, and after 1500 calls that ran out of fuel "
                + least
                + ": the store may take so much more than its limit"
        );
#endif
    }
#endif
}
