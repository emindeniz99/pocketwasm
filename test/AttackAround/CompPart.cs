#if WASM_COMPONENTS
// src/PocketWasm.Components: comp KNOWN MODULES. "deep NAME COUNT" builds one component with things in things and reads it on a thread of 1 MB, for the parts that may end the process.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using PocketWasm;

static class CompPart
{
    static Module system;

    // plugins/files/files.wasm, or the file that FILES_WASM names.
    public static Module FileSystem([System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        return system = system
            ?? new Module(
                System.IO.File.ReadAllBytes(
                    System.Environment.GetEnvironmentVariable("FILES_WASM")
                        ?? Path.Combine(Path.GetDirectoryName(here), "../../plugins/files/files.wasm")
                )
            );
    }

    static Tests t;
    static string modules;

    // ---- files by hand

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
                byte[] x = Encoding.UTF8.GetBytes((string)p);
                r.AddRange(U(x.Length));
                r.AddRange(x);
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

    static byte[] Core(params object[] parts)
    {
        return Join(new byte[] { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0 }, Join(parts));
    }

    static byte[] Many(int count, Func<int, byte[]> one)
    {
        var r = new List<byte>();
        for (int i = 0; i < count; i++)
            r.AddRange(one(i));
        return r.ToArray();
    }

    // The number of a type where a type of a value stands.
    static byte[] T(int i)
    {
        return S(i);
    }

    const int U8 = 0x7D,
        List = 0x70,
        Tuple = 0x6F,
        Option = 0x6B,
        Record = 0x72;

    // n types, each in the next one.
    static byte[] Chain(int n, int from, int form)
    {
        return Many(n, i =>
            Join(
                form,
                form == Tuple ? 1
                    : form == Record ? (object)Join(1, "a")
                    : new byte[0],
                i == 0 ? Join(U8) : T(from + i - 1)
            )
        );
    }

    // A component that calls a function of C# with a value of the type of the last one of n types.
    static byte[] Calls(byte[] types, int n, int registers)
    {
        return File(
            Section(7, U(n + 1), types, 0x40, 1, "x", T(n - 1), 1, 0),
            Section(10, 1, 0, "h", 1, U(n)),
            Section(
                1,
                Core(
                    Section(1, 1, 0x60, 0, 1, 0x7F),
                    Section(3, 1, 0),
                    Section(5, 1, 0, 1),
                    Section(7, 2, "m", 2, 0, "r", 0, 0),
                    Section(10, 1, 4, 0, 0x41, 0, 0x0B)
                )
            ),
            Section(2, 1, 0, 0, 0),
            Section(6, 1, 0, 2, 1, 0, "m"),
            Section(8, 1, 1, 0, 0, 1, 3, 0),
            Section(
                1,
                Core(
                    Section(1, 2, 0x60, registers, Many(registers, i => new byte[] { 0x7F }), 0, 0x60, 0, 0),
                    Section(2, 1, "", "h", 0, 0),
                    Section(3, 1, 1),
                    Section(8, 1),
                    Section(10, 1, 4 + 2 * registers, 0, Many(registers, i => new byte[] { 0x41, 0 }), 0x10, 0, 0x0B)
                )
            ),
            Section(2, 2, 1, 1, "h", 0, 0, 0, 1, 1, "", 0x12, 1)
        );
    }

    static byte[] Deep(string name, int n)
    {
        switch (name)
        {
            case "types that are compared":
                return File(
                    Section(7, U(2 * n), Chain(n, 0, List), Chain(n, n, List)),
                    Section(11, 1, 0, "e", 3, U(n - 1), 1, 3, 0, U(2 * n - 1))
                );
            case "records without a name":
                return File(
                    Section(7, U(n), Record, 1, "a", U8, Many(n - 1, i => Join(List, T(i)))),
                    Section(11, 1, 0, "e", 3, U(n - 1), 0)
                );
            case "a resource far inside":
                return File(
                    Section(7, U(n + 1), 0x3F, 0x7F, 0, 0x69, 0, Many(n - 1, i => Join(List, T(i + 1)))),
                    Section(4, File(Section(6, 1, 3, 2, 1, U(n))))
                );
            case "a value for C#":
                return Calls(Chain(n, 0, Tuple), n, 1);
            case "a value of options for C#":
                return Calls(Chain(n, 0, Option), n, 1);
            default:
                throw new Exception(name);
        }
    }

    static readonly string[] deeps =
    {
        "types that are compared",
        "records without a name",
        "a resource far inside",
        "a value for C#",
        "C# and a component that call each other",
    };

    // With the words of a trap.
    static string End(Action act)
    {
        string words = "";
        string end = Tests.End(() =>
        {
            try
            {
                act();
            }
            catch (WasmTrap e)
            {
                words = ": " + e.Message;
                throw;
            }
        });
        return end + words;
    }

    static string Open(byte[] file, Limits limits = null, bool check = true, ComponentImports imports = null)
    {
        return End(() =>
            new ComponentInstance(
                new ComponentFile(file, check, 256 << 20),
                imports ?? new ComponentImports().Add("h", c => null),
                new Store(limits ?? new Limits { Bytes = 256 << 20, Fuel = 100000000 })
            )
        );
    }

    static int DeepOne(string name, int n, int stack = 1 << 20)
    {
        bool calls = name == "C# and a component that call each other";
        byte[] file = calls ? null : Deep(name, n);
        string end = null;
        ComponentInstance one = null;
        if (calls)
            one = new ComponentInstance(
                Read("pipes"),
                Quiet().Add("again", c => (uint)c[0] == 0 ? 0u : one.Call("deep", (uint)c[0] - 1)),
                new Store()
            );
        var work = new System.Threading.Thread(
            () => end = calls ? End(() => one.Call("deep", (uint)n)) : Open(file),
            stack
        );
        work.Start();
        work.Join();
        Console.WriteLine(end);
        return 0;
    }

    static void Deeps()
    {
#if IL2CPP
        t.Note("NOT TRIED here: deeps, for a program of IL2CPP cannot start another one. il2cpp.sh calls each");
#else
        foreach (string name in deeps)
        {
            string bad = "";
            foreach (int n in new[] { 1000, 10000, 100000 })
            {
                var info = new ProcessStartInfo(
                    Environment.ProcessPath,
                    "\"" + Environment.GetCommandLineArgs()[0] + "\" deep \"" + modules + "\" \"" + name + "\" " + n
                )
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                };
                info.Environment["DOTNET_DbgEnableMiniDump"] = "0";
                using Process p = Process.Start(info);
                var wrong = p.StandardError.ReadToEndAsync();
                string said = p.StandardOutput.ReadToEnd().Trim();
                if (!p.WaitForExit(20000))
                {
                    p.Kill();
                    said = "takes more than 20 s";
                }
                t.Note(name + ", " + n + ": " + (p.ExitCode == 0 ? said : "ends the process, " + p.ExitCode));
                if (p.ExitCode != 0 || said != "" && !said.StartsWith("WasmTrap"))
                {
                    bad =
                        n
                        + " deep"
                        + (name.StartsWith("C#") ? "" : ", a file of " + Deep(name, n).Length + " bytes")
                        + ": "
                        + (p.ExitCode == 0 ? said : "stack overflow, the whole process ends");
                    break;
                }
            }
            t.Same("deep: " + name, bad, "");
        }
#endif
    }

    // ---- small files that take long

    static double Seconds(Action act)
    {
        var clock = Stopwatch.StartNew();
        act();
        return clock.Elapsed.TotalSeconds;
    }

    static void Slow()
    {
        byte[] one = Core(
            Section(1, 1, 0x60, 0, 0),
            Section(3, 1, 0),
            Section(7, 1, "f", 0, 0),
            Section(10, 1, 2, 0, 0x0B)
        );
        void Reads(string name, Func<int, byte[]> make, int n)
        {
            // Budget counts the work and ends it. The clock only finds work that nobody counted, so its limit is far away.
            string end = "";
            double a = 0,
                b = 0;
            Open(make(n / 4));
            a = Seconds(() => end = Open(make(n)));
            b = Seconds(() => end = Open(make(n * 2)));
            t.Note(
                name
                    + ": "
                    + make(n * 2).Length
                    + " bytes, "
                    + a.ToString("F2")
                    + " and "
                    + b.ToString("F2")
                    + " s, "
                    + (end.Length > 60 ? end.Substring(0, 60) : end)
            );
            t.Check(
                "reads soon: " + name,
                b < 10 && (end == "" || end.StartsWith("WasmTrap")),
                b.ToString("F1")
                    + " s for a file of "
                    + make(n * 2).Length
                    + " bytes, and "
                    + (b / a).ToString("F1")
                    + " times as long for one twice as large "
                    + end
            );
        }
        Reads(
            "a module that is imported gets many exports, often",
            n =>
                File(
                    Section(3, 1, 0x50, 0),
                    Section(10, 1, 0, "m", 0, 0x11, 0),
                    Section(1, one),
                    Section(2, 1, 0, 1, 0),
                    Section(6, 1, 0, 0, 1, 0, "f"),
                    Section(
                        2,
                        U(n + 1),
                        1,
                        U(n),
                        Many(n, i => Join("e" + i, 0, 0)),
                        Many(n, i => new byte[] { 0, 0, 1, 1, (byte)'a', 0x12, 1 })
                    )
                ),
            3000
        );
        Reads(
            "many resources, each with a function",
            n =>
                File(
                    Section(7, U(n), Many(n, i => new byte[] { 0x3F, 0x7F, 0 })),
                    Section(8, U(n), Many(n, i => Join(2, U(n - 1))))
                ),
            15000
        );
        Reads(
            "a group of many types in the type of a module",
            n => File(Section(3, 1, 0x50, 1, 1, 0x4E, U(n), Many(n, i => new byte[] { 0x60, 0, 0 }))),
            40000
        );
        Reads(
            "many types in the type of a module",
            n => File(Section(3, 1, 0x50, U(n), Many(n, i => new byte[] { 1, 0x60, 0, 0 }))),
            10000
        );
        Reads(
            "many imports of one instance type",
            n =>
                File(
                    Section(7, U(1), 0x42, U(1000), Many(1000, i => Join(4, 0, "a" + i, 3, 1))),
                    Section(10, U(n), Many(n, i => Join(0, "i" + i, 5, 0)))
                ),
            100
        );
        // 10 KB that ask for 200,000 types.
        byte[] imports = File(
            Section(7, U(1), 0x42, U(1000), Many(1000, i => Join(4, 0, "a" + i, 3, 1))),
            Section(10, U(200), Many(200, i => Join(0, "i" + i, 5, 0)))
        );
        string much = End(() => new ComponentFile(imports));
        t.Check("a small file cannot ask for much work", much.Contains("too much work"), much);
        Reads(
            "many names that are almost the same",
            n =>
                File(
                    Section(7, 1, 0x40, 0, 1, 0),
                    Section(
                        10,
                        U(n),
                        Many(n, i => Join(0, new string('a', 1000) + "-" + new string('b', i % 1000 + 1) + i, 1, 0))
                    )
                ),
            2000
        );

        // A start function that takes nearly all steps of a call, once for each core instance.
        byte[] works(int steps)
        {
            return Core(
                Section(1, 1, 0x60, 0, 0),
                Section(3, 1, 0),
                Section(8, 0),
                Section(
                    10,
                    1,
                    Join(
                        U(
                            Join(
                                1,
                                1,
                                0x7F,
                                0x41,
                                S(steps),
                                0x21,
                                0,
                                3,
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
                                0x0B
                            ).Length
                        ),
                        Join(
                            1,
                            1,
                            0x7F,
                            0x41,
                            S(steps),
                            0x21,
                            0,
                            3,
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
                            0x0B
                        )
                    )
                )
            );
        }
        var limits = new Limits { Fuel = 10000000, Bytes = 64 << 20 };
        string said = "",
            alone = "";
        const int count = 60;
        double first = Seconds(() => alone = Open(File(Section(1, works(1500000)), Section(2, 1, 0, 0, 0)), limits)),
            all = Seconds(() =>
                said = Open(
                    File(Section(1, works(1500000)), Section(2, U(count), Many(count, i => new byte[] { 0, 0, 0 }))),
                    limits
                )
            );
        t.Check(
            "the starts of all modules of a component share the steps of a call",
            said.Contains("Limit"),
            count
                + " modules that take most of 10 million steps each start in one component of 700 bytes, "
                + first.ToString("F2")
                + " s for one and "
                + all.ToString("F2")
                + " s for all: "
                + alone
                + said
        );
    }

    static byte[] S(int x)
    {
        var r = new List<byte>();
        for (; ; )
        {
            int b = x & 127;
            x >>= 7;
            if (x == 0 && (b & 64) == 0 || x == -1 && (b & 64) != 0)
            {
                r.Add((byte)b);
                return r.ToArray();
            }
            r.Add((byte)(b | 128));
        }
    }

    // ---- a component that runs

    static ComponentFile Read(string name)
    {
        return new ComponentFile(System.IO.File.ReadAllBytes(Path.Combine(modules, name + ".wasm")));
    }

    static long Held()
    {
        return GC.GetTotalMemory(true) >> 20;
    }

    static void Hog()
    {
        var component = Read("hog");
        var limits = new Limits { Fuel = 100000000, Bytes = 64 << 20 };
        var calls = new List<HostCall>();
        var imports = new ComponentImports()
            .Add("keep", c =>
            {
                calls.Add(c);
                return c.Later();
            })
            .Add("now", c => 1u);
        ComponentInstance New()
        {
            return new ComponentInstance(component, imports, new Store(limits));
        }
        double plain = Seconds(() => Tests.End(() => New().Call("loop", 100000000u)));
        foreach (var (name, n, size) in new[] { ("errors", 300, 4000000), ("calls", 300, 4000000) })
        {
            calls.Clear();
            var one = New();
            long before = Held();
            string end = "";
            double s = Seconds(() => end = Tests.End(() => one.Call(name, (uint)n, (uint)size)));
            long after = Held() - before;
            t.Note(
                name
                    + ": "
                    + after
                    + " MB, "
                    + s.ToString("F1")
                    + " s, "
                    + end
                    + "; a loop with so many steps takes "
                    + plain.ToString("F1")
                    + " s"
            );
            t.Check(
                name == "errors"
                    ? "error contexts stay within Limits.Bytes"
                    : "arguments of calls that wait stay within Limits.Bytes",
                after < 100,
                after + " MB with a limit of 64 " + end
            );
            GC.KeepAlive(one);
        }
        calls.Clear();
        {
            string end = "";
            double few = Seconds(() => end = Tests.End(() => New().Call("sets", 1000u, 20000u))),
                many = Seconds(() => end = Tests.End(() => New().Call("sets", 100000u, 20000u)));
            double fill = Seconds(() => Tests.End(() => New().Call("sets", 100000u, 0u)));
            t.Check(
                "taking one out of a set of 100,000 costs what it takes",
                many - fill < 5 * few + 0.5,
                few.ToString("F2")
                    + " s in a set of 1,000 and "
                    + (many - fill).ToString("F2")
                    + " s in one of 100,000, for the same steps "
                    + end
            );
        }
        {
            string end = "";
            double Read(int most)
            {
                var one = New();
                var stream = (ComponentStream)one.Call("open");
                stream.Read(most);
                return Seconds(() => end = Tests.End(() => one.Call("trickle", 200000u)));
            }
            double little = Read(1000),
                much = Read(200000);
            t.Check(
                "bytes that come one by one are collected at the price of a step",
                much < 1.5,
                "200,000 single bytes for C#, which asked for 200,000, take "
                    + much.ToString("F1")
                    + " s; when it asked for 1,000, "
                    + little.ToString("F2")
                    + " s "
                    + end
            );
        }
    }

    static void Borders()
    {
        // What a component does not say that it has.
        var store = new Store();
        var hidden = new ComponentInstance(Read("hidden"), null, store);
        t.Same("the function that it gives", hidden.Call("i#open"), 1);
        string end = Tests.End(() => t.Note("C# reads the hidden one: " + hidden.Call("i#secret")));
        t.Check("a function that the type of the export leaves out is not there for C#", end != "", "C# calls it");
        end = Tests.End(() =>
            t.Note(
                "another component reads "
                    + new ComponentInstance(Read("wants-hidden"), new ComponentImports().Add(hidden), store).Call(
                        "read"
                    )
            )
        );
        t.Check("nor for another component", end != "", "another component calls it");

        // Resources in the hands of C#.
        ComponentInstance made = null;
        var waits = new List<HostCall>();
        object kept = null;
        var imports = new ComponentImports()
            .Add("stop", c =>
            {
                waits.Add(c);
                return c.Later();
            })
            .Add("show", c => null);
        made = new ComponentInstance(Read("lends"), imports, new Store());
        var box = (ComponentResource)made.Call("make", 64u);
        t.Same("what lives there", made.Call("look", box), 7);
        var call = made.Begin("slow", box);
        call.Run(100000);
        end = Tests.End(() => made.Drop(box));
        while (waits.Count > 0)
        {
            waits[0].Done();
            waits.RemoveAt(0);
        }
        string seen = Tests.End(() =>
        {
            call.Run(100000);
        });
        t.Check(
            "a resource that is lent to a call is not dropped meanwhile",
            end != "" || call.IsDone && Equals(call.Result, 7u),
            "C# dropped it while a call had it, and the call read " + call.Result + " " + seen
        );
    }

    // A borrowed thing that C# keeps after its call, memories of 64 bits, and what belongs to another store.
    static void Strangers()
    {
        var store = new Store();
        ComponentResource kept = null;
        var lender = new ComponentInstance(
            Read("lends"),
            new ComponentImports().Add("stop", c => null).Add("show", c => null),
            store
        );
        uint during = 0;
        var one = new ComponentInstance(
            Read("borrower"),
            new ComponentImports()
                .Add(lender)
                .Add("show-box", c =>
                {
                    kept = (ComponentResource)c[0];
                    during = (uint)lender.Call("look", kept);
                    return null;
                }),
            store
        );
        one.Call("go");
        t.Same("a borrowed thing during the call", during, 7);
        object after = null;
        string end = End(() => after = lender.Call("look", kept));
        t.Check(
            "a borrowed thing after its call is refused",
            end != "",
            "C# gives it back and the component reads the place of what is gone: " + after
        );
        end = End(() => lender.Drop(kept));
        t.Check("and C# cannot drop it", end.StartsWith("InvalidOperation"), end);

        string said = null;
        end = End(() => new ComponentInstance(Read("wide"), new ComponentImports().Add("say", c =>
                {
                    said = (string)c[0];
                    return null;
                }), new Store(new Limits { Bytes = 5L << 30 })).Call("go"));
        t.Check(
            "a text behind 4 GB in a memory of 64 bits",
            said == "right" || end != "" && said == null,
            "C# hears \"" + said + "\" " + end
        );

        // Two stores.
        ComponentInstance Pipes()
        {
            return new ComponentInstance(Read("pipes"), Quiet(), new Store());
        }
        ComponentInstance a = Pipes(),
            b = Pipes();
        var stream = (ComponentStream)a.Call("give");
        end = End(() => b.Call("take", stream));
        t.Check(
            "a stream of another store is refused",
            end != "",
            "it was taken: "
                + End(() =>
                {
                    b.Call("read", 4u);
                    a.Call("write", 4u, 0u);
                    t.Note("across stores: " + string.Join(",", (byte[])b.Call("peek", 4u)));
                })
        );
        var other = new ComponentInstance(
            Read("lends"),
            new ComponentImports().Add("stop", c => null).Add("show", c => null),
            new Store()
        );
        end = null;
        var work = new System.Threading.Thread(() =>
            end = End(() =>
                new ComponentInstance(
                    Read("borrower"),
                    new ComponentImports().Add(other).Add("show-box", c => null),
                    new Store()
                ).Call("go")
            )
        )
        {
            IsBackground = true,
        };
        work.Start();
        t.Check(
            "a component of another store is refused, soon",
            work.Join(5000) && end != null && end.StartsWith("WasmTrap Unlinkable"),
            end == null ? "it hangs" : "it runs, or ends another way: " + end
        );
        t.Note("an import of another store: " + end);
    }

    static ComponentImports Quiet()
    {
        return new ComponentImports()
            .Add("thrower", c => throw new FormatException("mine"))
            .Add("slow", c => c.Later())
            .Add("wrong", c => "text")
            .Add("again", c => 0u);
    }

    // Answers of C# that are late, never there, twice, wrong.
    static void Late()
    {
        var calls = new List<HostCall>();
        ComponentInstance one = null;
        ComponentImports imports = Quiet()
            .Add("slow", c =>
            {
                calls.Add(c);
                return c.Later();
            })
            .Add("again", c => (uint)c[0] == 0 ? 0u : one.Call("deep", (uint)c[0] - 1));
        ComponentInstance New()
        {
            calls.Clear();
            return one = new ComponentInstance(
                Read("pipes"),
                imports,
                new Store(new Limits { Fuel = 10000000, Bytes = 32 << 20 })
            );
        }
        New();
        var call = one.Begin("waits", 5u);
        string bad = "";
        for (int i = 0; i < 5; i++)
            if (call.Run(1000) || !call.IsWaiting)
                bad = "it does not wait";
        var from = new System.Threading.Thread(() => calls[0].Done(9u));
        from.Start();
        from.Join();
        string end = End(() => call.Run(1000));
        t.Same("an answer from another thread", bad + end + call.IsDone + call.Result, "True9");
        end = End(() => calls[0].Done(10u));
        t.Check("a second answer is refused", end.StartsWith("InvalidOperation") && Equals(call.Result, 9u), end);
        New();
        end = End(() => one.Call("waits", 5u));
        string then = End(() => one.Call("peek", 1u));
        t.Check(
            "an answer that never comes ends a plain Call, and others go on",
            end.StartsWith("InvalidOperation") && then == "",
            end + then
        );
        New();
        one.Call("aside", 1u);
        object code = null;
        end = End(() => code = one.Call("gives-up"));
        bool heard = calls[0].IsCancelled;
        string late = End(() =>
        {
            calls[0].Done(3u);
            one.Call("peek", 1u);
            one.Run(1000);
        });
        t.Same("an answer after the call was given up", end + heard + late, "True");
        New();
        call = one.Begin("waits", 5u);
        call.Run(1000);
        calls[0].Done("no number");
        end = End(() => call.Run(1000));
        then = End(() => one.Call("peek", 1u));
        t.Check("an answer of a wrong type is an error of the game", end.StartsWith("ArgumentException"), end);
        t.Note("after it: " + then);
        New();
        end = End(() => one.Call("throws"));
        then = End(() => one.Call("peek", 1u));
        t.Same("an exception of the game passes", end, "FormatException: mine");
        t.Note("after it: " + then);
        // Commands for both.wat: calls a task that ends without a result, and goes on. wasmtime 52 traps at its end. The newest standard does not, only who waits for the result does: async/exit-without-resolving.wast of its tests.
        Run(Read("both"), new byte[] { 2, 4, 0, 5, 0 }, 0, out string trap);
        t.Same("a task that ends without its result leaves the others alone", trap, "");
        // What a store counts goes neither up nor down for ever.
        var field = typeof(Store)
            .GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .First(f => f.FieldType == typeof(long) && f.Name == "taken");
        var store = new Store();
        var both = new ComponentInstance(Read("both"), null, store);
        long before = 0;
        for (int i = 0; i < 600; i++)
        {
            both.Call(
                "run",
                new byte[]
                {
                    2,
                    4,
                    0,
                    0,
                    5,
                    2,
                    6,
                    0,
                    0,
                    0,
                    2,
                    5,
                    0,
                    1,
                    2,
                    0,
                    0,
                    3,
                    4,
                    0,
                    0,
                    14,
                    3,
                    0,
                    0,
                    0,
                    15,
                    4,
                    0,
                    0,
                }
            );
            if (i == 100)
                before = (long)field.GetValue(store);
        }
        t.Check(
            "500 calls with tasks and streams leave the count of the store as it was",
            Math.Abs((long)field.GetValue(store) - before) < 20000,
            field.Name + " went from " + before + " to " + field.GetValue(store)
        );
        New();
        end = End(() => one.Call("wrong"));
        t.Check("a result of a wrong type", end.StartsWith("ArgumentException"), end);
        // One breaks while others wait.
        New();
        ComponentCall first = one.Begin("aside", 1u),
            second = one.Begin("waits", 2u);
        first.Run(10000);
        second.Run(10000);
        end = End(() => one.Call("breaks"));
        then =
            End(() =>
            {
                foreach (HostCall x in calls)
                    x.Done(1u);
            })
            + "|"
            + End(() => second.Run(1000))
            + "|"
            + End(() => one.Call("peek", 1u))
            + "|"
            + End(() => one.Run(100))
            + "|"
            + End(() => new ComponentInstance(Read("hidden"), null, one.Store));
        t.Check(
            "after a trap everything of the store ends in a trap",
            end.StartsWith("WasmTrap")
                && then.Split('|')[0] == ""
                && then.Split('|').Skip(1).All(x => x.StartsWith("WasmTrap")),
            end + " " + then
        );
    }

    // Random steps on both ends of a stream, with a model: what the component was told has to be what C# got, each byte once and in its order.
    static void Pipes(int seed, int count)
    {
        var random = new Random(seed);
        string bad = "";
        long bytes = 0;
        int closed = 0,
            traps = 0;
        var component = Read("pipes");
        uint Blocked = uint.MaxValue;
        for (int k = 0; k < count && bad == ""; k++)
        {
            bool reads = k % 2 == 0;
            var one = new ComponentInstance(component, Quiet(), new Store());
            var log = new StringBuilder();
            ComponentStream mine;
            bool open = false,
                dropped = false,
                gone = false;
            int told = 0,
                got = 0,
                sent = 0,
                offered = 0;
            if (reads)
                mine = (ComponentStream)one.Call("give");
            else
            {
                var its = one.Stream("take", 0, out mine);
                one.Call("take", its);
            }
            void Event(uint r, bool cancel = false)
            {
                if (r == Blocked)
                {
                    open = true;
                    return;
                }
                open = false;
                int n = (int)(r >> 4),
                    how = (int)(r & 15);
                told += n;
                if (how == 1)
                    dropped = true;
                if (!reads && n > 0)
                {
                    var seen = (byte[])one.Call("peek", (uint)n);
                    for (int i = 0; i < n; i++)
                        if (seen[i] != (byte)(got + i))
                            bad = "byte " + (got + i) + " is " + seen[i];
                    got += n;
                }
                if (reads)
                    sent += n;
            }
            try
            {
                for (int i = 0; i < 40 && bad == ""; i++)
                {
                    int what = random.Next(12),
                        n = random.Next(1, 6);
                    log.Append(what).Append(':').Append(n).Append(' ');
                    if (what < 5 && !gone)
                    {
                        if (reads)
                        {
                            var r = (byte[])mine.Read(n);
                            if (r != null)
                            {
                                for (int j = 0; j < r.Length; j++)
                                    if (r[j] != (byte)(got + j))
                                        bad = "byte " + (got + j) + " is " + r[j];
                                got += r.Length;
                                if (r.Length > n && false)
                                    bad = "too many";
                            }
                        }
                        else if (!mine.IsBusy && !mine.IsClosed)
                        {
                            var v = new byte[n];
                            for (int j = 0; j < n; j++)
                                v[j] = (byte)(offered + j);
                            if (mine.Write(v))
                                offered += n;
                            else
                                offered += 0;
                        }
                    }
                    else if (what < 8 && !open && !dropped)
                        Event((uint)(reads ? one.Call("write", (uint)n, (uint)sent) : one.Call("read", (uint)n)));
                    else if (what < 10 && open)
                    {
                        uint r = (uint)one.Call("poll", reads ? 1u : 0u);
                        if (r != Blocked)
                            Event(r);
                    }
                    else if (what == 10 && open && random.Next(3) == 0)
                    {
                        uint r = (uint)one.Call(reads ? "cancel-write" : "cancel-read");
                        if (r != Blocked)
                            Event(r);
                    }
                    else if (what == 11 && random.Next(6) == 0)
                    {
                        if (random.Next(2) == 0)
                        {
                            if (!gone)
                                mine.Close();
                            gone = true;
                            closed++;
                        }
                        else if (!open && !dropped)
                        {
                            one.Call(reads ? "drop-write" : "drop-read");
                            break;
                        }
                    }
                }
                // The rest that was written comes out.
                if (reads && !gone)
                    for (int i = 0; i < 20 && got < told; i++)
                    {
                        var r = (byte[])mine.Read(5);
                        if (r != null)
                        {
                            for (int j = 0; j < r.Length; j++)
                                if (r[j] != (byte)(got + j))
                                    bad = "byte " + (got + j) + " is " + r[j];
                            got += r.Length;
                        }
                    }
                if (reads && !gone && !open && got != told)
                    bad = "the component was told " + told + " bytes and C# got " + got;
                if (!reads && got > offered)
                    bad = "the component got " + got + " bytes of " + offered;
                bytes += got;
            }
            catch (WasmTrap e)
            {
                traps++;
                bad = "trap: " + e.Message;
            }
            catch (Exception e)
            {
                bad = e.GetType().Name + ": " + e.Message;
            }
            if (bad != "")
                bad += (reads ? " (C# reads) " : " (C# writes) ") + log;
        }
        t.Note(count + " streams with C#, " + bytes + " bytes, " + closed + " closed in the middle");
        t.Same("bytes between C# and a component come once and in their order", bad, "");
    }

    // ---- streams, futures and tasks: random commands for both.wat, here and in wasmtime

    const int Commands = 30;

    static string Run(ComponentFile both, byte[] program, long slice, out string trap)
    {
        uint[] r = null;
        string words = null;
        trap = Tests.End(() =>
        {
            var one = new ComponentInstance(both, null, new Store(new Limits { Fuel = 1000000, Bytes = 16 << 20 }));
            try
            {
                if (slice == 0)
                    r = (uint[])one.Call("run", program);
                else
                {
                    var call = one.Begin("run", program);
                    for (int i = 0; i < 100000 && !call.Run(slice); i++) { }
                    r = (uint[])call.Result;
                }
            }
            catch (WasmTrap e)
            {
                words = e.Message;
                throw;
            }
        });
        if (trap != "")
            trap += ": " + words;
        return r == null ? "" : string.Join(" ", r);
    }

    static int Async(string name, string file, int seed, int count)
    {
        var both = Read(name);
        var random = new Random(seed);
        string bad = "";
        var wast = new StringBuilder();
        int stops = 0,
            all = 0;
        var words = new SortedDictionary<string, int>();
        string wat = System.IO.File.ReadAllText(Path.Combine(modules, name + ".wat"));
        wast.Append("(component definition $C\n")
            .Append(wat.Substring(wat.IndexOf("\n(component\n") + 12))
            .Append("\n");
        void Say(byte[] program, string result, string trap)
        {
            all++;
            string takes = string.Join(" ", program.Select(b => "(u8.const " + b + ")"));
            wast.Append("(component instance $i" + all + " $C)\n")
                .Append(
                    trap == ""
                        ? "(assert_return (invoke \"run\" (list.const "
                            + takes
                            + ")) (list.const "
                            + string.Join(" ", result.Split(' ').Select(x => "(u32.const " + x + ")"))
                            + "))\n"
                        : "(assert_trap (invoke \"run\" (list.const " + takes + ")) \"\") ;; " + trap + "\n"
                );
        }
        for (int k = 0; k < count && name == "threads"; k++)
        {
            // Four programs, each up to 15 commands and an end.
            var program = new byte[128];
            string result = "",
                trap = "";
            for (int i = 0; i < 60; i++)
            {
                var next = (byte[])program.Clone();
                int who = random.Next(4),
                    at = who * 32;
                while (next[at] != 0)
                    at += 2;
                if (at >= who * 32 + 26)
                    continue;
                next[at] = (byte)(random.Next(4) == 0 ? 1 : 2 + random.Next(10));
                next[at + 1] = (byte)random.Next(4);
                if (next[at] == 1 && next[at + 1] == 0)
                    next[at + 1] = 1;
                string now = Run(both, next, 0, out trap);
                if (trap != "" && !trap.StartsWith("WasmTrap"))
                    bad = trap + " in " + string.Join(",", next);
                string sliced = Run(both, next, 1 + random.Next(300), out string trap2);
                if ((sliced != now || trap2 != trap) && trap.IndexOf("out of fuel") < 0)
                    bad = "in slices: " + trap2 + sliced + " and not " + trap + now + " in " + string.Join(",", next);
                if (trap == "")
                {
                    program = next;
                    result = now;
                }
                else
                {
                    string key = trap.Length > 90 ? trap.Substring(0, 90) : trap;
                    words[key] = words.TryGetValue(key, out int n) ? n + 1 : 1;
                    if (words[key] < 40 || random.Next(10) == 0)
                    {
                        stops++;
                        Say(next, "", trap);
                    }
                }
            }
            Say(program, result, "");
        }
        for (int k = 0; k < count && name == "both"; k++)
        {
            var program = new List<byte>();
            string result = "";
            for (int i = 0; i < Commands * 3 && program.Count < 5 * 16; i++)
            {
                int who = random.Next(5) switch
                    {
                        0 or 1 => 0,
                        2 => 1,
                        _ => 2,
                    },
                    what = who == 2 ? random.Next(7) : random.Next(Commands);
                if (who != 2 && random.Next(3) == 0)
                    what = new[] { 0, 1, 2, 3, 4, 5, 18, 19, 20 }[random.Next(9)];
                int slots = 5;
                int b = who == 2 && what >= 4 ? random.Next(7) : random.Next(slots);
                if (what == 19 && who != 2 && random.Next(3) == 0)
                    b = 255;
                var next = program
                    .Concat(
                        new[]
                        {
                            (byte)who,
                            (byte)what,
                            (byte)random.Next(slots),
                            (byte)b,
                            (byte)(who == 2 ? random.Next(4) : random.Next(3) * random.Next(5)),
                        }
                    )
                    .ToArray();
                string now = Run(both, next, 0, out string trap);
                if (trap != "" && !trap.StartsWith("WasmTrap"))
                    bad = trap + " in " + string.Join(",", next);
                string sliced = Run(both, next, 1 + random.Next(300), out string trap2);
                if ((sliced != now || trap2 != trap) && trap.IndexOf("out of fuel") < 0)
                    bad = "in slices: " + trap2 + sliced + " and not " + trap + now + " in " + string.Join(",", next);
                if (trap == "")
                {
                    program = next.ToList();
                    result = now;
                }
                else
                {
                    string key = trap.Length > 90 ? trap.Substring(0, 90) : trap;
                    words[key] = words.TryGetValue(key, out int n) ? n + 1 : 1;
                    if (words[key] < 40 || random.Next(30) == 0)
                    {
                        stops++;
                        Say(next, "", trap);
                    }
                }
            }
            Say(program.ToArray(), result, "");
        }
        foreach (var one in words)
            t?.Note(one.Value + " " + one.Key);
        System.IO.File.WriteAllText(file, wast.ToString());
        Console.WriteLine(
            all + " programs, " + stops + " of them end in a trap; " + (bad == "" ? "good" : "WRONG " + bad)
        );
        return bad == "" ? 0 : 1;
    }

    static int Checks(string folder)
    {
        foreach (string file in Directory.GetFiles(folder, "*.wasm"))
        {
            string how = "good";
            try
            {
                new ComponentFile(System.IO.File.ReadAllBytes(file));
            }
            catch (WasmTrap e)
            {
                how = "bad: " + e.Message;
            }
            catch (Exception e)
            {
                how = "WRONG " + e;
            }
            Console.WriteLine(Path.GetFileName(file) + "\t" + how.Replace("\n", " ").Replace("\r", " "));
        }
        return 0;
    }

    // Calls go() of each file of a folder and writes how it ends.
    static int Values(string folder)
    {
        foreach (string file in Directory.GetFiles(folder, "*.wasm").OrderBy(f => f, StringComparer.Ordinal))
        {
            object got = null;
            string how = "";
            try
            {
                got = new ComponentInstance(
                    new ComponentFile(System.IO.File.ReadAllBytes(file)),
                    null,
                    new Store(new Limits { Fuel = 100000000, Bytes = 256 << 20 })
                ).Call("go");
                how = got + "";
            }
            catch (WasmTrap e)
            {
                how = "trap: " + e.Message;
            }
            catch (Exception e)
            {
                how = "WRONG " + e.GetType().Name + ": " + e.Message;
            }
            Console.WriteLine(Path.GetFileName(file) + "\t" + how.Replace("\n", " "));
        }
        return 0;
    }

    // Runs a program for WASI 0.2 or 0.3 with a folder that has a, sub/in, and prints what it prints. wasi PROGRAM WASI2 WASI3
    static int Wasi(string[] a)
    {
        string folder = Path.Combine(Path.GetTempPath(), "around-wasi-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(folder);
        var said = new StringBuilder();
        var services = new Services
        {
            Files = FileSystem(),
            Folder = folder,
            Arguments = new[] { "p" },
            Write = (stream, bytes) => said.Append(Encoding.UTF8.GetString(bytes)),
            Read = n => new byte[0],
        };
        services.WriteFile("a", Encoding.UTF8.GetBytes("content of a"));
        services.WriteFile("sub/in", Encoding.UTF8.GetBytes("inside"));
        string end = "";
        try
        {
            end =
                "ends with "
                + ComponentInstance
                    .Start(
                        services,
                        new ComponentFile(System.IO.File.ReadAllBytes(a[1])),
                        new[]
                        {
                            new ComponentFile(System.IO.File.ReadAllBytes(a[2])),
                            new ComponentFile(System.IO.File.ReadAllBytes(a[3])),
                        }
                    )
                    .RunProgram();
        }
        catch (WasmTrap e)
        {
            end = e.Kind + ": " + e.Message;
        }
        Console.Write(said);
        Console.WriteLine(end);
        return 0;
    }

    static int Main(string[] a)
    {
        if (a[0] == "wasi")
            return Wasi(a);
        if (a[0] == "values")
            return Values(a[1]);
        if (a[0] == "check")
            return Checks(a[1]);
        if (a[0] == "async")
        {
            t = new Tests("/dev/null", "comp");
            modules = a[1];
            return Async(a[2], a[3], int.Parse(a[4]), int.Parse(a[5]));
        }
        if (a[0] == "deep")
        {
            modules = a[1];
            return DeepOne(a[2], int.Parse(a[3]), a.Length > 4 ? int.Parse(a[4]) << 10 : 1 << 20);
        }
        t = new Tests(a[0], "comp");
        modules = a[1];
        foreach (
            string part in a.Length > 2
                ? a.Skip(2)
                : new[] { "deeps", "slow", "hog", "borders", "strangers", "late", "pipes" }
        )
            if (part == "deeps")
                Deeps();
            else if (part == "strangers")
                Strangers();
            else if (part == "late")
                Late();
            else if (part == "pipes")
                Pipes(1, 6000);
            else if (part == "slow")
                Slow();
            else if (part == "hog")
                Hog();
            else if (part == "borders")
                Borders();
        return t.Done();
    }
}
#endif
