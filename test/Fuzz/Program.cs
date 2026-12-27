// fuzz TARGET: what libFuzzer calls again and again with other bytes, led by which branches of the core they reach (SharpFuzz). fuzz TARGET FILE...: each of these files once, without libFuzzer. run.sh builds and starts it.
// A target throws when the core does what it may not: any exception but a WasmTrap, one that says of a fault of the core, or another result than a second way gives.
using System;
using System.Collections.Generic;
using System.IO;
using SharpFuzz;

namespace Fuzz
{
    sealed class Found : Exception
    {
        public Found(string what, Exception inner = null)
            : base(what, inner) { }
    }

    static class Program
    {
        static readonly Dictionary<string, Action<byte[]>> Targets = new Dictionary<string, Action<byte[]>>
        {
            ["module"] = Modules.Read,
            ["unchecked"] = Modules.Unchecked,
            ["calls"] = Modules.Against,
            ["states"] = States.Restore,
            ["kept"] = States.Kept,
            ["values"] = Values.Call,
            ["events"] = Events.Play,
            ["order"] = Events.Order,
        };

        static int Main(string[] a)
        {
            // libFuzzer starts it without a word.
            string given = Environment.GetEnvironmentVariable("FUZZ");
            if (a.Length == 0 && given != null)
                a = new[] { given };
            if (a.Length == 0 || !Targets.TryGetValue(a[0], out Action<byte[]> target))
            {
                Console.Error.WriteLine("fuzz TARGET [FILE...], one of " + string.Join(", ", Targets.Keys));
                return 2;
            }
            if (a.Length == 1)
            {
                Fuzzer.LibFuzzer.Run(bytes => target(bytes.ToArray()));
                return 0;
            }
            int files = 0,
                wrong = 0;
            for (int i = 1; i < a.Length; i++)
                foreach (string file in Directory.Exists(a[i]) ? Directory.GetFiles(a[i]) : new[] { a[i] })
                {
                    files++;
                    try
                    {
                        target(File.ReadAllBytes(file));
                    }
                    catch (Exception e)
                    {
                        wrong++;
                        Console.WriteLine("WRONG " + a[0] + ", " + Path.GetFileName(file) + ": " + e);
                    }
                }
            Console.WriteLine(a[0] + ": " + files + " files, " + wrong + " wrong");
            return wrong > 0 || files == 0 ? 1 : 0;
        }
    }
}
