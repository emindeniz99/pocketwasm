// engines NAME FILE.wasm SCRIPT [WASI.wasm FOLDER ARGUMENTS...]: the nine games in one engine. SCRIPT goes in as input, or with WASI.wasm (plugins/wasi) all files of FOLDER are there and ARGUMENTS name one.
// The script prints "go" before each game and its name and result behind it, three times. Prints for each the best time, and before them the time to read the module, the time to the first line, and what the store holds in the end.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using WasmCore;

static class Engines
{
    static readonly Stopwatch watch = new Stopwatch();
    static readonly StringBuilder line = new StringBuilder();
    static readonly List<string> order = new List<string>();
    static readonly Dictionary<string, double> best = new Dictionary<string, double>();
    static double first = -1;

    static void Say(int stream, byte[] bytes)
    {
        double now = watch.Elapsed.TotalMilliseconds;
        foreach (char c in Encoding.UTF8.GetString(bytes))
            if (c != '\n')
                line.Append(c);
            else
            {
                string one = line.ToString();
                line.Clear();
                if (first < 0)
                    first = now;
                if (one != "go")
                {
                    if (!best.TryGetValue(one, out double old))
                        order.Add(one);
                    best[one] = old == 0 ? now : Math.Min(old, now);
                }
                // Not after each piece: some engines write a line in four.
                watch.Restart();
            }
    }

    static int Main(string[] a)
    {
        byte[] file = File.ReadAllBytes(a[1]),
            script = File.ReadAllBytes(a[2]);
        watch.Start();
        var module = new Module(file);
        double read = watch.Elapsed.TotalMilliseconds;
        var limits = new Limits { Bytes = 1L << 30, Fuel = long.MaxValue / 4 };
        Store store;
        long held;
        int code;
        if (a.Length > 3)
        {
            string folder = Path.Combine(Path.GetTempPath(), "engines-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var services = new Services
            {
                Arguments = new List<string>(a).GetRange(5, a.Length - 5).ToArray(),
                Environment = new[] { "PYTHONHOME=/" },
                Folder = folder,
                MostBytes = 1 << 30,
                Write = Say,
            };
            foreach (string one in Directory.GetFiles(a[4], "*", SearchOption.AllDirectories))
                services.WriteFile(one.Substring(a[4].Length).TrimStart('/'), File.ReadAllBytes(one));
            services.WriteFile("script", script);
            watch.Restart();
            Instance program = services.Start(module, new Module(File.ReadAllBytes(a[3])), limits: limits);
            store = program.Store;
            code = Services.Run(program);
            held = program.Memory.BytesHeld;
            services.Close();
        }
        else
        {
            int at = 0;
            var wasi = new Wasi
            {
                Write = Say,
                Read = most =>
                {
                    int n = Math.Min(most, script.Length - at);
                    at += n;
                    return script.AsSpan(at - n, n).ToArray();
                },
            };
            store = new Store(limits);
            watch.Restart();
            var program = new Instance(module, wasi.AddTo(new Imports(), module), store);
            if (program.Export("run") == null)
                code = Wasi.Run(program);
            else
            {
                // cpython/entry.c. One of tools/started has begun already.
                if (program.Export("_initialize") != null)
                    program.Call("_initialize");
                if (program.Export("start") != null && a[0].IndexOf("started") < 0)
                    program.Call("start", a[0].IndexOf("bare") < 0 ? 1 : 0);
                Console.WriteLine("  started after " + watch.Elapsed.TotalMilliseconds.ToString("0.0") + " ms, " + program.Memory.BytesHeld / 1024 + " KB written");
                int to = (int)program.Call("room", script.Length + 1);
                program.Memory.Write(to, script);
                program.Memory.Write(to + script.Length, new byte[1]);
                code = (int)program.Call("run", to);
            }
            held = program.Memory.BytesHeld;
        }
        double sum = 0;
        var all = new StringBuilder();
        foreach (string one in order)
        {
            sum += Math.Log(best[one]);
            all.Append(one.Split(' ')[0]).Append(' ').Append(best[one].ToString("0.0")).Append("  ");
        }
        Console.WriteLine(a[0] + ": read " + read.ToString("0.0") + " ms, to the first line " + first.ToString("0.0") + ", " + store.BytesUsed / 1024 + " KB of which it wrote to " + held / 1024 + " KB, ends with " + code + "\n  " + all + " mean " + Math.Exp(sum / Math.Max(1, order.Count)).ToString("0.0"));
        // For a check: name and result.
        Console.WriteLine("  " + string.Join(";", order));
        return code;
    }
}
