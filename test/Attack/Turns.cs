#if !WASM_NO_PAUSE && !WASM_NO_STACKS && !WASM_NO_JOIN
// Attacks on Stacks and on paused calls that go on in any order: attack stacks FOLDER [known.txt]. FOLDER: the modules of programs/stacks, which stacks.sh made.
using System;
using System.Diagnostics;
using PocketWasm;

static class Turns
{
    sealed class World
    {
        public Stacks Stacks;
        public Store Store;
        public Instance One;
        public HostFunction H = c => 0;

        public World(Module module, Limits limits = null)
        {
            Store = new Store(limits ?? new Limits());
            Stacks = new Stacks(Store);
            var joiner = new Joiner { Imports = Stacks.AddTo(new Imports()) };
            One = new Instance(
                module,
                joiner.AddTo(Stacks.AddTo(new Imports())).Add("e", "h", "i:i", c => H(c)),
                Store
            );
        }

        // How a call ends, and what it gives.
        public string Call(string name, params long[] x)
        {
            return Slices(name, long.MaxValue / 4, x);
        }

        public string Slices(string name, long steps, params long[] x)
        {
            try
            {
                Execution call = One.Begin(name, x);
                for (int i = 0; i < 1000000; i++)
                    if (call.Run(steps))
                        return call.Result.ToString();
                call.Stop();
                return "no end";
            }
            catch (WasmTrap e)
            {
                return e.Kind + ": " + e.Message;
            }
            catch (Exception e)
            {
                return e.GetType().Name + ": " + e.Message;
            }
            finally
            {
                Stacks.Stop();
            }
        }
    }

    public static void All(string folder, Tests t)
    {
        Func<string, byte[]> file = name => System.IO.File.ReadAllBytes(folder + "/" + name + ".wasm");
        var module = new Module(file("stacks"));
        Module work = null;
        try
        {
            work = new Module(file("work"));
        }
        catch (WasmTrap e) when (e.Message.IndexOf("took out of this build") >= 0)
        {
            t.Note("  without the work: " + e.Message);
        }
        Gone(t, module, file);
#if !WASM_COMPILED
        // A function that was compiled to C# would not stop in the middle of these.
        Many(t, module);
#endif
        Wishes(t, module);
        if (work != null)
        {
            Side(t, work);
            Tasks(t, work);
            Counts(t, work);
        }
        Limits_(t, module);
        Twice(t, module);
        Hosts(t, module, new Module(file("hosts")));
    }

    // ---- thousands of calls in any order

    sealed class Job
    {
        public Execution Run;
        public Pending Waits;
        public string Want;
        public string Name;
    }

    static readonly string[] works =
    {
        "work0",
        "work1",
        "work2",
        "work3",
        "work4",
        "work5",
        "work6",
        "work7",
        "work8",
        "work9",
    };

    static string End(Func<string> a)
    {
        try
        {
            return a();
        }
        catch (WasmTrap e)
        {
            return e.Kind + ": " + e.Message;
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message;
        }
    }

    static Instance Work(Module module, Store store, HostFunction pause)
    {
        return new Instance(module, new Stacks(store).AddTo(new Imports()).Add("p", "pause", ":", pause), store);
    }

    static void Side(Tests t, Module module)
    {
        // What each call gives alone, in one go.
        var alone = new System.Collections.Generic.Dictionary<long, string>();
        Instance single = Work(module, new Store(), c => 0);
        Func<int, int, string> want = (f, x) =>
        {
            long key = (long)f << 32 | (uint)x;
            if (!alone.TryGetValue(key, out string s))
                alone[key] = s = End(() => single.Call(works[f], x).ToString());
            return s;
        };
        var random = new Random(11);
        string bad = "";
        var store = new Store();
        Job now = null;
        bool may = false;
        int compiled = 0;
        HostFunction pause = c =>
        {
            // Below a function that was compiled to C# it is a trap, and the call goes on at once.
            try
            {
                if (may && random.Next(3) > 0)
                    now.Waits = c.Later();
            }
            catch (WasmTrap e) when (e.Message.IndexOf("compiled to C#") >= 0)
            {
                compiled++;
            }
            return 0;
        };
        Instance one = Work(module, store, pause);
        int ended = 0,
            stopped = 0,
            trapped = 0,
            whole = 0,
            waited = 0;
        for (int round = 0; round < 2 && bad == ""; round++)
        {
            var jobs = new Job[3000];
            for (int step = 0; step < 60000 && bad == ""; step++)
            {
                int k = random.Next(jobs.Length);
                if (jobs[k] == null)
                {
                    int f = random.Next(works.Length),
                        x = random.Next(4000);
                    jobs[k] = new Job
                    {
                        Run = one.Begin(works[f], x),
                        Want = want(f, x),
                        Name = works[f] + "(" + x + ")",
                    };
                }
                now = jobs[k];
                if (random.Next(300) == 0)
                {
                    now.Run.Stop();
                    if (End(() => now.Run.Run(5).ToString()).IndexOf("InvalidOperation") != 0)
                        bad = "a call that was stopped goes on";
                    jobs[k] = null;
                    stopped++;
                    continue;
                }
                if (random.Next(60) == 0)
                {
                    int f = random.Next(works.Length),
                        x = random.Next(4000);
                    string got = End(() => one.Call(works[f], x).ToString());
                    if (got != want(f, x))
                        bad = works[f] + "(" + x + ") whole gives " + got + ", want " + want(f, x);
                    whole++;
                }
                if (random.Next(500) == 0)
                    Collect(store);
                if (now.Waits != null)
                {
                    long before = now.Run.Steps;
                    if (random.Next(3) == 0)
                    {
                        if (now.Run.Run(1000) || !now.Run.IsWaiting || now.Run.Steps != before)
                            bad = now.Name + " goes on without its result";
                        continue;
                    }
                    now.Waits.Done();
                    now.Waits = null;
                    waited++;
                }
                may = true;
                bool done = false;
                string end = End(() =>
                {
                    done = now.Run.Run(random.Next(5) == 0 ? random.Next(3) : random.Next(1, 1500));
                    return done ? now.Run.Result.ToString() : "";
                });
                may = false;
                if (end == "")
                    continue;
                jobs[k] = null;
                if (done)
                    ended++;
                else
                    trapped++;
                if (end != now.Want)
                    bad = now.Name + " gives " + end + ", alone " + now.Want;
                if (!now.Run.IsDone)
                    bad = now.Name + " ended and says it did not";
            }
            foreach (Job j in jobs)
                j?.Run.Stop();
        }
        t.Same("paused calls in any order give what each gives alone", bad, "");
        // Now with calls that let nothing grow, to the byte.
        Collect(store);
        long free = store.BytesUsed;
        for (int n = 0; n < 3; n++)
        {
            var many = new Execution[2000];
            for (int k = 0; k < many.Length; k++)
                many[k] = one.Begin(works[k % 2], 23 * k + 1);
            for (int k = 0; k < 20000; k++)
                many[random.Next(many.Length)].RunSome(random.Next(200));
            foreach (Execution x in many)
                x.Stop();
        }
        t.Same("bytes that stay after them", store.BytesUsed - free + "", "0");
        t.Note(
            "  "
                + ended
                + " calls ended, "
                + trapped
                + " trapped, "
                + stopped
                + " stopped, "
                + whole
                + " whole ones between, "
                + waited
                + " waits"
        );
    }

    static void Collect(Store store)
    {
#if !WASM_NO_GC
        store.Collect();
#endif
    }

    static void RunSome(this Execution x, long steps)
    {
        if (!x.IsDone)
            x.Run(steps);
    }

    // The same work as stacks that a module goes on with at random, whole and in slices, while calls of C# are paused in the same store.
    static void Tasks(Tests t, Module module)
    {
        Instance single = Work(module, new Store(), c => 0);
        int all = 0,
            refused = 0,
            slices = 0;
        foreach (long steps in new[] { long.MaxValue / 4, 20000, 300, 1 })
        {
            string bad = "";
            var store = new Store(new Limits { Fuel = 1L << 50 });
            var stacks = new Stacks(store);
            // The function "suspend" of stacks-1 under the name of the other one.
            var passes = new Instance(
                new Module(new Build().Type().Add(2, "stacks-1", "suspend", 0, 0).Export("s", 0, 0).Bytes()),
                stacks.AddTo(new Imports()),
                store
            );
            var one = new Instance(module, stacks.AddTo(new Imports()).Add("p", "pause", passes.Export("s")), store);
            Instance plain = Work(module, store, c => 0);
            var random = new Random(3);
            var beside = new Execution[20];
            for (int round = 0; round < 2 && bad == ""; round++)
            {
                Execution call = one.Begin("tasks", 5 + round, steps < 1000 ? 6000 : 60000);
                string end = End(() =>
                {
                    while (!call.Run(steps))
                    {
                        if (slices++ % 7 > 0)
                            continue;
                        int k = random.Next(beside.Length);
                        if (beside[k] == null || beside[k].IsDone)
                            beside[k] = plain.Begin("work" + random.Next(6), random.Next(4000));
                        beside[k].Run(random.Next(400));
                        if (random.Next(50) == 0)
                            Collect(store);
                    }
                    return "done";
                });
                // Nothing can suspend itself below such a function, so there the call ends.
                if (end.IndexOf("compiled to C#") >= 0)
                {
                    refused++;
                    break;
                }
                if (end != "done")
                    bad = end;
                int made = (int)((Global)one.Export("made")).Value,
                    ended = 0;
                for (int i = 0; i < made && bad == ""; i += 2)
                    if (one.Memory[8192 + i] == 1)
                    {
                        ended++;
                        // A child has the next number, and is done before.
                        for (int k = i; k < i + (i % 7 == 0 ? 2 : 1); k++)
                        {
                            string got = one.Memory.ReadInt(131072 + k * 4).ToString(),
                                want = single.Call(works[k % 6], k).ToString();
                            if (got != want)
                                bad = "task " + k + " gives " + got + ", alone " + want;
                        }
                    }
                all += ended;
                if (bad == "" && (ended == 0 || !call.IsDone))
                    bad = "nothing came to its end";
                one.Memory.Write(0, new byte[131072]);
                ((Global)one.Export("made")).Value = 0;
            }
            foreach (Execution x in beside)
                x?.Stop();
            t.Same("stacks in slices of " + (steps > 1 << 30 ? "any number of" : steps + "") + " steps", bad, "");
        }
        t.Note(
            "  "
                + all
                + " tasks came to their end, in "
                + slices
                + " slices"
                + (refused > 0 ? ", " + refused + " calls met a function compiled to C#" : "")
        );
    }

    // A call takes as many steps in slices as in one go, and as many of the fuel as a plain call.
    static void Counts(Tests t, Module module)
    {
        var random = new Random(2);
        Instance one = Work(module, new Store(), c => 0);
        string bad = "";
        for (int n = 0; n < 300 && bad == ""; n++)
        {
            // Those that make no objects: a collection takes steps, and comes when it is needed.
            string f = works[new[] { 0, 1, 4, 5, 8 }[n % 5]];
            // Odd, because work5 lets a table grow for some even ones, and the price of that is its size.
            int x = random.Next(1500) * 2 + 1;
            // So that nothing has to be compiled any more.
            one.Call(f, x);
            Execution whole = one.Begin(f, x);
            whole.Run(long.MaxValue / 4);
            foreach (int most in new[] { 2, 50, 5000 })
            {
                Execution parts = one.Begin(f, x);
                while (!parts.Run(random.Next(most))) { }
                if (parts.Steps != whole.Steps)
                    bad +=
                        f
                        + "("
                        + x
                        + ") takes "
                        + parts.Steps
                        + " in slices below "
                        + most
                        + ", "
                        + whole.Steps
                        + " whole; ";
            }
        }
        t.Same("steps in slices", bad, "");
    }

    // At the end of the memory of a store: stacks without number, and deep ones. Afterwards the store holds what it held.
    static void Limits_(Tests t, Module module)
    {
        string bad = "";
        for (int n = 0; n < 40; n++)
        {
            var w = new World(module, new Limits { Bytes = 1500000 + n * 1111, Fuel = 1L << 40 });
            w.Call("many", 10);
            long free = w.Store.BytesUsed;
            string end = w.Slices("many", n % 2 == 0 ? 1000 : long.MaxValue / 4, 1 << 30);
            if (end.IndexOf("Limit: too much memory") != 0)
                bad = "stacks without number end with " + end;
            long left = w.Store.BytesUsed - free;
            if (left != 0)
                bad = "after stacks without number " + left + " bytes stay";
            if (w.Call("many", 10) != "1")
                bad = "the store does not work afterwards";
        }
        t.Same("stacks without number", bad, "");
    }

    // Stacks where they do not belong.
    static void Twice(Tests t, Module module)
    {
        var w = new World(module);
        Execution call = w.One.Begin("lasts", 0);
        t.Same("a call that stays", call.Run(500) + "", "False");
#if !WASM_NO_SNAPSHOTS
        t.Same(
            "a state while stacks are there",
            End(() => w.One.Save().Length + ""),
            "InvalidOperationException: a module of the store has stacks"
        );
#endif
        t.Same("another call with stacks of the same object", w.One.Begin("lasts", 0).Run(500) + "", "False");
        t.Same("the first one goes on", End(() => call.Run(500) + ""), "False");
        call.Stop();
        t.Same("a new call after it", w.Call("many", 3), "1");
        // By a second instance: numbers are those of the object, not of a module.
        var second = new Instance(
            module,
            new Joiner { Imports = null }
                .AddTo(w.Stacks.AddTo(new Imports()))
                .Add("e", "h", "i:i", c => 0),
            w.Store
        );
        t.Same(
            "a plain call of another instance",
            End(() => w.One.Call("make", 1) + " " + second.Call("resume", 1) + " " + second.Call("resume", 2)),
            "Trap: no such stack"
        );
        t.Same("and the stack that there was", End(() => second.Call("resume", 1) + ""), "0");
        w.Stacks.Stop();
        // C# that a stack called gives up the others, goes on with its own call, stops it, or resumes a stack that runs.
        foreach (int what in new[] { 0, 1, 2, 3 })
        {
            long free = w.Store.BytesUsed;
            Execution main = null;
            string said = "";
            w.H = c =>
            {
                said = End(() =>
                {
                    if (what == 0)
                        w.Stacks.Stop();
                    else if (what == 1)
                        main.Run(100);
                    else if (what == 2)
                        main.Stop();
                    else
                        return w.One.Call("resume", 1) + "";
                    return "nothing";
                });
                return 0;
            };
            string end = "";
            for (int n = 0; n < 3; n++)
            {
                if (n == 2)
                    free = w.Store.BytesUsed;
                end = End(() =>
                {
                    main = w.One.Begin("asked", 1);
                    main.Run(100000);
                    return main.IsDone ? main.Result + "" : "stays";
                });
                w.Stacks.Stop();
            }
            string name =
                new[] { "Stacks.Stop", "Execution.Run", "Execution.Stop", "a plain call" }[what] + " below a stack";
            t.Same(name, end, what == 0 ? "Trap: no such stack" : "41");
            t.Same(
                name + ", what is said",
                said.Split(':')[0],
                what == 0 ? "nothing"
                    : what == 3 ? "Trap"
                    : "InvalidOperationException"
            );
            t.Same(name + ", bytes", w.Store.BytesUsed - free + "", "0");
        }
    }

    static void Gone(Tests t, Module module, Func<string, byte[]> file)
    {
        byte[] child = file("child"),
            other = file("other");
        foreach (bool comes in new[] { false, true })
        foreach (bool first in new[] { true, false })
        {
            var w = new World(module);
            w.One.Memory.Write(1000, child);
            w.One.Memory.Write(2000, other);
            string end = w.Call("gone", child.Length, comes ? other.Length : 0, first ? 1 : 0),
                did = w.One.Memory.ReadInt(3000) + " " + w.One.Memory.ReadInt(3004) + " " + w.One.Memory.ReadInt(3008);
            t.Same(
                "a stack of a module that goes"
                    + (first ? " while it stands still" : " before it begins")
                    + (comes ? ", and another one comes" : ""),
                end + "; " + did + "; " + w.One.Memory.ReadInt(3100),
                // It stays until the stack is over, which has one turn less when it begins later.
                "0; 1 50 " + (first ? 7 : 0) + "; 0"
            );
        }
    }

    // How many times as long one of many takes as one of few. The load of the machine changes both; so the best of some tries.
    static double Ratio(Func<int, double> time, int few, int many)
    {
        double a = double.MaxValue,
            b = double.MaxValue;
        for (int n = 0; n < 5; n++)
        {
            a = Math.Min(a, time(few));
            b = Math.Min(b, time(many));
        }
        return b / a;
    }

    static double Seconds(Action a)
    {
        var watch = Stopwatch.StartNew();
        a();
        return watch.Elapsed.TotalSeconds;
    }

    static void Many(Tests t, Module module)
    {
        // The end of a call with n stacks, for each of them.
        double ends = Ratio(
            n =>
            {
                var w = new World(module, new Limits { Fuel = 1L << 40 });
                Execution call = w.One.Begin("last", n, 1 << 30);
                while (((Global)w.One.Export("n")).Value == 0)
                    call.Run(20000);
                return Seconds(w.Stacks.Stop) / n;
            },
            3000,
            48000
        );
        t.Check(
            "the end of 48,000 stacks",
            ends < 5,
            "each takes " + ends.ToString("0") + " times as long as one of 3,000"
        );
        // A million steps that make a stack behind n others and end it.
        double last = Ratio(
            n =>
            {
                var w = new World(module, new Limits { Fuel = 1L << 40 });
                Execution call = w.One.Begin("last", n, 1 << 30);
                while (((Global)w.One.Export("n")).Value == 0)
                    call.Run(20000);
                double time = Seconds(() => call.Run(100000));
                w.Stacks.Stop();
                return time;
            },
            300,
            48000
        );
        t.Check(
            "to end a stack behind 48,000",
            last < 5,
            "takes " + last.ToString("0") + " times as long as behind 300, for as many steps"
        );
    }

    // C# resumes a stack in a plain call of its own, in the middle of the call that made it. It has its one turn then, and none later.
    static void Wishes(Tests t, Module module)
    {
        foreach (long steps in new[] { long.MaxValue / 4, 1000 })
        {
            var w = new World(module);
            w.H = c =>
            {
                try
                {
                    return w.One.Call("resume", c.Int(0));
                }
                catch (WasmTrap)
                {
                    return 5;
                }
            };
            t.Same("a resume through C#" + (steps == 1000 ? ", in slices" : ""), w.Slices("wish", steps), "1000");
        }
    }

    // A C# function in the table is no stack: it has nothing that could stand still.
    static void Hosts(Tests t, Module module, Module hosts)
    {
        var w = new World(module);
        new Instance(
            hosts,
            w.Stacks.AddTo(new Imports())
                .Add("env", "table", w.One.Export("table"))
                .Add("e", "wait", "i:", c =>
                {
                    c.Later();
                    return 0;
                }),
            w.Store
        );
        foreach (int place in new[] { 8, 9 })
            t.Same(
                "a function of C# as a stack",
                w.Slices("two", 100000, place, 1),
                "Trap: a function that is C# cannot be a stack"
            );
    }
}
#endif
