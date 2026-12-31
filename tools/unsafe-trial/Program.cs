using System;
using System.Diagnostics;
using System.IO;
using PocketWasm;

static class M
{
    static double Best(Func<long> f, out long r)
    {
        double best = 1e9;
        r = 0;
        for (int k = 0; k < 15; k++)
        {
            var w = Stopwatch.StartNew();
            r = f();
            best = Math.Min(best, w.Elapsed.TotalMilliseconds);
        }
        return best;
    }

    static string Try(Action a)
    {
        try
        {
            a();
            return "NOTHING";
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }

    static void Main(string[] a)
    {
        var i = new Instance(new Module(File.ReadAllBytes(a[0])));
        foreach (string n in new[] { "loop", "fib", "sieve" })
            i.Call(n, 3);
        Console.WriteLine(
            "limits: "
                + Try(() => Threaded.Run(i, "loop", 1000000, 1000))
                + ", "
                + Try(() => Threaded.Run(i, "fib", 300, 1L << 40, 200))
        );
        foreach (var (n, x) in new[] { ("loop", 3000000), ("fib", 24), ("sieve", 3) })
        {
            long p,
                q;
            double old = Best(() => i.Call(n, x), out p),
                own = Best(() => Threaded.Run(i, n, x), out q);
            Console.WriteLine(
                "{0}: one loop {1:F2} ms, from instruction to instruction {2:F2} ms, {3}",
                n,
                old,
                own,
                (int)p == q ? "same result" : "DIFFERENT " + p + " " + q
            );
        }
    }
}
