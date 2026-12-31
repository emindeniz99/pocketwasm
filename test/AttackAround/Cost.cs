// What work costs, in numbers that other programs on the machine do not change.
using System;
using PocketWasm;

static class Cost
{
    // (module (import "c" "go" (func)) (func (export "go") call 0))
    static readonly byte[] go = Convert.FromBase64String(
        "AGFzbQEAAAABBAFgAAACCAEBYwJnbwAAAwIBAAcGAQJnbwABCgYBBAAQAAs="
    );

    /// <summary>Milliseconds of the processor, of all threads of this process. A clock on the wall also counts the time in which others had the processor: 350 ms were 340 to 930 beside eight busy programs, and here 340 to 560.</summary>
    public static double Milliseconds(Action work)
    {
        double before = Now;
        work();
        return Now - before;
    }

#if MONO
    // Mono and IL2CPP have no such number that each player can read, so there the machine has to be quiet.
    static readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
    static double Now
    {
        get { return watch.Elapsed.TotalMilliseconds; }
    }
#else
    static double Now
    {
        get { return Environment.CpuUsage.TotalTime.TotalMilliseconds; }
    }
#endif

    /// <summary>All steps in this store while the work runs: the same number each time. What a module starts through C# takes its steps from the same purse, so the work runs inside of a call.</summary>
    public static long Steps(Store store, Action work)
    {
        long before = 0,
            after = 0;
        new Instance(new Module(go), new Imports().Add("c", "go", ":", c =>
            {
                before = store.Fuel;
                work();
                after = store.Fuel;
                return 0;
            }), store).Call("go");
        return before - after;
    }
}
