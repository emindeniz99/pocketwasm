// Plugins that the kits of Extism made, on the core: extism KERNEL.wasm HTTP.wasm PLUGIN.wasm... Each PLUGIN has the functions of programs/rust/src/lib.rs; HTTP is Extism's own example that asks the network. Ends with 1 when something is wrong.
// Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;
using PocketWasm.Extism;

static class Program
{
    static int tests,
        wrong;

    static void Same(string got, string want, string what)
    {
        tests++;
        if (got == want)
            return;
        wrong++;
        Console.WriteLine("WRONG " + what + ": got " + got + ", want " + want);
    }

    // What it answers, or how it ends.
    static string Try(Func<string> f)
    {
        try
        {
            return f();
        }
        catch (WasmTrap e)
        {
            return e.Kind + " " + e.Code + ": " + e.Message;
        }
        catch (Exception e)
        {
            return e.ToString();
        }
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var kernel = new Module(File.ReadAllBytes(a[0]));
        string text = Words(5000),
            first = null;
        for (int i = 2; i < a.Length; i++)
        {
            string name = Path.GetFileNameWithoutExtension(a[i]);
            byte[] file = File.ReadAllBytes(a[i]);
            var watch = Stopwatch.StartNew();
            double Lap()
            {
                double t = watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                return t;
            }
            var module = new Module(file);
            double read = Lap();
            var log = new StringBuilder();
            ExtismPlugin New(Limits limits = null)
            {
                var one = new ExtismPlugin(kernel, module, limits)
                {
                    Log = (level, line) => log.Append(level).Append(line.TrimEnd('\n')).Append(';'),
                };
                return one.Add("player", "l:l", c => one.New(one.Text(c.Long(0)).ToUpperInvariant()));
            }
            ExtismPlugin plugin = New();
            plugin.Config["greeting"] = "Grüße";
            Same(plugin.Call("greet", "Ada"), "Grüße, ADA!", name + " greets");
            double start = Lap();
            Same(log.ToString(), "2greet Ada;", name + "'s log");
            plugin.LogLevel = 3;
            plugin.Call("greet", "Ada");
            Same(log.ToString(), "2greet Ada;", name + "'s log for warnings only");
            Same(
                plugin.Call("add", "5") + plugin.Call("add", "7") + plugin.Call("add", "-2"),
                "51210",
                name + " keeps a sum"
            );
            // The game saves the variables and gives them to a new one.
            ExtismPlugin second = New();
            foreach (var one in plugin.Variables)
                second.Variables[one.Key] = one.Value;
            Same(second.Call("add", "1"), "11", name + " goes on");
            second.MostVariables = 10;
            Same(
                Try(() => second.Call("add", "1")),
                "Limit 0: the variables of the plugin are full",
                name + " with full variables"
            );
            string error = Try(() => plugin.Call("fail", "12x"));
            Same(error.Substring(0, 9) + error.Contains("no number: 12x"), "ExceptionTrue", name + " fails: " + error);
            Same(plugin.Call("add", "1"), "11", name + " works after an error");
            Same(
                Try(() => plugin.Call("none", "")),
                "Unlinkable 0: the plugin has no function none for Extism",
                name + " without the function"
            );
            Lap();
            string words = plugin.Call("words", text);
            double work = Lap();
            for (int k = 0; k < 9; k++)
                plugin.Call("words", text);
            work = Math.Min(work, Lap() / 9);
            first ??= words;
            Same(words, first, name + " counts words");
            for (int k = 0; k < 200; k++)
                plugin.Call("add", "0");
            double small = Lap() / 200;
            Same(
                Try(() => New(new Limits { Fuel = 20000 }).Call("words", text)).Substring(0, 5),
                "Limit",
                name + " with little fuel"
            );
            // Over many frames.
            Execution call = plugin.Begin("words", Encoding.UTF8.GetBytes(text));
            int frames = 1;
            while (!call.Run(100000))
                frames++;
            Same(
                Encoding.UTF8.GetString(plugin.Answer(call.Result)) == first ? "same" : "other",
                "same",
                name + " over frames"
            );
            Console.WriteLine(
                name
                    + ": "
                    + file.Length
                    + " bytes, read "
                    + read.ToString("F0")
                    + " ms, started and greeted "
                    + start.ToString("F0")
                    + " ms, 5,000 words "
                    + work.ToString("F1")
                    + " ms in "
                    + frames
                    + " slices, a small call "
                    + (small * 1000).ToString("F0")
                    + " us, "
                    + plugin.Instance.Store.BytesUsed / 1024
                    + " KB"
            );
        }
        Network(kernel, new Module(File.ReadAllBytes(a[1])));
        Small(kernel);
        Hostile(kernel);
        Console.WriteLine(tests + " tests, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }

    static void Network(Module kernel, Module http)
    {
        const string request = "{\"url\":\"https://example.com/scores\",\"method\":\"GET\"}";
        Same(
            Try(() => new ExtismPlugin(kernel, http).Call("http_request", request)),
            "Trap 0: the game gives its plugins no network",
            "a request without a network"
        );
        string asked = null;
        var plugin = new ExtismPlugin(kernel, http)
        {
            Http = (json, body, done) =>
            {
                asked = json;
                done(200, Encoding.UTF8.GetBytes("[1,2]"));
            },
        };
        Same(plugin.Call("http_request", request), "[1,2]", "a request");
        Same((asked ?? "").Contains("https://example.com/scores").ToString(), "True", "what it asked for: " + asked);
        // The answer comes three frames later.
        Action<int, byte[]> answer = null;
        plugin = new ExtismPlugin(kernel, http) { Http = (json, body, done) => answer = done };
        Execution call = plugin.Begin("http_request", Encoding.UTF8.GetBytes(request));
        int frame = 0;
        while (!call.Run(1000000))
            if (++frame == 3)
                answer(200, Encoding.UTF8.GetBytes("later"));
        Same(Encoding.UTF8.GetString(plugin.Answer(call.Result)), "later", "a request that takes frames");
    }

    // What the kits do not show: a code without a text, and the price of a text.
    static void Small(Module kernel)
    {
        var plugin = new ExtismPlugin(
            kernel,
            new Module(new Build().Type("", "i").Function(0, null, 0x41, 3).Export("go", 0, 0).Bytes()),
            new Limits { Fuel = 1000000 }
        );
        Same(Try(() => plugin.Call("go", "x")), "Exception 3: the plugin ended with 3", "a code without a text");
        long handle = plugin.New(new byte[40000]),
            before = plugin.Instance.Store.Fuel;
        plugin.Bytes(handle);
        Same((before - plugin.Instance.Store.Fuel >= 10000).ToString(), "True", "a text costs fuel");
        // It asks whether the game has a function: HAS-gift for gift, docs/doors.md. 3 is its answer for a game without it.
        var asks = new Module(
            new Build()
                .Type("", "i")
                .Type("l")
                .Add(2, "extism:host/user", "HAS-gift", 0, 0)
                .Add(2, "extism:host/user", "gift", 0, 1)
                .Function(0, null, 0x10, 0, 0x04, 0x7F, 0x42, 5, 0x10, 1, 0x41, 0, 0x05, 0x41, 3, 0x0B)
                .Export("go", 0, 2)
                .Bytes()
        );
        long gifts = 0;
        Same(
            Try(() => new ExtismPlugin(kernel, asks).Call("go", "x")),
            "Exception 3: the plugin ended with 3",
            "a game without the function"
        );
        new ExtismPlugin(kernel, asks).Add("gift", "l:", c => gifts = c.Long(0)).Call("go", "x");
        Same(gifts.ToString(), "5", "a game that has it");
    }

    // Modules that call the functions of the host with any number.
    static void Hostile(Module kernel)
    {
        string[] names =
        {
            "config_get l:l",
            "var_get l:l",
            "var_set ll:",
            "log_info l:",
            "http_request ll:l",
            "free l:",
            "length l:l",
            "input_set ll:",
            "output_set ll:",
            "error_set l:",
            "load_u8 l:i",
            "store_u64 ll:",
            "alloc l:l",
            "reset :",
        };
        long[] places = { 0, 1, 8, 65, 1000, 65535, 65536, 1L << 31, 1L << 32, -1, long.MinValue, long.MaxValue };
        var random = new Random(1);
        for (int round = 0; round < 3000; round++)
        {
            var b = new Build().Type("", "i");
            var code = new System.Collections.Generic.List<byte>();
            for (int i = 0; i < 4; i++)
            {
                string[] one = names[random.Next(names.Length)].Split(' ');
                string takes = one[1].Split(':')[0],
                    gives = one[1].Split(':')[1];
                b.Type(takes, gives).Add(2, "extism:host/env", one[0], 0, Build.U(i + 1));
                foreach (char _ in takes)
                    code.AddRange(Build.Join(0x42, Build.S(places[random.Next(places.Length)])));
                code.AddRange(Build.Join(0x10, i));
                if (gives.Length > 0)
                    code.Add(0x1A);
            }
            byte[] module = b.Function(0, null, code.ToArray(), 0x41, 0).Export("go", 0, 4).Bytes();
            string end = Try(() =>
                new ExtismPlugin(kernel, new Module(module), new Limits { Fuel = 1000000, Bytes = 1 << 22 })
                {
                    Http = (json, body, done) => done(200, body),
                }.Call("go", "x")
            );
            if (end.Contains("Exception") && !end.StartsWith("Exception ", StringComparison.Ordinal))
                Same(end, "", "hostile " + round);
            tests++;
        }
    }

    static string Words(int count)
    {
        var r = new StringBuilder();
        long x = 1;
        for (int i = 0; i < count; i++)
        {
            x = x * 16807 % 2147483647;
            r.Append(i == 0 ? "" : " ").Append('w').Append(x % 300);
        }
        return r.ToString();
    }
}
