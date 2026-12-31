// How long QuickJS and an event take from a file on the disk to their first work, and what each part of that costs. With Work.cs, and in a core with ReadyCode.cs. unity/Trial has the same file.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using PocketWasm;

public static class Starts
{
    // What a round measured, in milliseconds.
    sealed class Round
    {
        public double All,
            File,
            Read,
            Code,
            Translate;
    }

    static double Ms(long from)
    {
        return (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
    }

    static double Middle(List<Round> all, Func<Round, double> of)
    {
        var x = new double[all.Count];
        for (int i = 0; i < x.Length; i++)
            x[i] = of(all[i]);
        Array.Sort(x);
        return x[x.Length / 2];
    }

    static Round Once(string folder, string name, bool check, string code, Action work)
    {
        var r = new Round();
        GC.Collect();
        ReadyCode.Zero();
        long all = Stopwatch.GetTimestamp(),
            from = all;
        byte[] file = File.ReadAllBytes(Path.Combine(folder, name + ".wasm"));
        r.File = Ms(from);
        if (code != null)
        {
            from = Stopwatch.GetTimestamp();
            ReadyCode.Open(code);
            r.Code = Ms(from);
        }
        Work.Read = other =>
        {
            long begin = Stopwatch.GetTimestamp();
            var m = new Module(file, check);
            r.Read += Ms(begin);
            return m;
        };
        work();
        r.All = Ms(all);
        r.Translate = ReadyCode.Ticks * 1000.0 / Stopwatch.Frequency;
        return r;
    }

    /// <summary>The lines of the report. rounds: how often each start is measured; the middle one counts. temporary: a folder for the files with code.</summary>
    public static IEnumerable<string> Run(string folder, string temporary, int rounds)
    {
        Work.File_ = name => File.ReadAllBytes(Path.Combine(folder, name));
        var starts = new (string, string, Action)[]
        {
            ("QuickJS", "quickjs-alone", () => Work.QuickJs()),
            ("QuickJS and its first script", "quickjs-alone", () => Work.Eval(Work.QuickJs(), Work.Small)),
            ("the event hunt, three days", "hunt", () => Work.Event("hunt")),
        };
        yield return "| ms | first of all | checked | of it the file | reading and checking | translating | known | with ready code | of it reading the code | taking it | KB of code | functions |";
        yield return "|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|";
        foreach (var (what, name, work) in starts)
        {
            ReadyCode.Now = ReadyCode.Mode.Remember;
            Round first = Once(folder, name, true, null, work);
            string code = Path.Combine(temporary, "ready-code.bin");
            ReadyCode.Write(code);
            List<Round> checked_ = new List<Round>(),
                known = new List<Round>(),
                ready = new List<Round>();
            long bytes = 0,
                functions = 0;
            // By turns, so that a slower minute of the device meets all three.
            for (int i = 0; i < rounds; i++)
            {
                ReadyCode.Now = ReadyCode.Mode.Usual;
                checked_.Add(Once(folder, name, true, null, work));
                known.Add(Once(folder, name, false, null, work));
                bytes = ReadyCode.Bytes;
                functions = ReadyCode.Functions;
                ReadyCode.Now = ReadyCode.Mode.FromFile;
                ready.Add(Once(folder, name, false, code, work));
            }
            ReadyCode.Now = ReadyCode.Mode.Usual;
            File.Delete(code);
            string line = "| " + what;
            foreach (
                double x in new[]
                {
                    first.All,
                    Middle(checked_, r => r.All),
                    Middle(checked_, r => r.File),
                    Middle(checked_, r => r.Read),
                    Middle(checked_, r => r.Translate),
                    Middle(known, r => r.All),
                    Middle(ready, r => r.All),
                    Middle(ready, r => r.Code),
                    Middle(ready, r => r.Translate),
                }
            )
                line += " | " + x.ToString("F2");
            yield return line + " | " + bytes / 1024 + " | " + functions + " |";
        }
        Work.Read = name => new Module(Work.File_(name + ".wasm"));

        // Everything at once, as Prepare does behind a loading screen.
        foreach (string name in new[] { "quickjs-alone", "hunt" })
        {
            var module = new Module(Work.File_(name + ".wasm"), false);
            var all = new List<Round>();
            for (int i = 0; i < rounds; i++)
            {
                var one = new Instance(module, new Imports { MissingFunctionsTrap = true });
                ReadyCode.Zero();
                long from = Stopwatch.GetTimestamp();
                while (!one.WarmUp(1000)) { }
                all.Add(new Round { All = Ms(from) });
            }
            double best = double.MaxValue;
            foreach (Round r in all)
                best = Math.Min(best, r.All);
            yield return "translating all " + ReadyCode.Functions + " functions of " + name + ".wasm, " + ReadyCode.Bytes / 1024 + " KB of code: best " + best.ToString("F2") + " ms, middle " + Middle(all, r => r.All).ToString("F2") + " ms";
        }
    }
}
