// stacks FILE.wasm COUNT [time]: calls of a module that stand still and go on in any order. C# computes what each task has to give.
using System;
using System.Diagnostics;
using System.IO;
using WasmCore;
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
#if !WASM_NO_GC && !WASM_NO_EXCEPTIONS
        if (a[0] == "official")
            return
                Official.Run(a[1], long.MaxValue / 4, a.Length > 2) + Official.Run(a[1], 7) + Official.Run(a[1], 1) > 0
                ? 1
                : 0;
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
                Execution call = one.Begin("tasks", seed, few);
                long free = one.Store.BytesUsed;
                while (!stacks.Run(call, slice))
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
                Check(
                    End(() => one.Save()) == "InvalidOperationException: a module of the store has stacks",
                    "no state is saved while stacks stand"
                );
                stacks.Stop();
                long left = one.Store.BytesUsed - free;
                Check(left < 8 << 20 && End(() => one.Save().Length > 0) == "True", "nothing is left open: " + left);
                one.Memory.Write(0, new byte[512]);
                Check(end(one, stacks, "tasks", 9, 100).StartsWith("0"), "the same object once more");
            }
        Mistakes(module);
#if !WASM_NO_GC
        Owned(new Module(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(a[0]), "owned.wasm"))));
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
                return stacks.Run(call, 1000000) ? "0 " + call.Result : "stays";
            });
        }
    }

    static Instance Make(Module module, out Stacks stacks, Limits limits)
    {
        stacks = new Stacks();
        return new Instance(module, stacks.AddTo(new Imports()), new Store(limits));
    }

    static void Mistakes(Module module)
    {
        var limits = new Limits { Fuel = 1 << 24, Bytes = 8 << 20 };
        Instance one = Make(module, out Stacks stacks, limits);
        string Ends(string name, params long[] x)
        {
            string r = Goes(name, x);
            stacks.Stop();
            return r;
        }
        string Goes(string name, params long[] x)
        {
            return End(() =>
            {
                Execution call = one.Begin(name, x);
                for (int i = 0; i < 1000; i++)
                    if (stacks.Run(call, 100000))
                        return call.Result;
                return "no end";
            });
        }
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
        Same(Ends("bomb", 5, 1000), "Limit: too much memory: a paused call", "deep stacks without number");
        Same(Ends("never"), "no end", "made and ended without end");
        Same(Ends("suspend"), "Trap: nobody resumed this one", "suspend outside");
        Same(Ends("resume", 1), "Trap: no such stack", "no such stack");
        Same(Ends("resume", -1), "Trap: no such stack", "no such stack");
        Same(Ends("ended"), "Trap: no such stack", "a stack that ended");
        Same(Ends("own", 5), "Trap: no such stack", "nothing that somebody could own");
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
        Same(
            End(() => one.Call("turns", 1)),
            "Trap: a module can only use stacks in a call that Stacks.Run goes on with",
            "a plain call"
        );
        Same(
            End(() => one.Begin("turns", 1).Run(1000)),
            "Trap: a module can only use stacks in a call that Stacks.Run goes on with",
            "without the class"
        );
        // A call can come back at another place: inside of a C# function that a module called, as the components do it. Only the core can do that, so the test moves the end of the stack.
        Execution moves = one.Begin("down", 20);
        moves.Run(300);
        Check(one.Begin("sum", 3).Run(1000) && !moves.IsDone, "another one in its place");
        FieldInfo top = typeof(Store).GetField("top", BindingFlags.NonPublic | BindingFlags.Instance);
        int was = (int)top.GetValue(one.Store);
        top.SetValue(one.Store, was + 77);
        Check(moves.Run(100000) && moves.Result == 210 + 500500, "a call that goes on 77 registers higher");
        top.SetValue(one.Store, was);
        // What was made and is gone counts nothing.
        long used = one.Store.BytesUsed;
        for (int i = 0; i < 20; i++)
            Ends(i % 2 == 0 ? "turns" : "one", i % 2 == 0 ? new long[] { 5 } : new long[] { 5, 100 });
        Check(one.Store.BytesUsed == used, "bytes that stay: " + (one.Store.BytesUsed - used));
        // Turns cost steps, or a module makes much work of few: 105 for each round.
        var turned = (Global)one.Export("turned");
        turned.Value = 0;
        Execution call = one.Begin("turns", int.MaxValue);
        for (int i = 0; i < 100; i++)
            stacks.Run(call, 10000);
        Check(turned.Value > 9000 && turned.Value < 11000, "turns for a million steps: " + turned.Value);
        stacks.Stop();
        Check(call.IsDone, "stopped");
        while (!other.Run(100)) { }
        Check(other.Result == 500500, "the other call");
    }

#if !WASM_NO_GC
    static void Owned(Module module)
    {
        foreach (long slice in new[] { long.MaxValue / 4, 7 })
        {
            Instance one = Make(module, out Stacks stacks, new Limits { Bytes = 2 << 20, Fuel = 1L << 40 });
            long result(string name, int n)
            {
                Execution call = one.Begin(name, n);
                while (!stacks.Run(call, slice)) { }
                return call.Result;
            }
            Check(result("many", 100000) == 100000, "stacks that live as long as an object");
            Check(
                ((Global)one.Export("highest")).Value < 200,
                "stacks that nobody has: " + ((Global)one.Export("highest")).Value
            );
            Check(result("waits", 1000) == 77, "one that waits for another");
            one.Store.Collect();
            Check(result("many", 1000) == 1000, "after a collection between two calls");
            stacks.Stop();
            Check(one.Save().Length > 0, "all are gone");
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
            stacks.Run(call, long.MaxValue / 4);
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
