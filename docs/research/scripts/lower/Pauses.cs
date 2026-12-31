// app MODULE [ROUNDS [FRAMES]]: game.kt of scripts/frame, a frame of a small game with objects that stay. For 100, 1,000 and 10,000 of them the usual frame and the slowest one, in milliseconds.
// Every round does the same work, so the best time of each frame over the rounds is what it takes when nothing else disturbs.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using PocketWasm;

static class Program
{
    static void Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        int rounds = a.Length > 1 ? int.Parse(a[1]) : 5,
            frames = a.Length > 2 ? int.Parse(a[2]) : 600;
        var module = new Module(File.ReadAllBytes(a[0]));
        foreach (int n in new[] { 100, 1000, 10000 })
        {
            var best = new double[frames];
            long result = 0, bytes = 0, held = 0;
            for (int r = 0; r < rounds; r++)
            {
                var store = new Store(new Limits { Fuel = 1L << 40, Bytes = 1L << 30 });
                var imports = new Imports { MissingFunctionsTrap = true };
#if WASM_LOWERED
                Lowered.AddTo(imports);
#endif
                var x = new Instance(module, imports, store);
                x.Call("_start");
                x.Call("begin", n);
                for (int i = 0; i < frames; i++)
                {
                    long t = Stopwatch.GetTimestamp();
                    result = result * 31 + x.Call("frame", 100);
                    double ms = (Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency;
                    best[i] = r == 0 ? ms : Math.Min(best[i], ms);
                }
                bytes = store.BytesUsed;
                held = bytes - x.Memory.Size + x.Memory.BytesHeld;
            }
            Array.Sort(best);
            Console.WriteLine(n + "\tusual " + best[frames / 2].ToString("F2") + "\t99 of 100 " + best[frames * 99 / 100].ToString("F2") + "\tslowest " + best[frames - 1].ToString("F2") + " ms\tcounted " + (bytes >> 10) + " KB, held " + (held >> 10) + "\t" + result.ToString("x"));
        }
    }
}
