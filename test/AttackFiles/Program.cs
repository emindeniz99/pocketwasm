using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using WasmCore;

static partial class Program
{
    static Module system;

    static int Main(string[] a)
    {
        system = new Module(File.ReadAllBytes(a[0]));
        if (a[1] == "tests")
        {
            folder = a[2];
            only = a.Length > 4 ? a[4] : null;
            foreach (string line in File.ReadAllLines(a[3]))
                if (line.Length > 0 && line[0] != '#')
                    list.Add(line.Split(" | ")[0], line);
            All();
            foreach (var one in list)
                if (only == null)
                {
                    wrong++;
                    Console.WriteLine("WRONG known.txt names a test that is not there: " + one.Key);
                }
            Console.WriteLine(tests + " tests, " + wrong + " wrong, " + known + " known faults");
            return wrong == 0 ? 0 : 1;
        }
        if (a[1] == "fuzz")
        {
            var watch = Stopwatch.StartNew();
            string first = Fuzz(a[2], int.Parse(a[3]), int.Parse(a[4]), out int bad);
            Console.WriteLine(first ?? "");
            Console.WriteLine(
                a[2]
                    + ": "
                    + a[4]
                    + " rounds, "
                    + bad
                    + " wrong, "
                    + Model.Looks
                    + " starts looked at, "
                    + Model.Ends
                    + " ends, "
                    + Model.Faults
                    + " refusals, "
                    + watch.Elapsed.TotalSeconds.ToString("0")
                    + " s"
            );
        }
        return 0;
    }

    // The shortest of what went wrong, or null.
    static string Fuzz(string kinds, int from, int rounds, out int bad)
    {
        int wrongs = 0;
        string first = null;
        var gate = new object();
        Parallel.For(from, from + rounds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var m = new Model(system, i, kinds);
            try
            {
                m.Run(6);
            }
            catch (Exception e)
            {
                m.Wrong = "exception " + e;
            }
            if (m.Wrong == null)
                return;
            lock (gate)
            {
                wrongs++;
                string s = "seed " + i + ": " + m.Wrong.Replace(new string('n', 200), "N*");
                if (first == null || s.Length < first.Length)
                    first = s;
            }
        });
        bad = wrongs;
        return first;
    }
}
