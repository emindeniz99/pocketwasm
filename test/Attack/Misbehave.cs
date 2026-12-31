// Modules that misbehave, each with one promise of the core: a module ends in a WasmTrap within its limits, and reaches nothing but its memory and its imports.
// A test that fails today stands in known.txt with its cause.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using PocketWasm;
using static Build;

static class Misbehave
{
    static readonly byte[] none = null;
    const string WASI = "wasi_snapshot_preview1";

    // How it ends: "returned", the kind of the trap, or the name of an exception of .NET, which no module may cause.
    public static string End(Action f)
    {
        try
        {
            f();
            return "returned";
        }
        catch (WasmTrap e)
        {
            return e.Kind
                + (
                    e.InnerException == null || e.InnerException is IndexOutOfRangeException
                        ? ""
                        : " by " + e.InnerException.GetType().Name
                );
        }
        catch (Exception e)
        {
            return e.GetType().Name;
        }
    }

    public static Build One(byte[] locals, params object[] code)
    {
        return new Build().Type().Function(0, locals, code).Export("f", 0, 0);
    }

    public static Instance Make(byte[] b, Imports imports = null, Limits limits = null, bool check = true)
    {
        return new Instance(new Module(b, check), imports, new Store(limits));
    }

    public static void Part(string part, Tests t)
    {
        if (part == "hosts")
        {
            Hosts(t);
            NotChecked(t);
            Wasi_(t);
            Limits_(t);
            Middle(t);
#if !WASM_NO_SNAPSHOTS
            States(t);
#endif
            Many(t);
        }
        else if (part == "slow")
        {
            Slow(t);
            Names(t);
            TypesWithOneHash(t);
            Free(t);
        }
        else if (part == "steps")
            Steps(t);
        else
            Memory_(t);
    }

    // ---- functions of C#: what a module can make them do, and what they do to the core

    static void Hosts(Tests t)
    {
        var say = new Imports()
            .Add("game", "say", "ii:", c =>
            {
                c.Text(0);
                return 0;
            })
            .Add("game", "bytes", "ii:", c =>
            {
                c.Bytes(0);
                return 0;
            });
        // The example of README.md, and a module that has no memory.
        foreach (string name in new[] { "say", "bytes" })
            t.Same(
                "host-no-memory-" + name,
                End(() =>
                    Make(
                            new Build()
                                .Type("ii")
                                .Type()
                                .Add(2, "game", name, 0, 0)
                                .Function(1, none, 0x41, 0, 0x41, 1, 0x10, 0)
                                .Export("f", 0, 1)
                                .Bytes(),
                            say
                        )
                        .Call("f")
                ),
                "Trap"
            );
        // The module exports what it imports, so C# calls it without a caller.
        t.Same(
            "host-no-caller",
            End(() =>
                Make(new Build().Type("ii").Add(2, "game", "say", 0, 0).Add(5, 0, 1).Export("f", 0, 0).Bytes(), say)
                    .Call("f", 0, 1)
            ),
            "Trap"
        );
        t.Same(
            "host-text-outside",
            End(() =>
                Make(
                        new Build()
                            .Type("ii")
                            .Type()
                            .Add(2, "game", "say", 0, 0)
                            .Add(5, 0, 1)
                            .Function(1, none, 0x41, S(-1), 0x41, S(-1), 0x10, 0)
                            .Export("f", 0, 1)
                            .Bytes(),
                        say
                    )
                    .Call("f")
            ),
            "Trap"
        );

        // An exception of C# from any depth: the store works afterwards as before.
        HostFunction now = null;
        var imports = new Imports().Add("e", "h", "i:i", c => now(c));
        byte[] b = new Build()
            .Type("i", "i")
            .Add(2, "e", "h", 0, 0)
            .Add(5, 0, 1)
            .Function(
                0,
                none,
                0x20,
                0,
                0x45,
                0x04,
                I32,
                0x41,
                7,
                0x10,
                0,
                0x05,
                0x20,
                0,
                0x41,
                1,
                0x6B,
                0x10,
                1,
                0x41,
                1,
                0x6A,
                0x0B
            )
            .Export("f", 0, 1)
            .Bytes();
        var one = Make(b, imports, new Limits { Depth = 100, Fuel = 100000 });
        int wrong = 0;
        for (int i = 0; i < 1000; i++)
        {
            now = c =>
            {
                if (i % 3 == 0)
                    throw new InvalidOperationException();
                if (i % 3 == 1)
                {
                    End(() => one.Call("f", 1000));
                    throw new WasmTrap(TrapKind.Trap, "mine");
                }
                return End(() => one.Call("f", 1000)) == "Limit" ? 5 : 0;
            };
            string end = End(() => one.Call("f", 40));
            now = c => 1;
            if (one.Call("f", 90) != 91 || end != new[] { "InvalidOperationException", "Trap", "returned" }[i % 3])
                wrong++;
        }
        t.Same("host-throws-often", wrong + "", "0");

        // In the start function, from C#'s own exception.
        now = c => throw new FormatException();
        var start = new Build()
            .Type("i", "i")
            .Type()
            .Add(2, "e", "h", 0, 0)
            .Function(1, none, 0x41, 1, 0x10, 0, 0x1A)
            .Add(8, 1)
            .Bytes();
        t.Same("host-throws-in-start", End(() => Make(start, imports)), "FormatException");
#if !WASM_NO_EXCEPTIONS
        // A trap in C# is no exception that a module could catch.
        now = c => throw new WasmTrap(TrapKind.Trap, "mine");
        var catches = new Build()
            .Type("i", "i")
            .Type()
            .Add(2, "e", "h", 0, 0)
            .Function(1, none, 0x02, 0x40, 0x1F, 0x40, 1, 2, 0, 0x41, 1, 0x10, 0, 0x1A, 0x0B, 0x0B)
            .Export("f", 0, 1)
            .Bytes();
        t.Same("trap-is-not-caught", End(() => Make(catches, imports).Call("f")), "Trap");
#endif
        // Any number as a reference to a function.
        foreach (long bad in new long[] { -1, 999999, int.MinValue, 1L << 32 | 5 })
            t.Same(
                "host-gives-wrong-reference " + bad,
                End(() =>
                    Make(
                            new Build()
                                .Type("", "r")
                                .Type()
                                .Add(2, "e", "r", 0, 0)
                                .Add(4, Func, 0, 1)
                                .Function(1, none, 0x41, 0, 0x10, 0, 0x26, 0, 0x41, 0, 0x11, 1, 0)
                                .Export("f", 0, 1)
                                .Bytes(),
                            new Imports().Add("e", "r", ":r", c => bad)
                        )
                        .Call("f")
                ),
                "Trap"
            );
    }

    // Without the validator "a wrong module can disturb other modules of its store, though never C#" (Module.cs).
    static void NotChecked(Tests t)
    {
        t.Same(
            "not-checked-start-that-does-not-exist",
            End(() => Make(new Build().Type().Function(0, none).Add(8, 5).Bytes(), null, null, false)),
            "Engine"
        );
        t.Same(
            "not-checked-start-with-parameters",
            End(() => Make(new Build().Type("i").Function(0, none).Add(8, 0).Bytes(), null, null, false)),
            "Trap"
        );
    }

    // ---- WASI: a module declares the types of its imports itself

    static void Wasi_(Tests t)
    {
#if !WASM_NO_WASI
        string[] names =
        {
            "args_sizes_get",
            "args_get",
            "environ_sizes_get",
            "environ_get",
            "clock_res_get",
            "clock_time_get",
            "random_get",
            "sched_yield",
            "fd_write",
            "fd_read",
            "fd_close",
            "fd_prestat_get",
            "fd_prestat_dir_name",
            "fd_fdstat_get",
            "path_open",
            "proc_exit",
        };
        Func<byte[], Limits, Instance> make = (b, limits) =>
        {
            var m = new Module(b);
            return new Instance(
                m,
                new Wasi { Environment = new[] { "A=b" }, Read = most => new byte[Math.Min(most, 9)] }.AddTo(
                    new Imports(),
                    m
                ),
                new Store(limits)
            );
        };
        Func<string, bool> fine = end =>
            end == "returned" || end == "Trap" || end == "Limit" || end == "Exit" || end == "Unlinkable";
        string without = "",
            starts = "",
            exported = "",
            atEnd = "";
        foreach (string name in names)
        {
            // A list with one buffer cannot be read without a memory.
            string end = End(() =>
                make(
                        new Build()
                            .Type("iiii", "i")
                            .Type()
                            .Add(2, WASI, name, 0, 0)
                            .Function(1, none, 0x41, 1, 0x41, 0, 0x41, 1, 0x41, 0, 0x10, 0, 0x1A)
                            .Export("f", 0, 1)
                            .Bytes(),
                        null
                    )
                    .Call("f")
            );
            if (!fine(end))
                without += name + ":" + end + " ";
            end = End(() => make(new Build().Type().Add(2, WASI, name, 0, 0).Add(5, 0, 1).Add(8, 0).Bytes(), null));
            if (!fine(end))
                starts += name + ":" + end + " ";
            end = End(() =>
                make(
                        new Build().Type("iiii", "i").Add(2, WASI, name, 0, 0).Add(5, 0, 1).Export("f", 0, 0).Bytes(),
                        null
                    )
                    .Call("f", 1, 0, 1, 0)
            );
            if (!fine(end))
                exported += name + ":" + end + " ";
            // No parameters, where only few registers are left: a function that calls itself with n variables, and then the import.
            for (int registers = 8; registers < 40; registers++)
            {
                end = End(() =>
                    make(
                            new Build()
                                .Type()
                                .Add(2, WASI, name, 0, 0)
                                .Add(5, 0, 1)
                                .Function(0, none, 0x10, 0)
                                .Export("f", 0, 1)
                                .Function(0, Join(1, U(6), I32), 0x10, 0)
                                .Export("g", 0, 2)
                                .Bytes(),
                            new Limits { Registers = registers - 7 }
                        )
                        .Call("g")
                );
                if (!fine(end))
                {
                    atEnd += name + ":" + end + " ";
                    break;
                }
                end = End(() =>
                    make(
                            new Build()
                                .Type()
                                .Add(2, WASI, name, 0, 0)
                                .Add(5, 0, 1)
                                .Function(0, none, 0x10, 0)
                                .Export("f", 0, 1)
                                .Bytes(),
                            new Limits { Registers = registers - 7 }
                        )
                        .Call("f")
                );
                if (!fine(end))
                {
                    atEnd += name + ":" + end + " ";
                    break;
                }
            }
        }
        t.Same("wasi-no-memory", without, "");
        t.Same("wasi-as-start", starts, "");
        t.Same("wasi-no-caller", exported, "");
        t.Same("wasi-other-type-at-the-end-of-the-stack", atEnd, "");
#endif
    }

    // ---- limits

    static void Limits_(Tests t)
    {
        // "No limit" is a natural wish. A jump over long code adds to the fuel.
        byte[] jump = One(
                none,
                0x02,
                0x40,
                0x23,
                0,
                0x45,
                0x0D,
                0,
                Repeat(2000, 0x23, 0, 0x24, 0),
                0x0B,
                0x03,
                0x40,
                0x0B
            )
            .Add(6, I32, 1, 0x41, 0, 0x0B)
            .Bytes();
        foreach (long fuel in new[] { long.MaxValue / 2, long.MaxValue })
            t.Same(
                "fuel-" + (fuel == long.MaxValue ? "highest" : "half"),
                End(() =>
                {
                    var one = Make(jump, null, new Limits { Fuel = fuel });
                    one.Call("f");
                    one.Call("f");
                }),
                "returned"
            ); // The first call also pays for compiling.
        t.Same(
            "bytes-highest",
            End(() => Make(One(none).Add(5, 0, 1).Bytes(), null, new Limits { Bytes = long.MaxValue }).Call("f")),
            "returned"
        );
        foreach (int registers in new[] { 0, 1, 2, 3, 4 })
            t.Check(
                "registers-" + registers,
                "returned Limit".Contains(
                    End(() =>
                        Make(
                                new Build()
                                    .Type("ll", "ll")
                                    .Function(0, none, 0x20, 1, 0x20, 0)
                                    .Export("f", 0, 0)
                                    .Bytes(),
                                null,
                                new Limits { Registers = registers }
                            )
                            .Call("f", 1, 2)
                    )
                ),
                ""
            );
        // A table of at most 10 elements, and a wish for 2^27 more: the answer is -1. memory.grow gives it for nothing.
        var grows = Make(
            new Build()
                .Type("", "i")
                .Function(0, none, 0xD0, Func, 0x41, S(1 << 27), 0xFC, 15, 0)
                .Function(0, none, 0x41, S(1 << 27), 0x40, 0)
                .Add(4, Func, 1, 1, 10)
                .Add(5, 1, 1, 10)
                .Export("table", 0, 0)
                .Export("memory", 0, 1)
                .Bytes()
        );
        foreach (string f in new[] { "memory", "table" })
        {
            long r = grows.Call(f),
                cost = 10000000000 - grows.Store.Fuel;
            t.Check(
                "failed-grow-of-a-" + f + "-costs-little",
                r == -1 && cost < 1000,
                "gives " + r + " and costs " + cost + " steps"
            );
        }
        t.Same(
            "depth-0",
            End(() => Make(One(none, 0x10, 0).Bytes(), null, new Limits { Depth = 0 }).Call("f")),
            "Limit"
        );
    }

    // ---- time: nothing in the size of a small file may cost more than the budget of the core allows for all of it

    // How long this thread itself computed, where Linux says it: a busy machine does not change that. Else what the clock says.
    // For test/coverage.sh the core counts each of its places, and other tests run beside it, so there the clock says little. test/check.sh runs the same tests alone, with the limits as they stand here.
    public static readonly int Slower = Environment.GetEnvironmentVariable("COVERAGE") != null ? 5 : 1;

    public static long Milliseconds(Action f)
    {
        var w = Stopwatch.StartNew();
        long before = Computed();
        End(f);
        return before < 0 ? w.ElapsedMilliseconds : (Computed() - before) / 1000000;
    }

    static long Computed()
    {
        try
        {
            return long.Parse(System.IO.File.ReadAllText("/proc/thread-self/schedstat").Split(' ')[0]);
        }
        catch (System.IO.IOException)
        {
            return -1;
        }
    }

    static void Slow(Tests t)
    {
#if !WASM_NO_TAIL_CALLS
        // The validator counts the steps for long lists of types, and stops after 2^24 and 16 for each byte. Here are 2 * 10^9.
        foreach (int op in new[] { 0x0F, 0x12 })
            t.Same(
                "work that is not counted: " + (op == 0x0F ? "return" : "return_call"),
                End(() =>
                    new Module(
                        new Build()
                            .Type(U(0), Types(1000, I32))
                            .Function(0, none, 0x00, Repeat(2000000, op == 0x0F ? Join(0x01, op) : Join(op, 0)))
                            .Bytes()
                    )
                ),
                "Limit"
            );
#endif
        byte[] thousand = Types(1000, I32),
            nothing = U(0);
        var files = new List<(string, Func<byte[]>)>
        {
            ("empty blocks", () => One(none, Repeat(330000, 0x02, 0x40, 0x0B)).Bytes()),
            ("blocks with 1000 results", () =>
                new Build()
                    .Type()
                    .Type(nothing, thousand)
                    .Function(0, none, Repeat(250000, 0x02, 1, 0x00, 0x0B, 0x00))
                    .Export("f", 0, 0)
                    .Bytes()
            ),
            ("branches with 1000 values", () =>
                new Build()
                    .Type()
                    .Type(nothing, thousand)
                    .Function(
                        0,
                        none,
                        0x02,
                        1,
                        Repeat(1000, 0x41, 1),
                        Repeat(250000, 0x41, 0, 0x0D, 0),
                        0x0B,
                        Repeat(1000, 0x1A)
                    )
                    .Export("f", 0, 0)
                    .Bytes()
            ),
            ("calls with 1000 values", () =>
                new Build()
                    .Type()
                    .Type(thousand, thousand)
                    .Function(0, none, Repeat(1000, 0x41, 1), Repeat(500000, 0x10, 1), Repeat(1000, 0x1A))
                    .Function(1, none, Repeat(1, 0x00))
                    .Export("f", 0, 0)
                    .Bytes()
            ),
#if !WASM_NO_EXCEPTIONS
            ("1,000,000 catches of nothing", () =>
                One(none, 0x1F, 0x40, U(500000), Repeat(500000, 2, 0), 0x0B).Bytes()
            ),
#endif
        };
        long most = -1;
        string slowest = "";
        foreach (var (name, make) in files)
        {
            byte[] b = make();
            Module m = null;
            long read = Milliseconds(() => m = new Module(b)),
                runs = m == null
                    ? 0
                    : Milliseconds(() => new Instance(m, null, new Store(new Limits { Fuel = 50000000 })).Call("f"));
            t.Note("  1 MB of " + name + ": checked in " + read + " ms, called in " + runs + " ms");
            // 300 ms: .NET on this machine takes 90 at most, with the 2^24 steps that the validator may take beside 16 for each byte. With 2^28 it took 600.
            t.Check("slow: " + name, read < 300 * Slower && runs < 1500 * Slower, read + " ms, " + runs + " ms");
            if (read > most)
            {
                most = read;
                slowest = name;
            }
        }
        Slowest(t, "1 MB of " + slowest + " checked", most, 300);
    }

    // Printed also when all is right, so that a slow growth is seen.
    static void Slowest(Tests t, string what, long ms, long most)
    {
        t.Note("  slowest: " + what + ", " + ms + " ms of at most " + most);
    }

    // What the core does for a function of C#, without a step for it: a text of 4 MB is made anew for each call.
    static void Free(Tests t)
    {
        long before = 0,
            after = 0;
        Store store = null;
        var imports = new Imports().Add("game", "say", "ii:", c =>
        {
            before = store.Fuel;
            c.Text(0);
            after = store.Fuel;
            return 0;
        });
        store = new Store();
        var one = new Instance(
            new Module(
                new Build()
                    .Type("ii")
                    .Type()
                    .Add(2, "game", "say", 0, 0)
                    .Add(5, 0, 64)
                    .Function(1, none, 0x41, 0, 0x41, S(4 << 20), 0x10, 0)
                    .Export("f", 0, 1)
                    .Bytes()
            ),
            imports,
            store
        );
        long ms = Milliseconds(() => one.Call("f"));
        t.Check(
            "a text of 4 MB costs steps",
            before - after >= 1 << 18,
            "costs " + (before - after) + " steps and takes " + ms + " ms"
        );
    }

    // Names with the same hash code. .NET has another code for each process, Unity's class library has not.
    public static int OldHash(string s)
    {
        int a = 5381,
            b = 5381;
        for (int i = 0; i < s.Length; i += 2)
        {
            a = (a << 5) + a ^ s[i];
            if (i + 1 < s.Length)
                b = (b << 5) + b ^ s[i + 1];
        }
        return unchecked(a + b * 1566083941);
    }

    public static List<string> SameHash(int count, int state = 5381)
    {
        // Two letters that follow each other in the same half: after x comes (33 x ^ p) * 33 ^ q. Another p and q with the same result exist for each x, so each step doubles the number of names.
        var names = new List<string> { "" };
        while (names.Count < count)
        {
            var pairs = new Dictionary<int, string>();
            string one = null,
                two = null;
            for (char p = '!'; p < '~' && two == null; p++)
            for (char q = '!'; q < '~'; q++)
            {
                int h = unchecked(((state * 33) ^ p) * 33 ^ q);
                if (pairs.TryGetValue(h, out one) && one[0] != p)
                {
                    two = p + "-" + q + "-";
                    one = one[0] + "-" + one[1] + "-";
                    state = h;
                    break;
                }
                pairs[h] = "" + p + q;
            }
            var next = new List<string>();
            foreach (string n in names)
            {
                next.Add(n + one);
                next.Add(n + two);
            }
            names = next;
        }
        return names;
    }

    // The same for the parameters of a type, of which there are few kinds: rows of 24, where each second one is an i32, whose others lead to the same number. Found by chance, which 2^17 tries allow.
    static List<byte[]> SameTypes(int count, int state, byte other)
    {
#if !WASM_NO_FUNCTION_REFERENCES
        // Two letters for each parameter there, of which the first one differs: TypeList.Describe in References.cs. So all letters that differ are in one half, and no i32 is needed between.
        const int step = 1,
            more = 0x8000;
#else
        const int step = 2,
            more = 0;
#endif
        var random = new Random(1);
        byte[] kinds = { 0x7F, 0x7E, 0x7D, 0x7C, 0x70, 0x6F };
        var types = new List<byte[]> { new byte[0] };
        while (types.Count < count)
        {
            var seen = new Dictionary<int, byte[]>();
            byte[] one = null,
                two = null;
            while (two == null)
            {
                var row = new byte[24];
                int h = state;
                for (int i = 0; i < 24; i += step)
                {
                    row[i] = kinds[random.Next(kinds.Length)];
                    if (step == 2)
                        row[i + 1] = other;
                    h = unchecked(h * 33 ^ (row[i] | more));
                }
                if (seen.TryGetValue(h, out one))
                {
                    bool same = true;
                    for (int i = 0; i < 24; i++)
                        same &= one[i] == row[i];
                    if (!same)
                    {
                        two = row;
                        state = h;
                    }
                }
                else
                    seen[h] = row;
            }
            var next = new List<byte[]>();
            foreach (byte[] n in types)
            {
                next.Add(Join(n, one));
                next.Add(Join(n, two));
            }
            types = next;
        }
        return types;
    }

    static void TypesWithOneHash(Tests t)
    {
        const int count = 16000;
        List<byte[]> same = SameTypes(count, 5381, I32);
        var random = new Random(2);
        Func<Func<int, byte[]>, long> time = type =>
        {
            var b = One(none);
            for (int i = 0; i < count; i++)
            {
                byte[] p = type(i);
                b.Add(1, 0x60, U(p.Length), p, 0);
            }
            byte[] file = b.Bytes();
            long ms = 0;
            for (int i = 0; i < 2; i++)
                ms = Milliseconds(() => new Instance(new Module(file)));
            return ms;
        };
        long plain = time(i =>
            {
                byte[] p = (byte[])same[i].Clone();
                for (int k = 0; k < p.Length; k += 2)
                    p[k] = (byte)(0x7F - random.Next(4));
                return p;
            }),
            equal = time(i => same[i]);
        t.Check(
#if !WASM_NO_FUNCTION_REFERENCES
            "types with one hash code, in groups",
#else
            "types with one hash code",
#endif
            equal < 20 * plain + 200,
            count + " types with " + same[0].Length + " parameters take " + equal + " ms, others " + plain + " ms"
        );
    }

    static void Names(Tests t)
    {
        List<string> same = SameHash(20000);
        t.Note(
            "  names with the old hash code: "
                + same.Count
                + ", "
                + (OldHash(same[0]) == OldHash(same[same.Count - 1]) ? "equal" : "NOT EQUAL")
                + "; this library "
                + (
                    "abcd".GetHashCode() == OldHash("abcd")
                        ? "uses that code"
                        : "has another one: " + "abcd".GetHashCode()
                )
        );
        Func<Func<int, string>, long> time = name =>
        {
            var b = One(none);
            for (int i = 0; i < 20000; i++)
                b.Export(name(i), 0, 0);
            byte[] file = b.Bytes();
            long ms = 0;
            for (int i = 0; i < 2; i++)
                ms = Milliseconds(() => new Module(file));
            return ms;
        };
        string padding = new string('-', same[0].Length - 5);
        long plain = time(i => padding + (10000 + i)),
            equal = time(i => same[i]);
        t.Check(
            "exports with one hash code",
            equal < 20 * plain + 200,
            "20,000 names take " + equal + " ms, others " + plain + " ms"
        );
    }

    // ---- time for a step: Limits.cs says that ten billion steps are some dozens of seconds, so a step may take some 10 ns

    static void Steps(Tests t)
    {
        var codes = new List<(string, byte[])>
        {
            ("i32.add", Join(0x20, 0, 0x20, 1, 0x6A, 0x21, 0)),
            ("i32.div_s", Join(0x20, 0, 0x41, 7, 0x6D, 0x21, 0)),
            ("i64.rem_u", Join(0x20, 2, 0x20, 3, 0x82, 0x21, 2)),
            ("i64.ctz", Join(0x20, 2, 0x7A, 0x21, 2)),
            ("f64.nearest", Join(0x20, 4, 0x9E, 0x21, 4)),
            ("f64.sqrt", Join(0x20, 4, 0x9F, 0x21, 4)),
            ("f64.mul, tiny", Join(0x20, 5, 0x20, 4, 0xA2, 0x1A)),
            ("i64.trunc_sat_f64_u", Join(0x20, 4, 0xFC, 7, 0x21, 2)),
            ("i64.load, across words", Join(0x20, 1, 0x29, 0, 3, 0x21, 2)),
            ("i64.store, across words", Join(0x20, 1, 0x20, 2, 0x37, 0, 3)),
            ("i32.store8", Join(0x20, 1, 0x20, 0, 0x3A, 0, 3)),
            ("memory.size", Join(0x3F, 0, 0x1A)),
            ("memory.grow 0", Join(0x41, 0, 0x40, 0, 0x1A)),
            ("memory.copy 0", Join(0x41, 0, 0x41, 0, 0x41, 0, 0xFC, 10, 0, 0)),
            ("memory.fill 64", Join(0x41, 0, 0x41, 0, 0x41, S(64), 0xFC, 11, 0)),
            ("memory.fill 65536", Join(0x41, 0, 0x41, 0, 0x41, S(65536), 0xFC, 11, 0)),
            ("memory.copy 65535, odd", Join(0x41, 0, 0x41, 1, 0x41, S(65535), 0xFC, 10, 0, 0)),
            ("table.fill 1000", Join(0x41, 0, 0xD0, Func, 0x41, S(1000), 0xFC, 17, 0)),
            ("table.grow 0", Join(0xD0, Func, 0x41, 0, 0xFC, 15, 0, 0x1A)),
            ("table.set", Join(0x41, 0, 0xD0, Func, 0x26, 0)),
            ("elem.drop", Join(0xFC, 13, 0)),
            ("call", Join(0x10, 1)),
            ("call_indirect", Join(0x41, 1, 0x11, 0, 0)),
            ("call of C#", Join(0x10, 0)),
            ("call with 1000 arguments", Join(0x02, 0x40, 0x10, 2, 0x10, 3, 0x0B)),
            ("call with 1000 variables", Join(0x10, 4)),
#if !WASM_NO_EXCEPTIONS
            ("throw and catch", Join(0x02, 0x40, 0x1F, 0x40, 1, 2, 0, 0x08, 0, 0x0B, 0x0B)),
            ("throw and catch by reference", Join(0x02, Exn, 0x1F, 0x40, 1, 3, 0, 0x08, 0, 0x0B, 0x00, 0x0B, 0x1A)),
            ("throw 1000 values, from a call", Join(0x02, 0x40, 0x1F, 0x40, 1, 2, 0, 0x10, 2, 0x08, 1, 0x0B, 0x0B)),
#endif
#if !WASM_NO_WASI
            ("clock_time_get", Join(0x41, 0, 0x42, 0, 0x41, 0, 0x10, 5, 0x1A)),
            ("random_get 60", Join(0x41, 0, 0x41, 60, 0x10, 6, 0x1A)),
            ("fd_write, 20 empty buffers", Join(0x41, 1, 0x41, S(4096), 0x41, 20, 0x41, S(8192), 0x10, 7, 0x1A)),
            ("args_get", Join(0x41, S(9000), 0x41, S(9000), 0x10, 8, 0x1A)),
#endif
        };
#if !WASM_NO_SIMD
        for (int op = 0; op < 256; op++)
        {
            // A signature that fits every operation of a kind is found by trying: vectors, then with a number, then without a result.
            foreach (
                byte[] code in new[]
                {
                    Join(0x20, 6, 0x20, 7, 0xFD, U(op), 0x21, 6),
                    Join(0x20, 6, 0xFD, U(op), 0x21, 6),
                    Join(0x20, 6, 0x41, 3, 0xFD, U(op), 0x21, 6),
                    Join(0x20, 6, 0x20, 7, 0x20, 6, 0xFD, U(op), 0x21, 6),
                    Join(0x20, 6, 0xFD, U(op), 0x21, 0),
                    Join(0x20, 6, 0x20, 7, 0xFD, U(op), Repeat(16, 9), 0x21, 6),
                    Join(0x20, 1, 0xFD, U(op), 0, 1, 0x21, 6),
                    Join(0x20, 1, 0x20, 6, 0xFD, U(op), 0, 1),
                    Join(0x20, 1, 0x20, 6, 0xFD, U(op), 0, 1, 1),
                    Join(0x20, 1, 0x20, 6, 0xFD, U(op), 0, 1, 1, 0x21, 6),
                    Join(0x20, 6, 0xFD, U(op), 1, 0x21, 0),
                    Join(0x20, 6, 0xFD, U(op), 1, 0x21, 2),
                    Join(0x20, 6, 0x20, 0, 0xFD, U(op), 1, 0x21, 6),
                    Join(0x20, 6, 0x20, 2, 0xFD, U(op), 1, 0x21, 6),
                    Join(0x20, 6, 0x20, 4, 0xFD, U(op), 1, 0x21, 6),
                }
            )
                if (End(() => new Module(Loop(code, 50))) == "returned")
                {
                    codes.Add(("simd " + op, code));
                    break;
                }
        }
#endif
        var slow = new List<(double, string)>();
        foreach (var (name, code) in codes)
        {
            const long fuel = 300000;
            var m = new Module(Loop(code, 50));
            var imports = new Imports().Add("e", "h", ":", c => 0);
#if !WASM_NO_WASI
            new Wasi().AddTo(imports, m);
#endif
            var one = new Instance(m, imports, new Store(new Limits { Fuel = fuel, Bytes = 1 << 28 }));
            End(() => one.Call("f", 0)); // .NET compiles
            double best = double.MaxValue;
            for (int i = 0; i < 2; i++)
            {
                var w = Stopwatch.StartNew();
                string end = End(() => one.Call("f", 0));
                if (end != "Limit")
                {
                    t.Check("step ends: " + name, false, end);
                    break;
                }
                best = Math.Min(best, w.Elapsed.TotalMilliseconds * 1e6 / fuel);
            }
            slow.Add((best, name));
        }
        slow.Sort((x, y) => y.Item1.CompareTo(x.Item1));
        var worst = new StringBuilder();
        for (int i = 0; i < slow.Count; i++)
            if (i < 24)
                worst.Append(i % 6 == 0 ? "\n    " : "; ").Append(slow[i].Item2 + " " + slow[i].Item1.ToString("0.0"));
        t.Note(
            "  ns for a step, the slowest of "
                + slow.Count
                + " operations:"
                + worst
                + "\n    the middle one "
                + slow[slow.Count / 2].Item1.ToString("0.0")
        );
        // An operation that C# or the system does may take longer, but not without an end.
        foreach (var (ns, name) in slow)
            if (!name.StartsWith("simd"))
                t.Check("step: " + name, ns < 200 * Slower, ns.ToString("0.0") + " ns");
        foreach (var (ns, name) in slow)
            if (name.StartsWith("simd"))
            {
                t.Check(
                    "step: vectors",
                    ns < 50 * Slower,
                    name + " " + ns.ToString("0.0") + " ns, so ten billion steps are " + (int)(ns * 10) + " s"
                );
                break;
            }
    }

    // f: for ever this code, so often in each round. Variables: 0 and 1 of 32 bits, 2 and 3 of 64, 4 and 5 double, 6 and 7 vectors.
    static byte[] Loop(byte[] code, int often)
    {
        var b = new Build().Type("", "").Type("i", "");
        b.Add(1, 0x60, U(0), Types(1000, I64))
            .Add(1, 0x60, Types(1000, I64), U(0))
            .Type("ii", "i")
            .Type("ili", "i")
            .Type("iiii", "i");
        b.Add(2, "e", "h", 0, 0);
        int first = 1;
#if !WASM_NO_WASI
        // Numbers of functions: C# 0, then those of WASI, then our own. The code names our own as 1 to 4 and those of WASI as 5 to 8.
        first = 5;
        b.Add(2, WASI, "clock_time_get", 0, 5)
            .Add(2, WASI, "random_get", 0, 4)
            .Add(2, WASI, "fd_write", 0, 6)
            .Add(2, WASI, "args_get", 0, 4);
#endif
        byte[] mapped = (byte[])code.Clone();
        for (int i = 0; i + 1 < code.Length; i++)
            if (code[i] == 0x10 && code[i + 1] < 9 && code[i + 1] > 0 && (i == 0 || code[i - 1] != 0xFD) && first == 5)
            {
                mapped[i + 1] = (byte)(code[i + 1] < 5 ? code[i + 1] + 4 : code[i + 1] - 4);
                i++;
            }
        b.Function(0, none)
            .Function(2, none, Repeat(1000, 0x42, 1))
            .Function(3, none)
            .Function(0, Join(1, U(1000), I64));
        byte[] locals = Join(
            5,
            1,
            I32,
            2,
            I64,
            1,
            0x7C,
            1,
            0x7C,
#if !WASM_NO_SIMD
            2,
            0x7B
        );
#else
            2,
            0x7C
        );
#endif
        b.Function(
            1,
            locals,
            0x44,
            Repeat(1, 0, 0, 0, 0, 0, 0, 0xF8, 0x3F),
            0x21,
            4,
            0x44,
            Repeat(1, 1, 0, 0, 0, 0, 0, 0x08, 0),
            0x21,
            5,
            0x42,
            1,
            0x21,
            2,
            0x42,
            13,
            0x21,
            3,
            0x03,
            0x40,
            Repeat(often, mapped),
            0x0C,
            0,
            0x0B
        );
        b.Add(4, Func, 0, U(2000))
            .Add(5, 0, 1)
            .Add(9, 1, 0, 1, U(first))
            .Add(9, 0, 0x41, 1, 0x0B, 1, U(first))
            .Export("f", 0, first + 4);
#if !WASM_NO_EXCEPTIONS
        b.Add(13, 0, 0).Add(13, 0, 3);
#endif
        return b.Bytes();
    }

    // ---- memory: what the store counts against what is really kept

    public static long Kept(Func<object> make, out long counted)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        long before = GC.GetTotalMemory(true);
        object keep = make();
        long after = GC.GetTotalMemory(true) - before;
        counted = keep is Instance i ? i.Store.BytesUsed : 0;
        GC.KeepAlive(keep);
        return after;
    }

    static void Memory_(Tests t)
    {
        const long limit = 32 << 20;
        Action<string, Func<byte[]>, string> holds = (name, make, call) =>
        {
            byte[] b = make();
            string end = "";
            long kept = Kept(
                () =>
                {
                    Instance one = null;
                    end = End(() =>
                    {
                        one = Make(b, null, new Limits { Bytes = limit, Fuel = 400000000 });
                        if (call != null)
                            one.Call(call);
                    });
                    return one;
                },
                out long counted
            );
            t.Note(
                "  "
                    + name
                    + ", a file of "
                    + b.Length / 1024
                    + " KB: keeps "
                    + (kept >> 20)
                    + " MB, counts "
                    + (counted >> 20)
                    + " MB, limit "
                    + (limit >> 20)
                    + " MB: "
                    + end
            );
            t.Check("memory: " + name, kept < limit * 2 + b.Length * 40L, "keeps " + (kept >> 20) + " MB");
        };
#if !WASM_NO_EXCEPTIONS
        // Exceptions with 1000 values of 64 bits each, kept in a table.
        holds(
            "exceptions with 1000 values",
            () =>
                new Build()
                    .Type()
                    .Type(Types(1000, I64), U(0))
                    .Function(
                        0,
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
                        Repeat(1000, 0x42, 1),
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
                        S(20000),
                        0x48,
                        0x0D,
                        0,
                        0x0B
                    )
                    .Add(4, Exn, 0, U(60000))
                    .Add(13, 0, 1)
                    .Export("f", 0, 0)
                    .Bytes(),
            "f"
        );
        holds("catch clauses", () => One(none, 0x1F, 0x40, U(400000), Repeat(400000, 2, 0), 0x0B).Bytes(), "f");
#endif
        holds("deep blocks", () => One(none, Repeat(400000, 0x02, 0x40), Repeat(400000, 0x0B)).Bytes(), "f");
        holds(
            "a jump table",
            () => One(none, 0x02, I32, 0x41, 1, 0x41, 1, 0x0E, U(400000), Repeat(400001, 0), 0x0B, 0x1A).Bytes(),
            "f"
        );
        // Three instructions of 16 bytes for each byte of the file, and the limit is 32 MB.
        holds(
            "a jump table of 3 MB",
            () => One(none, 0x02, I32, 0x41, 1, 0x41, 1, 0x0E, U(3000000), Repeat(3000001, 0), 0x0B, 0x1A).Bytes(),
            "f"
        );
        holds(
            "functions",
            () =>
            {
                var b = new Build().Type();
                for (int i = 0; i < 200000; i++)
                    b.Function(0, none);
                return b.Export("f", 0, 0).Bytes();
            },
            "f"
        );
#if !WASM_NO_MEMORIES
        // 5000 memories with one byte each, and one is written in each. Then a million that are empty.
        holds(
            "memories of one byte",
            () =>
            {
                var code = new List<byte[]>();
                for (int i = 0; i < 5000; i++)
                    code.Add(Join(0x41, 0, 0x41, 1, 0x3A, 0x40, U(i), 0));
                var b = One(none, code.ToArray());
                for (int i = 0; i < 5000; i++)
                    b.Add(5, 8, 1, 0);
                return b.Bytes();
            },
            "f"
        );
        holds(
            "memories of nothing",
            () =>
            {
                var b = One(none);
                for (int i = 0; i < 1000000; i++)
                    b.Add(5, 0, 0);
                return b.Bytes();
            },
            "f"
        );
#endif
        holds(
            "globals",
            () =>
            {
                var b = One(none);
                for (int i = 0; i < 200000; i++)
                    b.Add(6, I32, 0, 0x41, 0, 0x0B);
                return b.Bytes();
            },
            "f"
        );
    }

    // ---- a trap in the middle of an operation on a range changes nothing

    static void Middle(Tests t)
    {
        byte[] b = new Build()
            .Type("iii")
            .Type("ii")
            .Add(5, 0, 1)
            .Add(4, Func, 0, 10)
            .Add(4, Func, 0, 10)
            .Add(9, 1, 0, 3, 0, 1, 2)
            .Add(12, 1)
            .Add(11, 1, U(200), Repeat(200, 0x55))
            .Function(0, none, 0x20, 0, 0x20, 1, 0x20, 2, 0xFC, 8, 0, 0)
            .Export("init", 0, 0)
            .Function(0, none, 0x20, 0, 0x20, 1, 0x20, 2, 0xFC, 10, 0, 0)
            .Export("copy", 0, 1)
            .Function(0, none, 0x20, 0, 0x20, 1, 0x20, 2, 0xFC, 11, 0)
            .Export("fill", 0, 2)
            .Function(0, none, 0x20, 0, 0x20, 1, 0x20, 2, 0xFC, 12, 0, 0)
            .Export("tinit", 0, 3)
            .Function(0, none, 0x20, 0, 0x20, 1, 0x20, 2, 0xFC, 14, 1, 0)
            .Export("tcopy", 0, 4)
            .Function(0, none, 0x20, 0, 0xD2, 0, 0x20, 2, 0xFC, 17, 0)
            .Export("tfill", 0, 5)
            .Function(1, none, 0x20, 0, 0x20, 1, 0xAC, 0x37, 0, 0)
            .Export("s64", 0, 6)
            .Function(1, none, 0x20, 0, 0x20, 1, 0x36, 0, 0)
            .Export("s32", 0, 7)
            .Function(1, none, 0x20, 0, 0x20, 1, 0x3B, 0, 0)
            .Export("s16", 0, 8)
#if !WASM_NO_SIMD
            .Function(1, none, 0x20, 0, 0x20, 1, 0xFD, 17, 0xFD, 11, 0, 0)
            .Export("s128", 0, 9)
            .Function(1, none, 0x20, 0, 0x20, 1, 0xFD, 17, 0xFD, 91, 0, 0, 1)
            .Export("lane", 0, 10)
#endif
            .Export("m", 2, 0)
            .Export("t", 1, 0)
            .Export("u", 1, 1)
            .Bytes();
        var one = Make(b);
        for (int i = 0; i < 65536; i++)
            one.Memory[i] = (byte)(i * 7 + 3);
        one.Call("tinit", 2, 0, 3);
        Func<string> state = () =>
        {
            int h = 0;
            foreach (byte x in one.Memory.Read(0, (int)one.Memory.Size))
                h = unchecked(h * 31 + x);
            var s = new StringBuilder(h + " ");
            foreach (string n in new[] { "t", "u" })
            {
                var x = (Table)one.Export(n);
                for (int i = 0; i < x.Length; i++)
                    s.Append(x[i] == null ? "-" : "f");
            }
            return s.ToString();
        };
        string before = state(),
            bad = "";
        uint[] edges =
        {
            0,
            1,
            9,
            10,
            11,
            100,
            65500,
            65529,
            65533,
            65535,
            65536,
            65537,
            0x7FFFFFFF,
            0x80000000,
            0xFFFF0000,
            0xFFFFFFF0,
            0xFFFFFFFF,
        };
        int traps = 0;
        foreach (string f in new[] { "init", "copy", "fill", "tinit", "tcopy", "tfill" })
        foreach (uint x in edges)
        foreach (uint y in edges)
        foreach (uint z in edges)
        {
            long to = f[0] == 't' ? 10 : 65536,
                from = f == "init" ? 200
                : f == "tinit" ? 3
                : to;
            if (x + (long)z <= to && (f.EndsWith("fill") || y + (long)z <= from))
                continue;
            traps++;
            string end = End(() => one.Call(f, (int)x, (int)y, (int)z));
            if (end != "Trap")
                bad += f + " " + x + " " + y + " " + z + ": " + end + "; ";
        }
        foreach (var (f, size) in new[] { ("s64", 8), ("s32", 4), ("s16", 2), ("s128", 16), ("lane", 8) })
            if (one.Export(f) != null)
                for (int at = 65536 - size + 1; at < 65540; at++)
                {
                    traps++;
                    string end = End(() => one.Call(f, at, -1));
                    if (end != "Trap")
                        bad += f + " " + at + ": " + end + "; ";
                }
        t.Same("middle-ends", bad.Length > 200 ? bad.Substring(0, 200) : bad, "");
        t.Same("middle-changes-nothing", state(), before);
        t.Note("  " + traps + " operations on ranges that do not fit");
    }

    // ---- snapshots: damaged ones, of another module, and with every value at the places of the counts

#if !WASM_NO_SNAPSHOTS
    static void States(Tests t)
    {
        byte[] b = new Build()
            .Type("i", "i")
            .Type("")
            .Add(2, "e", "h", 0, 0)
            .Add(4, Func, 1, 3, 9)
            .Add(4, Build.Extern, 0, 2)
            .Add(5, 1, 1, 4)
            .Add(6, I32, 1, 0x41, 1, 0x0B)
            .Add(6, I32, 0, 0x41, 9, 0x0B)
            .Add(6, Func, 1, 0xD2, 1, 0x0B)
            .Add(6, 0x7C, 1, 0x44, Repeat(8, 1), 0x0B)
            .Add(9, 0, 0x41, 0, 0x0B, 2, 0, 1)
            .Add(9, 1, 0, 1, 1)
            .Add(12, 1)
            .Add(11, 1, 4, 1, 2, 3, 4)
            .Function(0, none, 0x20, 0, 0x20, 0, 0x11, 0, 0)
            .Export("f", 0, 1)
            .Export("m", 2, 0)
            .Export("t", 1, 0)
            .Function(1, none, 0x41, 0, 0x41, 0, 0x41, 4, 0xFC, 8, 0, 0, 0x41, 0, 0x41, 0, 0x41, 1, 0xFC, 12, 1, 0)
            .Export("g", 0, 2)
            .Bytes();
        var module = new Module(b);
        var imports = new Imports().Add("e", "h", "i:i", c => c.Int(0) + 1);
        var first = new Instance(module, imports);
        first.Memory[100] = 1;
        first.Memory[60000] = 2;
        byte[] state = first.Save();
        int[] values =
        {
            0,
            1,
            2,
            3,
            4,
            9,
            10,
            -1,
            -2,
            int.MaxValue,
            int.MinValue,
            16383,
            16384,
            16385,
            32768,
            65536,
            0x40000000,
            0x7FFFC000,
            unchecked((int)0xFFFFC000),
        };
        string bad = "";
        int works = 0,
            refused = 0;
        for (int at = 0; at + 4 <= state.Length; at++)
            foreach (int x in values)
            {
                byte[] changed = (byte[])state.Clone();
                BitConverter.GetBytes(x).CopyTo(changed, at);
                Instance one = null;
                var w = Stopwatch.StartNew();
                string end = End(() =>
                    one = Instance.FromState(
                        changed,
                        module,
                        imports,
                        new Store(new Limits { Bytes = 8 << 20, Fuel = 100000 })
                    )
                );
                if (end == "returned")
                {
                    works++;
                    for (int i = -1; i < 11; i++)
                    {
                        string e = End(() => one.Call("f", i));
                        if (e != "returned" && e != "Trap" && e != "Limit")
                            end = e;
                    }
                    string g = End(() => one.Call("g"));
                    if (g != "returned" && g != "Trap")
                        end = g;
                    string s = End(() => one.Save());
                    if (s != "returned")
                        end = "save " + s;
                    if (one.Store.BytesUsed > 8 << 20 || one.Memory.Pages > 4 || ((Table)one.Export("t")).Length > 9)
                        end = "more than the module allows";
                }
                else
                    refused++;
                if (
                    end != "returned" && end != "Malformed" && end != "Limit" && end != "Trap"
                    || w.ElapsedMilliseconds > 500
                )
                    bad += at + "=" + x + ": " + end + " " + w.ElapsedMilliseconds + " ms; ";
            }
        t.Same("state-damaged", bad.Length > 200 ? bad.Substring(0, 200) : bad, "");
        t.Note("  " + works + " damaged states work, " + refused + " are refused");
        // Of a module that differs in one byte.
        byte[] near = (byte[])b.Clone();
        near[near.Length - 2] ^= 1;
        string of = End(() => Instance.FromState(state, new Module(near, false), imports, null));
        t.Check("state-of-another-module", of == "Malformed", of);
        t.Same("state-null", End(() => Instance.FromState(new byte[0], module, imports, null)), "Malformed");
        // A state must not change what the module has declared constant: other code relies on it.
        int index = -1;
        for (int i = 12; i + 8 < state.Length; i += 8)
            if (state[i] == 9 && state[i + 1] == 0)
            {
                index = i;
                break;
            }
        // Going on in a store that others use leaves them alone.
        var store = new Store();
        var neighbour = new Instance(module, imports, store);
        neighbour.Memory[5] = 77;
        var second = Instance.FromState(state, module, imports, store);
        second.Memory[5] = 1;
        second.Call("g");
        t.Same(
            "state-beside-others",
            neighbour.Memory[5] + " " + End(() => neighbour.Call("f", 1)) + " " + index,
            "77 Limit 20"
        );
    }
#endif

    // ---- many instances in one store

    static void Many(Tests t)
    {
        var store = new Store(new Limits { Bytes = 64 << 20 });
        byte[] b = new Build()
            .Type("i", "i")
            .Add(2, "a", "f", 0, 0)
            .Add(2, "a", "t", 1, Func, 0, 1)
            .Add(5, 0, 1)
            .Add(6, I32, 1, 0x41, 0, 0x0B)
            .Function(
                0,
                none,
                0x23,
                0,
                0x20,
                0,
                0x6A,
                0x24,
                0,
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
                0,
                0x05,
                0x23,
                0,
                0x0B
            )
            .Export("f", 0, 1)
            .Export("t", 1, 0)
            .Bytes();
        var module = new Module(b);
        var last = new Instance(
            new Module(
                new Build()
                    .Type("i", "i")
                    .Function(0, none, 0x20, 0)
                    .Add(4, Func, 0, 1)
                    .Export("f", 0, 0)
                    .Export("t", 1, 0)
                    .Bytes()
            ),
            null,
            store
        );
        int made = 0;
        string sums = "";
        string end = End(() =>
        {
            for (; ; made++)
            {
                last = new Instance(module, new Imports().Add("a", last), store);
                if (made % 300 == 299)
                    sums += last.Call("f", 500) + " ";
            }
        });
        t.Check("many-instances", end == "Limit" && made > 900 && made < 1024, end + " after " + made);
        t.Same("many-instances-work", sums, "200 300 300 ");
        // One that fails to start takes no place for good? What was made lives as long as the store: the limit still holds.
        var bad = new Module(new Build().Type().Function(0, none, 0x00).Add(8, 0).Add(5, 0, 16).Bytes());
        var small = new Store(new Limits { Bytes = 32 << 20 });
        int tries = 0;
        string e = "";
        while (tries < 1000 && (e = End(() => new Instance(bad, null, small))) == "Trap")
            tries++;
        t.Check("many-failed-starts", e == "Limit" && tries >= 30 && tries <= 32, e + " after " + tries);
    }
}
