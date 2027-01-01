// engines NAME FILE.wasm SCRIPT [WASI.wasm FOLDER ARGUMENTS...]: the nine games in one engine. SCRIPT goes in as input, or with WASI.wasm (plugins/wasi) all files of FOLDER are there and ARGUMENTS name one.
// The script prints "go" before each game and its name and result behind it, three times. A name with "saved" in it: from a state that Save gave. Prints for each the best time and the steps, and before them the time to read the module, the time to the first line, and what the store holds in the end.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using PocketWasm;

static class Engines
{
    static readonly Stopwatch watch = new Stopwatch();
    static readonly StringBuilder line = new StringBuilder();
    static readonly List<string> order = new List<string>();
    static readonly Dictionary<string, double> best = new Dictionary<string, double>();
    static double first = -1;
    static readonly Dictionary<string, long> steps = new Dictionary<string, long>();
    static Store running;
    static long left;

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
                    steps[one] = left - running.Fuel;
                }
                // Not after each piece: some engines write a line in four.
                left = running.Fuel;
                watch.Restart();
            }
    }

    static int Main(string[] a)
    {
        byte[] file = File.ReadAllBytes(a[1]),
            script = File.ReadAllBytes(a[2]);
        watch.Start();
        var module = new Module(file);
#if WASM_COMPILED
        // compiled.sh makes this class.
        if (!Made.Attach(module))
            Console.WriteLine("  as C#: this is another file");
#endif
        double read = watch.Elapsed.TotalMilliseconds;
        var limits = new Limits { Bytes = 1L << 30, Fuel = long.MaxValue / 4, Depth = int.Parse(Environment.GetEnvironmentVariable("DEPTH") ?? "8192") };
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
                MaxBytes = 1 << 30,
                Write = Say,
            };
            foreach (string one in Directory.GetFiles(a[4], "*", SearchOption.AllDirectories))
                services.WriteFile(one.Substring(a[4].Length).TrimStart('/'), File.ReadAllBytes(one));
            services.WriteFile("script", script);
            watch.Restart();
            Instance program = services.Start(module, new Module(File.ReadAllBytes(a[3])), limits: limits);
            running = store = program.Store;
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
            running = store = new Store(limits);
            watch.Restart();
            // An engine of plugins/guests/guest.h, without a class of the game.
            Imports imports = wasi.AddTo(new Imports(), module)
                .Add("guest", "print", "ii:", c =>
                {
                    Say(1, c.Memory.Read(c.Int(0), c.Int(1)).ToArray());
                    Say(1, new[] { (byte)'\n' });
                    return 0;
                })
                .Add("guest", "failed", "ii:", c => 0)
                .Add("guest", "drop", "ii:", c => 0)
                .Add("guest", "leave", "i:", c => 0)
                .Add("guest", "call", "iiiii:i", c => 0)
                .Add("guest", "answer", "i:", c => 0)
                .Add("guest", "leave", "i:", c => 0)
                .Add("guest", "seed", ":i", c => 1)
                // The same time each time: QuickJS begins its hashes with it, and other hashes are other steps. CLOCK: another one.
                .Add("guest", "time", "i:l", c => 1700000000000000000 + long.Parse(Environment.GetEnvironmentVariable("CLOCK") ?? "0"));
            var program = new Instance(module, imports, store);
            if (program.Export("guest_run") == null)
                code = Wasi.Run(program);
            else
            {
                if (program.Export("_initialize") != null)
                    program.Call("_initialize");
                program.Call("guest_start", program.Call("guest_room", 1), 0, 0);
                double started = watch.Elapsed.TotalMilliseconds;
                if (a[0].IndexOf("saved") >= 0)
                {
                    byte[] state = program.Save();
                    Console.WriteLine("  a saved start has " + state.Length / 1024 + " KB");
                    running = store = new Store(limits);
                    watch.Restart();
                    program = Instance.FromState(state, module, imports, store);
                    program.Call("guest_forget");
                    started = watch.Elapsed.TotalMilliseconds;
                }
                Console.WriteLine("  started after " + started.ToString("0.0") + " ms, " + program.Memory.BytesHeld / 1024 + " KB written");
                // Two texts: the name of the script, and the script.
                var bytes = new List<byte> { 0, 6, 1, 0, 0, 0, (byte)'g', 6 };
                bytes.AddRange(BitConverter.GetBytes(script.Length));
                bytes.AddRange(script);
                int to = (int)program.Call("guest_room", bytes.Count);
                program.Memory.Write(to, bytes.ToArray());
                int said = (int)program.Call("guest_run", to, bytes.Count);
                code = program.Memory.Read(said + 4, 1)[0];
                if (code != 0)
                    Console.WriteLine(Encoding.UTF8.GetString(program.Memory.Read(said + 10, program.Memory.ReadInt(said + 6))));
            }
            held = program.Memory.BytesHeld;
#if WASM_PROFILE
            File.WriteAllText(a[1] + ".profile", program.Profile());
#endif
        }
        double sum = 0;
        var all = new StringBuilder();
        foreach (string one in order)
        {
            sum += Math.Log(best[one]);
            all.Append(one.Split(' ')[0]).Append(' ').Append(best[one].ToString("0.0")).Append("  ");
        }
        Console.WriteLine(a[0] + ": read " + read.ToString("0.0") + " ms, to the first line " + first.ToString("0.0") + ", " + store.BytesUsed / 1024 + " KB of which it wrote to " + held / 1024 + " KB, ends with " + code + "\n  " + all + " mean " + Math.Exp(sum / Math.Max(1, order.Count)).ToString("0.0"));
        Console.WriteLine("  steps, thousands: " + string.Join("  ", order.ConvertAll(one => one.Split(' ')[0] + " " + steps[one] / 1000)));
        // For a check: name and result.
        Console.WriteLine("  " + string.Join(";", order));
        return code;
    }
}
