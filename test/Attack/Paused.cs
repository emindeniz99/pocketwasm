// With PAUSE=1 each call runs in slices, some of 0 steps, and C# functions give some results later. Between the slices the store collects, and other calls into it begin, pause, end or are stopped. The results have to be what they are in one go.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using PocketWasm;
using static Build;

static class Paused
{
    static readonly bool on = System.Environment.GetEnvironmentVariable("PAUSE") == "1";

    [ThreadStatic]
    static Random random;

    [ThreadStatic]
    static bool may;
    static long pauses,
        waits;
    public static string Shown
    {
        get { return on ? ", paused " + pauses + " times and waited " + waits + " times" : ""; }
    }

#if !WASM_NO_PAUSE
    sealed class Noise
    {
        public Instance One;
    }

    static readonly ConditionalWeakTable<Store, Noise> noise = new ConditionalWeakTable<Store, Noise>();
    static Module module;

    [ThreadStatic]
    static List<KeyValuePair<Pending, long[]>> later;

    // junk(n): calls itself n times, each with 40 variables full of numbers, and gives n.
    static Module Junk()
    {
        var code = new List<object>();
        for (int i = 1; i < 40; i++)
        {
            code.Add(0x42);
            code.Add(S(0x7777777777770001 + i * 2));
            code.Add(0x21);
            code.Add(i);
        }
        code.AddRange(
            new object[] { 0x20, 0, 0x04, I32, 0x20, 0, 0x41, 1, 0x6B, 0x10, 0, 0x41, 1, 0x6A, 0x05, 0x41, 0, 0x0B }
        );
        return new Module(
            new Build().Type("i", "i").Function(0, Join(1, 39, I64), code.ToArray()).Export("junk", 0, 0).Bytes()
        );
    }

    static void Other(Store store)
    {
        // Only at the end of the limits of the store there is no room for it.
        try
        {
#if !WASM_NO_GC
            if (random.Next(4) == 0)
                store.Collect();
#endif
            if (random.Next(4) > 0)
                return;
            if (!noise.TryGetValue(store, out Noise n))
                noise.Add(store, n = new Noise { One = new Instance(module ?? (module = Junk()), null, store) });
            if (random.Next(2) == 0)
            {
                if (n.One.Call("junk", 9) != 9)
                    throw new Exception("the call between two slices is wrong");
                return;
            }
            Execution x = n.One.Begin("junk", 30);
            x.Run(random.Next(200));
            if (random.Next(2) == 0)
                x.Stop();
            else
            {
                while (!x.Run(random.Next(50))) { }
                if (x.Result != 30)
                    throw new Exception("the paused call between two slices is wrong");
            }
        }
        catch (WasmTrap e) when (e.Kind == TrapKind.Limit) { }
    }
#endif

    public static void Call(Function f, long[] arguments, long[] results, long fuel)
    {
#if !WASM_NO_PAUSE
        if (on)
        {
            random = random ?? new Random(5);
            later = later ?? new List<KeyValuePair<Pending, long[]>>();
            later.Clear();
            Execution x = f.Begin(arguments);
            for (long used = 0; ; )
            {
                int steps =
                    random.Next(6) == 0
                        ? 0
                        : random.Next(
                            1,
                            used < 20000 ? 60
                                : used < 2000000 ? 20000
                                : 2000000
                        );
                bool done;
                may = true;
                try
                {
                    done = x.Run(steps);
                }
                finally
                {
                    may = false;
                }
                if (done)
                    break;
                pauses++;
                if (used < 200000 || random.Next(100) == 0)
                    Other(f.Store_());
                foreach (var one in later)
                    one.Key.Done(one.Value);
                later.Clear();
                if ((used += steps + 1) > fuel)
                {
                    x.Stop();
                    throw new WasmTrap(TrapKind.Limit, "out of fuel: more steps than Limits.Fuel. An endless loop?");
                }
            }
            if (results != null)
                Array.Copy(x.Results, results, x.Results.Length);
            return;
        }
#endif
        f.Call(arguments, results);
    }

    // What a C# function gives: now, or later.
    public static long Give(Call c, long[] results)
    {
#if !WASM_NO_PAUSE
        if (may && random.Next(3) == 0)
        {
            // Not below a function that was compiled to C#: there it is a trap, and the results come at once.
            Pending wait = null;
            try
            {
                wait = c.Later();
            }
            catch (WasmTrap e) when (e.Message.IndexOf("compiled to C#") >= 0) { }
            if (wait != null)
            {
                waits++;
                later.Add(new KeyValuePair<Pending, long[]>(wait, results));
                return 1;
            }
        }
#endif
        for (int i = 1; i < results.Length; i++)
            c.SetResult(i, results[i]);
        return results.Length > 0 ? results[0] : 0;
    }

    // The store of a function is no part of what games see.
    static readonly ConditionalWeakTable<Function, Store> stores = new ConditionalWeakTable<Function, Store>();

    public static void Of(Function f, Store store)
    {
        if (on && !stores.TryGetValue(f, out _))
            stores.Add(f, store);
    }

    static Store Store_(this Function f)
    {
        return stores.TryGetValue(f, out Store s) ? s : null;
    }
}
