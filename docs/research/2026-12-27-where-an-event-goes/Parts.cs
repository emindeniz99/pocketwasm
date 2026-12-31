// parts.sh: an event of tools/scripts, part by part. Parts.exe MODULES time ROUNDS | MODULES once EVENT read, check, open, all, first or none
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using PocketWasm;
using PocketWasm.Scripts;

static class Parts
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    static Module Reads(byte[] b)
    {
        return new Module(b, false);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static Module Checks(byte[] b)
    {
        return new Module(b);
    }

    // The imports, a store and an instance, and nothing runs.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static JzScript Opens(Module m)
    {
        return new JzScript(m, new Dictionary<string, Func<object[], object>>(game));
    }

    static readonly Dictionary<string, Func<object[], object>> game = new Dictionary<string, Func<object[], object>>();

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Tops(JzScript s)
    {
        s.Start();
    }

    // All of it: an instance, the top, and three days with the game's answers.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static string Runs(Module m, string n)
    {
        return Work.Event(m, n);
    }

    static double Best(int rounds, Action before, Action f)
    {
        double best = 1e9;
        for (int i = 0; i < rounds; i++)
        {
            before?.Invoke();
            var w = Stopwatch.StartNew();
            f();
            best = Math.Min(best, w.Elapsed.TotalMilliseconds);
        }
        return best;
    }

    static int Main(string[] a)
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        Work.File_ = name => File.ReadAllBytes(Path.Combine(a[0], name));
        foreach (string f in new[] { "showOffer", "hideOffer", "showBadge", "hideBadge", "playSound", "playEffect", "giveItems", "playerName", "level", "coins", "has", "facts", "bought", "nameOf", "saved", "save", "pay", "giveReward", "giveDrawn", "loadPicture", "request", "showWindow" })
            game[f] = x => null;
        if (a[1] == "time")
        {
            int rounds = int.Parse(a[2]);
            Console.WriteLine("| ms | read | check | instance | top | three days | all from the bytes | second start | all functions ahead |\n|---|---:|---:|---:|---:|---:|---:|---:|---:|");
            foreach (string n in Work.Events)
            {
                byte[] b = File.ReadAllBytes(Path.Combine(a[0], n + ".wasm"));
                Module m = new Module(b);
                JzScript s = null;
                double read = Best(rounds, null, () => Reads(b)),
                    check = Best(rounds, null, () => Checks(b)) - read,
                    open = Best(rounds, null, () => Opens(m)),
                    top = Best(rounds, () => s = Opens(m), () => Tops(s)),
                    all = Best(rounds, null, () => Runs(m, n)),
                    first = Best(rounds, null, () => Runs(new Module(b), n)),
                    ahead = 0;
#if PREPARE
                ahead = Best(rounds, () => s = Opens(new Module(b, false)), () => s.Prepare());
#endif
                Console.WriteLine("| " + n + " | " + read.ToString("F3") + " | " + check.ToString("F3") + " | " + open.ToString("F3") + " | " + top.ToString("F3") + " | " + (all - open - top).ToString("F3") + " | " + first.ToString("F3") + " | " + all.ToString("F3") + " | " + ahead.ToString("F3") + " |");
            }
            return 0;
        }
        // Once to warm up what the runtime makes at the first use, then the one that is counted.
        byte[] one = File.ReadAllBytes(Path.Combine(a[0], a[2] + ".wasm"));
        Module module = new Module(one);
        Work.Event(module, a[2]);
        Mark(() =>
        {
            if (a[3] == "read")
                Reads(one);
            else if (a[3] == "check")
                Checks(one);
            else if (a[3] == "open")
                Opens(module);
            else if (a[3] == "first")
                Console.WriteLine(Runs(new Module(one), a[2]));
            else if (a[3] == "all")
                Console.WriteLine(Runs(module, a[2]));
        });
        return 0;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Mark(Action f)
    {
        f();
    }
}
