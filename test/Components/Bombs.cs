// components bombs [PART PARTS]: small files that ask for much. Each has to end in a WasmTrap, soon, and within the memory that the game allows.
// PART PARTS: only each PARTS-th one, from PART on. A browser gives memory back between two frames only, so unity/Trial takes a frame for each part.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using PocketWasm;

static class Bombs
{
    static byte[] U(long n)
    {
        var r = new List<byte>();
        do
        {
            int b = (int)(n & 127);
            n >>= 7;
            r.Add((byte)(n != 0 ? b | 128 : b));
        } while (n != 0);
        return r.ToArray();
    }

    // int: a byte. byte[]: as it is. string: a name.
    static byte[] Join(params object[] parts)
    {
        var r = new List<byte>();
        foreach (object p in parts)
            if (p is int i)
                r.Add((byte)i);
            else if (p is byte[] b)
                r.AddRange(b);
            else
            {
                byte[] t = Encoding.UTF8.GetBytes((string)p);
                r.AddRange(U(t.Length));
                r.AddRange(t);
            }
        return r.ToArray();
    }

    static byte[] Section(int id, params object[] parts)
    {
        byte[] b = Join(parts);
        return Join(id, U(b.Length), b);
    }

    static byte[] File(params object[] parts)
    {
        return Join(new byte[] { 0, 0x61, 0x73, 0x6D, 13, 0, 1, 0 }, Join(parts));
    }

    static byte[] Many(int count, Func<int, byte[]> one)
    {
        var r = new List<byte>();
        for (int i = 0; i < count; i++)
            r.AddRange(one(i));
        return r.ToArray();
    }

    const int List = 0x70,
        Tuple = 0x6F,
        Record = 0x72,
        Enum = 0x6D,
        U8 = 0x7D,
        U32 = 0x79;

    // A number of a type as a type of a value: it has a sign, for the simple types are below 0.
    static byte[] T(int i)
    {
        var r = new List<byte>();
        for (; i > 63; i >>= 7)
            r.Add((byte)(i & 127 | 128));
        r.Add((byte)i);
        return r.ToArray();
    }

    static int wrong,
        part,
        parts = 1,
        next;

    // il2cpp stops the program at the function that counts everything, so there this is only what is there now.
    static long Taken()
    {
#if NET
        return GC.GetAllocatedBytesForCurrentThread();
#else
        return GC.GetTotalMemory(false);
#endif
    }

    // end: how it has to end, also without a check.
    static void Try(string name, Func<byte[]> file, bool mayWork = false, string end = null)
    {
        if (next++ % parts != part)
            return;
        byte[] bytes = file();
        for (int check = 1; check >= 0; check--)
        {
            var watch = Stopwatch.StartNew();
            long before = Taken();
            string how;
            try
            {
                var one = new ComponentFile(bytes, check == 1, 64 << 20);
                new ComponentInstance(one, null, new Store(new Limits { Bytes = 64 << 20, Fuel = 100000000 }));
                how = "works";
#if !WASM_NO_VALIDATOR
                if (!mayWork && check == 1)
                    wrong++;
#endif
            }
            catch (WasmTrap e)
            {
                how = e.Kind + ": " + e.Message;
            }
            catch (Exception e)
            {
                how = "WRONG " + e.GetType().Name + ": " + e.Message;
                wrong++;
            }
            if (end != null && !how.StartsWith(end))
            {
                how = "WRONG, another end: " + how;
                wrong++;
            }
            double seconds = watch.Elapsed.TotalSeconds;
            long took = Taken() - before >> 20;
            if (seconds > 4 || took > 1000)
            {
                how = "WRONG, too much: " + how;
                wrong++;
            }
            Console.WriteLine(
                name
                    + (check == 1 ? "" : ", not checked")
                    + ", "
                    + bytes.Length
                    + " bytes: "
                    + how
                    + "; "
                    + seconds.ToString("0.00")
                    + " s, "
                    + took
                    + " MB"
            );
        }
    }

    public static int Run(string[] a)
    {
        next = wrong = part = 0;
        parts = 1;
        if (a.Length > 2)
        {
            part = int.Parse(a[1]);
            parts = int.Parse(a[2]);
        }
        // Each type has the one before twice in it.
        Try("types that double", () =>
            File(
                Section(
                    7,
                    U(100),
                    0x72,
                    1,
                    "a",
                    U8,
                    Many(99, i => i % 2 == 0 ? Join(Tuple, 2, T(i), T(i)) : Join(List, T(i)))
                )
            )
        );
        // The same, small in memory because of the lists, and compared again and again.
        byte[] doubling = Section(
            7,
            U(41),
            0x72,
            1,
            "a",
            U8,
            Many(40, i => i % 2 == 0 ? Join(Tuple, 2, T(i), T(i)) : Join(List, T(i)))
        );
        Try("types that double, exported often", () =>
            File(doubling, Section(11, U(3000), Many(3000, i => Join(0, "e" + i, 3, U(31), 0))))
        );
        // Each component makes two instances of the one before.
        Try("instances that double", () =>
            File(
                Many(40, i =>
                    Section(
                        4,
                        i == 0 ? File() : File(Section(6, 1, 4, 2, 1, U(i - 1)), Section(5, 2, 0, 0, 0, 0, 0, 0))
                    )
                ),
                Section(5, 1, 0, 39, 0)
            )
        );
        // The same with types only: what an instance exports is two of the one before.
        Try("types of instances that double", () =>
            File(
                Section(7, U(1), 0x42, 0),
                Many(40, i => Section(7, 1, 0x42, 3, 2, 3, 2, 1, U(i), 4, 0, "a", 5, 0, 4, 0, "b", 5, 0))
            )
        );
        Try("resources in types that double", () =>
            File(
                Section(7, U(1), 0x42, 1, 4, 0, "r", 3, 1),
                Many(40, i => Section(7, 1, 0x42, 3, 2, 3, 2, 1, U(i), 4, 0, "a", 5, 0, 4, 0, "b", 5, 0)),
                Section(10, 1, 0, "i", 5, 40)
            )
        );
        // Types in each other: as many as the limit allows work, and one more is refused, with a check or without. Nobody can catch the stack overflow of a type that is too deep.
        foreach (int n in new[] { 99, 100, 100000 })
        {
            bool works = n < 100;
            Try(
                "lists in each other, " + n,
                () => File(Section(7, U(n), List, U8, Many(n - 1, i => Join(List, T(i))))),
                works,
                works ? null : "Limit: types inside"
            );
            Try(
                "instances in each other, " + n,
                () =>
                    File(Section(7, U(n + 1), 0x42, 0, Many(n, i => Join(0x42, 2, 2, 3, 2, 1, U(i), 4, 0, "a", 5, 0)))),
                works,
                works ? null : "Limit: types inside"
            );
        }
        // Two towers of types, each with a type of the floor below as an export. They are the same, and to see it must not take twice as long for each floor.
        byte[] tower(int from, int n)
        {
            return Join(0x42, 0, Many(n - 1, i => Join(0x42, 2, 2, 3, 2, 1, U(from + i), 4, 0, "a", 3, 0, 0)));
        }
        Try(
            "towers of types that are compared",
            () =>
                File(
                    Section(7, U(120), tower(0, 60), tower(60, 60)),
                    Section(11, 1, 0, "e", 3, U(59), 1, 3, 0, U(119))
                ),
            true
        );
        Try("components in each other", () =>
        {
            byte[] deep = File();
            for (int i = 0; i < 2000; i++)
                deep = File(Section(4, deep));
            return deep;
        });
        Try("types in each other", () => File(Section(7, 1, Many(20000, i => new byte[] { 0x41, 1, 1 }), 0x41, 0)));
        Try("a list of 2^28 lists", () =>
            File(Section(7, 3, 0x67, U8, U((1 << 28) - 1), 0x67, 0, U((1 << 28) - 1), 0x67, 1, U((1 << 28) - 1)))
        );
        Try("a count of 2^32 - 1", () => File(Section(7, U(uint.MaxValue))));
        Try("an enum of 100,000 names, compared 10,000 times", () =>
            File(
                Section(7, U(1), Enum, U(100000), Many(100000, i => Join("n" + i))),
                Section(11, U(10000), Many(10000, i => Join(0, "e" + i, 3, U(0), 1, 3, 0, 0)))
            )
        );
        Try("a million empty instances", () => File(Section(2, U(1000000), Many(1000000, i => new byte[] { 1, 0 }))));
        // A module with 10,000 exports, 10,000 times.
        byte[] module = Join(
            new byte[] { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0 },
            Section(1, 1, 0x60, 0, 0),
            Section(3, 1, 0),
            Section(7, U(10000), Many(10000, i => Join("e" + i, 0, 0))),
            Section(10, 1, 2, 0, 0x0B)
        );
        Try("10,000 exports, 10,000 times", () =>
            File(Section(1, module), Section(2, U(10000), Many(10000, i => new byte[] { 0, 0, 0 })))
        );
        // A module whose start function never ends.
        Try("a start that never ends", () =>
            File(
                Section(
                    1,
                    new byte[] { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0 },
                    Section(1, 1, 0x60, 0, 0),
                    Section(3, 1, 0),
                    Section(8, 0),
                    Section(10, 1, 7, 0, 3, 0x40, 0x0C, 0, 0x0B, 0x0B)
                ),
                Section(2, 1, 0, 0, 0)
            )
        );
        // Without the check: a component that starts itself.
        Try("a component that gets itself", () =>
            File(
                Section(
                    4,
                    File(Section(7, 1, 0x41, 0), Section(10, 1, 0, "c", 4, 0), Section(5, 1, 0, 0, 1, "c", 4, 0))
                ),
                Section(5, 1, 0, 0, 1, "c", 4, 0)
            )
        );
        Console.WriteLine(wrong + " bombs did harm");
        return wrong > 0 ? 1 : 0;
    }
}
