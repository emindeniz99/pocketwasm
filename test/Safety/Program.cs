// A module can do nothing but end in a WasmTrap, within its limits: safety attacks | callbacks | edges | damage SEED COUNT FILE... [-off]
//   attacks: modules that want too much time, memory or stack, or that make reading, checking or compiling slow.
//   callbacks: functions of C# that call back, throw, catch and change things meanwhile.
//   edges: what the official tests leave out: the limits themselves, what costs how much, wrong modules that no test there has.
//   damage: random damage to the modules of the files (.wasm, or what test/Random/make.js wrote). -off: without the validator.
// Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only. Ends with 1 when something is wrong.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using PocketWasm;
using static Build;
using BindingFlags = System.Reflection.BindingFlags;
using FieldInfo = System.Reflection.FieldInfo;

static class Program
{
    static int tests,
        wrong;

    static void Check(bool good, string what)
    {
        tests++;
        if (good)
            return;
        wrong++;
        Console.WriteLine("WRONG " + what);
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (a[0] == "attacks")
            Attacks(a.Length > 1 ? a[1] : "");
        else if (a[0] == "callbacks")
            Callbacks();
        else if (a[0] == "edges")
            Edges();
        else
            Damage(a);
        Console.WriteLine(tests + " tests, " + wrong + " wrong");
        return wrong > 0 || tests == 0 ? 1 : 0;
    }

    // ---- attacks

    static string only;

    // Two times what a slow phone would take is still a second here.
    // SLOWER: how many times as much an emulator may take.
    static readonly int Slower = int.Parse(Environment.GetEnvironmentVariable("SLOWER") ?? "1"),
        MostMilliseconds = 3000 * Slower;

    // Reads the module, starts it and calls "f". kind: how it has to end, or null for any end. Fuel: 20 million steps, which are some tenths of a second.
    static void Attack(string name, TrapKind? kind, Func<byte[]> make, Imports imports = null, Limits limits = null)
    {
        if (!name.Contains(only))
            return;
        byte[] b = make();
        limits = limits ?? new Limits { Fuel = 20000000, Bytes = 64 << 20 };
        foreach (bool check in new[] { true, false })
        {
            bool isSecond = false;
            again:
            GC.Collect();
            string end = "returned",
                step = "read";
            long before = GC.GetTotalMemory(true),
                most;
            var w = Watch.StartNew();
            long read = 0;
            object keep = null;
            bool good = kind == null;
            try
            {
                var module = new Module(b, check, 64 << 20);
                keep = module;
                read = w.ElapsedMilliseconds;
                step = "start";
                var instance = new Instance(module, imports, new Store(limits));
                keep = instance;
                step = "call";
                if (instance.Export("f") != null)
                    instance.Call("f");
            }
            catch (WasmTrap e)
            {
                end = e.Kind + ", " + e.Message;
                good = kind == null || kind == e.Kind;
                if (e.InnerException != null && !(e.InnerException is IndexOutOfRangeException))
                {
                    good = false;
                    end += " by " + e.InnerException;
                }
            }
            catch (Exception e)
            {
                good = false;
                end = e.ToString();
            }
            long time = w.ElapsedMilliseconds;
            most = GC.GetTotalMemory(false) - before;
            GC.KeepAlive(keep);
            // Other tests run beside this one. The faster one of two runs says how long it takes.
            if (time > MostMilliseconds && !isSecond)
            {
                isSecond = true;
                goto again;
            }
            if (time > MostMilliseconds || most > 700 << 20)
                good = false;
            // Without the validator another end is right too: it says no later or never.
            if (!check && !good && time <= MostMilliseconds && most <= 700 << 20 && !end.Contains("Exception"))
                good = true;
            Check(good, name + (check ? "" : " (not checked)") + " wants " + kind);
            Console.WriteLine(
                (name + (check ? "" : ", not checked")).PadRight(58)
                    + (b.Length / 1024 + " KB").PadLeft(9)
                    + (read + " + " + (time - read) + " ms").PadLeft(16)
                    + (most / 1048576 + " MB").PadLeft(8)
                    + "  "
                    + step
                    + ": "
                    + (end.Length > 90 ? end.Substring(0, 90) : end)
            );
        }
    }

    // A module with one function of no arguments, which is exported.
    static Build One(byte[] locals, params object[] code)
    {
        return new Build().Type().Function(0, locals, code).Export("f", 0, 0);
    }

    const int Many = 400000;

    static void Attacks(string name)
    {
        only = name;
        byte[] none = null;
        var limit = TrapKind.Limit;
        // ---- time
        Attack("loop for ever", limit, () => One(none, 0x03, 0x40, 0x0C, 0, 0x0B).Bytes());
        Attack("loop for ever around much code", limit, () =>
            One(none, 0x03, 0x40, Repeat(100000, 0x41, 1, 0x1A, 0x01), Repeat(100000, 0x23, 0, 0x24, 0), 0x0C, 0, 0x0B)
                .Add(6, I32, 1, 0x41, 0, 0x0B)
                .Bytes()
        );
        Attack("recursion", limit, () => One(none, 0x10, 0).Bytes());
        Attack("start function loops", limit, () =>
            new Build().Type().Function(0, none, 0x03, 0x40, 0x0C, 0, 0x0B).Add(8, 0).Bytes()
        );
        Attack("2^40 calls", limit, () =>
        {
            Build b = One(none, 0x10, 1, 0x10, 1);
            for (int i = 1; i < 40; i++)
                b.Function(0, none, 0x10, i + 1, 0x10, i + 1);
            return b.Function(0, none).Bytes();
        });
        Attack("calls with 50,000 variables", limit, () =>
            One(none, 0x03, 0x40, 0x10, 1, 0x0C, 0, 0x0B).Function(0, Join(1, U(49999), I32)).Bytes()
        );
        Attack("filling memory in a loop", limit, () =>
            One(none, 0x03, 0x40, 0x41, 0, 0x41, 0, 0x41, S(50 << 20), 0xFC, 11, 0, 0x0C, 0, 0x0B)
                .Add(5, 0, U(800))
                .Bytes()
        );
        Attack("copying memory in a loop", limit, () =>
            One(none, 0x03, 0x40, 0x41, 0, 0x41, 1, 0x41, S(50000000), 0xFC, 10, 0, 0, 0x0C, 0, 0x0B)
                .Add(5, 0, U(800))
                .Bytes()
        );
        Attack("growing memory page by page", limit, () =>
            One(none, 0x03, 0x40, 0x41, 1, 0x40, 0, 0x1A, 0x0C, 0, 0x0B).Add(5, 0, 1).Bytes()
        );
        Attack("growing a table one by one", limit, () =>
            One(none, 0x03, 0x40, 0xD0, Func, 0x41, 1, 0xFC, 15, 0, 0x1A, 0x0C, 0, 0x0B).Add(4, Func, 0, 0).Bytes()
        );
        Attack("filling a table in a loop", limit, () =>
            One(none, 0x03, 0x40, 0x41, 0, 0xD0, Func, 0x41, S(1000000), 0xFC, 17, 0, 0x0C, 0, 0x0B)
                .Add(4, Func, 0, U(1000000))
                .Bytes()
        );
        Attack("moving 1000 values in a loop", limit, () =>
            new Build()
                .Type()
                .Type(Types(1000, I32), U(0))
                .Function(0, none, Repeat(1000, 0x41, 7), 0x03, 1, Repeat(1000, 0x41, 7), 0x0C, 0, 0x0B)
                .Export("f", 0, 0)
                .Bytes()
        );
        // ---- memory
        Attack("large memory", limit, () => One(none).Add(5, 0, U(65536)).Bytes());
        Attack("large table", limit, () => One(none).Add(4, Func, 0, U(uint.MaxValue)).Bytes());
        Attack("many tables", limit, () =>
            One(none).Add(4, Repeat(1, Func, 0, U(10000000))).Add(4, Func, 0, U(10000000)).Bytes()
        );
#if !WASM_NO_MEMORIES
        Attack("discarding memory in a loop", limit, () =>
            One(none, 0x03, 0x40, 0x41, 0, 0x41, S(50 << 20), 0xFC, 18, 0, 0x0C, 0, 0x0B).Add(5, 0, U(800)).Bytes()
        );
        Attack("growing a memory byte by byte", limit, () =>
            One(none, 0x03, 0x40, 0x41, 1, 0x40, 0, 0x1A, 0x0C, 0, 0x0B).Add(5, 8, 1, 0).Bytes()
        );
        Attack("copying between memories in a loop", limit, () =>
            One(none, 0x03, 0x40, 0x41, 0, 0x41, 1, 0x41, S(50000000), 0xFC, 10, 0, 1, 0x0C, 0, 0x0B)
                .Add(5, 0, U(800))
                .Add(5, 0, U(800))
                .Bytes()
        );
        Attack("many memories", limit, () =>
        {
            var b = One(none);
            for (int i = 0; i < 100000; i++)
                b.Add(5, 0, 1);
            return b.Bytes();
        });
        Attack("a memory of 2^48 pages", limit, () => One(none).Add(5, 4, U(1L << 48)).Bytes());
        Attack("one of 2^63 bytes", limit, () =>
            One(none).Add(5, 12, new byte[] { 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x40 }, 0).Bytes()
        );
        Attack("a table of 2^40 places", limit, () => One(none).Add(4, Func, 4, U(1L << 40)).Bytes());
        Attack("growing by 2^63 pages", null, () =>
            One(
                    none,
                    0x42,
                    1,
                    0x40,
                    0,
                    0x1A,
                    0x42,
                    S(long.MinValue),
                    0x40,
                    0,
                    0x1A,
                    0x42,
                    S(-1L),
                    0x40,
                    0,
                    0x1A,
                    0x42,
                    S(1L << 47),
                    0x40,
                    0,
                    0x1A
                )
                .Add(5, 4, 1)
                .Bytes()
        );
#endif
        Attack("growing memory at once", null, () =>
            One(none, 0x41, S(65535), 0x40, 0, 0x1A, 0x41, S(-1), 0x40, 0, 0x1A).Add(5, 0, 1).Bytes()
        );
        Attack("a count of 2^32 - 1 types", TrapKind.Malformed, () =>
            Join(new Build().Bytes(), 1, 5, U(uint.MaxValue))
        );
        Attack("a count of 2^31 variables", limit, () => One(Join(1, U(1L << 31), I32)).Bytes());
        Attack("many functions, few bytes", null, () =>
        {
            var b = new Build().Type();
            for (int i = 0; i < Many; i++)
                b.Function(0, none);
            return b.Export("f", 0, 0).Bytes();
        });
        Attack("many functions with 50,000 variables", null, () =>
        {
            var b = new Build().Type();
            byte[] v = Join(1, U(50000), I32);
            for (int i = 0; i < Many; i++)
                b.Function(0, v);
            return b.Export("f", 0, 0).Bytes();
        });
        Attack("many globals", null, () =>
        {
            var b = One(none);
            for (int i = 0; i < Many; i++)
                b.Add(6, I32, 0, 0x41, 0, 0x0B);
            return b.Bytes();
        });
        // ---- reading and checking
        Attack("many types, all the same", null, () =>
        {
            var b = One(none);
            for (int i = 0; i < Many; i++)
                b.Type();
            return b.Bytes();
        });
        Attack("many types with 1000 parameters", null, () =>
        {
            var b = One(none);
            for (int i = 0; i < 4000; i++)
                b.Type(Types(1000, I32), Types(i % 1000, I64));
            return b.Bytes();
        });
        Attack("a type with 100,000 parameters", limit, () => One(none).Type(Types(100000, I32), U(0)).Bytes());
        Attack("many exports", null, () =>
        {
            var b = One(none);
            for (int i = 0; i < Many; i++)
                b.Export("e" + i, 0, 0);
            return b.Bytes();
        });
        Attack("many imports", TrapKind.Unlinkable, () =>
        {
            var b = One(none);
            for (int i = 0; i < Many; i++)
                b.Add(2, "a", "b" + i, 0, 0);
            return b.Bytes();
        });
        Attack(
            "many imports that exist",
            null,
            () =>
            {
                var b = new Build().Type();
                for (int i = 0; i < Many; i++)
                    b.Add(2, "a", "b", 0, 0);
                return b.Export("f", 0, 0).Bytes();
            },
            new Imports().Add("a", "b", ":", c => 0)
        );
        Attack("a long constant", TrapKind.Invalid, () =>
            One(none).Add(6, I32, 0, Repeat(Many, 0x41, 1), 0x0B).Bytes()
        );
        Attack("a long sum as a constant", null, () =>
            One(none).Add(6, I32, 0, 0x41, 0, Repeat(Many, 0x41, 1, 0x6A), 0x0B).Bytes()
        );
        Attack("many elements", null, () =>
            One(none).Add(4, Func, 0, 1).Add(9, 1, 0, U(5000000), Repeat(5000000, 0)).Bytes()
        );
        Attack("a long custom section", null, () =>
            Join(One(none).Bytes(), 0, U(5000002), 1, 0x61, Repeat(5000000, 0))
        );
        // ---- one function that is slow to check or to compile
        Attack("deep blocks", null, () => One(none, Repeat(Many, 0x02, 0x40), Repeat(Many, 0x0B)).Bytes());
        Attack("deep loops", null, () => One(none, Repeat(Many, 0x03, 0x40), Repeat(Many, 0x0B)).Bytes());
        Attack("many operands, then blocks", null, () =>
            One(none, Repeat(50000, 0x41, 1), Repeat(Many, 0x02, 0x40, 0x0B), Repeat(50000, 0x1A)).Bytes()
        );
        Attack("many copies of a variable, then sets", null, () =>
            One(
                    Join(1, 2, I32),
                    Repeat(50000, 0x20, 0),
                    Repeat(Many, 0x20, 1, 0x41, 1, 0x21, 1, 0x1A),
                    Repeat(50000, 0x1A)
                )
                .Bytes()
        );
        Attack("copies of two variables, one set often", null, () =>
            One(Join(1, 2, I32), Repeat(50000, 0x20, 0), Repeat(Many, 0x41, 1, 0x21, 1), Repeat(50000, 0x1A)).Bytes()
        );
        Attack("many operands, then calls", null, () =>
            One(none, Repeat(50000, 0x41, 1), Repeat(Many, 0x10, 1), Repeat(50000, 0x1A)).Function(0, none).Bytes()
        );
        Attack("a jump table with 1,000,000 targets", null, () =>
            One(none, 0x02, 0x40, 0x41, 0, 0x0E, U(1000000), Repeat(1000001, 0), 0x0B).Bytes()
        );
        Attack("jump tables with 1000 values", null, () =>
            new Build()
                .Type()
                .Type(U(0), Types(1000, I32))
                .Function(
                    0,
                    none,
                    Repeat(300, 0x02, 1),
                    Repeat(1000, 0x41, 1),
                    Repeat(100, 0x41, 0, 0x0E, U(5000), Repeat(5001, 0)),
                    0x00,
                    Repeat(300, 0x0B, Repeat(1000, 0x1A)),
                    0x00
                )
                .Export("f", 0, 0)
                .Bytes()
        );
        Attack("jumps with 1000 values", null, () =>
            new Build()
                .Type()
                .Type(U(0), Types(1000, I32))
                .Function(
                    0,
                    none,
                    0x02,
                    1,
                    Repeat(1000, 0x41, 1),
                    Repeat(200000, 0x41, 0, 0x0D, 0),
                    0x0B,
                    Repeat(1000, 0x1A)
                )
                .Export("f", 0, 0)
                .Bytes()
        );
        Attack("blocks with 1000 values, unreachable", null, () =>
            new Build()
                .Type()
                .Type(U(0), Types(1000, I32))
                .Function(0, none, Repeat(200000, 0x02, 1, 0x00, 0x0B, 0x00))
                .Export("f", 0, 0)
                .Bytes()
        );
        Attack("blocks that leave 1000 values each", limit, () =>
            new Build()
                .Type()
                .Type(U(0), Types(1000, I32))
                .Function(0, none, Repeat(200000, 0x02, 1, 0x00, 0x0B), 0x00)
                .Export("f", 0, 0)
                .Bytes()
        );
        Attack("many groups of variables", null, () =>
            One(Join(U(1000000), Repeat(1000000, 0, I32)), Repeat(10000, 0x01)).Bytes()
        );
        Attack("many variables of many types, read often", null, () =>
            One(Join(U(40000), Repeat(20000, 1, I32, 1, I64)), Repeat(Many, 0x20, U(39999), 0x1A)).Bytes()
        );
        Attack("a function of 5 MB", null, () => One(none, Repeat(1000000, 0x41, 1, 0x41, 2, 0x6A, 0x1A)).Bytes());
#if !WASM_NO_EXCEPTIONS
        byte[] everything = Join(2, 0x40, 0x1F, 0x40, 1, 2, 0); // a block, and in it a block that catches everything and leaves the outer one
        Attack("exceptions in a loop", limit, () =>
            One(none, 0x03, 0x40, everything, 0x08, 0, 0x0B, 0x0B, 0x0C, 0, 0x0B).Add(13, 0, 0).Bytes()
        );
        Attack("exceptions in a loop, kept", limit, () =>
            One(
                    Join(1, 1, Exn),
                    0x03,
                    0x40,
                    0x02,
                    Exn,
                    0x1F,
                    0x40,
                    1,
                    3,
                    0,
                    0x08,
                    0,
                    0x0B,
                    0x00,
                    0x0B,
                    0x21,
                    0,
                    0x0C,
                    0,
                    0x0B
                )
                .Add(13, 0, 0)
                .Bytes()
        );
        Attack("exceptions kept in a table", null, () =>
            One(
                    Join(1, 1, I32),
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
                    0,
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
                    0x22,
                    0,
                    0x41,
                    S(1000000),
                    0x48,
                    0x0D,
                    0,
                    0x0B
                )
                .Add(4, Exn, 0, U(1000000))
                .Add(13, 0, 0)
                .Bytes()
        );
        Attack("a throw below 100,000 catches", limit, () =>
            new Build()
                .Type()
                .Type(U(0), Types(1, I32))
                .Function(
                    0,
                    none,
                    Repeat(100000, 0x1F, 0x40, 1, 0, 0, 0, 0x0B),
                    0x03,
                    0x40,
                    everything,
                    0x08,
                    1,
                    0x0B,
                    0x0B,
                    0x0C,
                    0,
                    0x0B
                )
                .Export("f", 0, 0)
                .Add(13, 0, 0)
                .Add(13, 0, 0)
                .Bytes()
        );
        Attack("a throw through 8000 calls in a loop", limit, () =>
            new Build()
                .Type()
                .Type("i")
                .Function(0, none, 0x03, 0x40, everything, 0x41, S(8000), 0x10, 1, 0x0B, 0x0B, 0x0C, 0, 0x0B)
                .Function(1, none, 0x20, 0, 0x45, 0x04, 0x40, 0x08, 0, 0x0B, 0x20, 0, 0x41, 1, 0x6B, 0x10, 1)
                .Export("f", 0, 0)
                .Add(13, 0, 0)
                .Bytes()
        );
#endif
#if !WASM_NO_GC
        // Type 1 is a node: a reference to another one and a number. Type 2: an array of nodes. Type 3: an array of bytes.
        Func<byte[], object[], byte[]> heap = (locals, code) =>
            One(locals, code)
                .Add(1, 0x5F, 2, 0x63, 1, 1, I32, 1)
                .Add(1, 0x5E, 0x63, 1, 1)
                .Add(1, 0x5E, 0x78, 1)
                .Add(9, 1, 0, 0)
                .Bytes();
        byte[] node = Join(1, 1, 0x63, 1),
            array = Join(1, 1, 0x63, 2);
        Func<object[], object[]> forever = code => new object[] { 0x03, 0x40, Join(code), 0x0C, 0, 0x0B };
        Attack("objects that nobody keeps", limit, () => heap(none, forever(new object[] { 0xFB, 1, 1, 0x1A })));
        Attack("a list that grows for ever", limit, () =>
            heap(node, forever(new object[] { 0x20, 0, 0x41, 1, 0xFB, 0, 1, 0x21, 0 }))
        );
        Attack("a list with 1,000,000 nodes, then others", limit, () =>
            heap(
                Join(2, 1, 0x63, 1, 1, I32),
                new object[]
                {
                    0x03,
                    0x40,
                    0x20,
                    0,
                    0x41,
                    1,
                    0xFB,
                    0,
                    1,
                    0x21,
                    0,
                    0x20,
                    1,
                    0x41,
                    1,
                    0x6A,
                    0x22,
                    1,
                    0x41,
                    S(1000000),
                    0x48,
                    0x0D,
                    0,
                    0x0B,
                    Join(forever(new object[] { 0xFB, 1, 1, 0x1A })),
                }
            )
        );
        Attack("an array with 1,000,000 new nodes, again and again", limit, () =>
            heap(array, forever(new object[] { 0xFB, 1, 1, 0x41, S(1000000), 0xFB, 6, 2, 0x21, 0 }))
        );
        Attack("many arrays of arrays", limit, () =>
            heap(none, forever(new object[] { 0x41, S(100000), 0xFB, 7, 3, 0x1A, 0xFB, 1, 1, 0x1A }))
        );
        Attack("an array of 4 GB", limit, () => heap(none, new object[] { 0x41, S(-1), 0xFB, 7, 3, 0x1A }));
        Attack("an array of 32 GB", limit, () => heap(none, new object[] { 0x41, S(-1), 0xFB, 7, 2, 0x1A }));
        Attack("filling an array in a loop", limit, () =>
            heap(
                Join(1, 1, 0x63, 3),
                new object[]
                {
                    0x41,
                    S(10000000),
                    0xFB,
                    7,
                    3,
                    0x21,
                    0,
                    Join(forever(new object[] { 0x20, 0, 0x41, 0, 0x41, 1, 0x41, S(10000000), 0xFB, 16, 3 })),
                }
            )
        );
        Attack("copying an array in a loop", limit, () =>
            heap(
                Join(1, 1, 0x63, 3),
                new object[]
                {
                    0x41,
                    S(10000000),
                    0xFB,
                    7,
                    3,
                    0x21,
                    0,
                    Join(
                        forever(new object[] { 0x20, 0, 0x41, 1, 0x20, 0, 0x41, 0, 0x41, S(9999999), 0xFB, 17, 3, 3 })
                    ),
                }
            )
        );
        Attack("a constant with 2^32 - 1 elements behind a jump", limit, () =>
            heap(none, new object[] { 0x00, 0xFB, 8, 2, U(uint.MaxValue), 0x1A })
        );
        Attack("structures with 10,000 fields", limit, () =>
        {
            var fields = Join(0x5F, U(10000), Repeat(10000, I64, 1));
            return new Build()
                .Type()
                .Add(1, fields)
                .Function(0, none, forever(new object[] { 0xFB, 1, 1, 0x1A }))
                .Export("f", 0, 0)
                .Bytes();
        });
        Attack("a structure with 10,001 fields", limit, () =>
            One(none).Add(1, 0x5F, U(10001), Repeat(10001, I32, 0)).Bytes()
        );
        Attack("many globals with large arrays", limit, () =>
        {
            var b = One(none).Add(1, 0x5E, 0x78, 1);
            for (int i = 0; i < 1000; i++)
                b.Add(6, 0x63, 1, 0, 0x41, S(10000000), 0xFB, 7, 1, 0x0B);
            return b.Bytes();
        });
        Attack("types that are each a part of the one before", limit, () =>
        {
            var b = One(none).Add(1, 0x50, 0, 0x5F, 0);
            for (int i = 1; i < 20000; i++)
                b.Add(1, 0x50, 1, U(i), 0x5F, 0);
            return b.Bytes();
        });
        Attack("many groups of types, all the same", null, () =>
        {
            var b = One(none);
            for (int i = 0; i < Many / 16; i++)
                b.Add(1, 0x4E, 2, 0x5F, 1, 0x63, S(i * 2 + 2), 0, 0x5F, 1, 0x63, S(i * 2 + 1), 0);
            return b.Bytes();
        });
        Attack("one group of 400,000 types", null, () =>
        {
            var types = new object[Many + 2];
            types[0] = 0x4E;
            types[1] = U(Many);
            for (int i = 0; i < Many; i++)
                types[i + 2] = Join(0x5F, 1, 0x63, S((i + 7) % Many + 1), 1);
            return One(none).Add(1, types).Bytes();
        });
#if !WASM_NO_EXCEPTIONS
        // Each exception holds the one before.
        Attack("a chain of exceptions, then a collection", limit, () =>
            new Build()
                .Type()
                .Type("x")
                .Add(1, 0x5F, 0)
                .Function(
                    0,
                    Join(1, 1, Exn),
                    0x03,
                    0x40,
                    0x02,
                    Exn,
                    0x1F,
                    0x40,
                    1,
                    3,
                    0,
                    0x20,
                    0,
                    0x08,
                    0,
                    0x0B,
                    0x00,
                    0x0B,
                    0x21,
                    0,
                    0xFB,
                    1,
                    2,
                    0x1A,
                    0x0C,
                    0,
                    0x0B
                )
                .Export("f", 0, 0)
                .Add(13, 0, 1)
                .Bytes()
        );
#endif
#endif
#if !WASM_NO_TAIL_CALLS
        Attack("tail calls for ever", limit, () => One(none, 0x12, 0).Bytes());
#endif
    }

    // ---- C# functions that call back

    static string End(Action a)
    {
        try
        {
            a();
            return "returned";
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

    // From the fifth turn on the main loop leaves the thread's stack before it calls C#. What a module does and what it costs must not depend on that.
    static void Turns()
    {
        var b = new Build()
            .Type("i", "i")
            .Type("i", "")
            .Add(2, "e", "h", 0, 0)
            .Add(2, "e", "down", 0, 0)
            .Function(0, null, 0x20, 0, 0x10, 0, 0x20, 0, 0x10, 0, 0x6A)
            .Function(0, null, 0x20, 0, 0x10, 1)
            .Export("twice", 0, 2)
            .Export("down", 0, 3);
        var names = new List<string> { "twice" };
#if !WASM_NO_TAIL_CALLS
        b.Function(0, null, 0x20, 0, 0x12, 0)
            .Function(0, null, 0x20, 0, 0x10, 4, 0x20, 0, 0x6A)
            .Export("tail", 0, 4)
            .Export("inside", 0, 5);
        names.AddRange(new[] { "tail", "inside" });
#if !WASM_NO_EXCEPTIONS
        // throw; catches what C# lets through; does not, and its caller does.
        b.Add(13, 0, 1)
            .Function(0, null, 0x20, 0, 0x08, 0)
            .Function(0, null, 0x02, I32, 0x1F, I32, 1, 0, 0, 0, 0x20, 0, 0x10, 0, 0x0B, 0x0B, 0x20, 0, 0x6A)
            .Function(0, null, 0x02, I32, 0x1F, I32, 1, 0, 0, 0, 0x20, 0, 0x10, 2, 0x0B, 0x0B, 0x20, 0, 0x6A)
            .Function(0, null, 0x02, I32, 0x1F, I32, 1, 0, 0, 0, 0x20, 0, 0x10, 5, 0x0B, 0x0B, 0x20, 0, 0x6A)
            .Export("throw", 0, 6)
            .Export("try", 0, 7)
            .Export("caller", 0, 8)
            .Export("tried", 0, 9);
        names.AddRange(new[] { "try", "caller", "tried" });
#endif
#endif
        var module = new Module(b.Bytes());
        foreach (string inner in new[] { "nothing", "trap", "twice", "throw" })
        foreach (string name in names)
        {
            string near = null;
            foreach (int turns in new[] { 1, 4, 5, 9 })
            {
                Instance one = null;
                int depth = 0,
                    calls = 0;
                var said = new System.Text.StringBuilder();
                one = new Instance(
                    module,
                    new Imports()
                        .Add("e", "h", "i:i", c =>
                        {
                            if (++calls % 2 == 0 || inner == "nothing" || inner == "throw" && !names.Contains("try"))
                                return c.Int(0) * 3;
                            if (inner == "trap")
                                throw new InvalidOperationException("mine");
                            return one.Call(inner, 7);
                        })
                        .Add("e", "down", "i:i", c =>
                        {
                            if (++depth < turns)
                                return one.Call("down", 0);
                            // With each amount of steps, so that it ends in each place.
                            for (long steps = 0; steps < 200; steps++)
                            {
                                calls = 0;
                                one.Store.Fuel = steps;
                                long r = 0;
                                string end = End(() => r = one.Call(name, 5));
                                said.Append(end + " " + r + " " + one.Store.Fuel + ", ");
                            }
                            one.Store.Fuel = 1000000;
                            return 0;
                        })
                );
                string all = End(() => one.Call("down", 0)) + ": " + said;
                near = near ?? all;
                Check(all == near && all.Length > 1000, name + " with " + inner + " after " + turns + " turns");
            }
        }
    }

    // What somebody reads who begins: each text says what to do next. An official test compares only the beginning.
    static void Texts()
    {
        void Says(string what, string text, Action a)
        {
            string said = "nothing";
            try
            {
                a();
            }
            catch (Exception e) when (e is WasmTrap || e is ArgumentException)
            {
                said = e.Message;
            }
            Check(said == text, what + ": " + said);
        }
        HostFunction none = c => 0;
        // say takes two numbers. loop() runs for ever.
        byte[] file = new Build()
            .Type("ii", "")
            .Type("", "")
            .Add(2, "game", "say", 0, 0)
            .Function(1, null, 0x03, 0x40, 0x0C, 0, 0x0B)
            .Export("loop", 0, 1)
            .Bytes();
        Instance With(Imports imports)
        {
            return new Instance(new Module(file), imports, new Store(new Limits { Fuel = 1000 }));
        }
        Says("a wrong name of an import", "unknown import: game.say. Imports.Add has to give it as \"ii:\"", () =>
            With(new Imports().Add("game", "sey", "ii:", none))
        );
        Says(
            "a wrong type of an import",
            "incompatible import type: game.say. Imports.Add has to give it as \"ii:\"",
            () => With(new Imports().Add("game", "say", "i:i", none))
        );
        Says(
            "a memory in place of a function",
            "incompatible import type: game.say. Imports.Add has to give it as \"ii:\"",
            () =>
            {
                var store = new Store(new Limits());
                new Instance(new Module(file), new Imports().Add("game", "say", new Memory(store, 1)), store);
            }
        );
        Says(
            "a program that wants WASI",
            "unknown import: wasi_snapshot_preview1.fd_write. This is WASI: take the class Wasi or Services",
            () =>
                new Instance(
                    new Module(
                        new Build().Type("iiii", "i").Add(2, "wasi_snapshot_preview1", "fd_write", 0, 0).Bytes()
                    ),
                    new Imports()
                )
        );
        Says("a signature without a colon", "a signature is like \"ii:i\": ii", () =>
            new Imports().Add("game", "say", "ii", none)
        );
        Says("a type that is not there", "no type is called s. Take i, l, f or d", () =>
            new Imports().Add("game", "say", "s:", none)
        );
        Says(
            "a memory that is too large says how much it wants",
            "memory too large: it begins with 2 MB, above Limits.Bytes or what the core can hold",
            () => new Memory(new Store(new Limits { Bytes = 1 << 20 }), 17)
        );
        Instance good = With(new Imports().Add("game", "say", "ii:", none));
        Says("a wrong name of an export", "the module exports no function lop. See Module.ExportNames", () =>
            good.Call("lop")
        );
        Says("too many arguments", "the function takes 0 arguments and got 1", () => good.Call("loop", 1));
        Says("a loop without end", "out of fuel: more steps than Limits.Fuel. An endless loop?", () =>
            good.Call("loop")
        );
        // give() asks for 1,000 pages and then gives up, as Rust does when it gets none. up() only gives up.
        byte[] hungry = new Build()
            .Type("", "")
            .Function(0, null, 0x41, Build.S(1000), 0x40, 0, 0x1A, 0x00)
            .Function(0, null, 0x00)
            .Add(5, 0, 1)
            .Export("give", 0, 0)
            .Export("up", 0, 1)
            .Bytes();
        var small = new Instance(new Module(hungry), null, new Store(new Limits { Bytes = 1 << 20 }));
        const string more = "unreachable, after Limits.Bytes allowed no more memory";
        Says("a module that got no memory", more, () => small.Call("give"));
        Says("the next call has nothing to do with that", "unreachable", () => small.Call("up"));
        Says("enough memory", "unreachable", () =>
            new Instance(new Module(hungry), null, new Store(new Limits { Bytes = 100 << 20 })).Call("give")
        );
#if !WASM_NO_PAUSE
        Execution slices = small.Begin("give");
        Says("the same in slices", more, () =>
        {
            while (!slices.Run(1)) { }
        });
#endif
        // Which list has no room first depends on the parts of the build.
        string full = "";
        try
        {
            new Instance(new Module(hungry), null, new Store(new Limits { Bytes = 1000 }));
        }
        catch (WasmTrap e)
        {
            full = e.Message;
        }
        Check(
            full.StartsWith("too much memory: ") && full.EndsWith(", above Limits.Bytes"),
            "no room for the start: " + full
        );
        const string noModule = "magic header not detected: no .wasm file. A web page, zipped, text?";
        Says("a web page", noModule, () => new Module(System.Text.Encoding.ASCII.GetBytes("<!DOCTYPE html>")));
        Says("an empty file", "unexpected end: the file is empty", () => new Module(new byte[0]));
        Says("half a file", "unexpected end, length out of bounds: the file is cut off or damaged", () =>
            new Module(file.AsSpan(0, file.Length / 2).ToArray())
        );
        Says("a component", "unknown binary version: a component, for ComponentFile and WASM_COMPONENTS", () =>
            new Module(new byte[] { 0, 0x61, 0x73, 0x6D, 0x0D, 0, 1, 0 })
        );
    }

    static void Callbacks()
    {
        Texts();
        States();
        Kept();
        Turns();
        // A module with the import h and the functions: call(i) = h(i) + 1; loop() for ever; bad() has an unreachable; grow() grows the memory; get(at) reads a byte; deep(n) calls itself n times, then h.
        byte[] b = new Build()
            .Type("i", "i")
            .Type("", "")
            .Add(2, "e", "h", 0, 0)
            .Function(0, null, 0x20, 0, 0x10, 0, 0x41, 1, 0x6A)
            .Function(1, null, 0x03, 0x40, 0x0C, 0, 0x0B)
            .Function(1, null, 0x00)
            .Function(1, null, 0x41, 1, 0x40, 0, 0x1A)
            .Function(0, null, 0x20, 0, 0x10, 0, 0x1A, 0x20, 0, 0x2D, 0, 0)
            .Function(
                0,
                null,
                0x20,
                0,
                0x04,
                I32,
                0x20,
                0,
                0x41,
                1,
                0x6B,
                0x10,
                6,
                0x05,
                0x41,
                5,
                0x10,
                0,
                0x0B,
                0x20,
                0,
                0x6A
            )
            .Add(5, 0, 1)
            .Export("m", 2, 0)
            .Export("call", 0, 1)
            .Export("loop", 0, 2)
            .Export("bad", 0, 3)
            .Export("grow", 0, 4)
            .Export("get", 0, 5)
            .Export("deep", 0, 6)
            .Bytes();
        var module = new Module(b);
        HostFunction now = null;
        var imports = new Imports().Add("e", "h", "i:i", c => now(c));
        var store = new Store(new Limits { Fuel = 1000000, Nesting = 16 });
        var one = new Instance(module, imports, store);

        now = c => c.Int(0) * 2;
        Check(one.Call("call", 20) == 41, "a plain call");
        now = c => c.Int(0) == 0 ? 100 : one.Call("call", c.Int(0) - 1);
        Check(one.Call("call", 5) == 106, "five calls into each other");
        Check(End(() => one.Call("call", 1000)) == "Limit", "a thousand calls into each other");
        Check(one.Call("call", 5) == 106, "after that");

        // The own exception of a C# function reaches its caller as it is, also when it looks like one of the core's.
        now = c => throw new InvalidOperationException("mine");
        Check(End(() => one.Call("call", 1)) == "InvalidOperationException", "an exception of the C# function");
        now = c => throw new IndexOutOfRangeException("mine");
        Check(End(() => one.Call("call", 1)) == "IndexOutOfRangeException", "one that the core has too");
        now = c =>
        {
            if (c.Int(0) == 0)
                throw new IndexOutOfRangeException("mine");
            return one.Call("call", c.Int(0) - 1);
        };
        Check(End(() => one.Call("call", 3)) == "IndexOutOfRangeException", "the same through several calls");
        now = c => c.Int(0) * 2;
        Check(one.Call("call", 20) == 41, "after an exception");

        // It catches what a call into the module did, and goes on.
        now = c =>
        {
            string s = End(() => one.Call("bad"));
            return s == "Trap" ? c.Int(0) + 7 : 0;
        };
        Check(one.Call("deep", 100) == 5050 + 12, "a trap inside that C# catches");
        now = c =>
        {
            string s = End(() => one.Call("get", 70000));
            return s == "Trap" ? 1 : 0;
        };
        int inside = 0;
        now = c =>
        {
            if (inside++ > 0)
                return 0;
            string s = End(() => one.Call("get", 70000));
            return s == "Trap" ? 1 : 0;
        };
        Check(one.Call("call", 1) == 2, "an access outside of the memory inside");
        now = c =>
        {
            End(() => one.Call("loop"));
            return 1;
        };
        Check(
            End(() => one.Call("call", 1)) == "Limit",
            "the fuel that a loop inside took is gone for the outer call too"
        );
        now = c =>
        {
            End(() => one.Call("loop"));
            store.Fuel = 1000;
            return 1;
        };
        Check(one.Call("call", 1) == 2, "C# may give new fuel");

        // Traps that C# catches are not free: long code that ran before one counts, and a jump over long code gives no steps back. The count of a stopped call is not exact, and must not be too low.
        foreach (bool jumped in new[] { false, true })
        {
            byte[] longCode = jumped
                ? Join(0x02, 0x40, 0x23, 0, 0x45, 0x0D, 0, Repeat(20000, 0x23, 0, 0x24, 0), 0x0B, 0x00)
                : Join(Repeat(20000, 0x23, 0, 0x24, 0), 0x00);
            Instance traps = null;
            int times = 0;
            byte[] pair = new Build()
                .Type("", "")
                .Add(2, "e", "h", 0, 0)
                .Function(0, null, 0x03, 0x40, 0x10, 0, 0x0C, 0, 0x0B)
                .Function(0, null, longCode)
                .Add(6, I32, 1, 0x41, 0, 0x0B)
                .Export("go", 0, 1)
                .Export("trap", 0, 2)
                .Bytes();
            traps = new Instance(new Module(pair), new Imports().Add("e", "h", ":", c =>
                {
                    times++;
                    End(() => traps.Call("trap"));
                    return 0;
                }), new Store(new Limits { Fuel = 1000000 }));
            Check(
                End(() => traps.Call("go")) == "Limit" && times > 2 && times <= (jumped ? 300000 : 30),
                "calls that trap" + (jumped ? " behind a jump" : "") + " used up a million steps after " + times
            );
        }

        // A C# function that takes fuel for a number of the module, and one that catches what goes wrong and calls the module again.
        Instance asks = null;
        int asked = 0;
        byte[] spends = new Build()
            .Type("", "")
            .Type("l", "")
            .Add(2, "e", "h", 0, 0)
            .Add(2, "e", "spend", 0, 1)
            .Function(0, null, 0x03, 0x40, 0x10, 0, 0x0C, 0, 0x0B)
            .Function(0, null, 0x42, 0x7F, 0x10, 1)
            .Function(0, null, 0x42, S(long.MaxValue), 0x10, 1)
            .Export("go", 0, 2)
            .Export("less", 0, 3)
            .Export("most", 0, 4)
            .Bytes();
        asks = new Instance(
            new Module(spends),
            new Imports()
                .Add("e", "h", ":", c =>
                {
                    asked++;
                    for (int i = 0; i < 4; i++)
                        End(() => c.Spend(long.MaxValue));
                    return 0;
                })
                .Add("e", "spend", "l:", c =>
                {
                    c.Spend(c.Long(0));
                    return 0;
                }),
            new Store(new Limits { Fuel = 1000000 })
        );
        Check(End(() => asks.Call("less")) == "Trap", "fuel for a number below zero");
        Check(
            End(() => asks.Call("go")) == "Limit" && asked == 1,
            "fuel for 2^63 - 1 again and again: " + asked + " rounds"
        );
#if !WASM_NO_PAUSE
        // The same where the function that asks may stop. An even number of times: after an odd one the sum is below 0 again.
        asked = 0;
        asks = new Instance(
            new Module(spends),
            new Imports()
                .Add("e", "h", ":", c =>
                {
                    asked++;
                    for (int i = 0; i < 4; i++)
                        End(() => c.Spend(long.MaxValue));
                    return 0;
                })
                .Add("e", "spend", "l:", c => 0),
            new Store(new Limits { Fuel = 1000000 })
        );
        Execution going = asks.Begin("go");
        Check(
            End(() =>
            {
                while (!going.Run(1000) && asked < 100) { }
            }) == "Limit"
                && asked == 1,
            "the same in a call that can stop: " + asked + " rounds"
        );
#endif

        // Added without a signature, so the module says how many arguments there are. Another one than those is not a register of somebody else.
        var fewer = new Instance(
            new Module(
                new Build()
                    .Type("i", "i")
                    .Add(2, "e", "h", 0, 0)
                    .Function(0, null, 0x20, 0, 0x10, 0)
                    .Export("f", 0, 1)
                    .Bytes()
            ),
            new Imports().Add("e", "h", null, c => c.Int(0) == 1 ? c.Int(0) + c.Int(1) : c.Int(0))
        );
        Check(
            fewer.Call("f", 2) == 2 && End(() => fewer.Call("f", 1)) == "Trap",
            "an argument that the module does not give"
        );

        // The same for results. One that the function does not give is 0, and not what somebody left there.
        HostFunction answers = null;
        var three = new Instance(
            new Module(
                new Build()
                    .Type("i", "iii")
                    .Type("", "i")
                    .Type("iiiiiiii", "")
                    .Add(2, "e", "h", 0, 0)
                    .Function(1, null, 0x41, 1, 0x10, 0, 0x0F)
                    .Function(2, null)
                    .Export("h", 0, 0)
                    .Export("f", 0, 1)
                    .Export("fill", 0, 2)
                    .Bytes()
            ),
            new Imports().Add("e", "h", null, c => answers(c))
        );
        var gave = new long[3];
        three.Call("fill", 7, 7, 7, 7, 7, 7, 7, 7);
        answers = c => 5;
        three.Function("h").Call(new long[] { 1 }, gave);
        Check(
            gave[0] == 5 && gave[1] == 0 && gave[2] == 0,
            "results that C# does not give: " + gave[1] + " and " + gave[2]
        );
        answers = c =>
        {
            c.SetResult(1, 6);
            c.SetResult(2, 8);
            return 5;
        };
        Check(three.Call("f") == 8, "three results");
        foreach (int i in new[] { 3, -1, int.MaxValue })
        {
            answers = c =>
            {
                c.SetResult(i, 6);
                return 5;
            };
            Check(End(() => three.Call("f")) == "Trap", "result " + i + " of three");
        }

        // The module may also say that a reference comes back. A number is none then: 1 is the first function of the store, whosever it is.
        HostFunction gives = null;
        var loose = new Instance(
            new Module(
                new Build()
                    .Type("", "e")
                    .Type("", "r")
                    .Add(2, "e", "h", 0, 0)
                    .Add(2, "e", "g", 0, 1)
                    .Export("h", 0, 0)
                    .Export("g", 0, 1)
                    .Bytes()
            ),
            new Imports().Add("e", "h", null, c => gives(c)).Add("e", "g", null, c => gives(c))
        );
        gives = c => 1;
#if !WASM_NO_GC
        Check(End(() => loose.Call("h")) == "Trap", "a number for an object, without a signature");
        var some = new object();
        gives = c => loose.Store.Reference(some);
        Check(loose.Store.Object(loose.Call("h")) == some, "an object of C#, without a signature");
        gives = c => 1;
#else
        Check(loose.Call("h") == 1, "a number of C#, without a signature");
#endif
        Check(End(() => loose.Call("g")) == "Trap", "a number for a function, without a signature");
#if !WASM_NO_PAUSE
        Pending number = null;
        gives = c =>
        {
            number = c.Later();
            return 0;
        };
        Execution waits = loose.Begin("g");
        waits.Run(10);
        number.Done(1);
        Check(End(() => waits.Run(10)) == "Trap", "a number for a function that comes later");
#endif
        gives = c => 0;
        Check(loose.Call("g") == 0, "no function, without a signature");

        // Bytes that lie in two pieces of the memory are a copy, whose length the module chose.
        byte[] reads = new Build()
            .Type("ii", "")
            .Type("", "")
            .Add(2, "e", "h", 0, 0)
            .Function(1, null, 0x03, 0x40, 0x41, 0, 0x41, S(100 << 16), 0x10, 0, 0x0C, 0, 0x0B)
            .Add(5, 0, U(100))
            .Export("f", 0, 1)
            .Bytes();
        long steps = 0;
        Imports text = new Imports().Add("e", "h", "ii:", c =>
        {
            steps = c.Caller.Store.Fuel;
            c.Text(0);
            steps -= c.Caller.Store.Fuel;
            return 0;
        });
        new Instance(
            new Module(
                new Build()
                    .Type("ii", "")
                    .Type("", "")
                    .Add(2, "e", "h", 0, 0)
                    .Function(1, null, 0x41, 0, 0x41, S(40000), 0x10, 0)
                    .Add(5, 0, 1)
                    .Export("f", 0, 1)
                    .Bytes()
            ),
            text
        ).Call("f");
        Check(steps >= 10000, "a text of 40,000 bytes costs " + steps);
        int copies = 0;
        var reader = new Instance(new Module(reads), new Imports().Add("e", "h", "ii:", c =>
            {
                copies++;
                return c.Bytes(0).Length;
            }), new Store(new Limits { Fuel = 20000000 }));
        Check(
            End(() => reader.Call("f")) == "Limit" && copies < 100,
            "6 MB for C# again and again: " + copies + " times"
        );

        // The memory moves while the module waits for C#.
        now = c =>
        {
            one.Call("grow");
            one.Memory[c.Int(0)] = 77;
            return 0;
        };
        Check(one.Call("get", 65536) == 77, "memory that grew inside");
        // New instances in the same store while a function runs: all arrays of the store move.
        var others = new List<Instance>();
        now = c =>
        {
            for (int i = 0; i < 100; i++)
                others.Add(new Instance(module, imports, store));
            return 3;
        };
        Check(one.Call("deep", 10) == 55 + 3, "a hundred new instances inside");
        now = c => c.Int(0);
        Check(others[99].Call("call", 8) == 9, "one of them");

        // The right end when a function of C# is the export itself, and wrong calls of C#.
        Check(End(() => one.Call("call")) == "ArgumentException", "too few arguments");
        Check(End(() => one.Call("call", 1, 2)) == "ArgumentException", "too many arguments");
        Check(End(() => one.Call("nothing")) == "Unlinkable", "no such function");

        // The stack of the thread: a small one, as other threads have on an iPhone (512 KB), holds as many calls into each other as the limits allow.
        string end = "";
        now = c => one.Call("call", c.Int(0) - 1);
        var t = new Thread(() => end = End(() => one.Call("call", 1000000)), 256 * 1024);
        t.Start();
        t.Join();
        Check(end == "Limit", "calls into each other on a small stack: " + end);

#if !WASM_NO_GC
        Shared();
        Collects();
#endif
#if !WASM_NO_EXCEPTIONS
        Thrown();
#endif
        Copies();
        Grows();
        Engine();
#if !WASM_NO_TRACES
        Traces();
#endif
#if !WASM_NO_PAUSE
        Pauses();
#endif
#if WASM_ATOMICS
        Atomics.All(Check);
#endif
        Stores();
#if !WASM_NO_JOIN
        Joins();
#endif

        // C# gives all steps that there are and calls back. A place in the code is added to them, so they must not be the highest number: a jump over much code, and then a loop that looks at them.
        Instance far = null;
        far = new Instance(
            new Module(
                new Build()
                    .Type("i", "i")
                    .Add(2, "e", "h", 0, 0)
                    .Function(0, null, 0x20, 0, 0x10, 0)
                    .Function(
                        0,
                        null,
                        Join(0x02, 0x40, 0x20, 0, 0x0D, 0),
                        Repeat(3000, 0x41, 1, 0x24, 0),
                        Join(0x0B, 0x03, 0x40, 0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B, 0x41, 7)
                    )
                    .Add(6, I32, 1, 0x41, 0, 0x0B)
                    .Export("ask", 0, 1)
                    .Export("far", 0, 2)
                    .Bytes()
            ),
            new Imports().Add("e", "h", "i:i", c =>
            {
                far.Store.Fuel = long.MaxValue;
                return far.Call("far", 3);
            }),
            new Store()
        );
        string ends = End(() => far.Call("ask", 1));
        Check(ends == "returned" && far.Call("ask", 1) == 7, "all steps that there are: " + ends);

        // Two stores do not see each other.
        var alone = new Instance(module, imports, new Store());
        Check(
            End(() =>
                new Instance(
                    new Module(new Build().Type("i", "i").Add(2, "x", "call", 0, 0).Bytes()),
                    new Imports().Add("x", alone),
                    store
                )
            ) == "Unlinkable",
            "a function of another store"
        );
    }

    // C# makes a memory larger, as the host of a program of Emscripten has to: also while the module runs, which sees it at once, and never past a limit.
    static void Grows()
    {
        byte[] file = new Build()
            .Type("i", "i")
            .Type("ii", "i")
            .Add(2, "e", "memory", 2, 1, 1, 10)
            .Add(2, "e", "grow", 0, 0)
            // go(by, at): asks for so many pages, writes there, and gives the pages of the memory * 1000 and what it reads there.
            .Function(
                1,
                null,
                new byte[] { 0x20, 0, 0x10, 0, 0x1A, 0x20, 1, 0x41, 7, 0x36, 2, 0, 0x3F, 0, 0x41 },
                Build.S(1000),
                new byte[] { 0x6C, 0x20, 1, 0x28, 2, 0, 0x6A }
            )
            .Export("go", 0, 1)
            .Bytes();
        var limits = new Limits { Bytes = 1 << 20 };
        var store = new Store(limits);
        var m = new Memory(store, 1, 10);
        long answer = 0;
        var one = new Instance(
            new Module(file),
            new Imports().Add("e", "memory", m).Add("e", "grow", "i:i", c => answer = m.Grow(c.Int(0))),
            store
        );
        Check(End(() => one.Call("go", 0, 65536)) == "Trap", "a page that is not there");
        Check(m.Grow(1) == 1 && m.Pages == 2 && m.Size == 131072, "a page more from C#");
        Check(one.Call("go", 2, 200000) == 4007 && answer == 2, "two more while the module runs");
        Check(
            m.Grow(0) == 4 && m.Grow(-1) == -1 && m.Grow(long.MaxValue) == -1 && m.Pages == 4,
            "sizes that make no sense"
        );
        Check(m.Grow(7) == -1 && m.Pages == 4, "past its own greatest size");
        long used = store.BytesUsed;
        limits.Bytes = used + 65536;
        Check(m.Grow(2) == -1 && store.BytesUsed == used && m.Grow(1) == 4, "past the limit of the store");
        Check(store.BytesUsed == used + 65536, "a page counts whole: " + (store.BytesUsed - used));

        // f(n) calls itself n times: its registers grow, and a game that asks sees them. The calls themselves take 12 bytes each, 98,304 at most here. With WASM_COMPILED and WASM_SWITCHING they are there from the start.
#if !WASM_COMPILED && !WASM_SWITCHING
        var deep = new Instance(
            new Module(
                new Build()
                    .Type("i", "i")
                    .Function(0, null, 0x20, 0, 0x04, 0x40, 0x20, 0, 0x41, 1, 0x6B, 0x10, 0, 0x1A, 0x0B, 0x20, 0)
                    .Export("f", 0, 0)
                    .Bytes()
            ),
            null,
            new Store()
        );
        deep.Call("f", 1);
        used = deep.Store.BytesUsed;
        deep.Call("f", 5000);
        Check(
            deep.Store.BytesUsed - used >= 150000,
            "registers for 5,000 calls count: " + (deep.Store.BytesUsed - used)
        );
#endif

        // The work grows with the memory, so a module pays for it.
        limits = new Limits { Bytes = 1L << 30, Fuel = 5000 };
        store = new Store(limits);
        var large = new Memory(store, 9000);
        Check(large.Grow(1) == 9000, "C# alone pays nothing");
        HostFunction asks = c => large.Grow(1);
        var call = new Instance(
            new Module(new Build().Type().Add(2, "e", "f", 0, 0).Function(0, null, 0x10, 0).Export("f", 0, 1).Bytes()),
            new Imports().Add("e", "f", ":", c => asks(c) * 0),
            store
        );
        Check(End(() => call.Call("f")) == "Limit", "a module pays for what C# does for it");
    }

    // A C# function may copy what fits beside what the store holds, and a copy is not held.
    static void Copies()
    {
        byte[] file = new Build()
            .Type("ii", "")
            .Add(2, "e", "read", 0, 0)
            .Add(5, 0, 40)
            .Function(0, null, 0x20, 0, 0x20, 1, 0x10, 0)
            .Export("run", 0, 1)
            .Bytes();
        bool asText = false;
        long seen = 0;
        var imports = new Imports().Add("e", "read", "ii:", c =>
        {
            seen = asText ? c.Text(0).Length : c.Bytes(0).Length;
            return 0;
        });
        var store = new Store(new Limits { Bytes = 5000000, Fuel = 1 << 30 });
        var one = new Instance(new Module(file), imports, store);
        for (int i = 0; i < 5; i++)
            Check(End(() => one.Call("run", 10, 2 << 20)) == "returned" && seen == 2 << 20, "a copy that fits " + i);
#if !WASM_NO_PIECES
        Check(End(() => one.Call("run", 10, 2600000)) == "Limit", "a copy that does not fit");
#endif
        asText = true;
        Check(End(() => one.Call("run", 10, 2 << 20)) == "Limit", "a text of three times as many bytes");
        Check(End(() => one.Call("run", 10, 700000)) == "returned" && seen == 700000, "a text that fits");
        Check(End(() => new Instance(new Module(file, false), new Imports(), store)) == "Unlinkable", "still at work");
    }

    // What cannot come from a module that was checked says so: a phone reports whether the script was wrong or the core.
    static void Engine()
    {
        byte[] file = new Build().Type("", "").Function(0, null, 0x10, 99).Export("run", 0, 0).Bytes();
        Check(
            End(() => new Instance(new Module(file, false), new Imports(), new Store()).Call("run")) == "Engine",
            "a wrong module that nobody checked"
        );
    }

#if !WASM_NO_TRACES
    static WasmTrap Trap(Action a)
    {
        try
        {
            a();
        }
        catch (WasmTrap e)
        {
            return e;
        }
        return new WasmTrap(TrapKind.Exit, "nothing happened");
    }

    // The custom section "name" with these bytes in it, behind the last section.
    static byte[] Named(byte[] file, params object[] parts)
    {
        byte[] body = Build.Join("name", Build.Join(parts));
        return Build.Join(file, 0, Build.U(body.Length), body);
    }

    // The lines of the calls. An offset becomes the byte that stands there in the file, so 0 is unreachable and 10 a call.
    static string Lines(WasmTrap e, byte[] file)
    {
        var r = new System.Text.StringBuilder();
        foreach (string line in e.Calls.Split('\n'))
        {
            string one = line.Trim();
            int at = one.IndexOf(":0x", StringComparison.Ordinal);
            if (at >= 0)
            {
                int end = one.Length - (one.EndsWith(")", StringComparison.Ordinal) ? 1 : 0),
                    offset = Convert.ToInt32(one.Substring(at + 3, end - at - 3), 16);
                one = one.Substring(0, at) + " " + file[offset].ToString("x") + one.Substring(end);
            }
            if (one != "")
                r.Append(one).Append('\n');
        }
        return r.ToString().TrimEnd('\n');
    }

    static void Is(string got, string want, string name)
    {
        if (got != want)
            Console.WriteLine("got " + got + "\nwant " + want);
        Check(got == want, name);
    }

    // Where a trap was. test/Random compares the calls of thousands of traps with V8; here is what V8 does not have.
    static void Traces()
    {
        // buy(i) calls pay(i), which calls h(i) and then traps. deep calls itself for ever, loop runs for ever. twice(i) calls buy.
        byte[] plain = new Build()
            .Type("i", "i")
            .Type("", "")
            .Add(2, "e", "h", 0, 0)
            .Function(0, null, 0x20, 0, 0x10, 0, 0x1A, 0x00)
            .Function(0, null, 0x20, 0, 0x10, 1)
            .Function(1, null, 0x10, 3)
            .Function(1, null, 0x03, 0x40, 0x0C, 0, 0x0B)
            .Export("buy", 0, 2)
            .Export("deep", 0, 3)
            .Export("loop", 0, 4)
            .Bytes();
        byte[] file = Named(plain, 0, 6, "event", 1, 11, 2, 1, "pay", 2, "buy!");
        // The names of this map have 1 + 2 * (1 + 1) + 3 + 4 bytes.
        file = Named(plain, 0, 6, "event", 1, 12, 2, 1, "pay", 2, "buy!");
        HostFunction now = c => 0;
        var imports = new Imports().Add("e", "h", "i:i", c => now(c));
        var store = new Store(new Limits { Fuel = 100000 });
        var one = new Instance(new Module(file), imports, store);
        const string direct = "at pay (wasm:wasm-function[1] 0)\nat buy! (wasm:wasm-function[2] 10)";
        Is(Lines(Trap(() => one.Call("buy", 1)), file), direct, "the calls of a trap with their names");
        one.Module.Name = "event 3";
        Is(
            Lines(Trap(() => one.Call("buy", 1)), file),
            direct.Replace("(wasm", "(event 3"),
            "and the name of the module"
        );
        Is(Trap(() => new Module(new byte[] { 1 })).Calls, "", "no calls");

        // A load that the compiler joined with its address, of a number half of which lies behind the memory: the place is that of the load, and not that of the division before it.
        foreach (int load in new[] { 0x28, 0x29, 0x2F })
        foreach (string sum in new[] { "constant", "shifted", "table" })
        {
            object address =
                sum == "constant" ? new byte[] { 0x20, 0, 0x41, 1, 0x6A }
                : sum == "shifted" ? new byte[] { 0x20, 0, 0x20, 0, 0x41, 1, 0x74, 0x6A }
                : new byte[] { 0x20, 0, 0x41, 2, 0x74 };
            byte[] edge = new Build()
                .Type("i", "")
                .Function(0, null, 0x20, 0, 0x20, 0, 0x6D, 0x1A, address, load, 0, sum == "table" ? 3 : 0, 0x1A)
                .Add(5, 0, 1)
                .Export("f", 0, 0)
                .Bytes();
            int from =
                sum == "constant" ? 65534
                : sum == "shifted" ? 21845
                : 16383;
            WasmTrap e = Trap(() => new Instance(new Module(edge)).Call("f", from));
            Check(
                e.Message.Contains("memory") && Lines(e, edge).Contains(" " + load.ToString("x")),
                "the place of load " + load.ToString("x") + " from a " + sum + ": " + e.Message + " " + Lines(e, edge)
            );
        }

        // C# between: h calls buy again, once.
        now = c => c.Int(0) == 0 ? 0 : one.Call("buy", 0);
        string twice = Lines(Trap(() => one.Call("buy", 1)), file);
        Is(
            twice,
            (
                direct + "\nat a function of C#\nat pay (wasm:wasm-function[1] 10)\nat buy! (wasm:wasm-function[2] 10)"
            ).Replace("(wasm", "(event 3"),
            "calls through C#"
        );
        // One that C# throws itself, and one that it kept: the way of the first time stays, and the new one comes behind.
        now = c => throw new WasmTrap(TrapKind.Trap, "mine");
        Is(
            Lines(Trap(() => one.Call("buy", 1)), file),
            "at pay (event 3:wasm-function[1] 10)\nat buy! (event 3:wasm-function[2] 10)",
            "a trap of C#"
        );
        now = c => 0;
        WasmTrap kept = Trap(() => one.Call("buy", 1));
        now = c => throw kept;
        Check(Trap(() => one.Call("buy", 1)) == kept && kept.Calls.Split('\n').Length == 6, "one that C# kept");
        now = c =>
        {
            Trap(() => one.Call("buy", 1));
            return 0;
        };
        int inner = 0;
        now = c =>
        {
            if (inner++ == 0)
                Trap(() => one.Call("buy", 1));
            return 0;
        };
        Is(
            Lines(Trap(() => one.Call("buy", 1)), file),
            direct.Replace("(wasm", "(event 3"),
            "a trap that C# caught leaves nothing"
        );

        // Limits.
        now = c => 0;
        WasmTrap end = Trap(() => one.Call("loop"));
        Is(Lines(end, file), "at event 3:wasm-function[4] c", "a loop without end");
        string report = end.Report();
        Check(
            report.StartsWith(
                "Limit: out of fuel: more steps than Limits.Fuel. An endless loop?\nmodule: event 3\nsteps: 100000\nbytes: ",
                StringComparison.Ordinal
            ) && report.EndsWith("\n" + end.Calls, StringComparison.Ordinal),
            "a report"
        );
        end = Trap(() => one.Call("deep"));
        string[] deep = end.Calls.TrimEnd('\n').Split('\n');
        Check(
            end.Message == "call stack exhausted"
                && deep.Length == 65
                && deep[40].StartsWith("    ... ", StringComparison.Ordinal)
                && deep[39] == deep[41],
            "a long way is cut"
        );
        Check(end.ToString().Contains("wasm-function[3]"), "and is in the text for a log");

        // To ask costs the module nothing, and what it is asked for later is the same.
        long fuel = store.Fuel,
            used = store.BytesUsed;
        end = Trap(() => one.Call("buy", 1));
        fuel = store.Fuel;
        used = store.BytesUsed;
        string calls = end.Calls;
        Check(store.Fuel == fuel && store.BytesUsed == used && calls == end.Calls, "to ask costs nothing");
        // Without fuel and with a full store too.
        var small = new Store(new Limits { Fuel = 1000 });
        var poor = new Instance(new Module(file), imports, small);
        Is(Lines(Trap(() => poor.Call("loop")), file), "at wasm:wasm-function[4] c", "a store without fuel");

        // The function that a new instance starts with, made by C# that a module called.
        byte[] starts = new Build().Type().Function(0, null, 0x00).Add(8, 0).Bytes();
        starts = Build.Join(new Build().Type().Function(0, null, 0x00).Export("f", 0, 0).Bytes());
        now = c =>
        {
            new Instance(new Module(starts), null, store).Call("f");
            return 0;
        };
        Is(
            Lines(Trap(() => one.Call("buy", 1)), file).Split('\n').Length.ToString(),
            "4",
            "an instance made on the way"
        );

#if !WASM_NO_PAUSE
        // Slices: the steps of all of them, and the calls that waited since an earlier one.
        now = c => 0;
        Execution x = one.Begin("loop");
        for (int i = 0; i < 10; i++)
            x.Run(1000);
        x.Stop();
        Pending later = null;
        now = c =>
        {
            later = c.Later();
            return 0;
        };
        x = one.Begin("buy", 1);
        x.Run(1000);
        later.Done(7);
        end = Trap(() => x.Run(1000));
        Is(Lines(end, file), direct.Replace("(wasm", "(event 3"), "after a pause");
        // count(i) runs i rounds and traps.
        byte[] counts = new Build()
            .Type("i", "")
            .Function(0, null, 0x03, 0x40, 0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B, 0x00)
            .Export("count", 0, 0)
            .Bytes();
        x = new Instance(new Module(counts)).Begin("count", 5000);
        end = Trap(() =>
        {
            while (!x.Run(1000)) { }
        });
        string steps = end.Report();
        int at = steps.IndexOf("steps: ", StringComparison.Ordinal) + 7;
        long said = long.Parse(steps.Substring(at, steps.IndexOf('\n', at) - at));
        Check(said > 10000 && said < 25000, "the steps of all slices: " + said);
#endif

        // Names of a stranger: cut, without line breaks, and nothing but a missing name when the section is wrong.
        now = c => 0;
        string Name(byte[] strange)
        {
            string line = Trap(() => new Instance(new Module(strange), imports).Call("buy", 1)).Calls.Split('\n')[0];
            return line.Contains(" (wasm")
                ? line.Substring(7, line.LastIndexOf(" (wasm", StringComparison.Ordinal) - 7)
                : "";
        }
        Is(Name(Named(plain, 1, 8, 1, 1, "a\nb\u0007c")), "a?b?c", "a name with a line break");
        Is(Name(Named(plain, 1, Build.U(1004), 1, 1, new string('x', 1000))).Length.ToString(), "200", "a long name");
        Is(Name(Named(plain, 1, 4, 1, 1, 1, 0xFF)), "\uFFFD", "a name that is no text");
        Is(Name(Named(plain, 1, 3, 1, 1, 0)), "", "an empty name");
        foreach (
            byte[] wrong in new[]
            {
                new byte[] { 1 },
                new byte[] { 1, 100 },
                new byte[] { 1, 2, 1, 1 },
                Build.Join(1, 6, Build.U(uint.MaxValue), 1),
                Build.Join(1, 3, 1, 1, 100),
                Build.Join(1, 5, 1, 1, 0xFF, 0xFF, 0xFF),
                new byte[] { 0x80 },
                Build.Join(7, Build.U(uint.MaxValue)),
            }
        )
            Is(Name(Named(plain, wrong)), "", "a name section that is wrong");
        var random = new Random(5);
        string odd = "";
        for (int i = 0; i < 2000; i++)
        {
            byte[] hurt = { 0, 6, 5, 1, 2, 3, 4, 5, 1, 11, 2, 1, 3, 1, 2, 3, 2, 4, 1, 2, 3, 4 };
            for (int k = random.Next(1, 5); k > 0; k--)
                hurt[random.Next(hurt.Length)] = (byte)(random.Next(2) == 0 ? random.Next(25) : random.Next(256));
            string ends = End(() => Name(Named(plain, hurt)));
            if (ends != "returned")
                odd = ends;
        }
        Is(odd, "", "damaged name sections");
        // The last section that says it is one counts for nothing when the first one has the name.
        Is(Name(Named(Named(plain, 1, 6, 1, 1, "one"), 1, 6, 1, 1, "two")), "one", "two of them");

#if !WASM_NO_EXCEPTIONS
        // An exception that crosses C# keeps the way before it, and one that was caught begins anew.
        byte[] throws = new Build()
            .Type("i", "i")
            .Type("i", "")
            .Add(2, "e", "h", 0, 0)
            .Add(13, 0, 1)
            .Function(1, null, 0x20, 0, 0x08, 0)
            .Function(0, null, 0x20, 0, 0x10, 0)
            .Export("throw", 0, 1)
            .Export("call", 0, 2)
            .Bytes();
        var two = new Instance(new Module(throws), imports, store);
        now = c => two.Call("throw", 5);
        end = Trap(() => two.Call("call", 1));
        Is(
            end.Kind + "\n" + Lines(end, throws),
            "Exception\nat wasm:wasm-function[1] 8\nat a function of C#\nat wasm:wasm-function[2] 10",
            "an exception through C#"
        );
#endif

        // An indirect call that finds no function: beyond the end, nothing there, of another type. 7 / 7 notes another place before.
        byte[] table = new Build()
            .Type("i", "i")
            .Type("", "")
            .Function(0, null, 0x41, 7, 0x41, 7, 0x6D, 0x1A, 0x41, 1, 0x20, 0, 0x11, 0, 0)
            .Function(1, null)
            .Add(4, 0x70, 0, 3)
            .Add(9, 0, 0x41, 1, 0x0B, 1, 1)
            .Export("run", 0, 0)
            .Bytes();
        one = new Instance(new Module(table), new Imports(), new Store());
        foreach (int item in new[] { 0, 1, 3 })
            Is(
                Lines(Trap(() => one.Call("run", item)), table),
                "at wasm:wasm-function[0] 11",
                "an indirect call of " + item
            );
    }
#endif

#if !WASM_NO_EXCEPTIONS
    // Exceptions of a module that cross a function of C#.
    static void Thrown()
    {
        // throw(i) throws i. call(i) is h(i). catch(i) gives h(i) + 100, or what was thrown; all(i) the same with catch_all, or what stands in a global. tail(i): as catch, and h is the end of a function between. again(i) does catch for ever.
        byte[] take = Join(0x02, I32, 0x1F, 0x40, 1, 0, 0, 0, 0x20, 0, 0x10),
            after = Join(0x41, 0xE4, 0, 0x6A, 0x0F, 0x0B, 0x00, 0x0B);
        var build = new Build()
            .Type("i", "i")
            .Type("i", "")
            .Type("e", "")
            .Type("e", "e")
            .Add(2, "e", "h", 0, 0)
            .Add(2, "e", "x", 0, 3)
            .Add(13, 0, 1)
            .Add(13, 0, 2)
            .Function(1, null, 0x20, 0, 0x08, 0)
            .Function(0, null, 0x20, 0, 0x10, 0)
            .Function(0, null, take, 0, after)
            .Function(
                0,
                null,
                0x02,
                0x40,
                0x1F,
                0x40,
                1,
                2,
                0,
                0x20,
                0,
                0x10,
                0,
                0x41,
                0xE4,
                0,
                0x6A,
                0x0F,
                0x0B,
                0x00,
                0x0B,
                0x23,
                0
            )
            .Function(1, null, 0x03, 0x40, 0x20, 0, 0x10, 4, 0x1A, 0x0C, 0, 0x0B)
            .Function(2, null, 0x20, 0, 0x08, 1)
            .Function(3, null, 0x02, Build.Extern, 0x1F, 0x40, 1, 0, 1, 0, 0x20, 0, 0x10, 1, 0x0F, 0x0B, 0x00, 0x0B)
#if !WASM_NO_TAIL_CALLS
            .Function(0, null, 0x20, 0, 0x12, 0)
            .Function(0, null, take, 9, after)
            .Export("tail", 0, 10)
            // left(i) ends in h(i) inside of a block that catches all.
            .Function(0, null, 0x02, 0x40, 0x1F, 0x40, 1, 2, 0, 0x20, 0, 0x12, 0, 0x0B, 0x0B, 0x41, 1)
            .Export("left", 0, 11)
#endif
            .Add(6, I32, 0, 0x41, 55, 0x0B)
            .Export("throw", 0, 2)
            .Export("call", 0, 3)
            .Export("catch", 0, 4)
            .Export("all", 0, 5)
            .Export("again", 0, 6)
            .Export("throwE", 0, 7)
            .Export("catchE", 0, 8);
        var module = new Module(build.Bytes());
        HostFunction now = null;
        var imports = new Imports().Add("e", "h", "i:i", c => now(c)).Add("e", "x", "e:e", c => now(c));
        var store = new Store(new Limits { Fuel = 5000000, Bytes = 8 << 20 });
        var one = new Instance(module, imports, store);
        now = c => c.Int(0);
        Check(one.Call("catch", 1) == 101, "nothing thrown");
        now = c => one.Call("throw", c.Int(0) + 1);
        Check(one.Call("catch", 5) == 6 && one.Call("all", 5) == 55, "an exception that crosses C#");
#if !WASM_NO_TAIL_CALLS
        Check(one.Call("tail", 5) == 6, "one behind a tail call");
        Check(one.Call("tail", 7) == 8, "and again");
        Check(End(() => one.Call("left", 5)) == "Exception", "a block that a tail call left");
#endif
        Check(End(() => one.Call("call", 1)) == "Exception", "one that nobody catches");
        now = c =>
        {
            for (int i = 0; i < 100; i++)
                new Instance(module, imports, store);
            return one.Call("throw", 9);
        };
        Check(one.Call("all", 5) == 55, "a global after the store grew");
        Instance sets = null;
        sets = new Instance(
            new Module(
                new Build()
                    .Type()
                    .Type("i", "")
                    .Type("", "i")
                    .Add(2, "e", "h", 0, 0)
                    .Add(13, 0, 0)
                    .Function(1, null, 0x20, 0, 0x24, 0, 0x08, 0)
                    .Function(2, null, 0x02, 0x40, 0x1F, 0x40, 1, 2, 0, 0x10, 0, 0x0B, 0x0B, 0x23, 0)
                    .Add(6, I32, 1, 0x41, 55, 0x0B)
                    .Export("set", 0, 1)
                    .Export("get", 0, 2)
                    .Bytes()
            ),
            new Imports().Add("e", "h", ":", c =>
            {
                for (int i = 0; i < 1000; i++)
                    new Instance(module, imports, store);
                sets.Call("set", 66);
                return 0;
            }),
            store
        );
        Check(sets.Call("get") == 66, "a global that changed after the store grew");
        // What it writes then goes to the new list of the store.
        var writes = new Instance(
            new Module(
                new Build()
                    .Type("i", "i")
                    .Type()
                    .Add(2, "e", "h", 0, 0)
                    .Function(
                        1,
                        null,
                        0x02,
                        0x40,
                        0x1F,
                        0x40,
                        1,
                        2,
                        0,
                        0x41,
                        0,
                        0x10,
                        0,
                        0x1A,
                        0x0B,
                        0x0B,
                        0x41,
                        7,
                        0x24,
                        0
                    )
                    .Add(6, I32, 1, 0x41, 1, 0x0B)
                    .Export("f", 0, 1)
                    .Export("g", 3, 0)
                    .Bytes()
            ),
            imports,
            store
        );
        now = c =>
        {
            for (int i = 0; i < 1000; i++)
                new Global(store, 'i', i);
            return one.Call("throw", 9);
        };
        writes.Call("f");
        Check(((Global)writes.Export("g")).Value == 7, "a global that is set after the store grew");
        now = c => c.Int(0) == 0 ? one.Call("throw", 77) : one.Call("call", c.Int(0) - 1);
        Check(one.Call("catch", 5) == 77, "through six calls into each other");
        now = c =>
        {
            try
            {
                one.Call("throw", 5);
            }
            catch (WasmTrap) { }
            return 3;
        };
        Check(one.Call("catch", 1) == 103, "one that C# catches");
        now = c => throw new InvalidOperationException("mine");
        Check(
            End(() => one.Call("all", 1)) == "InvalidOperationException",
            "an exception of the game goes to the game"
        );
        now = c =>
        {
            new Instance(
                new Module(new Build().Type().Function(0, null, 0x00).Export("f", 0, 0).Bytes()),
                null,
                store
            ).Call("f");
            return 0;
        };
        Check(End(() => one.Call("all", 1)) == "Trap", "a trap is no exception of a module");

        // C# keeps it and throws it later, also into another store, which does not know its kind.
        WasmTrap kept = null;
        try
        {
            one.Call("throw", 66);
        }
        catch (WasmTrap e)
        {
            kept = e;
        }
        now = c => throw kept;
        Check(one.Call("catch", 1) == 66 && one.Call("catch", 1) == 66, "one that C# kept");
        var other = new Instance(module, imports, new Store());
        Check(
            End(() => other.Call("catch", 1)) == "Exception" && End(() => other.Call("all", 1)) == "Exception",
            "one of another store"
        );
#if !WASM_NO_GC
        var mine = new object();
        try
        {
            one.Call("throwE", store.Reference(mine));
        }
        catch (WasmTrap e)
        {
            kept = e;
        }
        now = c => 0;
        for (int i = 0; i < 300000; i++)
            one.Call("catchE", store.Reference(new object()));
        store.Collect();
        store.Reference(new object());
        now = c => throw kept;
        Check(store.Object(one.Call("catchE", 0)) == mine, "an object in an exception that C# kept");
        // The place of that exception, and an object of C#: neither is a reference to an exception.
        var rethrow = new Instance(
            new Module(new Build().Type("x", "").Function(0, null, 0x20, 0, 0x0A).Export("f", 0, 0).Bytes()),
            null,
            store
        );
        string ends = "";
        for (int i = 1; i < 5000; i += 2)
            if (End(() => rethrow.Call("f", i)) != "Trap")
                ends = "the number " + i;
        Check(
            ends == "" && End(() => rethrow.Call("f", store.Reference(mine))) == "Trap",
            "a number that is no exception: " + ends
        );
        now = c => one.Call("throwE", c.Long(0));
        for (int i = 0; i < 100000; i++)
            one.Call("catchE", store.Reference(mine));
        Check(store.Object(one.Call("catchE", store.Reference(mine))) == mine, "many exceptions with objects");
#if !WASM_NO_PAUSE
        Pending later = null;
        now = c =>
        {
            later = c.Later();
            return 8;
        };
        Execution x = one.Begin("catchE", 0);
        x.Run(100);
        later.Done(store.Reference(mine));
        Check(x.Run(100) && store.Object(x.Result) == mine, "an object that comes later");
        x = one.Begin("catchE", 0);
        x.Run(100);
        later.Done(8);
        Check(End(() => x.Run(100)) == "Trap" && x.IsDone, "a number that comes later and is no object");
#endif
#endif
        now = c => one.Call("throw", c.Int(0) + 1);
        Check(End(() => one.Call("again", 1)) == "Limit", "exceptions through C# for ever");
        // 5 million steps of exceptions, each time. Under qemu one of them takes four minutes.
        for (int i = 0; i < 20; i += Slower)
            End(() => one.Call("again", 1));
        Check(one.Call("catch", 5) == 6 && store.BytesUsed < 8 << 20, "and after many");
    }
#endif

    // C# functions of one store that call a module of another one: the thread's stack and the steps are the same ones.
    static void Deeper(int calls, Action what)
    {
        long a = calls,
            b = a * 3,
            c = b ^ a;
        if (calls == 0)
            what();
        else
            Deeper(calls - 1, what);
        GC.KeepAlive(a + b + c);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static WeakReference RunsLast(Module module)
    {
        var one = new Instance(module, new Imports().Add("e", "h", "i:i", c => 0), new Store());
        one.Call("work", 1);
        return new WeakReference(one.Store);
    }

    static void Stores()
    {
        // ask(x) is h(x) + 1, many(n) calls h(n) down to h(1), burn() never ends, work(n) goes n rounds.
        var module = new Module(
            new Build()
                .Type("i", "i")
                .Add(2, "e", "h", 0, 0)
                .Function(0, null, 0x20, 0, 0x10, 0, 0x41, 1, 0x6A)
                .Function(
                    0,
                    null,
                    Join(0x03, 0x40, 0x20, 0, 0x10, 0, 0x1A, 0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B, 0x41, 7)
                )
                .Function(0, null, 0x03, 0x40, 0x0C, 0, 0x0B, 0x41, 0)
                .Function(0, null, 0x03, 0x40, 0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B, 0x41, 3)
                .Export("ask", 0, 1)
                .Export("many", 0, 2)
                .Export("burn", 0, 3)
                .Export("work", 0, 4)
                .Bytes()
        );
        HostFunction now = c => 0;
        var limits = new Dictionary<Instance, Limits>();
        Func<long, int, Instance> make = (fuel, nesting) =>
        {
            var its = new Limits { Fuel = fuel, Nesting = nesting };
            var made = new Instance(module, new Imports().Add("e", "h", "i:i", c => now(c)), new Store(its));
            limits.Add(made, its);
            return made;
        };
        const long all = 1000000;
        var ring = new Instance[5];
        for (int i = 0; i < ring.Length; i++)
            ring[i] = make(all, i == 3 ? 20 : 30);
        Instance a = ring[0],
            b = ring[1];
        // Made once before, for the compiler costs steps too.
        foreach (Instance one in ring)
            one.Call("work", 1);
        int calls = 0,
            most = 0;
        now = c =>
        {
            most = Math.Max(most, ++calls);
            try
            {
                return ring[calls % 5].Call("ask", 1);
            }
            finally
            {
                calls--;
            }
        };
        Check(End(() => a.Call("ask", 1)) == "Limit" && most == 21, "five stores in a ring go as deep as one: " + most);
        // What a call that starts at C# has, so nothing of the thread stayed.
        Func<Instance, long> whole = x =>
        {
            x.Call("work", 1);
            return limits[x].Fuel - x.Store.Fuel;
        };
        Check(whole(a) < 20 && whole(b) < 20, "the thread is free after a trap: " + whole(a) + " " + whole(b));
        most = 0;
        End(() => a.Call("ask", 1));
        Check(most == 21, "and the depth begins anew: " + most);

        now = c => throw new InvalidOperationException("mine");
        HostFunction throws = now,
            asks = c => b.Call("ask", 1);
        now = c => c.Caller == a ? asks(c) : throws(c);
        Check(End(() => a.Call("ask", 1)) == "InvalidOperationException", "an exception of C# through two stores");
        Check(whole(b) < 20 && whole(a) < 20, "the thread is free after an exception of C#");

        // One that never ends takes what the first one has, but for a 64th, and not that again for each question.
        int ended = 0;
        long given = 0;
        now = c =>
        {
            if (End(() => b.Call("burn", 0)) == "Limit")
                ended++;
            return 0;
        };
        Check(a.Call("ask", 0) == 1 && ended == 1, "who asks one that never ends goes on: " + ended);
        Check(a.Store.Fuel > all / 80 && a.Store.Fuel < all / 60, "with a 64th of the steps: " + a.Store.Fuel);
        ended = 0;
        Check(End(() => a.Call("many", 100)) == "Limit" && ended < 5, "and does not ask it 100 times: " + ended);

        // What the other one used and no more.
        now = c =>
        {
            b.Call("work", 1000);
            given = b.Store.Fuel;
            return 0;
        };
        a.Call("ask", 0);
        long used = all - a.Store.Fuel;
        Check(used > 1000 && used < 9000, "the steps of the other store: " + used);
        Check(given > all / 2 && given < all, "it had those of the first one: " + given);
        limits[b].Fuel = 500;
        now = c => End(() => b.Call("work", 1000)) == "Limit" ? 1 : 0;
        Check(a.Call("ask", 0) == 2, "its own limit counts too");
        limits[b].Fuel = all;

        // And back into the first store, which pays once.
        now = c =>
            c.Int(0) == 2 ? b.Call("ask", 1)
            : c.Int(0) == 1 ? a.Call("work", 10000)
            : 0;
        a.Call("ask", 2);
        long around = all - a.Store.Fuel;
        a.Call("work", 10000);
        long straight = all - a.Store.Fuel;
        Check(
            around >= straight && around < straight + 100,
            "a store that calls itself through another one pays once: " + around + " " + straight
        );

        // A game that wants to give more.
        now = c =>
        {
            a.Store.Fuel = all * 10;
            long had = End(() => b.Call("work", 50000)) == "returned" ? 1 : 0;
            a.Store.Fuel = all;
            return had;
        };
        Check(a.Call("ask", 0) == 2, "C# may give the first one more");

#if !UNITY_WEBGL
        // Another thread has a stack of its own, and a time of its own.
        string end = "";
        long left = 0;
        most = 0;
        now = c =>
        {
            if (c.Caller != a)
            {
                most++;
                return most < 25 ? b.Call("ask", 1) : 0;
            }
            var other = new System.Threading.Thread(() =>
            {
                end = End(() => b.Call("ask", 1));
                left = b.Store.Fuel;
            });
            other.Start();
            other.Join();
            return 0;
        };
        limits[a].Nesting = 1;
        a.Call("ask", 0);
        Check(end == "returned" && left > all - 1000, "a call on another thread: " + end + " " + left);
        limits[a].Nesting = 30;

        // The last store of this thread runs on another one now. A call here has nothing to do with it.
        now = c => 0;
        a.Call("ask", 0);
        using (var begun = new System.Threading.ManualResetEventSlim())
        using (var goes = new System.Threading.ManualResetEventSlim())
        {
            now = c =>
            {
                a.Store.Fuel = 1000;
                begun.Set();
                goes.Wait();
                return 0;
            };
            var other = new System.Threading.Thread(() => End(() => a.Call("ask", 0)));
            other.Start();
            begun.Wait();
            b.Call("work", 1);
            left = b.Store.Fuel;
            goes.Set();
            other.Join();
        }
        Check(left > all - 1000, "a call beside the last store of the thread: " + left);

        // Behind a call of B, C# goes on for A: what asks B again still counts for A.
        now = c =>
        {
            b.Call("work", 1000);
            b.Call("work", 10000);
            return 0;
        };
        a.Call("ask", 0);
        Check(all - a.Store.Fuel > 11000, "two calls of another store: " + (all - a.Store.Fuel));

        // A thread keeps no store alive. Eight threads that go on, each after its last store: whoever keeps that one keeps eight.
        // The collectors of Mono and of IL2CPP take each number on a stack for an address, so they may find one or two of them there.
        var last = new WeakReference[8];
        using (var let = new System.Threading.CountdownEvent(last.Length))
        using (var looked = new System.Threading.ManualResetEventSlim())
        {
            var threads = new System.Threading.Thread[last.Length];
            for (int i = 0; i < last.Length; i++)
            {
                int mine = i;
                threads[i] = new System.Threading.Thread(() =>
                {
                    Deeper(20, () => last[mine] = RunsLast(module));
                    // Over what the calls left on the stack.
                    Deeper(40, () => { });
                    let.Signal();
                    looked.Wait();
                });
                threads[i].Start();
            }
            let.Wait();
            for (int i = 0; i < 5; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            int stay = 0;
            foreach (WeakReference one in last)
                stay += one.IsAlive ? 1 : 0;
            looked.Set();
            foreach (var one in threads)
                one.Join();
            Check(stay <= 2, "stores that ran last on their threads stay in memory: " + stay + " of " + last.Length);
        }
#endif
#if !WASM_NO_PAUSE

        // In slices: the other one has what is left of the whole call, and takes it from the slices that follow.
        now = c =>
        {
            b.Call("work", 20000);
            return 0;
        };
        Execution x = a.Begin("many", 5);
        int slices = 0;
        while (!x.Run(1000) && slices < 1000)
            slices++;
        Check(x.IsDone && slices == 4, "a call in slices that asks another store: " + slices);
        Check(whole(b) < 20 && whole(a) < 20, "the thread is free after slices");
        now = c =>
        {
            End(() => b.Call("burn", 0));
            return 0;
        };
        // Each slice may take as long as a whole call, and no longer.
        x = a.Begin("many", 100);
        slices = 0;
        while (!x.Run(1000) && slices < 1000)
            slices++;
        Check(x.IsDone && slices > 90, "one in slices that asks one that never ends: " + slices);

        // A slice of the other one inside of a call.
        Execution y = null;
        now = c =>
        {
            y = y ?? b.Begin("work", 1000000);
            y.Run(all / 10);
            return 0;
        };
        a.Call("ask", 0);
        used = all - a.Store.Fuel;
        Check(!y.IsDone && used > all / 10 && used < all / 10 + 1000, "the slice of another store: " + used);
        now = c => 0;
        Check(whole(a) < 20, "the thread is free after a pause");
        y.Stop();
        y = null;
        now = c =>
        {
            y = b.Begin("work", 10000000);
            y.Run(all * 100);
            return 0;
        };
        Check(
            a.Call("ask", 0) == 1 && a.Store.Fuel > all / 80,
            "a slice that is longer than what is left: " + a.Store.Fuel
        );
        y.Stop();
        // In it C# calls the other store once more. That cannot stop, so it may take what is behind the slice, and no more than the first store has.
        now = c =>
        {
            if (c.Caller == a)
            {
                y = b.Begin("ask", 1);
                End(() => y.Run(1000));
            }
            else
                End(() => b.Call("burn", 0));
            return 0;
        };
        Check(a.Call("ask", 0) == 1 && a.Store.Fuel > all / 80, "a call without end in that slice: " + a.Store.Fuel);
        y.Stop();
#endif
    }

#if !WASM_NO_JOIN
    // A module whose function at place slot of the table adds n to its argument with the function add of the caller. start: a function to call first.
    static byte[] Adds(int n, int slot, string from = "add", bool starts = false)
    {
        var b = new Build()
            .Type("ii", "i")
            .Type("i", "i")
            .Type("", "")
            .Add(2, "env", "memory", 2, 0, 1)
            .Add(2, "env", "table", 1, 0x70, 0, 1)
            .Add(2, "env", from, 0, 0)
            .Function(1, null, 0x20, 0, 0x41, Build.S(n), 0x10, 0)
            .Add(9, 0, 0x41, Build.S(slot), 0x0B, 1, 1);
        if (starts)
            b.Function(2, null, 0x41, 60, 0x41, 60, 0x28, 2, 0, 0x41, 1, 0x6A, 0x36, 2, 0).Add(8);
        byte[] r = b.Bytes();
        return starts ? Starting(r, 2) : r;
    }

    // The module with a start function: a section without a number of parts, which Build does not make.
    static byte[] Starting(byte[] module, int function)
    {
        var r = new List<byte>();
        for (int i = 0; i < 8; i++)
            r.Add(module[i]);
        for (int p = 8; p < module.Length; )
        {
            int from = p,
                id = module[p++],
                size = 0,
                shift = 0;
            do size |= (module[p] & 127) << shift;
            while ((module[p++] & 128) != 0 && (shift += 7) > 0);
            p += size;
            if (id == 8)
            {
                r.Add(8);
                r.Add(1);
                r.Add((byte)function);
            }
            else
                for (int i = from; i < p; i++)
                    r.Add(module[i]);
        }
        return r.ToArray();
    }

    // Modules that a module makes while it runs.
    static void Joins()
    {
        // join(at, length), leave(id), error(at, length), call(i, x) calls the table, add(a, b), leaves(x, id) lets go of it and gives x + 1000 * id, through(i, x) calls h, twice(at, length, i) joins, calls i and leaves, again and again.
        byte[] b = new Build()
            .Type("ii", "i")
            .Type("i", "")
            .Type("i", "i")
            .Type("iii", "")
            .Add(2, "wasm", "join", 0, 0)
            .Add(2, "wasm", "leave", 0, 1)
            .Add(2, "wasm", "error", 0, 0)
            .Add(2, "e", "h", 0, 0)
            .Add(4, 0x70, 0, 20)
            .Add(5, 0, 2)
            .Function(0, null, 0x20, 0, 0x20, 1, 0x10, 0)
            .Function(1, null, 0x20, 0, 0x10, 1)
            .Function(0, null, 0x20, 0, 0x20, 1, 0x10, 2)
            .Function(0, null, 0x20, 1, 0x20, 0, 0x11, 2, 0)
            .Function(0, null, 0x20, 0, 0x20, 1, 0x6A)
            .Function(0, null, 0x20, 1, 0x10, 1, 0x20, 0, 0x20, 1, 0x41, 0xE8, 0x07, 0x6C, 0x6A)
            .Function(0, null, 0x20, 0, 0x20, 1, 0x10, 3)
            .Function(
                3,
                Join(1, 1, I32),
                0x03,
                0x40,
                0x20,
                0,
                0x20,
                1,
                0x10,
                0,
                0x21,
                3,
                0x41,
                1,
                0x20,
                2,
                0x11,
                2,
                0,
                0x1A,
                0x20,
                3,
                0x10,
                1,
                0x0C,
                0,
                0x0B
            )
            .Export("memory", 2, 0)
            .Export("t", 1, 0)
            .Export("join", 0, 4)
            .Export("leave", 0, 5)
            .Export("error", 0, 6)
            .Export("call", 0, 7)
            .Export("add", 0, 8)
            .Export("leaves", 0, 9)
            .Export("through", 0, 10)
            .Export("twice", 0, 11)
            .Export("direct", 0, 0)
            .Bytes();
        HostFunction now = null;
        var module = new Module(b);
        Func<Store, Instance> make = s => new Instance(
            module,
            new Joiner().AddTo(new Imports().Add("e", "h", "ii:i", c => now(c))),
            s
        );
        var store = new Store(new Limits { Fuel = 20000000, Bytes = 8 << 20 });
        Instance one = make(store);
        Func<Instance, byte[], long> join = (to, m) =>
        {
            to.Memory.Write(1000, m);
            return to.Call("join", 1000, m.Length);
        };
        Func<string> error = () =>
        {
            int n = (int)one.Call("error", 100, 200);
            return one.Memory.Text(100, Math.Min(n, 200));
        };

        long id = join(one, Adds(5, 3));
        Check(id == 1 && one.Call("call", 3, 10) == 15, "a joined module");
        Check(
            join(one, Adds(7, 4)) == 2 && one.Call("call", 4, 10) == 17 && one.Call("call", 3, 10) == 15,
            "a second one"
        );
        one.Call("leave", 1);
        Check(End(() => one.Call("call", 3, 10)) == "Trap" && one.Call("call", 4, 10) == 17, "one that is gone");
        Check(
            End(() => one.Call("leave", 1)) == "Trap"
                && End(() => one.Call("leave", 0)) == "Trap"
                && End(() => one.Call("leave", 99)) == "Trap",
            "an id that is none"
        );
        Check(join(one, Adds(6, 5)) == 1 && one.Call("call", 5, 10) == 16, "a new one gets its place");
        one.Call("leave", 1);
        join(
            one,
            new Build()
                .Type("i", "i")
                .Add(2, "env", "table", 1, 0x70, 0, 1)
                .Function(0, null, 0x20, 0)
                .Add(9, 0, 0x41, 5, 0x0B, 1, 0)
                .Bytes()
        );
        Function kept = ((Table)one.Export("t"))[5];
        Check(kept.Call(3) == 3, "a function that C# calls");
        one.Call("leave", 1);
        Check(End(() => kept.Call(3)) == "Trap", "a function that C# kept");

        one.Call("add", 1, 1);
        long all = store.Fuel;
        join(one, new byte[8]);
        long small = all - store.Fuel;
        join(one, Join(new byte[8], new byte[5000]));
        Check(all - store.Fuel - small > 5000, "steps to read a module: " + (all - store.Fuel - small));

        // Refused ones leave nothing behind.
        Check(
            join(one, new byte[8]) == 0 && error().StartsWith("magic header not detected: no .wasm file"),
            "what is no module: " + error()
        );
        Check(
            join(one, Adds(5, 3, "sub")) == 0
                && error() == "unknown import: env.sub. Imports.Add has to give it as \"ii:i\"",
            "an import that is not there: " + error()
        );
        Check(
            join(one, new Build().Type("", "i").Function(0, null, 0x42, 1).Bytes()) == 0
                && error().StartsWith("type mismatch"),
            "a wrong module: " + error()
        );
        Check(End(() => join(one, Adds(5, 20))) == "Trap", "a place behind the table");
        Check(
            End(() => one.Call("join", 131072, 10)) == "Trap"
                && End(() => one.Call("join", 131070, 10)) == "Trap"
                && End(() => one.Call("join", 0, -1)) == "Trap",
            "bytes outside of the memory"
        );
        long before = store.BytesUsed;
        for (int i = 0; i < 1000; i++)
        {
            join(one, Adds(5, 3, "sub"));
            End(() => join(one, Adds(5, 20)));
        }
        Check(store.BytesUsed - before < 500, "bytes that refused modules left: " + (store.BytesUsed - before));

        // A start function; it runs once.
        one.Memory[60] = 0;
        id = join(one, Adds(5, 3, "add", true));
        Check(one.Memory[60] == 1 && one.Call("call", 3, 1) == 6, "a start function");
        one.Call("leave", id);

        // An instance that C# makes while the start function runs does not go with the joined module.
        Instance other = null;
        now = c =>
        {
            other = make(store);
            join(other, Adds(3, 2));
            return 0;
        };
        id = join(
            one,
            Starting(
                new Build()
                    .Type("ii", "i")
                    .Type()
                    .Add(2, "env", "through", 0, 0)
                    .Function(1, null, 0x41, 1, 0x41, 2, 0x10, 0, 0x1A)
                    .Add(8)
                    .Bytes(),
                1
            )
        );
        one.Call("leave", id);
        Check(
            id > 0 && other.Call("add", 2, 3) == 5 && other.Call("call", 2, 1) == 4,
            "an instance that C# made while a joined module started"
        );

        // Again and again.
        before = store.BytesUsed;
        for (int i = 0; i < 20000; i++)
        {
            id = join(one, Adds(i % 1000, i % 20));
            if (one.Call("call", i % 20, 10) != 10 + i % 1000)
                Check(false, "one of many");
            one.Call("leave", id);
        }
        Check(store.BytesUsed - before < 5000, "bytes that 20,000 modules left: " + (store.BytesUsed - before));
#if !WASM_NO_EXCEPTIONS
        byte[] catches = new Build()
            .Type("i", "i")
            .Add(2, "env", "table", 1, 0x70, 0, 1)
            .Function(0, null, 0x02, 0x40, 0x1F, 0x40, 20, Repeat(20, 2, 0), 0x0B, 0x0B, 0x20, 0)
            .Add(9, 0, 0x41, 5, 0x0B, 1, 0)
            .Bytes();
        before = store.BytesUsed;
        for (int i = 0; i < 1000; i++)
        {
            id = join(one, catches);
            one.Call("call", 5, 10);
            one.Call("leave", id);
        }
        Check(
            store.BytesUsed - before < 5000,
            "bytes that 1,000 modules with catch clauses left: " + (store.BytesUsed - before)
        );
#endif
        byte[] m1 = Adds(5, 7);
        one.Memory.Write(1000, m1);
        var clock = Watch.StartNew();
        Check(End(() => one.Call("twice", 1000, m1.Length, 7)) == "Limit", "a module that joins without end");
        Check(
            clock.ElapsedMilliseconds < 3000,
            "and it takes no longer than its fuel: " + clock.ElapsedMilliseconds + " ms"
        );
        // To check a call of a function with 1000 parameters and results takes longer than its two bytes say.
        byte[] numbers = Types(1000, I32),
            dear = new Build()
                .Type(numbers, numbers)
                .Function(0, null, Join(Repeat(1000, 0x20, 0), Repeat(20000, 0x10, 0)))
                .Bytes();
        clock.Restart();
        for (int i = 0; i < 200; i++)
            End(() =>
            {
                long made = join(one, dear);
                if (made > 0)
                    one.Call("leave", made);
            });
        Check(
            clock.ElapsedMilliseconds < MostMilliseconds,
            "200 modules that are dear to check: " + clock.ElapsedMilliseconds + " ms"
        );
        int most = 0;
        while (End(() => join(one, Adds(5, 7))) == "returned" && most < 1000000)
            most++;
        Check(most > 1000 && most < 100000, "memory ends after " + most + " modules");

        // Functions that run while their module is let go.
        store = new Store(new Limits { Fuel = 20000000, Bytes = 8 << 20 });
        one = make(store);
        id = join(one, Adds(1, 3, "leaves"));
        Check(id == 1 && one.Call("call", 3, 10) == 1010, "a function whose module goes while it runs");
        join(one, new byte[8]);
        Check(
            End(() => one.Call("call", 3, 10)) == "Trap",
            "after its end it is gone, when the next one is joined or let go"
        );
        id = join(one, Adds(4, 3));
        now = c =>
        {
            one.Call("leave", id);
            Check(End(() => one.Call("leave", id)) == "Trap", "let go twice");
            long r = one.Call("call", 3, 10);
            Check(join(one, Adds(5, 5)) == 2 && id == 1, "one that joins while another waits");
            return r;
        };
        Check(one.Call("through", 0, 0) == 14, "between two calls of C# it stays");
        Check(
            one.Call("call", 3, 10) == 14
                && join(one, new byte[8]) == 0
                && End(() => one.Call("call", 3, 10)) == "Trap",
            "and goes when that is over"
        );

        // It lets go of itself, calls the joiner, and lets another one join, whose function would get its number. When its code went, it came back into the code of that one, with constants of that one as instructions.
        one = make(store);
        byte[] next = Adds(7, 6);
        one.Memory.Write(2000, next);
        Func<Build> begin = () =>
            new Build()
                .Type("ii", "i")
                .Type("i", "i")
                .Type("i", "")
                .Type()
                .Add(2, "env", "memory", 2, 0, 1)
                .Add(2, "env", "table", 1, 0x70, 0, 1)
                .Add(2, "env", "join", 0, 0)
                .Add(2, "env", "call", 0, 0);
        byte[] another = Join(0x41, S(2000), 0x41, S(next.Length), 0x10, 0, 0x1A, 0x41, 6, 0x41, 1, 0x10, 1, 0x1A);
        id = join(
            one,
            begin()
                .Add(2, "env", "leave", 0, 2)
                .Add(2, "env", "direct", 0, 0)
                .Function(
                    1,
                    null,
                    Join(0x41, 1, 0x10, 2, 0x41, 0, 0x41, 0, 0x10, 3, 0x1A, another, 0x20, 0, 0x41, 1, 0x6A)
                )
                .Add(9, 0, 0x41, 3, 0x0B, 1, 4)
                .Bytes()
        );
        Check(id == 1 && one.Call("call", 3, 10) == 11, "a function that runs keeps its code: " + error());
        Check(
            join(one, new byte[8]) == 0
                && End(() => one.Call("call", 3, 10)) == "Trap"
                && one.Call("call", 6, 10) == 17,
            "and goes when it is over"
        );
#if !WASM_NO_PAUSE
        one = make(store);
        Check(
            join(
                one,
                new Build()
                    .Type("ii", "i")
                    .Type("i", "i")
                    .Add(2, "env", "table", 1, 0x70, 0, 1)
                    .Add(2, "env", "through", 0, 0)
                    .Function(1, null, 0x20, 0, 0x20, 0, 0x10, 0, 0x41, 1, 0x6A)
                    .Add(9, 0, 0x41, 3, 0x0B, 1, 1)
                    .Bytes()
            ) == 1,
            "one that waits: " + error()
        );
        Pending later = null;
        now = c =>
        {
            later = c.Later();
            return 0;
        };
        Execution x = one.Begin("call", 3, 10);
        x.Run(1000);
        one.Call("leave", 1);
        for (int i = 0; i < 100; i++)
            join(one, Adds(5, 7));
        later.Done(41);
        Check(x.Run(1000) && x.Result == 42, "a paused function whose module was let go");
#endif
#if !WASM_NO_STACKS

        // A stack of one of its functions keeps a module, or many of them would stay that nobody counts.
        one = make(store);
        var stacks = new Stacks(store);
        var maker = new Instance(
            new Module(
                new Build()
                    .Type("ii", "i")
                    .Type("i", "i")
                    .Add(2, "env", "table", 1, 0x70, 0, 1)
                    .Add(2, "stacks-1", "new", 0, 0)
                    .Function(0, null, 0x20, 0, 0x20, 1, 0x10, 0)
                    .Export("new", 0, 1)
                    .Bytes()
            ),
            stacks.AddTo(new Imports()).Add("env", "table", one.Export("t")),
            store
        );
        id = join(
            one,
            new Build()
                .Type("i", "")
                .Add(2, "env", "table", 1, 0x70, 0, 1)
                .Function(0, null, Repeat(5000, 0x01))
                .Add(9, 0, 0x41, 3, 0x0B, 1, 0)
                .Bytes()
        );
        long stack = maker.Call("new", 3, 0);
        one.Call("leave", id);
        join(one, new byte[8]);
        long with = store.BytesUsed;
        Check(stack == 1 && stacks.AddTo(new Imports()) != null, "a stack of a joined module: " + stack);
        stacks.Stop();
        join(one, new byte[8]);
        Check(store.BytesUsed < with - 5000, "the module goes with the stack: " + (with - store.BytesUsed));

        // Its start function makes a stack and fails. The stack is still there, so the function has to be too.
        one = new Instance(
            module,
            new Joiner { Imports = stacks.AddTo(new Imports()) }.AddTo(new Imports().Add("e", "h", "ii:i", c => 0)),
            store
        );
        one.Memory.Write(2000, next);
        Check(
            End(() =>
                join(
                    one,
                    Starting(
                        begin()
                            .Add(2, "stacks-1", "new", 0, 0)
                            .Function(2, null, Join(another, 0x41, 60, 0x41, 7, 0x36, 2, 0))
                            .Function(3, null, 0x41, 3, 0x41, 0, 0x10, 2, 0x1A, 0x00)
                            .Add(9, 0, 0x41, 3, 0x0B, 1, 3)
                            .Add(8)
                            .Bytes(),
                        4
                    )
                )
            ) == "Trap",
            "a start function that fails"
        );
        var runner = new Instance(
            new Module(
                new Build()
                    .Type("i", "i")
                    .Add(2, "stacks-1", "resume", 0, 0)
                    .Function(0, null, 0x20, 0, 0x10, 0)
                    .Export("resume", 0, 1)
                    .Bytes()
            ),
            stacks.AddTo(new Imports()),
            store
        );
        string runs = End(() => runner.Call("resume", 1));
        Check(runs == "returned" && one.Memory[60] == 7, "the stack of a module that failed: " + runs);
#endif

        // Two callers in one store do not let go of each other's modules, and damaged modules end in a trap or in 0.
        var joiner = new Joiner();
        Func<Instance> both = () =>
            new Instance(module, joiner.AddTo(new Imports().Add("e", "h", "ii:i", c => 0)), store);
        Instance first = both(),
            second = both();
        join(second, Adds(1, 9));
        id = join(first, Adds(1, 1));
        long turns = store.Fuel;
        join(first, Adds(1, 2));
        Check(store.Fuel - turns >= 1000, "callers that take turns pay for their exports: " + (store.Fuel - turns));
        Check(
            End(() => second.Call("leave", id)) == "Trap" && first.Call("call", 1, 1) == 2,
            "the module of somebody else"
        );
        Check(End(() => second.Call("call", 1, 1)) == "Trap", "the table of somebody else");
        var random = new Random(3);
        foreach (byte[] good in new[] { Adds(5, 3), Adds(5, 3, "add", true), Adds(5, 3, "leaves") })
            for (int i = 0; i < 3000; i++)
            {
                var damaged = (byte[])good.Clone();
                for (int k = random.Next(1, 4); k > 0; k--)
                    damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
                one = i % 100 == 0 ? make(new Store(new Limits { Fuel = 1000000, Bytes = 4 << 20 })) : one;
                string end = End(() =>
                {
                    long n = join(one, damaged);
                    End(() => one.Call("call", 3, 10));
                    if (n > 0)
                        one.Call("leave", n);
                });
                if (end != "returned" && end != "Trap" && end != "Limit")
                    Check(false, "a damaged module ends in " + end);
            }
    }
#endif

#if !WASM_NO_PAUSE
    // Calls that stop in the middle and go on later.
    static void Pauses()
    {
        // sum(n) is n + (n-1) + .. 1. ask(n) is h(n) + 1, deep(n) is h(5) + n behind n calls, bad(n) counts n down and traps, fill(n) fills 64 KB n times and gives a byte of it, wide(n) calls itself without end.
        // tail(n) ends in h(n), and more(n) is tail(n) + 1. three(n) is h(h(h(n))). try(n) gives h(n) + 100 through an exception that it throws after h.
#if WASM_NO_EXCEPTIONS
        const bool exceptions = false;
#else
        const bool exceptions = true;
#endif
        var build = new Build()
            .Type("i", "i")
            .Type("i", "")
            .Add(2, "e", "h", 0, 0)
            .Add(5, 0, 1)
            .Add(13, 0, 1)
            .Function(
                0,
                Join(1, 1, I32),
                0x03,
                0x40,
                0x20,
                0,
                0x20,
                1,
                0x6A,
                0x21,
                1,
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
                0x20,
                1
            )
            .Function(0, null, 0x20, 0, 0x10, 0, 0x41, 1, 0x6A)
            .Function(
                0,
                null,
                0x20,
                0,
                0x04,
                I32,
                0x20,
                0,
                0x41,
                1,
                0x6B,
                0x10,
                3,
                0x41,
                1,
                0x6A,
                0x05,
                0x41,
                5,
                0x10,
                0,
                0x0B
            )
            .Function(0, null, 0x03, 0x40, 0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B, 0x00)
            .Function(
                0,
                null,
                0x03,
                0x40,
                0x41,
                0,
                0x20,
                0,
                0x41,
                0x80,
                0x80,
                0x04,
                0xFC,
                11,
                0,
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
                9,
                0x2D,
                0,
                0
            )
            .Function(0, null, 0x20, 0, 0x10, 6)
#if !WASM_NO_TAIL_CALLS
            .Function(0, null, 0x20, 0, 0x12, 0)
            .Function(0, null, 0x20, 0, 0x10, 7, 0x41, 1, 0x6A)
            .Export("tail", 0, 7)
            .Export("more", 0, 8)
#else
            .Function(1, null)
            .Function(1, null)
#endif
#if !WASM_NO_EXCEPTIONS
            .Function(
                0,
                null,
                0x02,
                I32,
                0x1F,
                0x40,
                1,
                0,
                0,
                0,
                0x20,
                0,
                0x10,
                0,
                0x08,
                0,
                0x0B,
                0x00,
                0x0B,
                0x41,
                0xE4,
                0,
                0x6A
            )
            .Export("try", 0, 9)
#endif
            .Function(0, null, 0x20, 0, 0x10, 0, 0x10, 0, 0x10, 0)
            .Export("three", 0, exceptions ? 10 : 9)
            .Export("m", 2, 0)
            .Export("h", 0, 0)
            .Export("sum", 0, 1)
            .Export("ask", 0, 2)
            .Export("deep", 0, 3)
            .Export("bad", 0, 4)
            .Export("fill", 0, 5)
            .Export("wide", 0, 6);
#if WASM_NO_EXCEPTIONS
        var module = new Module(Without(build.Bytes(), 13));
#else
        var module = new Module(build.Bytes());
#endif
        HostFunction now = null;
        var store = new Store(new Limits { Fuel = 5000000, Depth = 1000 }) { AnyOrder = true };
        var one = new Instance(module, new Imports().Add("e", "h", "i:i", c => now(c)), store);

        // Steps.
        Execution x = one.Begin("sum", 1000);
        int runs = 1;
        while (!x.Run(100))
            runs++;
        Check(
            x.Result == 500500 && runs > 20 && runs < 100,
            "a loop of 1000 rounds in runs of 100 steps: " + x.Result + " after " + runs
        );
        Check(x.IsDone && x.Run(1) && x.Results.Length == 1, "a call that is done");
        Check(one.Begin("sum", 100000).Run(long.MaxValue), "all steps there are");
        x = one.Begin("sum", 1000000000);
        Check(!x.RunFor(1) && !x.IsDone && !x.IsWaiting, "one millisecond");
        x.Stop();
        Check(
            x.IsDone && x.Results == null && End(() => x.Run(1)) == "InvalidOperationException",
            "a call that was stopped"
        );
        Check(
            End(() => one.Begin("sum")) == "ArgumentException"
                && End(() => one.Begin("sum", 1, 2)) == "ArgumentException",
            "arguments that do not fit"
        );
        x = one.Begin("fill", 7);
        runs = 1;
        while (!x.Run(1))
            runs++;
        // A run ends behind such an instruction, or at the loop.
        Check(x.Result == 1 && runs >= 7 && runs <= 15, "an instruction with more steps than a run has: " + runs);
        x = one.Begin("bad", 50);
        Check(
            End(() =>
            {
                while (!x.Run(20)) { }
            }) == "Trap"
                && x.IsDone
                && End(() => x.Run(1)) == "InvalidOperationException",
            "a trap after some runs"
        );
        x = one.Begin("wide", 1);
        Check(
            End(() =>
            {
                while (!x.Run(20)) { }
            }) == "Limit"
                && one.Call("sum", 3) == 6,
            "a call without end after some runs"
        );

        // Other calls while one is paused.
        x = one.Begin("sum", 1000);
        for (int i = 1; !x.Run(100); i++)
            if (one.Call("sum", i) != i * (i + 1) / 2 || i % 10 == 0 && End(() => one.Call("wide", 1)) != "Limit")
                Check(false, "a call while another one is paused");
        Check(x.Result == 500500, "a paused call after other calls");
        x = one.Begin("sum", 1000);
        x.Run(100);
        Execution y = one.Begin("sum", 2000),
            z = one.Begin("sum", 10);
        Check(!y.Run(100) && !x.Run(100) && !y.Run(100) && !x.IsDone && !x.IsWaiting, "two by turns");
        Check(z.Run(1000) && z.Result == 55, "a third one that ends");
        while (!y.Run(1000)) { }
        while (!x.Run(1000)) { }
        Check(y.Result == 2001000 && x.Result == 500500, "and both come to their end");
        x = one.Begin("sum", 1000);
        x.Run(100);
        y = one.Begin("sum", 2000);
        y.Run(100);
        x.Stop();
        Check(!y.IsDone && one.Call("sum", 4) == 10, "the older one stops, and the newer one goes on");
        while (!y.Run(1000)) { }
        Check(y.Result == 2001000, "to its end");
        x = one.Begin("sum", 1000);
        x.Run(100);
#if !WASM_NO_SNAPSHOTS
        Check(End(() => one.Save()) == "InvalidOperationException", "a state while a call is paused");
        x.Stop();
        one.Save();
#else
        x.Stop();
#endif
        for (int i = 0; i < 300000; i++)
        {
            x = one.Begin("sum", 1000);
            x.Run(1);
            x.Stop();
        }
        Check(one.Call("sum", 4) == 10, "many that were given up");
        // C# that says "later" and has the result at once gives no steps for it: 1000 instructions stand before the call.
        byte[] waits = new Build()
            .Type("", "")
            .Add(2, "e", "h", 0, 0)
            .Function(0, null, Build.Repeat(500, 0x41, 1, 0x1A), 0x03, 0x40, 0x10, 0, 0x0C, 0, 0x0B)
            .Export("run", 0, 1)
            .Bytes();
        int calls = 0;
        var at = new Instance(new Module(waits), new Imports().Add("e", "h", ":", c =>
            {
                if (calls++ < 100000)
                    c.Later().Done();
                return 0;
            }), new Store());
        x = at.Begin("run");
        Check(!x.Run(10000) && calls > 1000 && calls < 10000, "steps of a loop that waits: " + calls + " calls");
        x.Stop();
#if !WASM_NO_SNAPSHOTS
        x = one.Begin("sum", 1000);
        x.Run(100);
        Check(
            one.Begin("sum", 5).Run(1000) && End(() => one.Save()) == "InvalidOperationException",
            "a state while a call is paused whose place another one took"
        );
        x.Stop();
        Check(End(() => one.Save()) == "returned", "a state after it stopped");
#endif
        // Many in any order, with other calls between them: what each gives, and that nothing stays counted.
        long free = one.Store.BytesUsed;
        var turns = new Random(4);
        var many = new Execution[300];
        var sums = new int[300];
        int ended = 0,
            badSums = 0;
        for (int i = 0; i < 60000; i++)
        {
            int k = turns.Next(many.Length);
            if (many[k] == null)
                many[k] = one.Begin("sum", sums[k] = turns.Next(1, 400));
            else if (turns.Next(200) == 0)
            {
                many[k].Stop();
                many[k] = null;
            }
            else if (many[k].Run(turns.Next(1, 300)))
            {
                if (many[k].Result != sums[k] * (sums[k] + 1) / 2)
                    badSums++;
                ended++;
                many[k] = null;
            }
            if (turns.Next(50) == 0 && one.Call("sum", 20) != 210)
                badSums++;
        }
        Check(badSums == 0 && ended > 3000 && one.Store.BytesUsed > free, "300 calls in any order: " + ended);
        foreach (Execution each in many)
            each?.Stop();
        Check(one.Store.BytesUsed == free, "nothing stays counted: " + (one.Store.BytesUsed - free));
        // As deep as the limits allow.
        x = one.Begin("wide", 1);
        string end = "returned";
        while (end == "returned")
        {
            end = End(() => x.Run(0));
            if (end == "returned")
            {
                string other = End(() => one.Call("wide", 1));
                if (other != "Limit")
                {
                    end = other;
                }
                other = End(() =>
                {
                    Execution top = one.Begin("wide", 1);
                    while (!top.Run(100000)) { }
                });
                if (other != "Limit")
                {
                    end = other;
                }
            }
        }
        Check(end == "Limit", "a call on top of a deep one: " + end);

        // C# whose result comes later.
        Pending later = null;
        now = c =>
        {
            later = c.Later();
            return 12345;
        };
        x = one.Begin("ask", 1);
        Check(!x.Run(1000) && x.IsWaiting && !x.Run(1000) && !x.RunFor(1000), "a result that is not there yet");
        Check(
            End(() => later.Done()) == "ArgumentException" && End(() => later.Done(1, 2)) == "ArgumentException",
            "results that do not fit"
        );
        Check(one.Call("sum", 4) == 10, "a call while another one waits");
        later.Done(41);
        Check(
            !x.IsWaiting && !x.IsDone && End(() => later.Done(41)) == "InvalidOperationException",
            "the result twice"
        );
        Check(x.Run(1000) && x.Result == 42, "the result");
        x = one.Begin("deep", 100);
        while (!x.Run(7) && !x.IsWaiting) { }
        later.Done(1000);
        while (!x.Run(7)) { }
        Check(x.Result == 1100, "behind a hundred calls");
        x = one.Begin("h", 5);
        x.Run(10);
        later.Done(77);
        Check(x.Run(10) && x.Result == 77, "a C# function alone");
        now = c =>
        {
            later = c.Later();
            later.Done(8);
            return 0;
        };
        x = one.Begin("ask", 1);
        Check(x.Run(1000) && x.Result == 9, "a result that comes before the function ends");
        // Each time that it went on gave the module as many steps as the call stands behind the start of its function, and Run never came back.
        long often = 0;
        x = new Instance(
            new Module(
                new Build()
                    .Type()
                    .Add(2, "e", "f", 0, 0)
                    .Add(6, 0x7F, 1, 0x41, 0, 0x0B)
                    .Function(0, null, Build.Repeat(100, 0x23, 0, 0x24, 0), 0x03, 0x40, 0x10, 0, 0x0C, 0, 0x0B)
                    .Export("loop", 0, 1)
                    .Bytes()
            ),
            new Imports().Add("e", "f", ":", c =>
            {
                if (++often > 100000)
                    throw new InvalidOperationException("for ever");
                c.Later().Done();
                return 0;
            })
        ).Begin("loop");
        Check(End(() => x.Run(10000)) == "returned" && !x.IsDone && often <= 10000, "a loop of such calls: " + often);
        now = c =>
        {
            Pending mine = c.Later();
            var t = new Thread(() =>
            {
                Thread.Sleep(5);
                mine.Done(c.Caller == null ? 0 : 6);
            });
            t.Start();
            return 0;
        };
        x = one.Begin("ask", 1);
        while (!x.Run(1000))
            Thread.Sleep(1);
        Check(x.Result == 7, "from another thread");
#if !WASM_NO_TAIL_CALLS
        now = c =>
        {
            later = c.Later();
            return 0;
        };
        x = one.Begin("tail", 1);
        x.Run(1000);
        later.Done(3);
        Check(x.Run(1000) && x.Result == 3, "at the end of a function");
        x = one.Begin("more", 1);
        x.Run(1000);
        later.Done(3);
        Check(x.Run(1000) && x.Result == 4, "at the end of a function that another one called");
#endif
#if !WASM_NO_EXCEPTIONS
        now = c =>
        {
            later = c.Later();
            return 0;
        };
        x = one.Begin("try", 1);
        x.Run(1000);
        later.Done(3);
        Check(x.Run(1000) && x.Result == 103, "an exception after that");
#endif
        now = c =>
        {
            later = c.Later();
            throw new InvalidOperationException("mine");
        };
        x = one.Begin("ask", 1);
        Check(
            End(() => x.Run(1000)) == "InvalidOperationException" && x.IsDone && !x.IsWaiting,
            "a C# function that waits and throws"
        );
        now = c =>
        {
            c.Later();
            return 0;
        };
        Check(End(() => one.Call("ask", 1)) == "Trap", "waiting in a call that cannot stop");
        x = one.Begin("ask", 1);
        x.Run(1000);
        x.Stop();
        Check(one.Call("sum", 4) == 10, "one that waits is given up");

        // What a C# function calls cannot stop. It takes from the fuel of a call, not only from the steps of the run.
        now = c => c.Int(0) == 5 ? one.Call("sum", 1000) : one.Call("ask", 5);
        x = one.Begin("ask", 5);
        Check(
            x.Run(10) && x.Result == 500501 || x.Run(10) && x.Result == 500501,
            "a call back that is longer than the run"
        );
        x = one.Begin("ask", 6);
        Check(
            End(() =>
            {
                while (!x.Run(10)) { }
            }) == "returned"
                && x.Result == 500502,
            "two of them"
        );
        now = c => one.Call("sum", 1000000000);
        x = one.Begin("ask", 5);
        Check(
            End(() =>
            {
                while (!x.Run(10)) { }
            }) == "Limit",
            "a call back without end"
        );
        now = c =>
        {
            one.Call("sum", 600000);
            return 1;
        };
        x = one.Begin("ask", 5);
        Check(
            End(() =>
            {
                while (!x.Run(10)) { }
            }) == "returned"
                && x.Result == 2,
            "a call back that takes half of the fuel"
        );
        x = one.Begin("three", 5);
        Check(
            End(() =>
            {
                while (!x.Run(10)) { }
            }) == "Limit",
            "three call backs share the fuel of one call"
        );
        now = c =>
        {
            if (c.Int(0) == 5)
                return one.Call("ask", 6);
            c.Later();
            return 0;
        };
        x = one.Begin("ask", 5);
        Check(
            End(() =>
            {
                while (!x.Run(10)) { }
            }) == "Trap",
            "waiting inside of a call back"
        );
        now = c =>
        {
            x.Run(10);
            return 0;
        };
        x = one.Begin("ask", 5);
        Check(
            End(() =>
            {
                while (!x.Run(10)) { }
            }) == "InvalidOperationException",
            "a run inside of the same call"
        );
        now = c =>
        {
            one.Begin("sum", 5).Run(10);
            return 0;
        };
        x = one.Begin("ask", 5);
        Check(
            End(() =>
            {
                while (!x.Run(10)) { }
            }) == "InvalidOperationException",
            "a run inside of another call"
        );
        now = c =>
        {
            x.Stop();
            return 0;
        };
        x = one.Begin("ask", 5);
        Check(
            End(() =>
            {
                while (!x.Run(10)) { }
            }) == "InvalidOperationException",
            "a call that stops itself"
        );
        Check(one.Call("sum", 4) == 10, "after all that");
    }

#if WASM_NO_EXCEPTIONS
    // The module without one of its sections.
    static byte[] Without(byte[] module, int section)
    {
        var r = new List<byte>();
        for (int i = 0; i < 8; i++)
            r.Add(module[i]);
        for (int p = 8; p < module.Length; )
        {
            int from = p,
                id = module[p++],
                size = 0,
                shift = 0;
            do size |= (module[p] & 127) << shift;
            while ((module[p++] & 128) != 0 && (shift += 7) > 0);
            p += size;
            if (id != section)
                for (int i = from; i < p; i++)
                    r.Add(module[i]);
        }
        return r.ToArray();
    }
#endif
#endif

#if !WASM_NO_GC
    // Objects that C# and a module share.
    static void Shared()
    {
        // Type 0: a structure with an externref and an i32. make(e, i) gives one, keep(any) puts it into a global, kept() gives that, other(any) the externref in it, number(any) the i32, waste(n) makes n more and forgets them,
        // ask(e) calls h with a new structure around e and gives the i32 of what the global has then.
        byte[] b = new Build()
            .Add(1, 0x5F, 2, Build.Extern, 1, I32, 1)
            .Type("ei", "a")
            .Type("a", "")
            .Type("", "a")
            .Type("a", "e")
            .Type("a", "i")
            .Type("i", "")
            .Type("e", "i")
            .Add(2, "e", "h", 0, 2)
            .Function(1, null, 0x20, 0, 0x20, 1, 0xFB, 0, 0)
            .Function(2, null, 0x20, 0, 0x24, 0)
            .Function(3, null, 0x23, 0)
            .Function(4, null, 0x20, 0, 0xFB, 22, 0, 0xFB, 2, 0, 0)
            .Function(5, null, 0x20, 0, 0xFB, 22, 0, 0xFB, 2, 0, 1)
            .Function(
                6,
                null,
                0x03,
                0x40,
                0xD0,
                Build.Extern,
                0x41,
                9,
                0xFB,
                0,
                0,
                0x1A,
                0x20,
                0,
                0x41,
                1,
                0x6B,
                0x22,
                0,
                0x0D,
                0,
                0x0B
            )
            .Function(7, null, 0x20, 0, 0x41, 33, 0xFB, 0, 0, 0x10, 0, 0x23, 0, 0xFB, 22, 0, 0xFB, 2, 0, 1)
            .Add(6, Any, 1, 0xD0, Any, 0x0B)
            .Export("make", 0, 1)
            .Export("keep", 0, 2)
            .Export("kept", 0, 3)
            .Export("other", 0, 4)
            .Export("number", 0, 5)
            .Export("waste", 0, 6)
            .Export("ask", 0, 7)
            .Bytes();
        HostFunction now = c => 0;
        var store = new Store(new Limits { Bytes = 4 << 20 });
        var one = new Instance(new Module(b), new Imports().Add("e", "h", "a:", c => now(c)), store);
        var mine = new object();
        one.Call("keep", one.Call("make", store.Reference(mine), 5));
        one.Call("waste", 3000000);
        Check(
            store.Object(one.Call("other", one.Call("kept"))) == mine && one.Call("number", one.Call("kept")) == 5,
            "an object of C# in an object of a module, after others came and went"
        );
        Check(store.BytesUsed < 4 << 20, "3,000,000 objects that nobody keeps");

        // What the module forgets, C# can free. IL2CPP's collector takes some numbers on the stack for references, so a few may stay.
        var weak = new WeakReference[100];
        Give(one, store, weak);
        store.Collect();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        int alive = 0;
        foreach (WeakReference w in weak)
            if (w.IsAlive)
                alive++;
        Check(alive < 10, "objects of C# that a module forgot: " + alive + " of 100 are still there");

        // C# keeps an object of the module, and lets it go.
        Held held = store.Hold(one.Call("make", 0, 1234));
        for (int i = 0; i < 100; i++)
            store.Hold(one.Call("make", 0, i));
        one.Call("keep", 0);
        one.Call("waste", 1000000);
        Check(one.Call("number", held.Reference) == 1234, "an object that C# keeps");
        GC.KeepAlive(held);

        // Calls inside of a function of C# collect, and what the outer call works with stays. The function stores what it got.
        now = c =>
        {
            long r = c.Long(0);
            one.Call("waste", 1000000);
            store.Collect();
            one.Call("keep", r);
            one.Call("waste", 1000000);
            return 0;
        };
        long asked = one.Call("ask", store.Reference(mine));
        Check(
            asked == 33 && store.Object(one.Call("other", one.Call("kept"))) == mine,
            "an object that is an argument while C# calls back"
        );

        for (int i = 0; i < 300000; i++)
            one.Call("keep", store.Reference(new object()));
        Check(store.BytesUsed < 4 << 20, "a new object of C# for each of 300,000 calls");

        // An instance that did not fit is known to the collector, though its elements were never made.
        var full = new Store(new Limits { Bytes = 400000 });
        var live = new Instance(new Module(b), new Imports().Add("e", "h", "a:", c => now(c)), full);
        string fits = End(() =>
            new Instance(
                new Module(
                    new Build().Add(9, 5, Build.Extern, U(100000), Repeat(100000, 0xD0, Build.Extern, 0x0B)).Bytes()
                ),
                null,
                full
            )
        );
        full.Collect();
        Check(
            fits == "Limit" && live.Call("number", live.Call("make", 0, 5)) == 5,
            "a collection after an instance that did not fit: " + fits
        );

        // Numbers that are no references.
        Check(
            End(() => one.Call("keep", 8)) == "Trap" && End(() => one.Call("keep", int.MinValue | 1000 << 1)) == "Trap",
            "a number that C# made up"
        );
        one.Call("keep", 5);
        Check(
            one.Call("kept") == 5 && End(() => one.Call("number", 5)) == "Trap",
            "a small number is one, and no structure"
        );
        Check(
            store.Object(5) == null && store.Object(0) == null && store.Reference(null) == 0,
            "what is no object of C#"
        );
    }

    // A collection that comes as a module calls C# has to keep the references the call carries as
    // arguments. They stand from "at" on, right above the caller's own registers, so the range reaches to
    // "at" plus the width of the call, not only to "at". relay() makes a fresh reference with mark, keeps it
    // on the stack across churn (which makes the store crowded, so the next call collects), then hands it to
    // grab as its one argument. A range that stopped at "at" would let the argument go, and grab, which the
    // collection is about to enter, would read a reference whose object is already gone.
    static void Collects()
    {
        var marker = new object();
        byte[] b = new Build()
            .Type("", "e")
            .Type("e", "i")
            .Type("", "")
            .Type("", "i")
            .Add(2, "m", "mark", 0, 0)
            .Add(2, "m", "grab", 0, 1)
            .Add(2, "m", "churn", 0, 2)
            .Function(3, null, 0x10, 0, 0x10, 2, 0x10, 1)
            .Export("relay", 0, 3)
            .Bytes();
        var store = new Store(new Limits { Bytes = 64 << 20 });
        var one = new Instance(
            new Module(b),
            new Imports()
                .Add("m", "mark", ":e", c => store.Reference(marker))
                .Add("m", "churn", ":", c =>
                {
                    for (int i = 0; i < 4000; i++)
                        store.Hold(store.Reference(new object()));
                    return 0;
                })
                .Add("m", "grab", "e:i", c => ReferenceEquals(store.Object(c.Long(0)), marker) ? 1 : 0),
            store
        );
        Check(one.Call("relay") == 1, "a collection at a call keeps the reference the call got");
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Give(Instance one, Store store, WeakReference[] weak)
    {
        for (int i = 0; i < weak.Length; i++)
        {
            var x = new object[10];
            weak[i] = new WeakReference(x);
            one.Call("keep", one.Call("make", store.Reference(x), i));
        }
        one.Call("keep", 0);
    }
#endif

    // ---- states that come back

    static void States()
    {
#if !WASM_NO_SNAPSHOTS
        byte[] none = null;
        // A table of 3 and a memory of 1 that grow to 5 and 2. No module can make them smaller than they were at the start, so a state that says so is damaged. One between the two is good.
        var module = new Module(
            new Build()
                .Type()
                .Add(4, 0x70, 0, 3)
                .Add(5, 0, 1)
                .Function(0, none, 0x41, 1, 0x40, 0, 0x1A)
                .Export("grow", 0, 0)
                .Export("t", 1, 0)
                .Export("m", 2, 0)
                .Bytes()
        );
        var one = new Instance(module);
        byte[] small = one.Save();
        one.Call("grow");
        byte[] large = one.Save();
        one.Restore(small);
        Check(one.Memory.Pages == 1, "a state from before");
        one.Restore(large);
        Check(one.Memory.Pages == 2, "and the later one");
        // At 20 the last number that a guest got for an object, at 24 the length of the table, its places behind it, then the size of the memory in 8 bytes.
        byte[] less = new byte[small.Length - 4];
        Array.Copy(small, 0, less, 0, 24);
        less[24] = 2;
        Array.Copy(small, 32, less, 28, small.Length - 32);
        Check(
            End(() => one.Restore(less)) == "Malformed" && ((Table)one.Export("t")).Length == 3,
            "a table that is smaller than at the start"
        );
        less = (byte[])small.Clone();
        Check(BitConverter.ToInt32(less, 40) == 65536, "where the size of the memory stands");
        BitConverter.GetBytes(0).CopyTo(less, 40);
        BitConverter.GetBytes(0).CopyTo(less, 48);
        Check(
            End(() => one.Restore(less)) == "Malformed" && one.Memory.Pages == 2,
            "a memory that is smaller than at the start"
        );
#if !WASM_NO_GC
        // A segment with an array of 3000 numbers, which each state brings back anew: elem.drop, a loop without an end, and the first number of the array.
        byte[] array = { 0x5E, 0x7F, 1 };
        module = new Module(
            new Build()
                .Add(1, array)
                .Type()
                .Type("", "i")
                .Add(4, 0x6A, 0, 1)
                .Function(1, none, 0xFC, 13, 0)
                .Function(1, none, 0x03, 0x40, 0x0C, 0, 0x0B)
                .Function(
                    2,
                    none,
                    0x41,
                    0,
                    0x41,
                    0,
                    0x41,
                    1,
                    0xFC,
                    12,
                    0,
                    0,
                    0x41,
                    0,
                    0x25,
                    0,
                    0xFB,
                    0x16,
                    0,
                    0x41,
                    0,
                    0xFB,
                    11,
                    0
                )
                .Export("drop", 0, 0)
                .Export("forever", 0, 1)
                .Export("first", 0, 2)
                .Add(9, 5, 0x6A, 1, 0x41, 5, 0x41, S(3000), 0xFB, 6, 0, 0x0B)
                .Bytes()
        );
        var limits = new Limits { Bytes = 2 << 20, Fuel = 20000 };
        one = new Instance(module, null, new Store(limits));
        byte[] state = one.Save();
        string end = "";
        int n = 0;
        for (; n < 2000 && end == ""; n++)
        {
            one.Call("drop");
            if (End(() => one.Call("forever")) != "Limit")
                end = "it ended";
            else
                try
                {
                    one.Restore(state);
                }
                catch (WasmTrap e)
                {
                    end = e.Message;
                }
        }
        Check(
            end == "" && one.Call("first") == 5,
            "a state after a call without fuel, " + n + " times with objects: " + end
        );
#if !WASM_NO_JOIN
        // The same with modules that are joined and let go. Each has a segment with such an array; variables stay in the store and count.
        byte[] with = new Build().Add(1, array).Add(9, 5, 0x6A, 1, 0x41, S(3000), 0xFB, 7, 0, 0x0B).Bytes();
        one = new Instance(
            new Module(
                new Build()
                    .Type("ii", "i")
                    .Type("i", "")
                    .Type("ii", "")
                    .Add(2, "wasm", "join", 0, 0)
                    .Add(2, "wasm", "leave", 0, 1)
                    .Add(5, 0, 1)
                    .Function(2, none, 0x20, 0, 0x20, 1, 0x10, 0, 0x10, 1)
                    .Export("both", 0, 2)
                    .Bytes()
            ),
            new Joiner().AddTo(new Imports()),
            new Store(new Limits { Bytes = 2 << 20 })
        );
        one.Memory.Write(0, with);
        end = "";
        for (n = 0; n < 2000 && end == ""; n++)
            try
            {
                one.Call("both", 0, with.Length);
            }
            catch (WasmTrap e)
            {
                end = e.Message;
            }
        Check(end == "", "modules with objects that come and go, " + n + " times: " + end);
        // Whatever fuel there is, a call that ends in the middle leaves nothing counted: also not when the collection takes the last of it.
        var few = new Limits { Bytes = 2 << 20 };
        one = new Instance(one.Module, new Joiner().AddTo(new Imports()), new Store(few));
        one.Memory.Write(0, with);
        for (int i = 0; i < 200; i++)
            one.Call("both", 0, with.Length);
        // Every second join collects, so one before each try with little fuel.
        // More than 500 bytes are an instance: that module was joined, and the fuel ended before it could leave.
        string leaks = "";
        for (long fuel = 1000; fuel < 3000 && leaks == ""; fuel++)
        {
            one.Call("both", 0, with.Length);
            long before = one.Store.BytesUsed;
            few.Fuel = fuel;
            string how = End(() => one.Call("both", 0, with.Length));
            few.Fuel = 1 << 30;
            if (how == "Limit" && one.Store.BytesUsed - before > 0 && one.Store.BytesUsed - before < 500)
                leaks = "with " + fuel + " steps " + (one.Store.BytesUsed - before) + " bytes";
        }
        Check(leaks == "", "joining without enough fuel keeps bytes: " + leaks);
#endif
#endif
#endif
    }

    // The code of a module that its last instance made, and what must not come along with it: test/Random does the same with AGAIN=1.
    static void Kept()
    {
        // Imports: the function h, and the number g, which never changes. Own: a number that is g. f(i) = h(i) + g + the own number + t[0](), which gives 1; far(i) calls f.
        byte[] b = new Build()
            .Type("i", "i")
            .Type("", "i")
            .Type("i", "")
            .Add(2, "e", "h", 0, 0)
            .Add(2, "e", "g", 3, I32, 0)
            .Add(5, 0, 1)
            .Add(4, 0x70, 0, 1)
            .Add(6, I32, 0, 0x23, 0, 0x0B)
            .Function(0, null, 0x20, 0, 0x10, 0, 0x23, 0, 0x6A, 0x23, 1, 0x6A, 0x41, 0, 0x11, 1, 0, 0x6A)
            .Function(1, null, 0x41, 1)
            .Function(0, null, 0x20, 0, 0x10, 1)
            .Add(9, 0, 0x41, 0, 0x0B, 1, 2)
            .Export("f", 0, 1)
            .Export("far", 0, 3)
            .Bytes();
        Instance Of(Module m, int g, Limits limits = null, int before = 0, int times = 2)
        {
            var store = new Store(limits);
            // Numbers that the store gives to somebody else first.
            for (int i = 0; i < before; i++)
                new Instance(new Module(b), Given(store, 1, 1), store);
            // Only types: then functions have the same numbers and their types have not.
            if (before < 0)
                new Instance(new Module(new Build().Type("dd", "d").Type("l", "l").Bytes()), null, store);
            return new Instance(m, Given(store, g, times), store);
        }
        Imports Given(Store store, int g, int times)
        {
            return new Imports().Add("e", "h", "i:i", c => c.Int(0) * times).Add("e", "g", new Global(store, 'i', g));
        }
        var module = new Module(b);
        Instance first = Of(module, 5),
            second = Of(module, 5);
        Check(first.Call("far", 10) == 31 && second.Call("far", 10) == 31, "two instances with the same code");
        Check(first.Store.Fuel == second.Store.Fuel, "the second one takes the same steps");
        Check(first.Store.BytesUsed == second.Store.BytesUsed, "and counts the same bytes");
        Check(Of(module, 7).Call("far", 10) == 35, "another number for a global that never changes");
        Check(Of(module, 5).Call("far", 10) == 31, "and the first number again");
        Check(Of(module, 5, null, 3).Call("far", 10) == 31, "other numbers in the store");
        Check(Of(module, 5, null, -1).Call("far", 10) == 31, "other numbers for types");
        Check(Of(module, 5, null, 0, 3).Call("far", 10) == 41, "another function of C#");
#if !WASM_NO_SNAPSHOTS
        // A state cannot bring other constants. Who made its instance before or after keeps its own too.
        byte[] state = Of(module, 9).Save();
        first = Of(module, 5);
        first.Call("far", 10);
        Check(End(() => first.Restore(state)) == "Malformed", "a restored state with other constants");
        Check(first.Call("far", 10) == 31, "and the instance has those of before");
        Check(Of(module, 5).Call("far", 10) == 31, "and an instance after it");
        Check(second.Call("far", 10) == 31, "and the one before it");
#endif
        // A change of an import gives the function another number. What is made after it is for this instance alone.
        first = Of(module, 5);
        var other = new Instance(
            new Module(new Build().Type("i", "i").Function(0, null, 0x41, 7).Export("h", 0, 0).Bytes()),
            null,
            first.Store
        );
        first.Link("e", other);
        long linked = first.Call("far", 10),
            next = Of(module, 5).Call("far", 10);
        Check(linked == 18 && next == 31, "an import that changed: " + linked + " and " + next);
#if !WASM_NO_EXCEPTIONS
        // It throws its number and catches it: a handler knows the tag of its own store.
        var throws = new Module(
            new Build()
                .Type("i", "i")
                .Type("i", "")
                .Add(13, 0, 1)
                .Function(0, null, 2, I32, 0x1F, 0x40, 1, 0, 0, 0, 0x20, 0, 8, 0, 0x0B, 0, 0x0B)
                .Export("f", 0, 0)
                .Bytes()
        );
        Check(
            new Instance(throws).Call("f", 7) == 7 && new Instance(throws).Call("f", 8) == 8,
            "a handler in two stores"
        );
#endif
        // However little fuel there is: with the code of before it ends as without it.
        string differs = "";
        for (int fuel = 1; fuel < 400 && differs == ""; fuel++)
        {
            var few = new Limits();
            Instance alone = Of(new Module(b), 5, few),
                with = Of(module, 5, few);
            few.Fuel = fuel;
            if (
                End(() => alone.Call("far", 10)) != End(() => with.Call("far", 10))
                || alone.Store.Fuel >= 0 && alone.Store.Fuel != with.Store.Fuel
            )
                differs = fuel + " steps";
        }
        Check(differs == "", "fuel with and without the code of before: " + differs);
        // Several threads, each with a store of its own.
        int bad = 0;
        for (int round = 0; round < 50; round++)
        {
            var shared = new Module(b);
            var threads = new System.Threading.Thread[4];
            for (int i = 0; i < threads.Length; i++)
            {
                int g = i & 1;
                threads[i] = new System.Threading.Thread(() =>
                {
                    for (int k = 0; k < 20; k++)
                        if (Of(shared, g).Call("far", k) != k * 2 + g * 2 + 1)
                            System.Threading.Interlocked.Increment(ref bad);
                });
                threads[i].Start();
            }
            foreach (System.Threading.Thread one in threads)
                one.Join();
        }
        Check(bad == 0, "one module on four threads: " + bad);
#if NET
        // The point of it: the second one makes no code.
        module = new Module(b);
        long Bytes(Instance one)
        {
            long had = GC.GetAllocatedBytesForCurrentThread();
            one.WarmUp();
            return GC.GetAllocatedBytesForCurrentThread() - had;
        }
        long made = Bytes(Of(module, 5)),
            found = Bytes(Of(module, 5));
        Check(found * 4 < made, "code that is there is not made again: " + made + " and " + found + " bytes");
#endif
    }

    // ---- edges

    static string Start(byte[] b, Limits limits = null)
    {
        return End(() =>
        {
            var i = new Instance(new Module(b), null, new Store(limits));
            if (i.Export("f") != null)
                i.Call("f");
        });
    }

    static long Cost(byte[] b)
    {
        var store = new Store(new Limits { Fuel = 1000000 });
        var i = new Instance(new Module(b), null, store);
        // The first call also pays for compiling.
        i.Call("f");
        i.Call("f");
        return 1000000 - store.Fuel;
    }

#if !WASM_NO_GC && !WASM_NO_PAUSE
    // Eight calls that go on in any order, each with an object that only its own registers know, while the collector runs and others make objects.
    static void Mixed()
    {
        byte[] file = new Build()
            .Add(1, 0x5F, 1, I32, 1)
            .Type("i", "i")
            .Function(
                1,
                Join(2, 1, 0x63, 0, 1, I32),
                Join(0x20, 0, 0xFB, 0, 0, 0x21, 1, 0x41, S(60), 0x21, 2),
                Join(0x03, 0x40, 0x41, 0, 0xFB, 0, 0, 0x1A, 0x20, 2, 0x41, 1, 0x6B, 0x22, 2, 0x0D, 0, 0x0B),
                Join(0x20, 1, 0xFB, 2, 0, 0)
            )
            .Export("f", 0, 0)
            .Bytes();
        var one = new Instance(new Module(file), null, new Store { AnyOrder = true });
        var calls = new Execution[8];
        var wants = new int[calls.Length];
        var random = new Random(12);
        int ends = 0,
            next = 0;
        for (int i = 0; i < 6000; i++)
        {
            int k = random.Next(calls.Length);
            if (calls[k] == null)
                calls[k] = one.Begin("f", wants[k] = ++next);
            if (calls[k].Run(random.Next(1, 120)))
            {
                Check(calls[k].Result == wants[k], "one of eight calls gives " + calls[k].Result + " for " + wants[k]);
                calls[k] = null;
                ends++;
            }
            if (i % 5 == 0)
                one.Store.Collect();
            if (i % 7 == 0)
                Check(one.Call("f", -i) == -i, "a call beside eight paused ones");
        }
        Check(ends > 300, "eight calls by turns: " + ends);
    }
#endif

#if !WASM_NO_PAUSE
    // A run stops at a loop or a call and nowhere else, whatever takes its last steps. The converter of components relies on it: it moves a memory and then writes down where it is.
    static void Whole()
    {
        byte[] file = new Build()
            .Type("i", "")
            .Add(2, "m", "f", 0, 0)
            .Function(
                0,
                null,
                Join(0x03, 0x40),
                Join(0x41, 0, 0x20, 0, 0x41, S(65536), 0xFC, 11, 0),
                Join(0x42, S(0x123456789AL), 0x24, 1),
                // Jumps forward, by a condition, a table and an else.
                Join(0x02, 0x40, 0x20, 0, 0x0D, 0, 0x41, 1, 0x1A, 0x0B),
                Join(0x02, 0x40, 0x02, 0x40, 0x20, 0, 0x0E, 1, 0, 1, 0x0B, 0x0B),
                Join(0x20, 0, 0x41, 1, 0x71, 0x04, 0x40, 0x41, 1, 0x1A, 0x05, 0x41, 2, 0x1A, 0x0B),
                Join(0x41, 0, 0x10, 0),
                Join(0x41, 0, 0x41, S(32768), 0x41, S(32768), 0xFC, 10, 0, 0),
                Join(0x20, 0, 0x24, 0),
                Join(0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B)
            )
            .Add(5, 0, 1)
            .Add(6, I32, 1, 0x41, 0, 0x0B)
            .Add(6, I64, 1, 0x42, 0, 0x0B)
            .Export("f", 0, 1)
            .Export("m", 2, 0)
            .Export("g", 3, 0)
            .Bytes();
        var random = new Random(5);
        int stops = 0;
        for (int round = 0; round < 20; round++)
        {
            Store store = new Store();
            var one = new Instance(new Module(file), new Imports().Add("m", "f", "i:", c =>
                {
                    c.Spend(random.Next(3000));
                    return 0;
                }), store);
            var memory = (Memory)one.Export("m");
            var written = (Global)one.Export("g");
            Execution call = one.Begin("f", 100);
            while (!call.Run(random.Next(1, 6000)))
            {
                stops++;
                Check(memory[0] == written.Value, "a run stops in the middle: " + memory[0] + ", " + written.Value);
            }
        }
        Check(stops > 1000, "runs that stop: " + stops);
    }

    // The same behind a C# function that takes the last steps: when the registers grew in it, when a tail call went to it, when its result comes later, and when other stores stand below on the thread.
    static void Behind(int below)
    {
        byte[] file = new Build()
            .Type("i", "i")
            .Add(2, "m", "f", 0, 0)
#if !WASM_NO_TAIL_CALLS
            .Function(0, null, 0x20, 0, 0x12, 0)
#else
            .Function(0, null, 0x20, 0, 0x10, 0)
#endif
            // sum += f(n); g = n; sum += tail(n + 1000); g = n + 1000, for n down to 1.
            .Function(
                0,
                Join(1, 1, I32),
                Join(0x03, 0x40, 0x20, 1, 0x20, 0, 0x10, 0, 0x6A, 0x21, 1, 0x20, 0, 0x24, 0),
                Join(0x20, 1, 0x20, 0, 0x41, S(1000), 0x6A, 0x10, 1, 0x6A, 0x21, 1),
                Join(0x20, 0, 0x41, S(1000), 0x6A, 0x24, 0),
                Join(0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B, 0x20, 1)
            )
            .Function(0, null, 0x20, 0, 0x04, I32, 0x20, 0, 0x41, 1, 0x6B, 0x10, 3, 0x41, 1, 0x6A, 0x05, 0x41, 0, 0x0B)
            .Add(6, I32, 1, 0x41, 0, 0x0B)
            .Export("f", 0, 2)
            .Export("deep", 0, 3)
            .Export("g", 3, 0)
            .Bytes();
        var module = new Module(file);
        var random = new Random(9);
        int stops = 0,
            waits = 0;
        Action play = () =>
        {
            for (int round = 0; round < 30; round++)
            {
                int ran = 0;
                Pending later = null;
                Instance one = null;
                one = new Instance(module, new Imports().Add("m", "f", "i:i", c =>
                    {
                        ran = c.Int(0);
                        if (random.Next(4) == 0)
                            one.Call("deep", random.Next(1500));
                        if (random.Next(2) == 0)
                            c.Spend(random.Next(3000));
                        // A game may also set it.
                        else if (random.Next(4) == 0)
                            one.Store.Fuel = -random.Next(50);
                        if (random.Next(3) > 0)
                            return ran * 2;
                        later = c.Later();
                        return 0;
                    }), new Store());
                var written = (Global)one.Export("g");
                Execution call = one.Begin("f", 40);
                while (!call.Run(random.Next(1, 200)))
                {
                    if (later != null)
                    {
                        waits++;
                        later.Done(ran * 2);
                        later = null;
                        continue;
                    }
                    stops++;
                    Check(written.Value == ran, "a run stops behind a call: " + written.Value + ", " + ran);
                }
                Check(call.Result == 83280, "the sum of 80 calls: " + call.Result);
            }
        };
        // Through so many C# functions of other stores.
        for (int i = 0; i < below; i++)
        {
            Action inner = play;
            var next = new Instance(module, new Imports().Add("m", "f", "i:i", c =>
                {
                    if (c.Int(0) == 1)
                        inner();
                    return 0;
                }), new Store());
            play = () => next.Call("f", 1);
        }
        play();
        Check(stops > 200 && waits > 100, "runs that stop behind calls: " + stops + ", " + waits);
    }
#endif

    // IL2CPP reads the next cell of the register code without a look at the length of its array. So the main loop must look before, whatever the compiler does wrong: here a test does it wrong for it.
    static void Damaged()
    {
        FieldInfo field = typeof(Function).GetField("Code", BindingFlags.NonPublic | BindingFlags.Instance);
        Func<Function, bool, long[], string> run = (f, paused, code) =>
        {
            field.SetValue(f, code);
            try
            {
#if !WASM_NO_PAUSE
                if (paused)
                    return f.Begin(3).Run(5000) ? "returned" : "paused";
#endif
                f.Call(3);
                return "returned";
            }
            catch (Exception e)
            {
                return e is WasmTrap ? e.Message : e.GetType().Name;
            }
        };
        byte[] param = Join(1, I32);
        var bodies = new[]
        {
            // A loop with an addition in its jump, one with a condition, two numbers of 64 bits, a call through the table of C# and one of the module, memory.grow, an operation outside of the main loop.
            Join(
                0x02,
                0x40,
                0x03,
                0x40,
                0x20,
                0,
                0x45,
                0x0D,
                1,
                0x20,
                0,
                0x41,
                0x7F,
                0x6A,
                0x21,
                0,
                0x0C,
                0,
                0x0B,
                0x0B
            ),
            Join(0x03, 0x40, 0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x41, 0, 0x4A, 0x0D, 0, 0x0B),
            Join(0x42, S(0x123456789AL), 0x42, S(0x223456789AL), 0x7C, 0x1A),
            Join(0x20, 0, 0x41, 0, 0x11, 0, 0),
            Join(0x20, 0, 0x41, 1, 0x11, 0, 0),
            Join(0x3F, 0, 0x40, 0, 0x1A),
            Join(0x41, 0, 0x41, 0, 0x41, 0, 0xFC, 11, 0),
        };
        int outside = 0,
            other = 0;
        var random = new Random(7);
        foreach (byte[] body in bodies)
        {
            var module = new Module(
                new Build()
                    .Type("i", "")
                    .Add(2, "m", "f", 0, 0)
                    .Function(0, null, body)
                    .Function(0, null)
                    .Add(4, Func, 0, 2)
                    .Add(5, 0, 1)
                    .Add(9, 0, 0x41, 0, 0x0B, 2, 0, 2)
                    .Export("f", 0, 1)
                    .Bytes()
            );
            Func<Function> made = () =>
            {
                var imports = new Imports().Add("m", "f", "i:", c => 0);
                var f = (Function)new Instance(module, imports, new Store(new Limits { Fuel = 20000 })).Export("f");
                f.Call(3);
                return f;
            };
            Function first = made();
            var whole = (long[])field.GetValue(first);
            Check((byte)whole[whole.Length - 1] == 0, "a function ends in a cell that does not go on");
            for (int k = 0; k < whole.Length; k++)
            for (int way = 0; way < 12; way++)
            {
                long[] code;
                if (way < 2)
                {
                    // Cut off, with the last cell of all functions behind it.
                    code = new long[k + 1];
                    Array.Copy(whole, code, k);
                }
                else
                {
                    code = (long[])whole.Clone();
                    if (k == whole.Length - 1)
                        break;
                    int length =
                        way < 4 ? 100000
                        : way < 6 ? -100000
                        : way < 8 ? int.MaxValue
                        : int.MinValue;
                    if (way < 10)
                        code[k] = (uint)code[k] | (long)length << 32;
                    else
                        code[k] = (uint)code[k] | (long)(short)(k == 0 ? 7777 : -7777) << 48;
                }
                string end = run(made(), way % 2 == 1, code);
                if (end == "a jump out of the code")
                    outside++;
                // .NET sees a read behind the array and makes another trap of it. IL2CPP would not see it.
                Check(
                    way > 1 && Array.IndexOf(bodies, body) > 1
                        || end == "returned"
                        || end == "paused"
                        || end == "unreachable"
                        || end == "a jump out of the code"
                        || end.StartsWith("out of fuel"),
                    "damaged code: " + end
                );
            }
            // Anything at all: it may end as it likes, but it ends, and the program is still there.
            for (int k = 0; k < 400; k++)
            {
                var code = (long[])whole.Clone();
                for (int i = random.Next(3); i >= 0; i--)
                    code[random.Next(code.Length - 1)] ^= 1L << random.Next(64);
                // GoOn, which the compiler never writes: it lets the call at the top go on, and that is this one, for ever.
                if (Array.Exists(code, cell => (byte)cell == 0xE4))
                    continue;
                if (run(made(), k % 2 == 1, code) != "returned")
                    other++;
            }
        }
        Check(outside > 20 && other > 200, "damaged code left its array " + outside + " times, ended " + other);
    }

    // Memory consists of pieces of 64 KB. What crosses from one to the next is the same as in an array.
    static void Borders()
    {
        // Loads 0x28 to 0x35 as l40 to l53, stores 0x36 to 0x3E as s54 to s62; fill, copy, init; set(at, x) and grow.
        var b = new Build()
            .Type("i", "i")
            .Type("i", "l")
            .Type("i", "f")
            .Type("i", "d")
            .Type("ii")
            .Type("il")
            .Type("if")
            .Type("id")
            .Type("iii")
            .Add(5, 1, 4, 6)
            .Add(12, 1);
        const string loads = "01230000111111",
            stores = "456744555";
        for (int i = 0; i < 14; i++)
            b.Function(loads[i] - '0', null, 0x20, 0, 0x28 + i, 0, 3);
        for (int i = 0; i < 9; i++)
            b.Function(stores[i] - '0', null, 0x20, 0, 0x20, 1, 0x36 + i, 0, 3);
        b.Function(8, null, 0x20, 0, 0x20, 1, 0x20, 2, 0xFC, 11, 0)
            .Function(8, null, 0x20, 0, 0x20, 1, 0x20, 2, 0xFC, 10, 0, 0)
            .Function(8, null, 0x20, 0, 0x20, 1, 0x20, 2, 0xFC, 8, 0, 0)
            .Function(0, null, 0x20, 0, 0x40, 0);
        var data = new byte[70000];
        var random = new Random(11);
        random.NextBytes(data);
        b.Add(11, 1, U(data.Length), data);
        for (int i = 0; i < 23; i++)
            b.Export("m" + i, 0, i);
        b.Export("fill", 0, 23)
            .Export("copy", 0, 24)
            .Export("init", 0, 25)
            .Export("grow", 0, 26)
            .Export("memory", 2, 0);
        var one = new Instance(new Module(b.Bytes()));
        Memory m = one.Memory;
        var model = new byte[4 << 16];
        Func<bool> same = () => m.Read(0, model.Length).SequenceEqual(model);
        Check(m.Size == 4 << 16 && m.Pages == 4 && same(), "a new memory");
#if !WASM_NO_PIECES
        Check(m.BytesHeld == 0, "a memory that nobody touched takes nothing: " + m.BytesHeld);
        one.Call("m4", 70000);
        Check(m.BytesHeld == 0, "reading makes nothing");
        m[70000] = 1;
        Check(m.BytesHeld == 65536, "one piece");
        m[70000] = 0;
        one.Call("fill", 65536, 0, 65536);
        Check(m.BytesHeld == 0, "a piece that was cleared is gone");
#endif
        int[] sizes = { 4, 8, 4, 8, 1, 1, 2, 2, 1, 1, 2, 2, 4, 4, 4, 8, 4, 8, 1, 2, 1, 2, 4 };
        int wrongs = 0;
        for (int round = 0; round < 30000; round++)
        {
            int k = random.Next(23),
                size = sizes[k],
                at = random.Next(1, 4) * 65536 + random.Next(-12, 9);
            if (round % 50 == 0)
                at = random.Next(model.Length - 40);
            // The instruction adds 3.
            if (k >= 14)
            {
                long x = (long)random.Next() << 33 ^ random.Next();
                // Those that store an i64 or an f64 take 64 bits.
                one.Call("m" + k, at - 3, k == 15 || k == 17 || k >= 20 ? x : (int)x);
                for (int i = 0; i < size; i++)
                    model[at + i] = (byte)(x >> i * 8);
            }
            else
            {
                long want = 0;
                for (int i = 0; i < size; i++)
                    want |= (long)model[at + i] << i * 8;
                // 8 and 16 bits with a sign, and 32 in 64.
                if (k == 4 || k == 8)
                    want = (sbyte)want;
                else if (k == 6 || k == 10)
                    want = (short)want;
                else if (k == 12)
                    want = (int)want;
                long got = one.Call("m" + k, at - 3);
                if (sizes[k] <= 4 && k < 8 ? (int)got != (int)want : got != want)
                    wrongs++;
            }
            if (round % 1000 == 0 && !same())
                wrongs++;
        }
        Check(wrongs == 0 && same(), "loads and stores across pieces: " + wrongs + " wrong");
        Check(
            End(() => one.Call("m1", 4 * 65536 - 7 - 3)) == "Trap"
                && one.Call("m1", 4 * 65536 - 8 - 3) == BitConverter.ToInt64(model, model.Length - 8),
            "the last 8 bytes"
        );
        byte[] before = (byte[])model.Clone();
        Check(
            End(() => one.Call("m15", 4 * 65536 - 4 - 3, -1)) == "Trap"
                && End(() => one.Call("m14", 4 * 65536 - 1 - 3, -1)) == "Trap"
                && End(() => one.Call("m19", 4 * 65536 - 1 - 3, -1)) == "Trap"
                && same(),
            "a store that does not fit changes nothing"
        );
        for (int round = 0; round < 2000; round++)
        {
            int kind = random.Next(4),
                length = random.Next(3) == 0 ? random.Next(200) : random.Next(140000);
            int to = random.Next(model.Length - length + 1),
                from = random.Next(model.Length - length + 1);
            if (random.Next(4) == 0)
                to = Math.Min(to & ~65535, model.Length - length);
            if (kind == 0)
            {
                byte x = (byte)(random.Next(2) * random.Next(256));
                one.Call("fill", to, x, length);
                model.AsSpan(to, length).Fill(x);
            }
            else if (kind == 1)
            {
                if (random.Next(2) == 0)
                    from = Math.Min(Math.Max(0, to + random.Next(-70000, 70000)), model.Length - length);
                one.Call("copy", to, from, length);
                Buffer.BlockCopy(model, from, model, to, length);
            }
            else if (kind == 2)
            {
                length = Math.Min(length, data.Length);
                from = random.Next(data.Length - length + 1);
                one.Call("init", to, from, length);
                Buffer.BlockCopy(data, from, model, to, length);
            }
            else
            {
                byte[] bytes = m.Read(from, length).ToArray();
                m.Write(to, bytes);
                Buffer.BlockCopy(model, from, model, to, length);
            }
            if (!same())
            {
                wrongs++;
                model = m.Read(0, model.Length).ToArray();
            }
        }
        Check(wrongs == 0, "whole ranges across pieces: " + wrongs + " wrong");
#if !WASM_NO_SNAPSHOTS
        byte[] state = one.Save();
        var again = Instance.FromState(state, one.Module);
        Check(again.Memory.Read(0, model.Length).SequenceEqual(model), "a state across pieces");
#endif
        Check(
            one.Call("grow", 2) == 4
                && m.Size == 6 << 16
                && m.Read(0, model.Length).SequenceEqual(model)
                && m.Read(4 << 16, 2 << 16).IndexOf(new byte[1]) == 0,
            "after it grew"
        );
#if !WASM_NO_SNAPSHOTS
        one.Restore(state);
        Check(m.Size == 4 << 16 && same(), "back to a smaller state");
#endif
        // What C# reads and writes is checked too.
        Check(
            End(() => m.Read((int)m.Size - 3, 4)) == "Trap"
                && End(() => m.Read(-1, 1)) == "Trap"
                && End(() => m.Read(0, -1)) == "Trap"
                && End(() => m.Write((int)m.Size, new byte[1])) == "Trap"
                && m.Read((int)m.Size, 0).Length == 0
                && End(() => m[(int)m.Size] = 1) == "Trap"
                && End(() => m.ReadInt((int)m.Size - 3)) == "Trap"
                && End(() => m.WriteInt(-4, 1)) == "Trap",
            "places that do not exist"
        );
        m.WriteInt(65533, 0x04030201);
        Check(m[65533] == 1 && m[65536] == 4 && m.ReadInt(65533) == 0x04030201, "a number across two pieces");
    }

#if WASM_PROPOSALS
    static byte[] Section(byte[] module, int id, params object[] parts)
    {
        byte[] b = Join(parts);
        return Join(module, id, U(b.Length), b);
    }

    // Proposals that a build has with WASM_PROPOSALS only. The official tests of the first two run with test/Spec/run.sh.
    static void Proposals()
    {
        // Wide arithmetic beside numbers of any size, with values that are near the limits often.
        var b = new Build().Type("llll", "ll").Type("ll", "ll");
        for (int i = 0; i < 4; i++)
        {
            bool four = i < 2;
            b.Function(four ? 0 : 1, null, 0x20, 0, 0x20, 1, four ? Join(0x20, 2, 0x20, 3) : new byte[0], 0xFC, 19 + i)
                .Export("f" + i, 0, i);
        }
        var wide = new Instance(new Module(b.Bytes()));
        var random = new Random(3);
        long[] near = { 0, 1, -1, long.MinValue, long.MaxValue, uint.MaxValue, 1L << 32, int.MinValue };
        Func<long> any = () =>
            random.Next(3) == 0
                ? near[random.Next(near.Length)]
                : (long)random.Next() << 33 ^ (long)random.Next() << 11 ^ random.Next();
        System.Numerics.BigInteger one64 = System.Numerics.BigInteger.One << 64,
            all = one64 * one64 - 1;
        int bad = 0;
        for (int i = 0; i < 40000; i++)
        {
            long[] x =  { any(), any(), any(), any() },
                r = new long[2];
            int which = i & 3;
            ((Function)wide.Export("f" + which)).Call(which < 2 ? x : new[] { x[0], x[1] }, r);
            System.Numerics.BigInteger p = (ulong)x[0] + one64 * (ulong)x[1],
                q = (ulong)x[2] + one64 * (ulong)x[3];
            var want =
                (
                    which == 0 ? p + q
                    : which == 1 ? p - q
                    : which == 2 ? new System.Numerics.BigInteger(x[0]) * x[1]
                    : new System.Numerics.BigInteger((ulong)x[0]) * (ulong)x[1]
                ) & all;
            if (want != (ulong)r[0] + one64 * (ulong)r[1])
                bad++;
        }
        Check(bad == 0, "128 bits: " + bad);
        // Compact imports: more of them than bytes.
        byte[] head = { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0 };
        foreach (int form in new[] { 0x7E, 0x7F })
        foreach (long count in new long[] { 5, 1000000, uint.MaxValue })
            Check(
                Start(Section(Section(head, 1, 1, 0x60, 0, 0), 2, 1, 1, 0x6D, 0, form, 0, 0, U(count), 1, 0x61))
                    == "Malformed",
                count + " compact imports in the form " + form
            );
#if !WASM_NO_GC
        NewCode();
#endif
    }

#if !WASM_NO_GC
    static void NewCode()
    {
        // h doubles; g is not for new code. run0 to run3 make a function of the bytes at a place and call it, each with another environment.
        var b = new Build()
            .Type("", "i")
            .Type("ii", "i")
            .Type("i", "i")
            .Add(5, 0, 1)
            .Add(6, I32, 1, 0x41, 7, 0x0B)
            .Export("memory", 2, 0)
            .Function(2, null, 0x20, 0, 0x41, 1, 0x74)
            .Function(0, null, 0x41, 9);
        for (int i = 0; i < 4; i++)
            b.Function(1, null, 0x20, 0, 0x20, 1, 0xFB, 39, 0, 0, 0, i, 0x14, 0).Export("run" + i, 0, 2 + i);
        // Makes one, and forgets it, so many times.
        b.Function(
                2,
                null,
                0x03,
                0x40,
                0x41,
                0,
                0x41,
                4,
                0xFB,
                39,
                0,
                0,
                0,
                0,
                0x1A,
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
                1
            )
            .Export("many", 0, 6);
        byte[] module = b.Bytes();
        module = Section(module, 14, 0, 3, 0, 0, 5, 2, 5, 0); // h, and the types i->i as 0 and ->i as 1
        module = Section(module, 14, 0, 0); // nothing
        module = Section(module, 14, 0, 2, 2, 0, 3, 0); // the memory and the global
        module = Section(module, 14, 0, 2, 0, 1, 0, 0); // g as 0, h as 1
        Instance one = null;
        Func<int, byte[], string> run = (which, code) =>
        {
            one.Memory.Write(100, code);
            string end = End(() => end_ = one.Call("run" + which, 100, code.Length));
            return end == "returned" ? end_.ToString() : end;
        };
        one = new Instance(new Module(module));
        byte[] twice = { 0, 0x41, 21, 0x10, 0, 0x0B };
        Check(run(0, twice) == "42", "new code calls a function: " + run(0, twice));
        Check(run(3, twice) == "Trap", "a function of another type");
        // Code that is wrong is not kept, so it does not count.
        long had = one.Store.BytesUsed;
        for (int i = 0; i < 100; i++)
            run(3, twice);
        Check(one.Store.BytesUsed == had, "wrong code a hundred times: " + (one.Store.BytesUsed - had) + " bytes stay");
        run(0, twice);
        Check(one.Store.BytesUsed > had + 1000, "right code counts: " + (one.Store.BytesUsed - had));
        // Nor does right code for which there is no room. It takes 1038 bytes, and its function 128: it is there with all of them, or with none.
        Instance usual = one;
        for (int more = 0, made = 0; more < 3000 || made == 0; more += 40)
        {
            Check(more < 100000, "new code never fits");
            one = new Instance(new Module(module));
            one = new Instance(new Module(module), null, new Store(new Limits { Bytes = one.Store.BytesUsed + more }));
            run(0, new byte[] { 0xFF }); // the code of run0 itself
            had = one.Store.BytesUsed;
            string end = run(0, twice);
            long stay = one.Store.BytesUsed - had;
            made += end == "42" ? 1 : 0;
            Check(
                stay >= 1038 + 128 || stay == 0 && end != "42",
                "new code with " + more + " bytes of room: " + end + ", " + stay + " stay"
            );
        }
        one = usual;
        Check(run(3, new byte[] { 0, 0x10, 0, 0x0B }) == "9", "the functions in the order of the environment");
        Check(run(3, new byte[] { 0, 0x41, 4, 0x10, 1, 0x0B }) == "8", "the second one");
        Check(
            run(1, twice) == "Trap"
                && run(2, twice) == "Trap"
                && run(0, new byte[] { 0, 0x41, 21, 0x10, 1, 0x0B }) == "Trap",
            "a function that the environment does not have"
        );
        Check(
            run(0, new byte[] { 0, 0x41, 5, 0xD2, 0, 0x14, 0, 0x0B }) == "10",
            "a reference to a function, and the types of the environment"
        );
        Check(run(0, new byte[] { 0, 0x41, 5, 0xD2, 0, 0x14, 2, 0x0B }) == "Trap", "a type that it does not have");
        Check(
            run(2, new byte[] { 0, 0x41, 0xE4, 0, 0x28, 2, 0, 0x0B }) == 0x00E44100.ToString(),
            "it reads its own code: " + run(2, new byte[] { 0, 0x41, 0xE4, 0, 0x28, 2, 0, 0x0B })
        );
        Check(
            run(2, new byte[] { 0, 0x23, 0, 0x41, 1, 0x6A, 0x24, 0, 0x23, 0, 0x0B }) == "8"
                && run(2, new byte[] { 0, 0x23, 0, 0x0B }) == "8",
            "a global of the module"
        );
        Check(
            run(0, new byte[] { 0, 0x41, 0, 0x28, 2, 0, 0x0B }) == "Trap"
                && run(0, new byte[] { 0, 0x23, 0, 0x0B }) == "Trap",
            "a memory and a global that the environment does not have"
        );
        Check(run(1, new byte[] { 2, 3, I32, 1, I64, 0x41, 3, 0x21, 0, 0x20, 0, 0x0B }) == "3", "variables");
        Check(run(1, new byte[] { 0, 0x03, 0x40, 0x0C, 0, 0x0B, 0x41, 0, 0x0B }) == "Limit", "a loop without an end");
        foreach (
            byte[] code in new[]
            {
                new byte[0],
                new byte[] { 0 },
                new byte[] { 0, 0x41, 1 },
                new byte[] { 0, 0x41, 1, 0x0B, 0x0B },
                new byte[] { 0, 0x42, 1, 0x0B },
                new byte[] { 0, 0x0B },
                new byte[] { 0, 0x41, 0, 0x41, 0, 0x41, 0, 0xFC, 8, 0, 0, 0x41, 0, 0x0B },
                new byte[] { 0, 0xFB, 39, 0, 0, 0, 0, 0x0B },
            }
        )
            Check(run(1, code) == "Trap", "wrong code: " + BitConverter.ToString(code));
        foreach (
            long[] at in new[]
            {
                new long[] { 65530, 7 },
                new long[] { -1, 1 },
                new long[] { 0, -1 },
                new long[] { -1, -1 },
                new long[] { 65537, 0 },
            }
        )
            Check(End(() => one.Call("run1", at)) == "Trap", "code outside the memory: " + at[0] + ", " + at[1]);
        // It counts against the limits.
        var small = new Instance(new Module(module), null, new Store(new Limits { Bytes = 1 << 20 }));
        small.Memory.Write(0, new byte[] { 0, 0x41, 1, 0x0B });
        Check(
            small.Call("many", 100) == 1
                && small.Store.BytesUsed > 100000
                && End(() => small.Call("many", 100000)) == "Limit",
            "100,000 functions in 1 MB"
        );
        // Any bytes end in a result or a trap, also a module whose bytes are changed.
        var random = new Random(8);
        var ends = new Dictionary<string, int>();
        one = new Instance(new Module(module), null, new Store(new Limits { Fuel = 100000, Bytes = 1L << 40 }));
        for (int i = 0; i < 20000; i++)
        {
            byte[] code = (byte[])
                (
                    i % 2 == 0
                        ? twice
                        : new byte[] { 1, 1, I32, 0x23, 0, 0x04, I32, 0x41, 4, 0x28, 2, 0, 0x05, 0x20, 0, 0x0B, 0x0B }
                ).Clone();
            for (int k = random.Next(3); k >= 0; k--)
                code[random.Next(code.Length)] = (byte)random.Next(256);
            string end = run(i % 4, code);
            if (end != "Trap" && end != "Limit")
                end = "returned";
            ends[end] = ends.TryGetValue(end, out int n) ? n + 1 : 1;
            byte[] other = (byte[])module.Clone();
            other[8 + random.Next(other.Length - 8)] = (byte)random.Next(256);
            string started = End(() =>
            {
                var x = new Instance(new Module(other), null, new Store(new Limits { Fuel = 100000 }));
                x.Memory.Write(0, twice);
                x.Call("run0", 0, twice.Length);
            });
            if (
                started != "returned"
                && started != "Trap"
                && started != "Limit"
                && started != "Malformed"
                && started != "Invalid"
                && started != "Unlinkable"
                && started != "ArgumentException"
                && started != "NullReferenceException"
            )
                Check(false, "a changed module: " + started);
        }
        Check(
            ends.Count == 3 || ends.ContainsKey("returned") && ends.ContainsKey("Trap"),
            "changed code: " + string.Join(", ", ends)
        );
        // The form of a module with environments.
        foreach (
            var (parts, want) in new (object[], string)[]
            {
                (new object[] { 0, 1, 0, 9 }, "Invalid"),
                (new object[] { 0, 1, 5, 9 }, "Invalid"),
                (new object[] { 0, 1, 6, 0 }, "Malformed"),
                (new object[] { 1, 0 }, "Malformed"),
                (new object[] { 0, 5, 0, 0 }, "Malformed"),
                (new object[] { 0, 0, 0 }, "Malformed"),
                (new object[] { 0, U(100000) }, "Malformed"),
            }
        )
            Check(
                Start(Section(module, 14, parts)) == want,
                "an environment " + BitConverter.ToString(Join(parts)) + ": " + Start(Section(module, 14, parts))
            );
        Check(Start(b.Bytes()) == "Invalid", "no such environment");
    }

    static long end_;
#endif
#endif

    // A number of C# that has no room in 32 bits is an error where it comes in, and does not lose its upper half.
    static void Numbers()
    {
        long gives = 0;
#if !WASM_NO_PAUSE
        Pending later = null;
#endif
        var imports = new Imports().Add("e", "h", "i:i", c =>
        {
#if !WASM_NO_PAUSE
            if (gives == 7)
                later = c.Later();
#endif
            if (gives == 8)
                return c.Caller.Call("long", c.Caller.Call("f", 1L << 40));
            return gives;
        });
        var one = new Instance(
            new Module(
                new Build()
                    .Type("i", "i")
                    .Type("l", "l")
                    .Add(2, "e", "h", 0, 0)
                    .Add(6, 0x7F, 1, 0x41, 0, 0x0B)
                    .Function(0, null, 0x20, 0, 0x10, 0)
                    .Function(1, null, 0x20, 0)
                    .Export("f", 0, 1)
                    .Export("long", 0, 2)
                    .Export("g", 3, 0)
                    .Bytes()
            ),
            imports
        );
        var g = (Global)one.Export("g");
        string end(Func<object> a)
        {
            try
            {
                return a().ToString();
            }
            catch (WasmTrap e)
            {
                return e.Message;
            }
            catch (ArgumentException e)
            {
                return "ArgumentException: " + e.Message;
            }
        }
        foreach (long x in new[] { 0, 5, -5, int.MaxValue, int.MinValue, uint.MaxValue, 1L + int.MaxValue })
        {
            gives = x;
            g.Value = x;
            Check(one.Call("f", x) == (int)x && g.Value == (int)x, "a number that fits: " + x);
        }
        foreach (long x in new[] { 1L + uint.MaxValue, -1L + int.MinValue, 5000000000, long.MaxValue, long.MinValue })
        {
            Check(one.Call("long", x) == x, "64 bits: " + x);
            gives = 0;
            string said = end(() => one.Call("f", x));
            Check(said == "ArgumentException: argument 0 is " + x + ", and the function takes 32 bits there", said);
            gives = x;
            said = end(() => one.Call("f", 0));
            Check(said == "a C# function gave " + x + ", and the module takes 32 bits", said);
            said = end(() => g.Value = x);
            Check(said == "ArgumentException: " + x + " is more than the 32 bits of the global", said);
            Check(g.Value == -1 << 31, "the global keeps its value: " + g.Value);
        }
        // A C# function may hand on what a module gave it.
        gives = 8;
        Check(
            end(() => one.Call("f", 1)) == "argument 0 is 1099511627776, and the function takes 32 bits there",
            "a trap inside of a call"
        );
#if !WASM_NO_PAUSE
        gives = 7;
        Execution call = one.Begin("f", 1);
        call.Run(1000);
        Check(
            end(() =>
                {
                    later.Done(5000000000);
                    return "";
                })
                .StartsWith("ArgumentException"),
            "a late result"
        );
        Check(call.IsWaiting, "it still waits");
        later.Done(uint.MaxValue);
        Check(call.Run(1000) && call.Result == -1, "one that fits: " + call.Result);
#endif
    }

    // Registers and places for calls begin small and grow. Whoever stands below when that happens goes on with what it had.
    static void Room()
    {
        // deep(n) is the sum to n, and each call holds n while the next one runs. outer(n) keeps 7 numbers, lets the game call deep, and adds them. tail(n) does the same and calls the game at its end.
        byte[] file = new Build()
            .Type("i", "i")
            .Add(2, "e", "in", 0, 0)
            .Function(0, null, 0x20, 0, 0x04, 0x7F, 0x20, 0, 0x20, 0, 0x41, 1, 0x6B, 0x10, 1, 0x6A, 0x05, 0x41, 0, 0x0B)
            .Function(
                0,
                Join(1, U(6), 0x7F),
                0x41,
                1,
                0x21,
                1,
                0x41,
                2,
                0x21,
                2,
                0x41,
                3,
                0x21,
                3,
                0x41,
                4,
                0x21,
                4,
                0x41,
                5,
                0x21,
                5,
                0x41,
                6,
                0x21,
                6,
                0x20,
                0,
                0x20,
                0,
                0x10,
                0,
                0x6A,
                0x20,
                1,
                0x6A,
                0x20,
                2,
                0x6A,
                0x20,
                3,
                0x6A,
                0x20,
                4,
                0x6A,
                0x20,
                5,
                0x6A,
                0x20,
                6,
                0x6A
            )
            .Function(
                0,
                null,
                0x20,
                0,
                0x04,
                0x7F,
                0x20,
                0,
                0x20,
                0,
                0x41,
                1,
                0x6B,
                0x10,
                3,
                0x6A,
                0x05,
                0x41,
                0xD0,
                0x0F,
                0x10,
                0,
                0x0B
            )
            .Export("deep", 0, 1)
            .Export("outer", 0, 2)
            .Export("under", 0, 3)
            .Bytes();
        var module = new Module(file);
        var imports = new Imports().Add("e", "in", "i:i", c => c.Caller.Call("deep", c.Int(0)));
        Func<long, long> sum = n => n * (n + 1) / 2;
        for (int n = 1; n < 8000; n = n * 5 / 4 + 1)
        {
            var one = new Instance(module, imports);
            long before = one.Store.BytesUsed;
            Check(before < 60000, "a small store: " + before);
            Check(one.Call("deep", n) == sum(n), "so deep: " + n);
            Check(n < 600 || one.Store.BytesUsed > before + n * 8, "it counts: " + n);
            // C# comes in, and only then there is no room.
            one = new Instance(module, imports);
            Check(one.Call("outer", n) == sum(n) + n + 21, "inside of a call: " + n);
            one = new Instance(module, imports);
            Check(n > 6000 || one.Call("under", n) == sum(n) + sum(2000), "far down: " + n);
#if !WASM_NO_PAUSE
            // In slices, so that each call of a function can be the one that the next slice begins with.
            Execution x = new Instance(module, imports).Begin("outer", n);
            while (!x.Run(77)) { }
            Check(x.Result == sum(n) + n + 21, "in slices: " + n);
            x = new Instance(module, imports).Begin("deep", n);
            while (!x.Run(77)) { }
            Check(x.Result == sum(n), "deep in slices: " + n);
#endif
        }
#if !WASM_NO_PAUSE
        // A call that stands at each depth where there is no place for one more, and others beside it.
        {
            var one = new Instance(module, imports, new Store { AnyOrder = true });
            Execution x = one.Begin("deep", 1100);
            int others = 0;
            while (!x.Run(3))
                others += (int)one.Call("deep", 3);
            Check(x.Result == sum(1100) && others > 6 * 1100, "others beside each depth: " + others);
            // The same with a function that has no code yet, around the first 256. Each slice goes one deeper.
            for (int depth = 250; depth < 262; depth++)
            {
                one = new Instance(module, imports, new Store { AnyOrder = true });
                x = one.Begin("deep", 1100);
                for (int i = 0; i < depth; i++)
                    x.Run(3);
                Check(one.Call("under", 0) == sum(2000) && !x.Run(1), "a new one at " + depth);
            }
        }
#endif
#if !WASM_NO_STACKS
        // A stack stands still in a small function that a large one called, and comes back further up. The large one needs its room there too.
        {
            byte[] many = Build.Repeat(1100, 0x41, 1, 0x10, 2),
                sum1100 = Build.Repeat(1099, 0x6A);
            byte[] large = new Build()
                .Type("i", "i")
                .Type("i", "")
                .Type("", "")
                .Add(2, "stacks-1", "resume", 0, 0)
                .Add(2, "stacks-1", "suspend", 0, 2)
                .Function(0, null, 0x20, 0)
                .Function(1, null, 0x10, 1, many, 0x41, 7, 0x10, 2, 0x1A, sum1100, 0x24, 0)
                .Function(0, null, 0x20, 0, 0x10, 0, 0x1A, many, 0x20, 0, 0x10, 0, 0x1A, sum1100, 0x1A, 0x23, 0)
                .Add(6, 0x7F, 1, 0x41, 0, 0x0B)
                .Export("large", 0, 3)
                .Export("main", 0, 4)
                .Bytes();
            var store = new Store();
            var stacks = new Stacks(store);
            var one = new Instance(new Module(large), stacks.AddTo(new Imports()), store);
            Check(one.Call("main", stacks.New(one.Function("large"), 0)) == 1100, "a large function further up");
        }
#endif
        // Calls that need hardly a register count too.
        byte[] thin = new Build()
            .Type("", "")
            .Add(6, 0x7F, 1, 0x41, U(400), 0x0B)
            .Function(0, null, 0x23, 0, 0x04, 0x40, 0x23, 0, 0x41, 1, 0x6B, 0x24, 0, 0x10, 0, 0x0B)
            .Export("thin", 0, 0)
            .Bytes();
        var calls = new Instance(new Module(thin), null, new Store(new Limits { Registers = 1024 }));
        long used = calls.Store.BytesUsed;
        calls.Call("thin");
        Check(calls.Store.BytesUsed - used > 256 * 12, "400 calls count: " + (calls.Store.BytesUsed - used));
        var small = new Instance(module, imports, new Store(new Limits { Bytes = 100000 }));
#if !WASM_COMPILED && !WASM_SWITCHING
        // The other builds have all registers from the start on.
        Check(
            End(() => small.Call("deep", 6000)) == "Limit" && small.Store.BytesUsed <= 100000,
            "more than the store may have"
        );
#endif
        Check(small.Call("deep", 100) == 5050, "and it goes on");
        var limits = new Limits { Depth = 100 };
        small = new Instance(module, imports, new Store(limits));
        Check(
            small.Call("deep", 99) == 4950 && End(() => small.Call("deep", 101)) == "Limit",
            "a limit below the start"
        );
        small = new Instance(module, imports, new Store(new Limits { Registers = 700 }));
        Check(
            small.Call("deep", 100) == 5050 && End(() => small.Call("deep", 700)) == "Limit",
            "the same for registers"
        );
    }

#if !WASM_NO_PAUSE
    // A module of C has one heap and one stack in its memory. So nobody comes in while a call stands anywhere in its work, and one that waits for the game goes on after those that came later.
    static void Order()
    {
        // work(n) runs around n times and gives n, asks(n) gives what the game says and n, calls(n) lets the game call work.
        byte[] file = new Build()
            .Type("i", "i")
            .Add(2, "e", "ask", 0, 0)
            .Add(2, "e", "in", 0, 0)
            .Function(
                0,
                Join(1, U(1), 0x7F),
                0x03,
                0x40,
                0x20,
                1,
                0x41,
                1,
                0x6A,
                0x22,
                1,
                0x20,
                0,
                0x48,
                0x0D,
                0,
                0x0B,
                0x20,
                1
            )
            .Function(0, null, 0x20, 0, 0x10, 0, 0x20, 0, 0x10, 2, 0x6A)
            .Function(0, null, 0x20, 0, 0x10, 1)
            .Function(0, null, 0x20, 0, 0x10, 2, 0x1A, 0x00)
            .Export("work", 0, 2)
            .Export("asks", 0, 3)
            .Export("calls", 0, 4)
            .Export("fails", 0, 5)
            .Bytes();
        Pending later = null;
        var imports = new Imports()
            .Add("e", "ask", "i:i", c =>
            {
                later = c.Later();
                return 0;
            })
            .Add("e", "in", "i:i", c => c.Caller.Call("work", c.Int(0)));
        var one = new Instance(new Module(file), imports);
        const string busy = "InvalidOperationException";
        Execution x = one.Begin("work", 1000),
            y = one.Begin("work", 500);
        Check(!y.IsWaiting && End(() => one.Call("work", 5)) == "returned", "two that did not begin");
        Check(!x.Run(100) && End(() => one.Call("work", 5)) == busy, "a call into the middle of another one");
        Check(y.IsWaiting && !y.Run(100000) && y.Steps == 0 && !y.RunFor(10), "one that waits for its turn");
        Check(!x.IsWaiting && x.Run(100000) && x.Result == 1000, "the first one");
        Check(!y.IsWaiting && y.Run(100000) && y.Result == 500, "and then the other one");

        x = one.Begin("asks", 1000);
        Check(!x.Run(100000) && one.Call("work", 5) == 5, "a call while one waits for the game");
        Pending first = later;
        y = one.Begin("work", 500);
        Check(!y.IsWaiting && !y.Run(100), "another one that begins then");
        first.Done(3);
        Check(x.IsWaiting && !x.Run(100000) && End(() => one.Call("work", 5)) == busy, "it lets that one end");
        Check(y.Run(100000) && !x.IsWaiting, "that one ends");
        // Its result came, but it still stands where it asked.
        Check(one.Call("work", 5) == 5 && x.Run(100000) && x.Result == 1003, "and it goes on");

        // The answers come in the wrong order. The newest one is in the middle, and one below it is given up.
        x = one.Begin("asks", 10);
        x.Run(1000);
        first = later;
        y = one.Begin("asks", 1000);
        y.Run(1000);
        Pending second = later;
        first.Done(1);
        Check(x.IsWaiting && !x.Run(1000), "the older one waits for a newer one that waits");
        Execution z = one.Begin("work", 1000);
        z.Run(100);
        second.Done(2);
        Check(x.IsWaiting && y.IsWaiting && !z.IsWaiting, "a pile of three");
        y.Stop();
        Check(!y.IsWaiting && x.IsWaiting && z.Run(100000) && !x.IsWaiting, "without the middle one");
        Check(x.Run(100000) && x.Result == 11, "the oldest one");

        // The two below are given up, the upper one first. The third must not find either when it ends.
        x = one.Begin("asks", 10);
        x.Run(1000);
        y = one.Begin("asks", 10);
        y.Run(1000);
        z = one.Begin("work", 1000);
        z.Run(100);
        y.Stop();
        x.Stop();
        Check(z.Run(100000) && End(() => one.Call("work", 5)) == "returned", "below it nobody stands any more");

        x = one.Begin("work", 1000);
        x.Run(100);
        x.Stop();
        Check(one.Call("work", 5) == 5, "one that was given up is in nobody's way");
        x = one.Begin("fails", 1000);
        x.Run(100);
        Check(End(() => x.Run(100000)) == "Trap" && one.Call("work", 5) == 5, "nor is one that failed");
        x = one.Begin("calls", 7);
        Check(x.Run(100000) && x.Result == 7, "the C# function of a paused call comes in");

        one.Store.AnyOrder = true;
        x = one.Begin("work", 1000);
        y = one.Begin("work", 500);
        Check(!x.Run(100) && !y.Run(100) && !x.IsWaiting && one.Call("work", 5) == 5, "in any order");
        Check(x.Run(100000) && y.Run(100000) && x.Result == 1000 && y.Result == 500, "and all are right");
    }

    // A call that is paused with nearly all of the stack in use does not take it from others.
    static void Deep()
    {
        // f(n) calls itself n times and runs around at the end: 0 for ever.
        byte[] file = new Build()
            .Type("i", "i")
            .Function(
                0,
                Join(1, U(30), 0x7E),
                0x20,
                0,
                0x04,
                0x7F,
                0x20,
                0,
                0x41,
                1,
                0x6B,
                0x10,
                0,
                0x05,
                0x03,
                0x40,
                0x0C,
                0,
                0x0B,
                0x41,
                7,
                0x0B
            )
            .Function(0, null, 0x20, 0, 0x04, 0x7F, 0x20, 0, 0x41, 1, 0x6B, 0x10, 1, 0x05, 0x41, 7, 0x0B)
            .Export("lasts", 0, 0)
            .Export("ends", 0, 1)
            .Bytes();
        // Once the functions are used up, and once the registers: 30 for each.
        foreach (
            var limits in new[]
            {
                new Limits { Depth = 100 },
                new Limits { Registers = 4000 },
            }
        )
        {
            var one = new Instance(new Module(file), null, new Store(limits) { AnyOrder = true });
            int most = 0;
            try
            {
                while (true)
                {
                    Execution x = one.Begin("lasts", most + 1);
                    x.Run(100000);
                    x.Stop();
                    most++;
                }
            }
            catch (WasmTrap e) when (e.Kind == TrapKind.Limit) { }
            Check(most > 50 && most < 200, "how deep it goes: " + most);
            Execution deep = one.Begin("lasts", most);
            Check(!deep.Run(100000), "a call that stands deep");
            Check(one.Call("ends", 90) == 7, "a plain call beside it");
            Execution other = one.Begin("ends", 90);
            Check(other.Run(100000) && other.Result == 7, "a paused one beside it");
            Check(!deep.Run(100000) && one.Call("ends", 90) == 7, "it goes on, and another plain call");
            deep.Stop();
        }
    }
#endif

    static void Lists()
    {
        // The lists of a store grow only for what the limit lets in.
        foreach (string list in new[] { "Globals", "tables", "Functions" })
        {
            var limits = new Limits();
            var store = new Store(limits);
            var asks = new Module(new Build().Type().Add(2, "e", "f", 0, 0).Bytes());
            Imports gives = new Imports().Add("e", "f", ":", c => 0);
            FieldInfo field = typeof(Store).GetField(
                list,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public
            );
            Func<int> length = () => ((Array)field.GetValue(store)).Length;
            Action add = () =>
            {
                if (list == "Globals")
                    new Global(store, 'i', 1);
                else if (list == "tables")
                    new Table(store, 'r', 0);
                else
                    new Instance(asks, gives, store);
            };
            add(); // with the type, which the others have too
            int had = length(),
                refused = 0;
            for (int i = 0; length() < had * 8; i++)
            {
                long bytes = store.BytesUsed;
                add();
                long takes = store.BytesUsed - bytes;
                int was = length();
                limits.Bytes = store.BytesUsed + takes - 1;
                refused += End(add) == "Limit" && length() == was ? 1 : -1000;
                limits.Bytes = 1 << 30;
                Check(i < 10000, list + " never grows");
            }
            Check(refused > had, list + " that grow for what is refused: " + refused);
        }
    }

    static void Edges()
    {
        Numbers();
#if !WASM_NO_PAUSE
        Deep();
        Order();
#endif
        Room();
        byte[] none = null;
#if WASM_PROPOSALS
        Proposals();
#else
        // Without the define an error says which one it is.
        foreach (
            byte[] file in new[]
            {
                One(none, 0x42, 1, 0x42, 1, 0xFC, 21, 0x1A, 0x1A).Bytes(),
                new Build().Type().Add(2, 0, 0, 0x7E).Bytes(),
                One(none, 0x41, 1, 0x41, 1, 0xFB, 39, 0, 0, 0, 0, 0x1A).Bytes(),
            }
        )
        {
            string why = "";
            try
            {
                new Module(file);
            }
            catch (WasmTrap e)
            {
                why = e.Message;
            }
#if WASM_NO_GC
            if (why.Contains("WASM_NO_GC"))
                continue;
#endif
            Check(why.Contains("WASM_PROPOSALS"), "a proposal without its define: " + why);
        }
#endif
        // Limits: what is just allowed runs.
        Check(Start(One(Join(1, U(50000), I32)).Bytes()) == "returned", "50,000 variables");
        Check(Start(One(Join(1, U(50001), I32)).Bytes()) == "Limit", "50,001 variables");
        Check(Start(new Build().Type(Types(1000, I32), U(0)).Bytes()) == "returned", "1000 parameters");
        Check(Start(new Build().Type(Types(1001, I32), U(0)).Bytes()) == "Limit", "1001 parameters");
        byte[] deep = new Build()
            .Type()
            .Type("i")
            .Function(0, none, 0x41, S(99), 0x10, 1)
            .Function(1, none, 0x20, 0, 0x04, 0x40, 0x20, 0, 0x41, 1, 0x6B, 0x10, 1, 0x0B)
            .Export("f", 0, 0)
            .Bytes();
        Check(Start(deep, new Limits { Depth = 100 }) == "returned", "a call of depth 100");
        Check(Start(deep, new Limits { Depth = 99 }) == "Limit", "the same with room for 99");
        byte[] pages = One(none).Add(5, 0, 2).Bytes();
        var used = new Store();
        new Instance(new Module(pages), null, used);
        Check(used.BytesUsed >= 131072 && used.BytesUsed < 133000, "two pages count as " + used.BytesUsed + " bytes");
        Check(Start(pages, new Limits { Bytes = used.BytesUsed + 100 }) == "returned", "memory that just fits");
        Check(Start(pages, new Limits { Bytes = 131071 }) == "Limit", "memory that just does not fit");
        // After a grow that failed nothing is taken.
        var store = new Store(new Limits { Bytes = 300000 });
        var grow = new Instance(
            new Module(
                new Build().Type("i", "i").Function(0, none, 0x20, 0, 0x40, 0).Export("f", 0, 0).Add(5, 0, 1).Bytes()
            ),
            null,
            store
        );
        long before = store.BytesUsed;
        Check(
            grow.Call("f", 100) == -1 && store.BytesUsed - before < 500 && grow.Memory.Pages == 1,
            "a grow that does not fit"
        );
        Check(grow.Call("f", 2) == 1 && grow.Memory.Pages == 3, "one that fits");
        // The fuel ends at each place of a call that grows the memory. What counts is there.
        var short_ = new Limits();
        var grows = new Instance(
            new Module(
                new Build().Type("i", "i").Function(0, none, 0x20, 0, 0x40, 0).Export("f", 0, 0).Add(5, 0, 1).Bytes()
            ),
            null,
            new Store(short_)
        );
        grows.Call("f", 20);
        before = grows.Store.BytesUsed - grows.Memory.Size;
        int ended = 0;
        for (int fuel = 1; fuel < 60; fuel++)
        {
            short_.Fuel = fuel;
            if (End(() => grows.Call("f", 1)) == "Limit")
                ended++;
        }
        Check(
            ended > 10 && grows.Store.BytesUsed - grows.Memory.Size == before,
            "memory that counts and is not there: "
                + (grows.Store.BytesUsed - grows.Memory.Size - before)
                + " bytes, after "
                + ended
                + " calls without fuel"
        );
        var places = new Instance(
            new Module(
                new Build()
                    .Type("i", "i")
                    .Function(0, none, 0xD0, Func, 0x20, 0, 0xFC, 15, 0)
                    .Export("f", 0, 0)
                    .Add(4, Func, 0, 1)
                    .Bytes()
            ),
            null,
            new Store(new Limits { Bytes = 300000 })
        );
        places.Call("f", 0);
        before = places.Store.BytesUsed;
        Check(
            places.Call("f", 100000) == -1
                && places.Store.BytesUsed == before
                && places.Call("f", 10000) == 1
                && places.Store.BytesUsed == before + 40000,
            "a table that does not fit, and one that does"
        );
        // Calls that wait: no room is taken before the limit has said yes. There was twice as much as was counted. With many limits, for the one of the registers can come first.
        var calls = new Module(
            new Build()
                .Type("i", "i")
                .Function(0, null, 0x20, 0, 0x45, 0x04, I32, 0x41, 0, 0x05, 0x20, 0, 0x41, 1, 0x6B, 0x10, 0, 0x0B)
                .Export("f", 0, 0)
                .Bytes()
        );
        BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        int waits = 0;
        for (int most = 100000; most < 1000000; most += 20000)
        {
            var one = new Instance(calls, null, new Store(new Limits { Bytes = most, Depth = 100000 }));
            string says = "";
            for (int i = 0; i < 2; i++)
                try
                {
                    one.Call("f", 90000);
                }
                catch (WasmTrap e)
                {
                    says = e.Message;
                }
            waits += says.Contains("waiting calls") ? 1 : 0;
            int there = ((int[])typeof(Store).GetField("frames", hidden).GetValue(one.Store)).Length / 3 - 1,
                counted = (int)typeof(Store).GetField("deep", hidden).GetValue(one.Store);
            Check(
                there == counted && one.Call("f", 10) == 0,
                "places for calls behind a limit of " + most + ": " + there + " there, " + counted + " counted. " + says
            );
        }
        Check(waits > 5, "limits that the waiting calls meet first: " + waits);
        Lists();
        places.Call("f", 0);
        long paid = places.Store.Fuel;
        places.Call("f", 100000);
        Check(
            paid - places.Store.Fuel < 1000,
            "a table that does not grow costs " + (paid - places.Store.Fuel) + " more than one that shall not"
        );
#if WASM_PROPOSALS && !WASM_NO_GC
        byte[] names = Join(0, U(400000), Repeat(400000, 5, 0));
        var reading = Watch.StartNew();
        string listed = End(() => new Module(Join(new Build().Type().Bytes(), 14, U(names.Length), names)));
        Check(
            listed == "returned" && reading.ElapsedMilliseconds < MostMilliseconds,
            "an environment of 400,000 names: " + listed + " after " + reading.ElapsedMilliseconds + " ms"
        );
        // An array that got one place more for each took 75 seconds for these.
        reading = Watch.StartNew();
        listed = End(() => new Module(Join(new Build().Type().Bytes(), Repeat(200000, 14, 2, 0, 0))));
        Check(
            listed == "returned" && reading.ElapsedMilliseconds < MostMilliseconds,
            "200,000 environments with nothing in them: " + listed + " after " + reading.ElapsedMilliseconds + " ms"
        );
#endif
        // 1000 types that do not fit are not there for free the second time.
        var types = new Build();
        for (int i = 0; i < 1000; i++)
        {
            var takes = new byte[10];
            for (int k = 0; k < 10; k++)
                takes[k] = (i >> k & 1) == 0 ? I32 : I64;
            types.Type(Join(10, takes), U(0));
        }
        var thousand = new Module(types.Bytes());
        var little = new Store(new Limits { Bytes = 200000 });
        Check(
            End(() => new Instance(thousand, null, little)) == "Limit"
                && End(() => new Instance(thousand, null, little)) == "Limit"
                && little.BytesUsed <= 200000,
            "types that do not fit, twice"
        );
        // Jumps longer than 16 bits, forth over 50,000 instructions and back, with a constant and with two variables in the comparison.
        foreach (byte[] other in new[] { Join(0x41, 5), Join(0x20, 1) })
        {
            var far = new Instance(
                new Module(
                    new Build()
                        .Type("ii", "i")
                        .Function(
                            0,
                            Join(1, 1, I32),
                            Join(0x02, 0x40, 0x20, 0, other, 0x46, 0x0D, 0),
                            Join(0x03, 0x40, Repeat(50000, 0x23, 0, 0x24, 0)),
                            Join(0x20, 2, 0x41, 1, 0x6A, 0x22, 2, other, 0x48, 0x0D, 0, 0x0B, 0x0B, 0x20, 2)
                        )
                        .Add(6, I32, 1, 0x41, 0, 0x0B)
                        .Export("f", 0, 0)
                        .Bytes()
                )
            );
            Check(far.Call("f", 5, 5) == 0 && far.Call("f", 4, 5) == 5, "jumps over 50,000 instructions");
        }
        // The last registers that the limit allows are there: 3,000 variables in a stack of 3,100, and not in one of 2,900.
        byte[] wideOne = One(Join(1, U(3000), I32), 0x41, 1, 0x21, U(2999)).Bytes();
        Check(
            End(() => new Instance(new Module(wideOne), null, new Store(new Limits { Registers = 3100 })).Call("f"))
                == "returned"
                && End(() =>
                    new Instance(new Module(wideOne), null, new Store(new Limits { Registers = 2900 })).Call("f")
                ) == "Limit",
            "a function at the end of the stack"
        );
        // Each way back to the start of a loop costs fuel: a jump, one with an addition, one with a condition, a table of jumps, a cast.
        Func<byte[], string> endlessly = b =>
            End(() => new Instance(new Module(b), null, new Store(new Limits { Fuel = 100000 })).Call("f"));
        Check(
            endlessly(One(none, 0x03, 0x40, 0x0C, 0, 0x0B).Bytes()) == "Limit"
                && endlessly(One(Join(1, 1, I32), 0x03, 0x40, 0x20, 0, 0x41, 1, 0x6A, 0x21, 0, 0x0C, 0, 0x0B).Bytes())
                    == "Limit"
                && endlessly(One(none, 0x03, 0x40, 0x41, 1, 0x0D, 0, 0x0B).Bytes()) == "Limit"
                && endlessly(One(none, 0x03, 0x40, 0x41, 0, 0x0E, 1, 0, 0, 0x0B).Bytes()) == "Limit",
            "loops without an end"
        );
        // Behind an endless loop whose jump also adds stands code that nothing reaches, and its jump must not take the first one for a sum.
        Check(
            endlessly(
                One(
                        Join(1, 1, I32),
                        Join(0x02, 0x40, 0x03, 0x40, 0x20, 0, 0x41, 0x7F, 0x6A, 0x21, 0, 0x0C, 0),
                        Join(0x0B, 0x0C, 0, 0x0B)
                    )
                    .Bytes()
            ) == "Limit",
            "a jump behind a loop without an end"
        );
#if !WASM_NO_GC
        byte[] cast = new Build()
            .Type()
            .Type(Join(1, 0x6C), U(0))
            .Function(0, none, 0x41, 1, 0xFB, 0x1C, 0x03, 1, 0xFB, 0x18, 1, 0, 0x6C, 0x6C, 0x1A, 0x0B)
            .Export("f", 0, 0)
            .Bytes();
        Check(endlessly(cast) == "Limit", "a loop without an end, by a cast");
        // A loop has registers for constants. One call leaves ten arrays of 160 KB in its registers, and the next one, whose registers these are now, makes five others of 400 KB where there is no room for all ten beside one of them.
        var leaves = new byte[0];
        for (int i = 0; i < 10; i++)
            leaves = Join(leaves, 0x41, S(40000), 0xFB, 7, 0, 0x21, i);
        byte[] kept = new Build()
            .Add(1, 0x5E, I32, 1)
            .Type()
            .Function(1, Join(1, 10, 0x63, 0), leaves)
            .Function(
                1,
                Join(2, 1, I32, 1, I64),
                Join(0x41, 5, 0x21, 0, 0x03, 0x40, 0x41, S(100000), 0xFB, 7, 0, 0x1A),
                Join(0x20, 1, 0x42, S(0x100000003), 0x85, 0x21, 1),
                Join(0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B)
            )
            .Export("leaves", 0, 0)
            .Export("loops", 0, 1)
            .Bytes();
        var after = new Instance(new Module(kept), null, new Store(new Limits { Bytes = 2050000 }));
        // The first call of a function clears all of its registers anyway.
        after.Call("loops");
        after.Call("leaves");
        Check(End(() => after.Call("loops")) == "returned", "what an earlier call left keeps no object");
#endif
        // The compiler asks for room while the code of a function grows, not only at its end: here an operation that does not exist would come first.
        Func<byte[], int, string> compile = (b, bytes) =>
            End(() => new Instance(new Module(b, false), null, new Store(new Limits { Bytes = bytes })).Call("f"));
        byte[] endless = One(none, Repeat(100000, 0x23, 0, 0x24, 0), 0xFF).Add(6, I32, 1, 0x41, 0, 0x0B).Bytes();
        Check(
            compile(endless, 1 << 20) == "Limit" && compile(endless, 1 << 24) == "Malformed",
            "code that is too much before it ends"
        );
#if !WASM_NO_EXCEPTIONS
        byte[] clauses = One(none, 0x1F, 0x40, U(1000), Repeat(1000, 2, 0), 0xFF).Bytes();
        Check(
            compile(clauses, 60000) == "Limit" && compile(clauses, 1 << 20) == "Malformed",
            "clauses that are too many before the code ends"
        );
#endif

#if !WASM_NO_GC
        // A list that stays takes 16 bytes for each of its nodes, a list that goes nothing.
        Func<int, bool, byte[]> list = (nodes, keep) =>
            One(
                    Join(2, 1, 0x63, 1, 1, I32),
                    0x41,
                    S(nodes),
                    0x21,
                    1,
                    0x03,
                    0x40,
                    keep ? 0x20 : 0xD0,
                    keep ? 0 : 1,
                    0x20,
                    1,
                    0xFB,
                    0,
                    1,
                    0x21,
                    0,
                    0x20,
                    1,
                    0x41,
                    1,
                    0x6B,
                    0x22,
                    1,
                    0x0D,
                    0,
                    0x0B
                )
                .Add(1, 0x5F, 2, 0x63, 1, 1, I32, 1)
                .Bytes();
        Check(Start(list(50000, true), new Limits { Bytes = 1 << 20 }) == "returned", "50,000 objects in 1 MB");
        Check(Start(list(66000, true), new Limits { Bytes = 1 << 20 }) == "Limit", "66,000 objects in 1 MB");
        Check(
            Start(list(3000000, false), new Limits { Bytes = 150000 }) == "returned",
            "3,000,000 objects one after the other in 150 KB"
        );
        Check(Start(list(60, true), new Limits { Bytes = 5000 }) == "returned", "60 objects in 5000 bytes");
#endif

        // One with a loop is translated from its start again, when the loop comes. It pays for its 15,000 bytes once all the same.
        var again = new Instance(
            new Module(One(none, Repeat(5000, 0x41, 1, 0x1A), 0x03, 0x40, 0x0B).Bytes()),
            null,
            new Store(new Limits { Fuel = 100000 })
        );
        again.Call("f");
        long translated = 100000 - again.Store.Fuel;
        again.Call("f");
        translated -= 100000 - again.Store.Fuel;
        Check(translated >= 15000 && translated < 16000, "translating 15,000 bytes costs " + translated);
        // A function pays for its registers, also at its first call, and stops there without the steps for them.
        byte[] large = new Build()
            .Type()
            .Type("", "i")
            .Function(1, Join(1, U(8000), I32), 0x41, 7)
            .Function(1, null, 0x10, 0)
            .Export("f", 0, 1)
            .Export("large", 0, 0)
            .Bytes();
        var pays = new Instance(new Module(large), null, new Store(new Limits { Fuel = 100000 }));
        pays.Call("large");
        long first = 100000 - pays.Store.Fuel;
        pays.Call("large");
        long second = 100000 - pays.Store.Fuel;
        Check(second >= 1000 && first >= second, "8,000 variables cost " + first + ", then " + second);
#if !WASM_NO_PAUSE
        Execution begun = new Instance(new Module(large)).Begin("f");
        int slices = 1;
        while (!begun.Run(100))
            slices++;
        Check(begun.Result == 7 && slices > 1 && slices < 5, "a first call that pauses at its start: " + slices);
#endif

        // Fuel: an instruction costs one, code that a loop does not reach costs that loop nothing, and the same call costs the same each time.
        long empty = Cost(One(none).Bytes()),
            some = Cost(One(none, Repeat(100, 0x23, 0, 0x24, 0)).Add(6, I32, 1, 0x41, 0, 0x0B).Bytes());
        Check(empty >= 1 && empty <= 3, "an empty function costs " + empty);
        Check(some - empty == 200, "200 instructions cost " + (some - empty));
        Func<int, int, byte[]> rounds = (n, more) =>
            One(
                    Join(1, 1, I32),
                    0x41,
                    S(n),
                    0x21,
                    0,
                    0x03,
                    0x40,
                    Repeat(more, 0x23, 0, 0x24, 0),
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
                    Repeat(5000, 0x23, 0, 0x24, 0)
                )
                .Add(6, I32, 1, 0x41, 0, 0x0B)
                .Bytes();
        long ten = Cost(rounds(10, 0)),
            twenty = Cost(rounds(20, 0)),
            wide = Cost(rounds(20, 10));
        Check(
            (twenty - ten) % 10 == 0 && (twenty - ten) / 10 >= 2 && (twenty - ten) / 10 <= 5,
            "a round of a short loop costs " + (twenty - ten) / 10.0
        );
        Check(wide - twenty == 20 * 20, "20 more instructions in 20 rounds cost " + (wide - twenty));
        byte[] nested = One(
                Join(1, 2, I32),
                0x41,
                10,
                0x21,
                0,
                0x03,
                0x40,
                0x41,
                10,
                0x21,
                1,
                0x03,
                0x40,
                0x20,
                1,
                0x41,
                1,
                0x6B,
                0x22,
                1,
                0x0D,
                0,
                0x0B,
                0x20,
                0,
                0x41,
                1,
                0x6B,
                0x22,
                0,
                0x0D,
                0,
                0x0B
            )
            .Bytes();
        long inner = Cost(nested);
        Check(inner > 100 * 2 && inner < 100 * 5 + 10 * 8 + 10, "a loop of 10 in a loop of 10 costs " + inner);

        // The main loop of an interpreter: 50 cases of 100 instructions, of which each round runs one.
        byte[] cases = Join(1, 1, I32, 0x41, 20, 0x21, 0, 0x03, 0x40, Repeat(51, 0x02, 0x40), 0x20, 0, 0x0E, 50);
        for (int k = 0; k <= 50; k++)
            cases = Join(cases, k);
        for (int k = 0; k < 50; k++)
            cases = Join(cases, 0x0B, Repeat(50, 0x23, 0, 0x24, 0), 0x0C, 49 - k);
        long table = Cost(
            One(Join(cases, 0x0B, 0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B)).Add(6, I32, 1, 0x41, 0, 0x0B).Bytes()
        );
        Check(table > 2000 && table < 2200, "20 rounds of one case of 100 instructions cost " + table);

        Borders();
        Damaged();
#if !WASM_NO_PAUSE
        Whole();
        Behind(0);
        Behind(6);
#endif
#if !WASM_NO_GC && !WASM_NO_PAUSE
        Mixed();
#endif

        // Wrong modules.
        Check(Start(One(none, 0x23, 0, 0x1A).Bytes()) == "Invalid", "a global that does not exist");
        Check(Start(One(none, 0x41, 0, 0x28, 2, 0, 0x1A).Bytes()) == "Invalid", "a load without a memory");
#if !WASM_NO_MEMORIES
        Check(Start(One(none).Add(5, 0, 1).Add(5, 0, 1).Bytes()) == "returned", "two memories");
        Check(
            Start(One(none, 0x41, 0, 0x28, 66, 1, 0, 0x1A).Add(5, 0, 1).Bytes()) == "Invalid"
                && Start(One(none, 0x3F, 1, 0x1A).Add(5, 0, 1).Bytes()) == "Invalid",
            "the second memory of a module with one"
        );
        Check(Start(One(none).Add(5, 8, 1, 3).Bytes()) == "Invalid", "pages of 8 bytes");
#else
        Check(Start(One(none).Add(5, 0, 1).Add(5, 0, 1).Bytes()) == "Malformed", "two memories");
#endif
#if !WASM_NO_FUNCTION_REFERENCES
        // 40,000 types, each with the one before. The last two take a reference to number 5 and to number 5 + 32,768: a function that gives one for the other is wrong.
        foreach (int other in new[] { 5, 5 + 32768 })
        {
            var many = new Build().Type();
            for (int i = 1; i < 40000; i++)
                many.Add(1, 0x60, 1, 0x63, S(i - 1), 0);
            many.Add(1, 0x60, 1, 0x63, S(5), 0)
                .Add(1, 0x60, 1, 0x63, S(other), 0)
                .Add(1, 0x60, 1, 0x63, S(40000), 1, 0x63, S(40001))
                .Function(40002, none, 0x20, 0);
            Check(
                Start(many.Bytes()) == (other == 5 ? "returned" : "Invalid"),
                "types with the numbers 5 and " + other
            );
        }
#endif
        Check(
            Start(One(none, 0xD0, Func, 0xD0, Func, 0x41, 0, 0x1B, 0x1A).Bytes()) == "Invalid",
            "a select of references that does not say so"
        );
        Check(
            Start(One(none, 0x00, 0xD0, Func, 0x41, 0, 0x1B, 0x1A).Bytes()) == "Invalid",
            "the same behind a jump, where one can be anything"
        );
        Check(Start(One(none, 0x0B).Bytes()) == "Malformed", "code after the end of a function");
        Check(
            Start(new byte[0]) == "Malformed" && Start(new byte[] { 0, 0x61, 0x73, 0x6D }) == "Malformed",
            "a file that ends in its head"
        );
        Check(End(() => new Module(null)) == "ArgumentNullException", "no bytes");
#if !WASM_NO_SIMD
        Check(
            Start(One(none, 0x41, 0, 0xFD, 0, 4, 0, 0x1A).Bytes()) == "Invalid",
            "a load of a vector without a memory"
        );
#if WASM_NO_RELAXED_SIMD
        Check(Start(One(none, 0x41, 0, 0xFD, U(256), 0x1A).Bytes()) == "Malformed", "a relaxed operation");
#else
        Check(
            Start(One(none, 0xFD, 12, new byte[16], 0xFD, 12, new byte[16], 0xFD, U(0x100), 0x1A).Bytes())
                == "returned",
            "a relaxed operation"
        );
        Check(
            Start(One(none, 0xFD, 12, new byte[16], 0xFD, U(162), 0x1A).Bytes()) == "Malformed",
            "a number that no operation has, though the core uses it inside"
        );
#endif
#endif

        // A module that needs a part which a define took out: the error names the define. In a build that has the part it is another error or none.
        string off = " "
#if WASM_NO_SIMD
            + "WASM_NO_SIMD "
#endif
#if WASM_NO_RELAXED_SIMD
            + "WASM_NO_RELAXED_SIMD "
#endif
#if WASM_NO_EXCEPTIONS
            + "WASM_NO_EXCEPTIONS "
#endif
#if WASM_NO_TAIL_CALLS
            + "WASM_NO_TAIL_CALLS "
#endif
#if WASM_NO_FUNCTION_REFERENCES
            + "WASM_NO_FUNCTION_REFERENCES "
#endif
#if WASM_NO_GC
            + "WASM_NO_GC "
#endif
#if WASM_NO_MEMORIES
            + "WASM_NO_MEMORIES "
#endif
        ;
        foreach (
            var (define, bytes) in new (string, byte[])[]
            {
                ("WASM_NO_SIMD", One(none, 0xFD, 15).Bytes()),
                ("WASM_NO_SIMD", One(Join(1, 1, 0x7B)).Bytes()),
                ("WASM_NO_RELAXED_SIMD", One(none, 0xFD, U(256)).Bytes()),
                ("WASM_NO_EXCEPTIONS", One(none).Add(13, 0, 0).Bytes()),
                ("WASM_NO_EXCEPTIONS", One(none, 0x1F, 0x40, 0, 0x0B).Bytes()),
                ("WASM_NO_EXCEPTIONS", One(none, 0x0A).Bytes()),
                ("WASM_NO_EXCEPTIONS", One(Join(1, 1, 0x69)).Bytes()),
                ("WASM_NO_EXCEPTIONS", One(none, 0xD0, 0x69).Bytes()),
                ("WASM_NO_TAIL_CALLS", One(none, 0x12, 0).Bytes()),
                ("WASM_NO_TAIL_CALLS", One(none, 0x13, 0, 0).Bytes()),
                ("WASM_NO_FUNCTION_REFERENCES", One(none, 0x14, 0).Bytes()),
                ("WASM_NO_FUNCTION_REFERENCES", One(none, 0xD4).Bytes()),
                ("WASM_NO_FUNCTION_REFERENCES", One(Join(1, 1, 0x63, 0x70)).Bytes()),
                ("WASM_NO_GC", new Build().Add(1, 0x5F, 0).Bytes()),
                ("WASM_NO_GC", new Build().Add(1, 0x5E, 0x7F, 0).Bytes()),
                ("WASM_NO_GC", new Build().Add(1, 0x50, 0, 0x60, 0, 0).Bytes()),
                ("WASM_NO_GC", One(none, 0xFB, 0, 0).Bytes()),
                ("WASM_NO_GC", One(none, 0xD3).Bytes()),
                ("WASM_NO_GC", One(Join(1, 1, 0x6E)).Bytes()),
                ("WASM_NO_GC", One(none, 0xD0, 0x6E).Bytes()),
                ("WASM_NO_GC", new Build().Add(6, 0x6F, 0, 0x41, 5, 0xFB, 0x1C, 0xFB, 0x1B, 0x0B).Bytes()),
                ("WASM_NO_GC", new Build().Add(6, 0x6C, 0, 0x41, 5, 0xFB, 0x1C, 0x0B).Bytes()),
                ("WASM_NO_GC", new Build().Add(6, 0x63, 0x6B, 0, 0xD0, 0x6B, 0x0B).Bytes()),
                ("WASM_NO_GC", new Build().Add(4, 0x6E, 0, 1).Bytes()),
                ("WASM_NO_FUNCTION_REFERENCES", new Build().Add(4, 0x40, 0, 0x70, 0, 1, 0xD0, 0x70, 0x0B).Bytes()),
                ("WASM_NO_FUNCTION_REFERENCES", new Build().Add(4, 0x64, 0x70, 0, 0).Bytes()),
                ("WASM_NO_FUNCTION_REFERENCES", new Build().Add(1, 0x60, 1, 0x63, 0x70, 0).Bytes()),
                ("WASM_NO_GC", new Build().Add(1, 0x4E, 1, 0x60, 0, 0).Bytes()),
                ("WASM_NO_SIMD", new Build().Add(6, 0x7B, 0, 0xFD, 12, new byte[16], 0x0B).Bytes()),
                ("WASM_NO_SIMD", new Build().Add(1, 0x60, 1, 0x7B, 0).Bytes()),
                ("WASM_NO_EXCEPTIONS", new Build().Type().Add(2, "a", "b", 4, 0, 0).Bytes()),
                ("WASM_NO_EXCEPTIONS", new Build().Add(6, 0x69, 0, 0xD0, 0x69, 0x0B).Bytes()),
                ("WASM_NO_MEMORIES", new Build().Add(5, 0, 1).Add(5, 0, 1).Bytes()),
                ("WASM_NO_MEMORIES", new Build().Add(2, "a", "b", 2, 0, 1).Add(5, 0, 1).Bytes()),
                ("WASM_NO_MEMORIES", new Build().Add(5, 0, 1).Add(5, 0, 1).Add(11, 2, 1, 0x41, 0, 0x0B, 1, 7).Bytes()),
                ("WASM_NO_MEMORIES", new Build().Add(5, 4, 1).Bytes()),
                ("WASM_NO_MEMORIES", new Build().Add(5, 8, 1, 0).Bytes()),
                ("WASM_NO_MEMORIES", new Build().Add(4, 0x70, 4, 1).Bytes()),
                ("WASM_NO_MEMORIES", One(none, 0x41, 0, 0x28, 0x42, 1, 0, 0x1A).Add(5, 0, 1).Bytes()),
                ("WASM_NO_MEMORIES", One(none, 0x3F, 1, 0x1A).Add(5, 0, 1).Bytes()),
                ("WASM_NO_MEMORIES", One(none, 0x41, 1, 0x40, 1, 0x1A).Add(5, 0, 1).Bytes()),
                ("WASM_NO_MEMORIES", One(none, 0x41, 0, 0x41, 0, 0x41, 0, 0xFC, 10, 0, 1).Add(5, 0, 1).Bytes()),
                ("WASM_NO_MEMORIES", One(none, 0x41, 0, 0x41, 0, 0x41, 0, 0xFC, 11, 1).Add(5, 0, 1).Bytes()),
            }
        )
        // Checked, and as a studio does that checks on its server: the build itself has to refuse it, when it reads the module or at the latest when it translates the function.
        foreach (bool check in new[] { true, false })
        {
#if WASM_NO_VALIDATOR
            if (check)
                continue;
#endif
            string message = "nothing";
            try
            {
                var module = new Module(bytes, check);
                if (!check)
                    new Instance(module, new Imports { MissingFunctionsTrap = true }, new Store()).WarmUp();
            }
            catch (WasmTrap e)
            {
                message = e.Message;
            }
            if (define == "WASM_NO_RELAXED_SIMD" && off.Contains(" WASM_NO_SIMD "))
                continue;
            bool out_ = off.Contains(" " + define + " ");
            Check(
                out_ ? message.Contains(" WASM_NO_") : !message.Contains(define + " "),
                (check ? "" : "not checked, ")
                    + "without "
                    + define
                    + ": "
                    + message
                    + ", "
                    + BitConverter.ToString(bytes, 8)
            );
        }
    }

    // ---- damage

    static void Damage(string[] a)
    {
        var random = new Random(int.Parse(a[1]));
        int count = int.Parse(a[2]),
            refused = 0,
            trapped = 0,
            returned = 0;
        bool check = a[a.Length - 1] != "-off";
        var modules = new List<byte[]>();
        for (int i = 3; i < a.Length; i++)
        {
            if (a[i] == "-off")
                continue;
            if (a[i].EndsWith(".wasm", StringComparison.Ordinal))
            {
                modules.Add(File.ReadAllBytes(a[i]));
                continue;
            }
            foreach (string line in File.ReadLines(a[i]))
                if (line[0] == 'M' || line[0] == 'G')
                    modules.Add(Convert.FromBase64String(line.Split('\t')[2]));
        }
        var limits = new Limits
        {
            Fuel = 100000,
            Bytes = 8 << 20,
            Registers = 1 << 14,
            Depth = 500,
        };
        long slowest = 0;
        for (int n = 0; n < count; n++)
        {
            byte[] b = Hurt((byte[])modules[random.Next(modules.Count)].Clone(), random);
            var w = Watch.StartNew();
            string step = "read";
            try
            {
                var module = new Module(b, check);
                step = "start";
                var instance = new Instance(module, new Imports { MissingFunctionsTrap = true }, new Store(limits));
                step = "call";
                foreach (string name in module.ExportNames)
                {
                    // The fuel of make.js.
                    if (instance.Export(name) is Global g && name == "g0" && g.TypeName == 'i')
                        try
                        {
                            g.Value = 300;
                        }
                        catch (InvalidOperationException) { }
                    if (!(instance.Export(name) is Function f))
                        continue;
                    string s = f.Signature;
                    int k = 0;
                    for (int i = 0; s[i] != ':'; i++)
                        k += s[i] == 'v' ? 2 : 1;
                    var arguments = new long[k];
                    for (int i = 0; i < k; i++)
                        arguments[i] = random.Next(4) == 0 ? random.Next() : random.Next(5);
                    // A reference that C# made up is the mistake of C#.
                    for (int i = 0; s[i] != ':'; i++)
                        if (s[i] == 'r' || s[i] == 'x' || s[i] == 'e' || s[i] == 'a')
                            Array.Clear(arguments, 0, k);
                    try
                    {
                        f.Call(arguments);
                        returned++;
                    }
                    catch (WasmTrap e)
                    {
                        trapped++;
                        Known(e, b, n, check);
                    }
                }
            }
            catch (WasmTrap e)
            {
                refused++;
                Known(e, b, n, check);
            }
            catch (Exception e)
            {
                Bad(step + ": " + e, b, n);
            }
            slowest = Math.Max(slowest, w.ElapsedMilliseconds);
            tests++;
            if (w.ElapsedMilliseconds > 2000)
                Bad(step + " took " + w.ElapsedMilliseconds + " ms", b, n);
        }
        Console.WriteLine(
            modules.Count
                + " modules, damaged "
                + count
                + " times"
                + (check ? "" : ", not checked")
                + ": "
                + refused
                + " refused, "
                + returned
                + " calls returned, "
                + trapped
                + " trapped; the slowest took "
                + slowest
                + " ms"
        );
    }

    // Without the validator a wrong module meets the checks of .NET in many places. With it only an access to the memory does.
    static void Known(WasmTrap e, byte[] b, int n, bool check)
    {
        if (check && e.Kind == TrapKind.Engine)
            Bad("a fault of the core: " + e.InnerException, b, n);
        if (
            e.InnerException == null
            || e.InnerException is IndexOutOfRangeException
            || e.InnerException is OutOfMemoryException
        )
            return;
        string at = e.InnerException.GetType().Name;
        if (Environment.GetEnvironmentVariable("SHOW") != null)
            Console.WriteLine(n + ": " + e.InnerException);
        kinds.TryGetValue(at, out int k);
        kinds[at] = k + 1;
        if (k == 0)
            Console.WriteLine("  first " + at + ": " + e.InnerException);
    }

    static readonly Dictionary<string, int> kinds = new Dictionary<string, int>();

    static void Bad(string what, byte[] b, int n)
    {
        if (wrong++ > 10)
            return;
        string file = Path.Combine(Path.GetTempPath(), "damage-" + n + ".wasm");
        File.WriteAllBytes(file, b);
        Console.WriteLine("WRONG " + n + " (" + file + ") " + what);
    }

    static byte[] Hurt(byte[] b, Random random)
    {
        for (int k = 1 + random.Next(random.Next(2) == 0 ? 1 : 6); k > 0; k--)
        {
            int at = 8 + random.Next(b.Length - 8);
            switch (random.Next(8))
            {
                case 0:
                    b[at] ^= (byte)(1 << random.Next(8));
                    break;
                case 1:
                    b[at] = (byte)random.Next(256);
                    break;
                case 2:
                    b[at]++;
                    break;
                case 3:
                    b[at] = 0xFF;
                    break;
                case 4:
                    b[at] = (byte)(random.Next(0xD3));
                    break;
                case 5:
                    b[at] = 0;
                    break;
                case 6:
                    if (random.Next(4) == 0)
                        Array.Resize(ref b, at + 1);
                    break;
                default:
                    {
                        int from = 8 + random.Next(b.Length - 8),
                            size = Math.Min(random.Next(12), b.Length - Math.Max(at, from));
                        Array.Copy(b, from, b, at, size);
                    }
                    break;
            }
        }
        return b;
    }
}
