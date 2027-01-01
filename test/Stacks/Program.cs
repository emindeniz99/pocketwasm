// stacks FILE.wasm COUNT [time]: calls of a module that stand still and go on in any order. C# computes what each task has to give.
using System;
using System.Diagnostics;
using System.IO;
using PocketWasm;
using BindingFlags = System.Reflection.BindingFlags;
using FieldInfo = System.Reflection.FieldInfo;

static class Program
{
    static int tests,
        wrong;

    static void Check(bool good, string name)
    {
        tests++;
        if (good)
            return;
        wrong++;
        Console.WriteLine("WRONG " + name);
    }

    static string End(Func<object> a)
    {
        try
        {
            return a().ToString();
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

    static int Deep(int n, int v)
    {
        return n == 0 ? v * 3 + 1 : Deep(n - 1, v + n) * 5 + n;
    }

    static int Task(int i)
    {
        int x = i;
        for (int n = (int)((uint)(i * 7) % 13) + 1; n > 0; n--)
        {
            x = x * 31 + n;
            if ((n & 3) == 0)
                x += Deep(5, x);
        }
        if (i % 5 == 0)
            x ^= Child(i);
        return x;
    }

    static int Child(int i)
    {
        int y = i * 3;
        for (int k = 3; k > 0; k--)
            y = y * 7 + k;
        return y;
    }

    static int Main(string[] a)
    {
#if !WASM_NO_GC && !WASM_NO_EXCEPTIONS || TRANSLATED
        if (a[0] == "official")
        {
            int bad = 0;
#if WASM_SWITCHING
            foreach (bool native in new[] { false, true })
#else
            const bool native = false;
#endif
            {
                foreach (long slice in new[] { long.MaxValue / 4, 7, 1 })
                    bad += Official.Run(a[1], slice, a.Length > 2 && a[2] == "why", native);
                bad += Official.Damage(a[1], a.Length > 2 && a[2] != "why" ? int.Parse(a[2]) : 200, native);
            }
#if WASM_SWITCHING && !WASM_NO_JOIN
            bad += Official.Left(a[1]);
#endif
#if TRANSLATED
            Owned(new Module(File.ReadAllBytes(Path.Combine(a[1], "owned.wasm"))), true);
            Console.WriteLine("stacks that belong to objects of a translated module: " + wrong + " wrong");
            bad += wrong;
#endif
            return bad > 0 ? 1 : 0;
        }
#endif
        var module = new Module(File.ReadAllBytes(a[0]));
        int count = int.Parse(a[1]);
        if (a.Length > 2)
            return Time(module, count);
        int turns = 0,
            all = 0;
        foreach (long slice in new[] { long.MaxValue / 4, 1000, 7, 1 })
            for (int seed = 1; seed < 6; seed++)
            {
                int few = slice < 1000 ? count / 20 : count;
                var one = Make(module, out Stacks stacks, new Limits { Fuel = 1L << 40, Bytes = 32 << 20 });
                one.Store.AnyOrder = true;
                Execution call = one.Begin("tasks", seed, few);
                long free = one.Store.BytesUsed;
                while (!call.Run(slice))
                    // The game calls the module in between.
                    if (turns++ % 100 == 0)
                        Check(one.Call("sum", 100) == 5050, "a call between two slices");
                int made = (int)((Global)one.Export("made")).Value,
                    ended = 0;
                bool good = true;
                for (int i = 0; i < made; i++)
                    if (one.Memory[4096 + i] == 1)
                    {
                        ended++;
                        good &= one.Memory.ReadInt(65536 + i * 4) == Task(i);
                    }
                all += ended;
                Check(
                    good && ended == call.Result && (few < 3000 || ended > few / 40),
                    "tasks " + seed + " in slices of " + slice
                );
#if !WASM_NO_SNAPSHOTS
                Check(
                    End(() => one.Save()) == "InvalidOperationException: a module of the store has stacks",
                    "no state is saved while stacks stand"
                );
#endif
                stacks.Stop();
                long left = one.Store.BytesUsed - free;
                Check(left < 8 << 20 && IsSaved(one), "nothing is left open: " + left);
                one.Memory.Write(0, new byte[512]);
                Check(end(one, stacks, "tasks", 9, 100).StartsWith("0"), "the same object once more");
            }
        Mistakes(module);
        string folder = Path.GetDirectoryName(a[0]);
        Groups(
            File.ReadAllBytes(Path.Combine(folder, "groups.wasm")),
            File.ReadAllBytes(Path.Combine(folder, "relay.wasm"))
        );
        Asks(new Module(File.ReadAllBytes(Path.Combine(folder, "asks.wasm"))));
#if !WASM_NO_SERVICES && !WASM_NO_HTTP
        Many(new Module(File.ReadAllBytes(Path.Combine(folder, "many.wasm"))));
#endif
#if WASM_ATOMICS
        Sleeps(new Module(File.ReadAllBytes(Path.Combine(folder, "sleeps.wasm"))));
#endif
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
        var store = new Store();
        var roots = new Instance(
            new Module(File.ReadAllBytes(Path.Combine(folder, "roots.wasm"))),
            Lowered.AddTo(new Stacks(store).AddTo(new Imports())),
            store
        );
        // The objects 1, 2 and 4: how many, and the sum of their numbers. Then also 5 and 6 of the stacks that run.
        long held = roots.Call("f");
        Check(held == 3 * 10000 + 7, "the objects that stacks hold: " + held);
        held = roots.Call("in a stack");
        Check(held == 5 * 10000 + 18, "and those of stacks that run: " + held);
#endif
#if !WASM_NO_EXCEPTIONS
        Thrown(new Module(File.ReadAllBytes(Path.Combine(folder, "thrown.wasm"))));
#endif
#if !WASM_NO_GC
        Owned(new Module(File.ReadAllBytes(Path.Combine(folder, "owned.wasm"))));
#endif
        Console.WriteLine(
            all + " tasks came to their end, paused " + turns + " times; " + tests + " tests, " + wrong + " wrong"
        );
        return wrong == 0 ? 0 : 1;

        string end(Instance one, Stacks stacks, string name, params long[] x)
        {
            return End(() =>
            {
                Execution call = one.Begin(name, x);
                return call.Run(1000000) ? "0 " + call.Result : "stays";
            });
        }
    }

#if !WASM_NO_EXCEPTIONS
    // An exception that only a call or a stack that stands still has in a register is there when it goes on, however many came and went meanwhile.
    static void Thrown(Module module)
    {
        var store = new Store(new Limits { Bytes = 4 << 20 }) { AnyOrder = true };
        var one = new Instance(module, new Stacks(store).AddTo(new Imports()), store);
        string got = End(() => one.Call("stack", 7, 50000));
        Check(got == "7", "an exception that a stack has: " + got);
        // The second call moves the first one away, and the third the second.
        Execution first = one.Begin("waits", 8, 1000),
            second = one.Begin("waits", 9, 1000);
        bool stands = !first.Run(500) && !second.Run(500);
        got = End(() => one.Call("waste", 50000));
        while (!first.Run(500)) { }
        while (!second.Run(500)) { }
        Check(
            stands && got == "1" && first.Result == 8 && second.Result == 9,
            "exceptions of paused calls: " + got + " " + first.Result + " " + second.Result
        );
    }
#endif

    static Instance Make(Module module, out Stacks stacks, Limits limits)
    {
        var store = new Store(limits);
        stacks = new Stacks(store);
        Imports imports = stacks.AddTo(new Imports());
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
        Lowered.AddTo(imports);
#endif
        return new Instance(module, imports, store);
    }

    static void Groups(byte[] file, byte[] relay)
    {
        foreach (long slice in new[] { long.MaxValue / 4, 3 })
        {
            Instance one = null;
            Stacks all = null;
            HostFunction back = c => one.Call("suspend");
            Instance made(Limits limits)
            {
                var store = new Store(limits);
                all = new Stacks(store);
                var imports = all.AddTo(new Imports())
                    .Add("two", new Instance(new Module(relay), new Stacks(store).AddTo(new Imports()), store))
                    .Add("game", "nothing", "i:", c => 0)
                    .Add("game", "back", ":", c => back(c));
                return new Instance(new Module(file), imports, store);
            }
            string ends(string name, params long[] x)
            {
                return End(() =>
                {
                    Execution call = one.Begin(name, x);
                    while (!call.Run(slice)) { }
                    return call.Result;
                });
            }
            one = made(new Limits { Fuel = 100000 });
            Check(ends("through") == 0x12A34B5 + "", "a suspend past another object's resume: " + ends("through"));
            ends("half");
            long used = one.Store.BytesUsed;
            Check(ends("half") == "0", "one ends with another inside");
            Check(one.Store.BytesUsed == used, "which ends too: " + (one.Store.BytesUsed - used));
            Check(
                ends("csharp") == "Trap: a function that is C# cannot be a stack",
                "a stack of C#: " + ends("csharp")
            );
            Check(ends("border") == "Trap: nobody resumed this one", "a suspend through C#: " + ends("border"));
            back = c =>
            {
                all.Stop();
                return 0;
            };
            Check(ends("border") == "0", "Stop while one runs: " + ends("border"));
            Check(ends("itself") == "Trap: the stack runs", "one that ends itself: " + ends("itself"));
#if !WASM_NO_EXCEPTIONS
            Check(ends("thrown") == "300", "exceptions that leave 300 stacks: " + ends("thrown"));
#endif
            // Wherever a stack begins or goes on, there is room or it is a limit.
            FieldInfo behind = typeof(Store).GetField("unclean", BindingFlags.NonPublic | BindingFlags.Instance);
            var limits = new[]
            {
                new Limits { Depth = 14, Fuel = 100000 },
                new Limits { Registers = 50, Fuel = 100000 },
            };
            foreach (Limits limit in limits)
            {
                int good = 0,
                    full = 0;
                for (int i = 0; i < 4000; i++)
                {
                    if (i % 100 == 0)
                        one = made(limit);
                    string got = ends("deep", i / 200, i / 2 % 100 / 4, i % 2);
                    // The array of the registers is longer than the limit, so nothing fails by itself when a stack goes behind it.
                    if ((int)behind.GetValue(one.Store) < 4096)
                        Check(false, "registers behind the limit");
                    if (got == "0" || got == "1")
                        good++;
                    else if (got == "Limit: call stack exhausted")
                        full++;
                    else
                        Check(false, "at the end of the room: " + got);
                }
                Check(good > 300 && full > 300, "room for " + good + ", none for " + full);
            }
        }
    }

    static int Answer(int asked)
    {
        return asked * 7919 ^ asked >> 3;
    }

    static int Sum(int id)
    {
        int sum = 0;
        for (int k = 0; k < 4; k++)
        {
            int below = Answer(id * 16 + 9);
            for (int n = 1; n <= id % 5; n++)
                below += n;
            sum = sum * 31 + Answer(id * 16 + k) + below;
#if !WASM_NO_TAIL_CALLS
            sum ^= Answer(id);
#endif
        }
        return sum;
    }

#if WASM_ATOMICS
    static void Sleeps(Module module)
    {
        long now = 0;
        var store = new Store { Now = () => now };
        var one = new Instance(module, new Stacks(store).AddTo(new Imports()), store);
        Execution call = one.Begin("f");
        Check(!call.Run(100000) && call.IsWaiting, "three sleep");
        now = 4999;
        Check(!call.Run(100000) && call.IsWaiting, "the time is not over");
        now = 5000;
        Check(!call.IsWaiting && call.Run(100000), "the time is over");
        string got = call.Result + "";
        for (int i = 0; i < 5; i++)
            got += " " + one.Memory.ReadInt(16 + i * 4);
        Check(got == "2222111 10 10 12 0 1", "who wakes up, and why: " + got);
        call = one.Begin("ends");
        Check(
            call.Run(100000) && call.Result == 11 && one.Memory.ReadInt(36) == 0 && one.Memory.ReadInt(40) == 10,
            "a stack that ended takes no wake-up: " + call.Result
        );
    }
#endif

#if !WASM_NO_SERVICES && !WASM_NO_HTTP
    // A module chooses how many stacks there are, how many wait, how deep it is and how wide a function. A step must not take longer for it.
    static void Many(Module module)
    {
        // The steps for the last argument, which says how often.
        long steps(string name, params long[] x)
        {
            long with = 0;
            for (int i = 0; i < 3; i++)
            {
                var one = Ready(module);
                // The first one compiles the functions.
                if (i == 1)
                    x[x.Length - 1] = 0;
                if (i == 2)
                    x[x.Length - 1] = 1000;
                one.Call("wide", 0);
                Execution call = one.Begin(name, x);
                Check(call.Run(long.MaxValue / 4), name + " comes to its end");
                with = i == 1 ? -call.Steps : with + call.Steps;
            }
            return with / 1000;
        }
        long few = steps("look", 10, 1, 1000),
            many = steps("look", 200000, 1, 1000);
        Check(few == many && few < 60, "stacks that do not wait cost nothing: " + few + " and " + many + " steps");
        // And no time: 2,000 looks at the one that waits are nothing beside making the others. A look at all of them each time takes some 50 times as long as making them, on a fast machine too.
        long alone = Fastest(module, 0),
            looked = Fastest(module, 2000);
        Check(looked < 5 * alone, "nor time: " + alone + " ticks without looks, and " + looked + " with them");
        few = steps("look", 0, 2000, 1000);
        Check(few >= 2000 && few < 2100, "those that wait cost a step each: " + few);
        few = steps("wide", 1000);
        Check(few >= 3000 >> 3 && few < 600, "registers behind the place where it suspends: " + few);
        few = steps("deep", 5, 1000);
        many = steps("deep", 5000, 1000);
        Check(many - few == 4995, "a wait below many calls: " + few + " and " + many);
        // In short slices the price ends some of them, and no answer may get lost there.
        foreach (long slice in new[] { 1, 3, 7, 40, 200 })
        {
            Execution call = Ready(module).Begin("deep", 50, 200);
            Check(
                End(() =>
                {
                    while (!call.Run(slice)) { }
                    return call.Result;
                }) == "200",
                "answers below many calls, in slices of " + slice
            );
        }
        var last = Ready(module);
        Execution next = last.Begin("next");
        Check(next.Run(100000) && next.Result == 2, "waits behind one that was given up: " + next.Result);
    }

    // The shortest of three runs: 200,000 stacks that do not wait, and so many looks beside them.
    static long Fastest(Module module, long looks)
    {
        long r = long.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            Execution call = Ready(module).Begin("look", 200000, 1, looks);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Check(call.Run(long.MaxValue / 4), "so many looks come to their end: " + looks);
            r = Math.Min(r, watch.ElapsedTicks);
        }
        return r;
    }

    static Instance Ready(Module module)
    {
        var store = new Store(new Limits { Bytes = 1 << 30 });
        var http = new WasiHttp(new HttpRules(), (q, answer) => { });
        return new Instance(
            module,
            http.AddTo(new Stacks(store).AddTo(new Imports()))
                .Add("game", "ask", ":", c =>
                {
                    c.Later();
                    return 0;
                })
                .Add("game", "now", ":i", c =>
                {
                    c.Later().Done(1);
                    return 0;
                }),
            store
        );
    }
#endif

    static void Asks(Module module)
    {
        var random = new Random(3);
        foreach (long slice in new[] { long.MaxValue / 4, 500, 7, 1 })
            for (int how = 0; how < 4; how++)
            {
                var store = new Store(new Limits { Fuel = 1 << 24, Bytes = 8 << 20 });
                var stacks = new Stacks(store);
                var asked = new System.Collections.Generic.List<(Pending Later, int What)>();
                int calls = 0;
                HostFunction thing = c => 5;
                var imports = stacks
                    .AddTo(new Imports())
                    .Add("game", "thing", null, c => thing(c))
                    .Add("game", "ask", "i:i", c =>
                    {
                        calls++;
                        int what = c.Int(0);
                        // Some answers come at once, and some while the function still runs.
                        if (how == 1 && what % 4 == 0)
                            return Answer(what);
                        Pending later = c.Later();
                        if (how == 2 && what % 3 == 0)
                            later.Done(Answer(what));
                        else
                            asked.Add((later, what));
                        return 0;
                    });
                var one = new Instance(module, imports, store);
                int n = slice < 100 ? 40 : 300,
                    frames = 0;
                Execution call = one.Begin("serve", n);
                while (!call.Run(slice))
                {
                    frames++;
                    if (call.IsWaiting)
                        Check(asked.Count > 0, "somebody waits for an answer");
                    // The oldest question gets its answer last, so the others must not wait for it.
                    for (
                        int k = random.Next(how == 3 ? 40 : 4);
                        k > 0 && asked.Count > 0 && (call.IsWaiting || slice > 100 || frames % 50 == 0);
                        k--
                    )
                    {
                        int i = asked.Count == 1 ? 0 : random.Next(1, asked.Count);
                        (Pending later, int what) = asked[i];
                        asked.RemoveAt(i);
                        later.Done(Answer(what));
                        Check(!call.IsWaiting, "an answer wakes the call");
                    }
                }
                bool good = true;
                for (int i = 0; i < n; i++)
                    good &= one.Memory.ReadInt(1024 + i * 4) == (i % 3 == 0 ? 50 : Sum(i));
                Check(
                    good && (call.Result > 0 || slice < long.MaxValue / 4 || how == 3),
                    "answers in any order, way " + how + ", slices of " + slice
                );
                Check(asked.Count == 0 && IsSaved(one), "nothing is left");

                string ends(string name, params long[] x)
                {
                    return End(() =>
                    {
                        Execution e = one.Begin(name, x);
                        for (int i = 0; i < 3000; i++)
                            if (e.Run(Math.Min(slice, 5000)))
                                return e.Result;
                        string r = e.IsWaiting ? "waits" : "no end";
                        e.Stop();
                        return r;
                    });
                }
                Check(ends("nobody") == "Trap: no stack waits for the game", "a wait for nothing: " + ends("nobody"));
                Check(
                    ends("one", 3) == "Trap: no stack waits for the game",
                    "one that waits for itself: " + ends("one", 3)
                );
                how = -1 - how;
                // The first call of a function compiles it, which counts.
                foreach (string name in new[] { "until", "circle", "give up" })
                    ends(name);
                stacks.Stop();
                asked.Clear();
                long used = store.BytesUsed;
                Check(ends("until") == "waits", "a call that waits: " + ends("until"));
                Check(ends("circle") == "no end", "one that asks in a circle: " + ends("circle"));
                Check(ends("give up") == "0", "a stack that ends while it waits: " + ends("give up"));
                stacks.Stop();
                Check(store.BytesUsed == used, "what stays of them");
                foreach (var late in asked)
                    late.Later.Done(1);
                asked.Clear();
                // Another call may do what this one waits for, so it looks again after each turn that a stack got, and only then.
                Execution first = one.Begin("until");
                while (!first.IsWaiting)
                    first.Run(slice);
                Check(ends("go on", 1) == "2" && first.IsWaiting, "a question that has no answer yet is no turn");
                Check(ends("one", 1) == "0" && !first.IsWaiting, "a turn in another call");
                while (!first.Run(slice)) { }
                stacks.Stop();
                asked.Clear();
                Execution both = one.Begin("waits too");
                while (!both.IsWaiting)
                    Check(!both.Run(slice), "it waits for an answer");
                asked[0].Later.Done(1);
                Check(!both.IsWaiting, "the answer is there");
                while (!both.Run(slice)) { }
                Check(both.Result == 221, "a stack that waits for the answer of another one: " + both.Result);
                stacks.Stop();
                asked.Clear();
                // What it costs to look, beside the number of those that wait: Many.
                long steps(string name)
                {
                    Execution e = one.Begin(name);
                    e.Run(100000);
                    e.Stop();
                    stacks.Stop();
                    return e.Steps;
                }
                Check(steps("until") > 140 && steps("give up") >= 160, "steps for a wait and for an end");
                asked.Clear();
                // What the stack waits for goes on when the call that asked is long over.
                Check(ends("one", 0) == "2", "a question that outlives its call");
                Check(ends("go on", 1) == "2", "no answer yet");
                asked[0].Later.Done(1);
                asked.Clear();
                Check(ends("go on", 1) == "2" && asked.Count == 1, "the next question");
                stacks.Stop();
                Check(ends("go on", 1) == "Trap: no such stack", "and the end");
                Check(
                    End(() => one.Call("one", 0))
                        .StartsWith("Trap: a C# function can only wait in a call that Begin made"),
                    "a question in a plain call"
                );
                // A trap in a plain call that C# makes for a stack goes through both, and says what it said first. Another stack stands beside.
                Check(ends("one", 1) == "0", "a stack that stands beside");
                thing = c => one.Call("suspends");
                string said = ends("one", 2);
                Check(said == "Trap: nobody resumed this one", "a trap through C#: " + said);
                Check(store.BytesUsed > used && ends("go on", 1) == "0", "the other one goes on");
                stacks.Stop();
                // An answer of the wrong kind is a trap in the stack that asked.
                Pending bad = null;
                thing = c =>
                {
                    bad = c.Later();
                    return 0;
                };
                Check(ends("one", 2) == "2", "it asks for an object");
                bad.Done(5);
#if !WASM_NO_GC
                Check(
                    ends("go on", 1).StartsWith("Trap: a C# function without a signature gave a number"),
                    "and gets a number"
                );
                Check(ends("go on", 1) == "Trap: no such stack", "which ends it");
#endif
                how = -1 - how;
            }
    }

    // A state is only saved when nothing stands.
    static bool IsSaved(Instance one)
    {
#if WASM_NO_SNAPSHOTS
        return true;
#else
        return End(() => one.Save().Length > 0) == "True";
#endif
    }

    static void Mistakes(Module module)
    {
        var limits = new Limits { Fuel = 1 << 24, Bytes = 8 << 20 };
        Instance one = Make(module, out Stacks stacks, limits);
        one.Store.AnyOrder = true;
        Execution last = null;
        string Ends(string name, params long[] x)
        {
            string r = Goes(name, x);
            last.Stop();
            stacks.Stop();
            return r;
        }
        string Goes(string name, params long[] x)
        {
            return End(() =>
            {
                Execution call = last = one.Begin(name, x);
                for (int i = 0; i < 1000; i++)
                    if (call.Run(100000))
                        return call.Result;
                return "no end";
            });
        }
#if !(WASM_COMPILED || WASM_SWITCHING)
        // Registers from 100 on hold what others left there. When there are more, they still do.
        const BindingFlags inside = BindingFlags.NonPublic | BindingFlags.Instance;
        FieldInfo rest = typeof(Store).GetField("unclean", inside),
            all = typeof(Store).GetField("Stack", inside);
        var need = typeof(Store).GetMethod("Need", inside);
        foreach (bool isClean in new[] { true, false })
        {
            var bare = new Store();
            int window = (int)rest.GetValue(bare);
            if (!isClean)
                rest.SetValue(bare, ((long[])all.GetValue(bare)).Length - 100);
            need.Invoke(bare, new object[] { 5000 });
            int from = ((long[])all.GetValue(bare)).Length - (int)rest.GetValue(bare);
            Check(isClean ? (int)rest.GetValue(bare) == window : from == 100, "what others left: " + from);
        }
#endif
        // The registers of the store grow once, and that room stays.
        End(() => one.Call("down", 100000));
        stacks.Stop();
        // Another call is paused all the time, and has to come through.
        Execution other = one.Begin("sum", 1000);
        other.Run(100);
        long free = one.Store.BytesUsed;
        void Same(string got, string want, string name)
        {
            Check(got == want, name + ": " + got);
            Check(one.Store.BytesUsed <= free + 20000, name + " leaves bytes: " + (one.Store.BytesUsed - free));
            free = Math.Max(free, one.Store.BytesUsed);
        }
        Same(Ends("turns", 10), "7", "ten turns");
        Same(Ends("one", 3, 0), "Trap: unreachable", "a trap in a stack");
        Same(Ends("one", 2, 0), "no end", "a stack without end");
        Same(Ends("one", 5, 100), "1", "one that suspends below 100 calls");
        Same(Ends("one", 5, 1000000), "Limit: call stack exhausted", "too deep");
        Same(Ends("one", 8, 0), "Trap: uninitialized element", "no such function");
        Same(Ends("one", 7, 0), "Trap: indirect call type mismatch", "a function of another type");
        Same(Ends("one", 6, 1), "Trap: the stack runs already", "one that resumes itself");
        Same(Ends("one", 10, 0), "Trap: undefined element", "beyond the table");
        Same(Ends("bomb", 4, 0).Split(':')[0], "Limit", "stacks without number");
        Same(
            Ends("bomb", 5, 1000),
            "Limit: too much memory: a stack, above Limits.Bytes",
            "deep stacks without number"
        );
        Same(Ends("never"), "no end", "made and ended without end");
        Same(Ends("suspend"), "Trap: nobody resumed this one", "suspend outside");
        Same(Ends("resume", 1), "Trap: no such stack", "no such stack");
        Same(Ends("resume", -1), "Trap: no such stack", "no such stack");
        Same(Ends("ended"), "Trap: no such stack", "a stack that ended");
        Same(Ends("own", 5), "Trap: no such stack", "nothing that somebody could own");
        // C# can make one too.
        int made = stacks.New(one.Function("keep"), 5);
        Same(Ends("resume", made), "1", "a stack that C# made");
        Same(End(() => stacks.New(one.Function("sum"), 5)), "Trap: indirect call type mismatch", "of another type");
        Same(End(() => stacks.New(null, 5)).Split(':')[0], "ArgumentNullException", "of nothing");
        Same(
            End(() => stacks.New(Make(module, out _, limits).Function("keep"), 5)),
            "ArgumentException: the function belongs to another store",
            "of another store"
        );
        // Stacks outlive the call that made them, and go on in a later one.
        Same(Goes("keep", 3), "0", "two stacks that stay");
        Same(Goes("one", 3, 0), "Trap: unreachable", "a trap beside them");
        for (int i = 1; i < 4; i++)
            Same(Goes("next"), i * 100 + 1 + "", "what they count in call " + i);
        Same(Goes("next"), "0", "they come to their end");
        Same(Goes("next"), "Trap: no such stack", "they are gone");
        Same(Goes("keep", 1000), "0", "two that nobody ends");
        long with = one.Store.BytesUsed;
        stacks.Stop();
        Check(one.Store.BytesUsed <= with - 600, "Stop ends them");
        stacks.Stop();
        Same(End(() => one.Call("turns", 1)), "7", "a plain call");
        stacks.Stop();
        // A call that is given up takes the stacks along that it runs, on the stack and beside it.
        for (int i = 0; i < 2; i++)
        {
            long before = one.Store.BytesUsed;
            Execution stopped = one.Begin("one", 2, 0);
            Check(!stopped.Run(1000), "one that a stack runs in");
            if (i > 0)
                Check(one.Begin("sum", 3).Run(1000), "another in its place");
            stopped.Stop();
            Check(one.Store.BytesUsed == before, "what it leaves: " + (one.Store.BytesUsed - before));
        }
        Execution left = one.Begin("wide", 100),
            right = one.Begin("wide", 200);
        for (int i = 0; i < 1000 && !(left.IsDone && right.IsDone); i++)
            (i % 2 == 0 ? left : right).Run(50);
        Check(left.Result == 5050 * 4 && right.Result == 20100 * 4, "two calls with vectors by turns");
        // A call can come back at another place: inside of a C# function that a module called, as the components do it. Only the core can do that, so the test moves the end of the stack.
        Execution moves = one.Begin("down", 20);
        moves.Run(300);
        Check(one.Begin("sum", 3).Run(1000) && !moves.IsDone, "another one in its place");
        FieldInfo top = typeof(Store).GetField("top", BindingFlags.NonPublic | BindingFlags.Instance);
        int was = (int)top.GetValue(one.Store);
        // So that the core clears registers from a low place on.
        one.Call("turns", 1);
        stacks.Stop();
        top.SetValue(one.Store, was + 200);
        Check(moves.Run(100000) && moves.Result == 210 + 500500, "a call that goes on 200 registers higher");
        top.SetValue(one.Store, was);
        // What was made and is gone counts nothing.
        long used = one.Store.BytesUsed;
        for (int i = 0; i < 20; i++)
            Ends(i % 2 == 0 ? "turns" : "one", i % 2 == 0 ? new long[] { 5 } : new long[] { 5, 100 });
        Check(one.Store.BytesUsed == used, "bytes that stay: " + (one.Store.BytesUsed - used));
        // Turns cost steps, or a module makes much work of few: 60 for each round.
        var turned = (Global)one.Export("turned");
        turned.Value = 0;
        Execution call = one.Begin("turns", int.MaxValue);
        for (int i = 0; i < 100; i++)
            call.Run(10000);
        Check(turned.Value > 15000 && turned.Value < 18500, "turns for a million steps: " + turned.Value);
        call.Stop();
        while (!other.Run(100)) { }
        Check(other.Result == 500500, "the other call");
    }

#if !WASM_NO_GC || TRANSLATED
    // small: the module is one of tools/lower, whose collector lets more stacks wait.
    static void Owned(Module module, bool small = false)
    {
        foreach (long slice in new[] { long.MaxValue / 4, 7 })
        {
            Instance one = Make(
                module,
                out Stacks stacks,
                new Limits { Bytes = small ? 16 << 20 : 2 << 20, Fuel = 1L << 40 }
            );
            long result(string name, int n)
            {
                Execution call = one.Begin(name, n);
                while (!call.Run(slice)) { }
                return call.Result;
            }
            // The first one of all, so it has the number that a new stack would get.
            Check(result("waits", small ? 9000 : 1000) == 78, "one that waits for another");
            Check(result("many", 100000) == 100000, "stacks that live as long as an object");
            Check(
                ((Global)one.Export("highest")).Value < (small ? 5000 : 200),
                "stacks that nobody has: " + ((Global)one.Export("highest")).Value
            );
            Check(result("number", 0) == 9001, "one that belongs to a number");
#if !WASM_NO_GC
            one.Store.Collect();
#endif
            if (small)
            {
                // The collector of a translated module knows its own objects only, so this stack stays.
                int number = (int)one.Call("owns", one.Store.Reference("an object of C#"));
                one.Call("lower.collect");
                Check(one.Call("goes", number) == 77002, "a stack that belongs to an object of C#");
                // 7 is a place where this module has no object. It may be one of another module, which nobody can ask.
                number = (int)one.Call("owns", 7);
                one.Call("lower.collect");
                Check(one.Call("goes", number) == 77002, "a stack that belongs to an object of another module");
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
                // Two of them in one store have their objects at the same places. What the first one lets go says nothing about the stacks of the second, which stands in the middle of its work.
                Instance other = new Instance(module, Lowered.AddTo(stacks.AddTo(new Imports())), one.Store);
                one.Store.AnyOrder = true;
                Execution half = other.Begin("many", 3000);
                for (int i = 0; i < 20; i++)
                {
                    half.Run(5000);
                    result("many", 100);
                    one.Call("lower.collect");
                }
                bool isHalf = !half.IsDone;
                while (!half.Run(slice)) { }
                Check(isHalf && half.Result == 3000, "the stacks of another instance: " + half.Result);
#endif
            }
            Check(result("many", 1000) == 1000, "after a collection between two calls");
            stacks.Stop();
#if !WASM_NO_SNAPSHOTS
            Check(one.Save().Length > 0, "all are gone");
#endif
        }
    }
#endif

    static int Time(Module module, int count)
    {
        Instance one = Make(module, out Stacks stacks, new Limits { Fuel = long.MaxValue / 4 });
        for (int round = 0; round < 4; round++)
        {
            Execution call = one.Begin("turns", count);
            var w = Stopwatch.StartNew();
            call.Run(long.MaxValue / 4);
            Console.WriteLine(
                "a resume and a suspend: "
                    + (w.Elapsed.TotalMilliseconds * 1000000 / count).ToString("0")
                    + " ns, "
                    + call.Steps
                    + " steps"
            );
        }
        return 0;
    }
}
