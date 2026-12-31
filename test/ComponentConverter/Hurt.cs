#if !WASM_NO_ASYNC
// hogs TOOL FILE: functions of hogs.wat that take more and more: each ends at a limit, soon, and C# holds no more for it than the limit says.
// hurt TOOL FOLDER SEED COUNT: components with async functions, damaged before the converter or after it. The converter gives a reason or a module, and then the core refuses the module, or each call of it ends in a result or a WasmTrap. FOLDER is what test/Components/prepare.py prints.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;
using PocketWasm.Converted;
using ComponentCall = PocketWasm.Converted.ComponentCall;
using ComponentImports = PocketWasm.Converted.ComponentImports;
using ComponentInstance = PocketWasm.Converted.ComponentInstance;

static class Hurt
{
    public static int Run(byte[] tool, string folder, int seed, int count)
    {
        var random = new Random(seed);
        byte[][] files = Directory
            .GetFiles(folder, "*.wasm", SearchOption.AllDirectories)
            .Where(f => f.Contains("async_") && new FileInfo(f).Length < 30000)
            .OrderBy(f => f, StringComparer.Ordinal)
            .Select(File.ReadAllBytes)
            .ToArray();
        int refused = 0,
            notValid = 0,
            calls = 0,
            traps = 0,
            wrong = 0;
        for (int i = 0; i < count; i++)
        {
            var b = (byte[])files[random.Next(files.Length)].Clone();
            if (i % 2 == 0)
                Damage(b, random);
            string step = "convert";
            try
            {
                byte[] made = Program.Convert(tool, b);
                if (i % 2 == 1)
                    Damage(made, random);
                step = "check";
                var module = new ComponentModule(made);
                foreach (string name in Names(made))
                {
                    step = "call " + name;
                    calls++;
                    try
                    {
                        var one = new ComponentInstance(
                            module,
                            new ComponentImports { MissingFunctionsTrap = true },
                            (Services)null,
                            new Store(new Limits { Fuel = 2000000, Bytes = 64 << 20 })
                        );
                        ComponentCall call = one.Begin(name);
                        for (int k = 0; k < 20 && !call.Run(100000) && !call.IsWaiting; k++) { }
                    }
                    catch (WasmTrap)
                    {
                        traps++;
                    }
                    // It wants arguments.
                    catch (ArgumentException) { }
                }
            }
            catch (WasmTrap)
            {
                refused += step == "convert" ? 1 : 0;
                notValid += step == "check" ? 1 : 0;
            }
            catch (Exception e)
            {
                wrong++;
                File.WriteAllBytes("hurt-" + seed + "-" + i + ".wasm", b);
                Console.WriteLine(
                    "WRONG hurt-"
                        + seed
                        + "-"
                        + i
                        + ".wasm, "
                        + step
                        + ": "
                        + e.GetType().Name
                        + " "
                        + e.Message
                        + e.StackTrace.Split('\n')[0]
                );
            }
        }
        Console.WriteLine(
            count
                + " damaged async components and modules: "
                + refused
                + " refused, "
                + notValid
                + " give a module that the core refuses, "
                + calls
                + " calls, "
                + traps
                + " of them end in a trap, "
                + wrong
                + " wrong"
        );
        return wrong == 0 ? 0 : 1;
    }

    public static int Hogs(byte[] tool, string file)
    {
        const int most = 64 << 20;
        var module = new ComponentModule(Program.Convert(tool, File.ReadAllBytes(file)));
        bool right = true;
        foreach (string name in new[] { "threads", "stacks", "tasks", "streams", "sets", "errors", "turns" })
        {
            var one = new ComponentInstance(
                module,
                null,
                (Services)null,
                new Store(new Limits { Fuel = 300000000, Bytes = most })
            );
            var watch = System.Diagnostics.Stopwatch.StartNew();
            string end = "no end";
            try
            {
                one.Call(name);
            }
            catch (WasmTrap e)
            {
                end = e.Kind + ": " + e.Message;
            }
            Console.WriteLine("hogs: " + name + " " + end + ", " + watch.ElapsedMilliseconds + " ms");
            right &= end != "no end" && watch.ElapsedMilliseconds < 20000;
        }
#if NET
        // Of the whole program. IL2CPP does not tell.
        long peak = System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64 >> 20;
        right &= peak < 500;
        Console.WriteLine("hogs: at most " + peak + " MB");
#endif
        Console.WriteLine(right ? "hogs: right" : "WRONG hogs: too long or too much");
        return right ? 0 : 1;
    }

    static void Damage(byte[] b, Random random)
    {
        for (int n = random.Next(1, 4); n > 0; n--)
        {
            int at = random.Next(8, b.Length);
            b[at] = (byte)(
                random.Next(3) == 0 ? random.Next(256)
                : random.Next(2) == 0 ? b[random.Next(b.Length)]
                : b[at] + random.Next(-2, 3)
            );
        }
    }

    // What it exports, out of the names that the official tests call.
    static IEnumerable<string> Names(byte[] made)
    {
        string all = System.Text.Encoding.GetEncoding(28591).GetString(made);
        return new[]
        {
            "run",
            "f",
            "g",
            "test",
            "run1",
            "run2",
            "setup",
            "producer-consumer",
            "sync-block",
            "read",
            "write",
        }.Where(x => all.Contains((char)x.Length + x + "\u0003"));
    }
}
#endif
