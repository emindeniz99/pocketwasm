// Calls a function in one go, or with SLICES=1 in many short runs with pauses between, for the tests of test/Random and test/Spec: the results must be the same.
using System;
using PocketWasm;

static class Slices
{
    static readonly bool on = Environment.GetEnvironmentVariable("SLICES") == "1";
    static readonly Random random = new Random(5);
    static long pauses;
    public static string Shown
    {
        get { return on ? ", paused " + pauses + " times" : ""; }
    }

    public static void Call(Function f, long[] arguments, long[] results, long fuel)
    {
#if !WASM_NO_PAUSE
        if (on)
        {
            Execution x = f.Begin(arguments);
            for (long used = 0; ; )
            {
                // Mostly a few steps; more of them after a while, so that long loops end.
                int steps = random.Next(1, used < 100000 ? 40 : 100000);
                if (x.Run(steps))
                    break;
                pauses++;
                if ((used += steps) > fuel)
                {
                    x.Stop();
                    throw new WasmTrap(TrapKind.Limit, "out of fuel: more steps than Limits.Fuel. An endless loop?");
                }
            }
            Array.Copy(x.Results, results, x.Results.Length);
            return;
        }
#endif
        f.Call(arguments, results);
    }
}
