// What a component of a stranger can do to a game through functions that come late, streams and other components. The same tests for the loader and for a component after the converter (WASM_CONVERTED). C# 9: it also runs as an IL2CPP program.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using PocketWasm;
#if WASM_CONVERTED
using PocketWasm.Converted;
#endif

static class Tasks_
{
    static Module system;

    // plugins/files/files.wasm, or the file that FILES_WASM names.
    static Module FileSystem([System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        return system = system
            ?? new Module(
                File.ReadAllBytes(
                    System.Environment.GetEnvironmentVariable("FILES_WASM")
                        ?? Path.Combine(Path.GetDirectoryName(here), "../../plugins/files/files.wasm")
                )
            );
    }

#if WASM_CONVERTED
    const string which = "converter ";
#else
    const string which = "loader ";
#endif
    static readonly Dictionary<string, bool> known = new Dictionary<string, bool>();
    static readonly HashSet<string> ran = new HashSet<string>();
    static int tests,
        wrong,
        faults;

    static void Same(string name, object got, object want)
    {
        string a = got + "",
            b = want + "";
        tests++;
        ran.Add(which + name);
        bool isKnown = known.ContainsKey(which + name);
        if (a == b && !isKnown)
            return;
        if (isKnown && a != b)
        {
            faults++;
            known[which + name] = true;
            Console.WriteLine("known " + name + ": got " + a + ", want " + b);
            return;
        }
        wrong++;
        Console.WriteLine(
            isKnown ? "REPAIRED " + name + ": take it out of known.txt" : "WRONG " + name + ": got " + a + ", want " + b
        );
    }

    static string End(Func<object> f)
    {
        try
        {
            return f() + "";
        }
        catch (WasmTrap e)
        {
            return e.Kind + ": " + e.Message;
        }
        catch (Exception e)
        {
            return "NO TRAP, " + e.GetType().Name + ": " + e.Message.Split('\n')[0];
        }
    }

    sealed class Door
    {
        public bool IsGone;
    }

    sealed class Gun { }

    // A component with everything that it asks for.
    sealed class World
    {
        public ComponentInstance One;
        public readonly List<HostCall> Waits = new List<HostCall>();
        public Func<HostCall, object> Add = c => (uint)c[0] + 1;
        public Door Last;
        public long Letters;
        public Store Store;

        // A module that lies gives the game what its own functions do not expect, and that is no fault of the converter.
        static T Its<T>(HostCall c)
            where T : class
        {
            return c[0] as T ?? throw new WasmTrap(TrapKind.Trap, "not what the function of the game takes");
        }

        public World(byte[] file, Limits limits = null, bool keeps = true, bool isAny = false)
        {
            ComponentImports imports = new ComponentImports()
                .Add("t:t/h", "wait", c => Late(c, keeps))
                .Add("t:t/h", "late", c => Late(c, keeps))
                .Add("t:t/h", "eat", c =>
                {
                    Letters += Its<string>(c).Length;
                    return Late(c, keeps);
                })
                .Add("t:t/h", "text", c =>
                {
                    Letters += Its<string>(c).Length;
                    return 0u;
                })
                .Add("t:t/h", "add", c => Add(c))
                .Add("t:t/h", "make-door", c => Last = new Door())
                .Add("t:t/h", "make-gun", c => new Gun())
                .Add("t:t/h", "open", c => Its<Door>(c).IsGone ? 0u : 1u)
                .Add("t:t/h", "fire", c => Its<Gun>(c) != null ? 1u : 0u)
                .Add("t:t/h", "slow-open", c =>
                {
                    Its<Door>(c).IsGone.ToString();
                    return Late(c, keeps);
                })
                .AddResource("t:t/h", "door", d => ((Door)d).IsGone = true)
                .AddResource("t:t/h", "gun", g => ((Gun)g).ToString());
            Store = new Store(limits ?? new Limits { Fuel = 1L << 40 });
            imports.MissingFunctionsTrap = isAny;
            One = Tasks_.New(file, imports, Store);
        }

        object Late(HostCall c, bool keeps)
        {
            c.Later();
            if (keeps)
                Waits.Add(c);
            return null;
        }
    }

#if WASM_CONVERTED
    static ComponentInstance New(byte[] file, ComponentImports imports, Store store)
    {
        return new ComponentInstance(new ComponentModule(file), imports, (Services)null, store);
    }
#else
    static ComponentInstance New(byte[] file, ComponentImports imports, Store store)
    {
        return new ComponentInstance(new ComponentFile(file), imports, store);
    }
#endif

    // Goes on until it is done, but not for ever.
    static object Rest(ComponentCall call, int most = 1000)
    {
        while (most-- > 0 && !call.Run(20000)) { }
        return call.IsDone ? call.Result ?? "nothing"
            : call.IsWaiting ? "waits"
            : "not done";
    }

    // How long this thread itself computed, where Linux says it, in ms.
    static long Computed()
    {
        try
        {
            return long.Parse(File.ReadAllText("/proc/thread-self/schedstat").Split(' ')[0]) / 1000000;
        }
        catch (IOException)
        {
            return Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;
        }
    }

    // ---- results that come at the same time, late, twice, or for nobody

    static void Results(byte[] many)
    {
        // Two calls of a function whose result C# has to let go of. Both hear from the game in the same frame.
        foreach (int count in new[] { 1, 2, 5 })
        {
            var w = new World(many);
            ComponentCall[] calls = Enumerable.Range(0, count).Select(i => w.One.Begin("slow-text", (uint)i)).ToArray();
            foreach (ComponentCall one in calls)
                one.Run(20000);
            for (int i = 0; i < w.Waits.Count; i++)
                w.Waits[i].Done((uint)i);
            string got = string.Join(" ", calls.Select(one => End(() => Rest(one))));
            Same(
                "texts of " + count + " calls that end in one frame",
                got,
                string.Join(" ", Enumerable.Range(0, count).Select(i => (char)(65 + i)))
            );
            Same("each of " + count + " results is let go", End(() => w.One.Call("after")), count);
        }
        // The game answers from the last one to the first one, some of them in the middle of others.
        {
            var w = new World(many);
            ComponentCall[] calls = Enumerable.Range(0, 50).Select(i => w.One.Begin("late", (uint)i)).ToArray();
            foreach (ComponentCall one in calls)
                one.Run(20000);
            for (int i = w.Waits.Count - 1; i >= 0; i--)
            {
                w.Waits[i].Done((uint)w.Waits[i][0] * 3);
                if (i % 3 == 0)
                    calls[i].Run(300);
            }
            Same(
                "50 answers in the wrong order",
                string.Join(" ", calls.Select(one => End(() => Rest(one)))),
                string.Join(" ", Enumerable.Range(0, 50).Select(i => i * 3))
            );
        }
        // A function of the game calls the component again, which ends there. Then the first call waits, and one slice is enough to say so. The loader needs a second one, which costs a frame and nothing else.
        if (which == "converter ")
        {
            var w = new World(many);
            w.Add = c => (uint)w.One.Call("after") + (uint)c[0];
            ComponentCall call = w.One.Begin("add-late", 5u);
            Same(
                "a call that waits after one inside of it",
                End(() => call.Run(1000000) + " " + call.IsWaiting),
                "False True"
            );
        }
        // A wrong argument is the game's mistake. The next call has to go well all the same.
        {
            var w = new World(many);
            string hears = End(() => Rest(w.One.Begin("late", "text"))).Split(':')[0];
            Same("a call with a wrong argument", hears, "Trap");
#if WASM_CONVERTED
            // Something that no component can have: C# sees that by itself, and the module everything else.
            Same(
                "a call with a date",
                End(() => w.One.Call("add", new DateTime(2026, 1, 1))).Split(':')[0]
                    + " "
                    + End(() => w.One.Call("add", 1u)),
                "Trap 2"
            );
#endif
            // The loader hears of it when the call begins to run, and then all is over.
            if (which == "converter ")
                for (int i = 0; i < 3; i++)
                    Same(
                        "a call after one with a wrong argument, " + i,
                        End(() => w.One.Call("add", 1u)) + " " + End(() => w.One.Run(100000)),
                        "2 True"
                    );
        }
        // An answer of the wrong type for one call takes nothing from the others.
        {
            var w = new World(many);
            ComponentCall[] calls = Enumerable.Range(0, 3).Select(i => w.One.Begin("late", (uint)i)).ToArray();
            foreach (ComponentCall one in calls)
                one.Run(20000);
            w.Waits[0].Done(1u);
            w.Waits[1].Done("text");
            w.Waits[2].Done(3u);
            End(() => calls[0].Run(20000));
            string[] got = calls.Select(one => End(() => Rest(one))).ToArray();
            // Over for all, or only for that one. But nobody waits for what was given already.
            Same("an answer of a wrong type", got.Count((string g) => g == "waits") + " wait", "0 wait");
        }
        // Answers for a component that ended.
        {
            var w = new World(many);
            ComponentCall waits = w.One.Begin("late", 1u);
            waits.Run(20000);
            Same("a component that breaks", End(() => w.One.Call("breaks", 1u)).Split(':')[0], "Trap");
            w.Waits[0].Done(5u);
            Same(
                "an answer for a component that ended",
                End(() => Rest(waits)),
                "Trap: cannot enter component instance: an error stopped the components of this store"
            );
        }
        // Given up by the component, and answered all the same.
        {
            var w = new World(many);
            Same("100 calls that are given up", End(() => w.One.Call("give-up", 100u)), 100);
            Same("the game hears of it", w.Waits.Count(c => c.IsCancelled), 100);
            foreach (HostCall c in w.Waits)
                c.Done(1u);
            Same("answers that nobody wants", End(() => w.One.Call("add", 1u)), 2);
        }
        // The game has the arguments of such a call until it answers, or asks and hears that nobody wants the result. So they count until then, and no longer.
        {
            var left = new List<long>();
            foreach (string game in new[] { "forgets", "asks", "answers" })
            {
                var w = new World(many);
                string end = End(() => w.One.Call("again", 10000u));
                foreach (HostCall c in w.Waits)
                    if (game == "answers")
                        c.Done(1u);
                    else if (game == "asks")
                        end += c.IsCancelled ? "" : " unheard";
                w.One.Run(20000);
                Same("10,000 calls that are given up, and the game " + game, end, 7);
                left.Add(w.Store.BytesUsed);
            }
            Same("those that the game forgets count", left[0] - left[1] >= 2000000, true);
            Same("those that it asks about or answers do not", left[1] - left[2], 0);
        }
        // Work of C# that is larger than the slice, and much smaller than what the game allows.
        foreach (long steps in new[] { 100, 1000000 })
        {
            var w = new World(many);
            w.Add = c =>
            {
                c.Spend(5000);
                return (uint)c[0] + 1;
            };
            ComponentCall call = w.One.Begin("add", 1u);
            Same(
                "work of C# in slices of " + steps,
                End(() =>
                {
                    for (int i = 0; i < 1000 && !call.Run(steps); i++) { }
                    return call.Result;
                }),
                2
            );
        }
        // An older call ends while a newer one runs.
        {
            var w = new World(many);
            ComponentCall older = w.One.Begin("add", 5u);
            Same(
                "a call while an older one ends",
                End(() => w.One.Call("add", 1u)) + " " + End(() => Rest(older)),
                "2 6"
            );
        }
        // The game runs the component in the middle of its own function: a refusal, or it works.
        {
            var w = new World(many);
            string inside = "";
            w.Add = c =>
            {
                if ((uint)c[0] == 1)
                    inside = End(() => w.One.Begin("add", 9u).Run(20000)).Split(':')[0];
                return (uint)c[0] + 1;
            };
            string got = End(() => w.One.Call("add", 1u));
            Same(
                "a run inside of a run",
                (inside == "True" || inside == "NO TRAP, InvalidOperationException" ? "" : inside + ", ")
                    + got
                    + " "
                    + End(() => w.One.Call("add", 2u)),
                "2 3"
            );
        }
        // What the game gives up: before it begins that is all, and later the component is over, and the store has its memory back.
        {
            const string over = "Trap: cannot enter component instance: an error stopped the components of this store";
            var w = new World(many);
            ComponentCall early = w.One.Begin("add", 1u);
            early.Stop();
            Same(
                "a call that stops before it begins",
                End(() => early.Run(1000)),
                "NO TRAP, InvalidOperationException: the call was stopped"
            );
            ComponentCall[] calls = Enumerable.Range(0, 20).Select(i => w.One.Begin("late", (uint)i)).ToArray();
            foreach (ComponentCall one in calls)
                one.Run(20000);
            Same("the others after it", End(() => w.One.Call("add", 1u)) + " " + w.Waits.Count, "2 20");
            long before = w.Store.BytesUsed;
            calls[3].Stop();
            calls[3].Stop();
            Same("the memory of what stood still", w.Store.BytesUsed < before ? "given back" : "kept", "given back");
            Same(
                "a call that was stopped",
                End(() => calls[3].Run(1000)),
                "NO TRAP, InvalidOperationException: the call was stopped"
            );
            Same(
                "the others after a stop",
                End(() => calls[4].Run(1000)) + End(() => w.One.Call("add", 1u)),
                over + over
            );
            foreach (HostCall c in w.Waits)
                c.Done(1u);
            w = new World(many);
            ComponentCall self = null;
            w.Add = c =>
            {
                self.Stop();
                return 0u;
            };
            self = w.One.Begin("add", 1u);
            Same(
                "a call that stops itself",
                End(() => self.Run(20000)),
                "NO TRAP, InvalidOperationException: the component is running"
            );
        }
        // Never answered: the others go on.
        {
            var w = new World(many);
            ComponentCall never = w.One.Begin("never", 1u);
            Same(
                "a call that waits for nobody",
                End(() => Rest(never)),
                "Trap: deadlock detected: event loop cannot make further progress"
            );
        }
    }

    // ---- objects of the game

    static void Objects(byte[] many)
    {
        Same("a door for a gun", End(() => new World(many).One.Call("mixed", 1u)).Split(':')[0], "Trap");
        Same(
            "the end of a door as the end of a gun",
            End(() => new World(many).One.Call("mixed-end", 1u)).Split(':')[0],
            "Trap"
        );
        var w = new World(many);
        Same(
            "a door that ends while a slow function has it",
            End(() => w.One.Call("lent", 1u)).Split(':')[0] + " " + w.Last.IsGone,
            "Trap False"
        );
    }

    // ---- what a component takes from the game: time that costs no fuel, and memory that no limit counts

    static long Work(string name, byte[] file, long fuel, string function, params object[] arguments)
    {
        var w = new World(file, new Limits { Fuel = fuel, Bytes = 128 << 20 });
        long before = Computed();
        string end = End(() => w.One.Call(function, arguments));
        long ms = Computed() - before;
        Console.WriteLine("  " + name + ": " + ms + " ms, " + end);
        return ms;
    }

    static void Hogs(byte[] many)
    {
        // This machine does more than 100,000 steps in a ms.
        long ms = Work("texts of 16 MB for the game", many, 1000000, "say", 1000u, 16u << 20);
        Same("texts of 16 MB for 1,000,000 steps", ms < 1000 ? "soon" : "more than 1 s", "soon");
        ms = Work("small texts for the game", many, 1000000, "say", 1000000u, 100u);
        Same("small texts for 1,000,000 steps", ms < 1000 ? "soon" : "more than 1 s", "soon");
        // Four times as many may take about four times as long.
        long few = Work("10,000 calls that are given up", many, 1L << 40, "again", 10000u),
            more = Work("40,000 calls that are given up", many, 1L << 40, "again", 40000u);
        Same(
            "calls that are given up",
            more <= 10 * Math.Max(few, 50) ? "in proportion" : "with the square of their number",
            "in proportion"
        );
        foreach (
            var one in new[]
            {
                ("calls that nobody answers", "begin", 1000000u, 0u),
                ("texts of 1 MB that nobody answers", "feed", 1000u, 1u << 20),
                ("objects of the game that nobody drops", "doors", 10000000u, 0u),
            }
        )
        {
            GC.Collect();
            long before = GC.GetTotalMemory(true);
            const int limit = 64 << 20;
            var w = new World(many, new Limits { Fuel = 200000000, Bytes = limit });
            ComponentCall call = null;
            string end = End(() =>
            {
                call =
                    one.Item4 == 0 ? w.One.Begin(one.Item2, one.Item3) : w.One.Begin(one.Item2, one.Item3, one.Item4);
                return Rest(call, 10000);
            });
            // Without a collection of the store: what C# keeps.
            long mb = (GC.GetTotalMemory(true) - before) >> 20;
            Console.WriteLine("  " + one.Item1 + ": " + w.Waits.Count + " calls, " + mb + " MB in C#, " + end);
            Same(
                one.Item1,
                mb <= 3 * (limit >> 20) ? "at most three times the limit" : mb + " MB",
                "at most three times the limit"
            );
            GC.KeepAlive(w);
        }
    }

    // ---- many calls by turns, in slices that may end anywhere

    static string Letters(int seed, int length, int more)
    {
        var random = new Random(seed);
        var all = new char[length];
        for (int i = 0; i < length; i++)
            all[i] = (char)(97 + random.Next(20) + more);
        return new string(all);
    }

    // together: how many calls at a time. isLast: the newest one ends before the others go on.
    static void Slices(string name, byte[] file, int least, int most, int together = 6, bool isLast = false)
    {
        int lost = 0;
        string first = "";
        for (int seed = 0; seed < 40; seed++)
        {
            var random = new Random(seed);
            string end = End(() =>
            {
                ComponentInstance one = New(file, new ComponentImports(), new Store(new Limits { Fuel = 1L << 40 }));
                var calls = new List<(ComponentCall, int)>();
                for (int begun = 0, turn = 0; begun < 100 || calls.Count > 0; turn++)
                {
                    if (turn == 1000000)
                        return "no end";
                    if (begun < 100 && calls.Count < together && random.Next(8) == 0)
                        calls.Add((one.Begin("g", Letters(begun, begun, 0), (uint)begun++), begun - 1));
                    if (calls.Count == 0)
                        continue;
                    int k = isLast ? calls.Count - 1 : random.Next(calls.Count);
                    if (!calls[k].Item1.Run(random.Next(least, most)))
                        continue;
                    var got = (object[])calls[k].Item1.Result;
                    int n = calls[k].Item2;
                    if ((string)got[0] != Letters(n, n, 3) || (uint)got[1] != n * 8)
                        return "call " + n + " gives " + got[0] + " " + got[1];
                    calls.RemoveAt(k);
                }
                return "right";
            });
            if (end == "right")
                continue;
            lost++;
            first = first == "" ? ", the first one: " + end.Substring(0, Math.Min(150, end.Length)) : first;
        }
        Same(name, lost + " of 40" + first, "0 of 40");
    }

    // The game writes texts into a stream while another function of the component stands in its allocator.
    static void Texts(byte[] file)
    {
        int lost = 0;
        string first = "";
        for (int seed = 0; seed < 40; seed++)
        {
            var random = new Random(seed);
            string end = End(() =>
            {
                ComponentInstance one = New(file, new ComponentImports(), new Store(new Limits { Fuel = 1L << 40 }));
                ComponentCall reads = one.Begin("texts", one.Stream("texts", 0, out ComponentStream into)),
                    works = one.Begin("work", 8u);
                int written = 0;
                for (int turn = 0; !reads.IsDone; turn++)
                {
                    if (turn == 1000000)
                        return "no end";
                    // Not at once, so that the component waits for the next ones by then.
                    if (random.Next(20) == 0 && !into.IsClosed && !into.IsBusy)
                    {
                        if (written >= 60)
                            into.Close();
                        else
                        {
                            var some = new object[random.Next(1, 4)];
                            for (int i = 0; i < some.Length; i++)
                                some[i] = new string((char)(97 + written++ % 26), random.Next(1, 50));
                            into.Write(some);
                        }
                    }
                    if (works.IsDone)
                        works = one.Begin("work", 8u);
                    (random.Next(2) == 0 ? works : reads).Run(random.Next(1, 200));
                }
                return (uint)reads.Result == written ? "right" : reads.Result + " of " + written;
            });
            if (end == "right")
                continue;
            lost++;
            first = first == "" ? ", the first one: " + end : first;
        }
        Same("texts of a stream while the component asks for memory", lost + " of 40" + first, "0 of 40");
    }

    // ---- programs that sleep

#if WASM_CONVERTED
    static ComponentInstance Sleeper(byte[] file, Services services, Limits limits)
    {
        return new ComponentInstance(new ComponentModule(file), null, services, new Store(limits));
    }
#else
    static byte[] s_Wasi;

    static ComponentInstance Sleeper(byte[] file, Services services, Limits limits)
    {
        return ComponentInstance.Start(
            services,
            new ComponentFile(file),
            new[] { new ComponentFile(s_Wasi) },
            null,
            limits
        );
    }
#endif

    static void Sleeps(byte[] file)
    {
        var sleepers = new List<Pending>();
        Func<Services> give = () =>
        {
            sleepers.Clear();
            return new Services { Files = FileSystem(), Sleep = (call, time) => sleepers.Add(call.Later()) };
        };
        Action wake = () =>
        {
            Pending[] all = sleepers.ToArray();
            sleepers.Clear();
            foreach (Pending p in all)
                p.Done();
        };
        var limits = new Limits { Fuel = 100000000, Bytes = 64 << 20 };
        {
            ComponentInstance one = Sleeper(file, give(), limits);
            ComponentCall[] calls = Enumerable.Range(0, 20).Select(i => one.Begin("nap", (uint)i)).ToArray();
            for (int i = 0; i < 30; i++)
            {
                foreach (ComponentCall c in calls)
                    c.Run(5000);
                wake();
            }
            Same(
                "20 that sleep twice",
                string.Join(" ", calls.Select(c => End(() => Rest(c)))),
                string.Join(" ", Enumerable.Range(1, 20))
            );
        }
        // The game lets go of a program that sleeps, and its clock wakes it all the same.
        {
            Services services = give();
            ComponentInstance one = Sleeper(file, services, limits);
            ComponentCall call = one.Begin("nap", 1u);
            End(() => call.Run(100000));
            services.Close();
            Same(
                "a clock that wakes a program after Close",
                End(() =>
                {
                    wake();
                    return "nothing";
                }),
                "nothing"
            );
            string end = End(() => call.Run(100000));
            Same(
                "a program that goes on after Close",
                end.StartsWith("NO TRAP") ? end : "a trap or an end",
                "a trap or an end"
            );
        }
        // It ends with an error while others sleep.
        {
            ComponentInstance one = Sleeper(file, give(), limits);
            ComponentCall sleeps = one.Begin("nap", 1u);
            End(() => sleeps.Run(100000));
            End(() => one.Call("breaks", 1u));
            Same(
                "a clock that wakes a program that ended with an error",
                End(() =>
                {
                    wake();
                    return "nothing";
                }),
                "nothing"
            );
            Same("and then it goes on", End(() => sleeps.Run(1000)).Split(':')[0], "Trap");
        }
        // As many as it likes, and what the game holds for them.
        {
            GC.Collect();
            long before = GC.GetTotalMemory(true);
            Services services = give();
            ComponentInstance one = Sleeper(file, services, limits);
            long time = Computed();
            string end = End(() => one.Call("naps", 10000000u));
            time = Computed() - time;
            long mb = (GC.GetTotalMemory(true) - before) >> 20;
            Console.WriteLine(
                "  sleeps without end: " + sleepers.Count + ", " + mb + " MB in C#, " + time + " ms, " + end
            );
            Same(
                "sleeps without end",
                mb <= 3 * 64 && time < 10000 ? "a limit" : mb + " MB, " + time + " ms",
                "a limit"
            );
            GC.KeepAlive(one);
        }
        // The plugin has room for 1,024 at a time. Each frame costs what they need, and no more.
        {
            ComponentInstance one = Sleeper(file, give(), limits);
            Same("1,000 sleeps", End(() => one.Call("naps", 1000u)), 1000);
            long time = Computed();
            End(() =>
            {
                for (int i = 0; i < 100; i++)
                    one.Run(1000);
                return null;
            });
            Console.WriteLine("  100 frames with 1,000 sleepers and 1,000 steps each: " + (Computed() - time) + " ms");
        }
    }

    // ---- components that call each other

    static ComponentInstance[] Ring(byte[] pair, int count, Store store)
    {
        var ring = new ComponentInstance[count];
        for (int i = 0; i < count; i++)
        {
            int next = (i + 1) % count;
            var waits = new List<(HostCall, ComponentCall)>();
            ring[i] = New(
                pair,
                new ComponentImports()
                    .Add("t:t/peer", "down", c => ring[next].Call("down", c[0]))
                    .Add("t:t/peer", "slow-down", c =>
                    {
                        turns.Add((c.Later(), ring[next].Begin("slow-down", c[0])));
                        return null;
                    }),
                store ?? new Store(new Limits { Fuel = 1L << 40 })
            );
        }
        return ring;
    }

    static readonly List<(HostCall, ComponentCall)> turns = new List<(HostCall, ComponentCall)>();

    static void Pairs(byte[] pair)
    {
        foreach (int count in new[] { 1, 2, 5 })
        {
            ComponentInstance[] ring = Ring(pair, count, null);
            Same(count + " that call each other", End(() => ring[0].Call("down", 40u)), 40);
            // Each call waits for the one of the next component.
            turns.Clear();
            ring = Ring(pair, count, null);
            ComponentCall first = ring[0].Begin("slow-down", 40u);
            string end = End(() =>
            {
                for (int frame = 0; frame < 1000 && !first.Run(1000); frame++)
                for (int i = turns.Count - 1; i >= 0; i--)
                    if (turns[i].Item2.Run(1000))
                    {
                        turns[i].Item1.Done(turns[i].Item2.Result);
                        turns.RemoveAt(i);
                    }
                return first.IsDone ? first.Result
                    : first.IsWaiting ? "waits"
                    : "not done";
            });
            Same(count + " that wait for each other", end, 40);
        }
        // A box of one component is no box of the other one.
        {
            ComponentInstance[] two = Ring(pair, 2, null);
            object box = two[0].Call("[constructor]box", 12345u);
            Same("a box in its own component", End(() => two[0].Call("[method]box.number", box)), 12345);
            two[1].Call("[constructor]box", 7u);
            Same("a box of another component", End(() => two[1].Call("[method]box.number", box)).Split(':')[0], "Trap");
            Same(
                "the end of a box in another component",
                End(() =>
                    {
                        two[1].Drop((ComponentResource)box);
                        return "taken";
                    })
                    .Split(':')[0],
                "NO TRAP, InvalidOperationException"
            );
        }
        // A component that waits for the game's end of a stream, which is no deadlock. And one that the game closed before the call began.
        {
            ComponentInstance one = Ring(pair, 1, null)[0];
            ComponentStream reader = one.Stream("double", 0, out ComponentStream writer),
                none = one.Stream("double", 0, out ComponentStream closed);
            ComponentCall call = one.Begin("double", reader),
                empty = one.Begin("double", none);
            closed.Close();
            string end = End(() =>
            {
                call.Run(20000);
                empty.Run(20000);
                var its = (ComponentStream)call.Result;
                var nothing = (ComponentStream)empty.Result;
                for (int i = 0; i < 5; i++)
                    one.Run(1000);
                bool isIdle = one.Run(1000);
                writer.Write(new byte[] { 1, 2 });
                Array got = its.Read(10);
                for (int i = 0; i < 5 && got == null; i++, got = its.Read(10))
                    one.Run(1000);
                for (int i = 0; i < 5 && !nothing.IsClosed; i++)
                {
                    nothing.Read(1);
                    one.Run(1000);
                }
                return isIdle + " " + got.Length + " " + nothing.IsClosed;
            });
            Same("a stream that the game writes late, and one that it closes early", end, "True 2 True");
        }
        foreach (int slice in new[] { 3000, 100, 20000 })
            Streams(pair, slice);
    }

    // A stream through three components, whose C# passes on what comes, in pieces at random. Somebody may end it.
    static void Streams(byte[] pair, int slice)
    {
        string bad = "";
        int bytes = 0,
            lost = 0,
            ended = 0;
        for (int seed = 0; seed < 100; seed++)
        {
            var random = new Random(seed);
            ComponentInstance[] ring = Ring(pair, 3, null);
            var into = new ComponentStream[3];
            var from = new ComponentStream[3];
            var held = new byte[3][];
            string end = End(() =>
            {
                for (int i = 0; i < 3; i++)
                    from[i] = (ComponentStream)ring[i].Call("double", ring[i].Stream("double", 0, out into[i]));
                int length = random.Next(2000),
                    written = 0,
                    stops = random.Next(4) == 0 ? random.Next(length + 1) : int.MaxValue;
                var got = new List<byte>();
                for (int turn = 0; turn < 100000; turn++)
                {
                    int i = random.Next(-1, 3);
                    if (i == -1)
                    {
                        if (!into[0].IsClosed && !into[0].IsBusy)
                        {
                            int n = Math.Min(length - written, random.Next(200));
                            if (written == length)
                                into[0].Close();
                            else
                            {
                                if (
                                    !into[0].Write(Enumerable.Range(written, n).Select(x => (byte)x).ToArray())
                                    && stops == int.MaxValue
                                )
                                    return "nobody reads";
                                written += n;
                            }
                        }
                    }
                    else
                    {
                        if (held[i] == null && !from[i].IsClosed)
                            held[i] = (byte[])from[i].Read(random.Next(1, 100));
                        if (i == 2)
                        {
                            if (held[i] != null)
                                got.AddRange(held[i]);
                            held[i] = null;
                            if (from[i].IsClosed)
                                break;
                            if (got.Count >= stops)
                            {
                                from[i].Close();
                                ended++;
                                break;
                            }
                        }
                        else if (!into[i + 1].IsClosed && !into[i + 1].IsBusy)
                        {
                            if (held[i] != null)
                                into[i + 1].Write(held[i]);
                            else if (from[i].IsClosed)
                                into[i + 1].Close();
                            held[i] = null;
                        }
                    }
                    ring[random.Next(3)].Run(random.Next(slice));
                }
                bytes += got.Count;
                for (int k = 0; k < got.Count; k++)
                    if (got[k] != (byte)(k * 8))
                        return "byte " + k + " is " + got[k];
                return got.Count >= Math.Min(stops, length) ? "right" : got.Count + " of " + length;
            });
            if (end == "right")
                continue;
            lost++;
            bad = bad == "" ? ", the first one: " + end : bad;
        }
        Console.WriteLine("  " + bytes + " bytes through three components, " + ended + " streams that the game ended");
        Same("streams through three components, slices to " + slice, lost + " of 100" + bad, "0 of 100");
    }

#if WASM_CONVERTED
    // ---- a module that says it came out of the converter

    // What a game does with it. Nothing but a WasmTrap may come out, or the word for a mistake of the game.
    static IEnumerable<(string, Func<object>)> Uses(World w)
    {
        ComponentInstance one = w.One;
        if (one.Has("late"))
        {
            ComponentCall a = one.Begin("slow-text", 1u),
                b = one.Begin("begin", 3u);
            ComponentStream units = null;
            yield return ("run", () => a.Run(20000) + " " + b.Run(20000));
            yield return ("answer", () =>
            {
                foreach (HostCall c in w.Waits)
                    if (!c.IsCancelled)
                        c.Done(1u);
                return null;
            });
            yield return ("rest", () => Rest(a, 20) + " " + Rest(b, 20));
            yield return ("add", () => one.Call("add", 1u));
            yield return ("give-up", () => one.Call("give-up", 5u));
            yield return ("nothing", () => units = one.Call("nothing", 5u) as ComponentStream);
            for (int i = 0; i < 3; i++)
                yield return ("units", () => units?.Read(3));
            yield return ("close", () =>
            {
                units?.Close();
                return null;
            });
            // This ends the component, so nothing after it would be tried.
            yield return ("lent", () => one.Call("lent", 1u));
        }
        else if (one.Has("double"))
        {
            ComponentStream into = null,
                from = null;
            ComponentResource box = null;
            yield return ("stream", () =>
                from = one.Call("double", one.Stream("double", 0, out into)) as ComponentStream
            );
            for (int i = 0; i < 3; i++)
            {
                yield return ("write", () => into?.IsBusy == false ? into.Write(new byte[100]) + "" : "busy");
                yield return ("run", () => one.Run(20000));
                yield return ("read", () =>
                    from?.Read(30)?.Length > 30 ? throw new Exception("more than the game asked for") : ""
                );
            }
            yield return ("close", () =>
            {
                into?.Close();
                return null;
            });
            yield return ("run", () => one.Run(20000));
            yield return ("end", () =>
            {
                from?.Close();
                return null;
            });
            yield return ("box", () => box = one.Call("[constructor]box", 5u) as ComponentResource);
            yield return ("number", () => box == null ? null : one.Call("[method]box.number", box));
            yield return ("drop", () =>
            {
                if (box != null)
                    one.Drop(box);
                return null;
            });
        }
        else
            yield return ("text", () => one.Call("g", "a text", 5u));
    }

    static readonly string[] s_Mistakes =
    {
        "the component waits for a function of C#",
        "the stream was closed or given away",
        "the component has not taken the last values yet",
        "a future needs its value before it is closed",
        "the resource is gone, or was only borrowed",
        "a resource of another type, or one that is gone or only borrowed",
        "not a stream or future of this component, or not free",
        "the component wants ",
        "a value of another type",
        "the type there is no stream and no future",
        "a future has one value",
    };

    // Files from the one with this number on. A line for each wrong end: file, what the game did, what came. lies.py ends the program after one that never ends, for nothing in C# can end a loop that asks the module again and again.
    static int Lies(string folder, int from)
    {
        string[] files = Directory.GetFiles(folder, "*.wasm").OrderBy(f => f, StringComparer.Ordinal).ToArray();
        for (int k = from; k < files.Length; k++)
        {
            World w = null;
            bool Look(string what, Func<object> act)
            {
                string bad = null;
                long bytes = GC.GetTotalMemory(false);
                var thread = new System.Threading.Thread(() =>
                {
                    try
                    {
                        act();
                    }
                    catch (WasmTrap) { }
                    catch (Exception e)
                    {
                        if (!s_Mistakes.Any(m => e.Message.StartsWith(m)))
                            bad = e.GetType().Name + ": " + e.Message.Split('\n')[0];
                    }
                })
                {
                    IsBackground = true,
                };
                thread.Start();
                bool ends = thread.Join(5000);
                if (!ends)
                    bad = "never ends";
                else if (
                    w != null
                    && w.Waits.Any(c => !c.IsCancelled && c.Arguments.FirstOrDefault() is Door d && d.IsGone)
                )
                    bad = "an object ended while a function of the game has it";
                else if (w != null && w.Store.BytesUsed < 0)
                    bad = "the store counts less than nothing";
                else if ((GC.GetTotalMemory(false) - bytes) >> 20 > 300)
                    bad = "makes more than 300 MB in C#";
                if (bad != null)
                    Console.WriteLine(Path.GetFileNameWithoutExtension(files[k]) + "\t" + what + "\t" + bad);
                if (!ends)
                    System.Threading.Thread.Sleep(60000);
                return bad == null;
            }

            Look("start", () =>
                w = new World(File.ReadAllBytes(files[k]), new Limits { Fuel = 40000000, Bytes = 64 << 20 }, true, true)
            );
            if (w == null)
                continue;
            IEnumerator<(string, Func<object>)> all = Uses(w).GetEnumerator();
            // The first calls begin before the first use.
            for (bool more = true; more; )
            {
                more = false;
                Look("begin", () => more = all.MoveNext());
                if (more)
                    Look(all.Current.Item1, all.Current.Item2);
            }
        }
        return 0;
    }
#endif

    // Components that call each other without end, on the thread that a phone gives to a game: 1 MB. A full stack ends the process, so this is one of its own.
    static int Deep(byte[] pair, int count, bool isShared, int kilobytes)
    {
        string end = "";
        var thread = new System.Threading.Thread(
            () =>
                end = End(() =>
                    Ring(pair, count, isShared ? new Store(new Limits { Fuel = 1L << 40 }) : null)[0]
                        .Call("down", 1000000u)
                ),
            kilobytes << 10
        );
        thread.Start();
        thread.Join();
        Console.WriteLine(end);
        return end.StartsWith("Limit") ? 0 : 1;
    }

    static int Main(string[] a)
    {
#if WASM_CONVERTED
        // convert OUT TOOL COMPONENT PLUGIN...
        if (a[0] == "convert")
        {
            var tool = new ComponentConverter(File.ReadAllBytes(a[2]), a.Skip(3).Select(File.ReadAllBytes).ToArray());
            while (!tool.Run(1000)) { }
            File.WriteAllBytes(a[1], tool.Result);
            return 0;
        }
#endif
        // deep FOLDER COUNT KILOBYTES [shared]
        if (a[0] == "deep")
            return Deep(File.ReadAllBytes(a[1] + "/pair.wasm"), int.Parse(a[2]), a.Length > 4, int.Parse(a[3]));
#if WASM_CONVERTED
        // lies FOLDER FROM: what lies.py made
        if (a[0] == "lies")
            return Lies(a[1], int.Parse(a[2]));
#endif
        // FOLDER known.txt [PART]
        foreach (string line in File.ReadAllLines(a[1]))
            if (line.StartsWith(which))
                known[line.Split('|')[0].Trim()] = false;
        Func<string, byte[]> file = name => File.ReadAllBytes(a[0] + "/" + name + ".wasm");
        string part = a.Length > 2 ? a[2] : "";
        if (part == "" || part == "results")
            Results(file("many"));
        if (part == "" || part == "objects")
            Objects(file("many"));
        if (part == "" || part == "hogs")
            Hogs(file("many"));
        if (part == "" || part == "slices")
            foreach (string name in new[] { "cross", "cross-async" })
            {
                Slices(name + ", whole calls", file(name), 1 << 20, 1 << 21);
                Slices(name + ", one call at a time", file(name), 1, 100, 1);
                Slices(name + ", the newest call ends first", file(name), 1, 100, 6, true);
                Slices(name + ", slices of 1 to 100", file(name), 1, 100);
                Slices(name + ", slices to 2,000", file(name), 100, 2000);
            }
        if (part == "" || part == "slices")
            Texts(file("texts"));
        if (part == "" || part == "sleeps")
        {
#if !WASM_CONVERTED
            s_Wasi = file("../wasi3");
#endif
            Sleeps(file("sleeper"));
        }
        if (part == "" || part == "pairs")
            Pairs(file("pair"));
        if (part == "")
            foreach (string name in known.Keys.Where(k => k != which + "deep" && !ran.Contains(k)))
            {
                wrong++;
                Console.WriteLine("WRONG known.txt: no test has the name " + name);
            }
        Console.WriteLine(which + tests + " tests, " + wrong + " wrong, " + faults + " known faults");
        return wrong == 0 ? 0 : 1;
    }
}
