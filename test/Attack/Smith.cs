// Runs the modules of smith/, and compares with what smith.mjs wrote behind each: attack smith FILE.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using PocketWasm;

static class Smith
{
    static readonly int[] numbers = { 0, 1, -1, 7, 65535, 2147483647, -2147483648, 100 };

    static long Value(char t, int k)
    {
        int x = numbers[k & 7];
        return t == 'i' || t == 'l' ? x
            : t == 'f' ? Bits.Of((float)(x / 2.0))
            : t == 'd' ? Bits.Of(x / 2.0)
            : 0;
    }

    static string Show(char t, long x)
    {
        if (t == 'f')
            return float.IsNaN(Bits.Float(x)) ? "nan" : ((int)x).ToString();
        if (t == 'd')
            return double.IsNaN(Bits.Double(x)) ? "nan" : x.ToString();
        return t == 'r'
            ? x == 0
                ? "null"
                : "function"
            : t == 'e' || t == 'a'
                ? x == 0
                    ? "null"
                    : "other"
                : x.ToString();
    }

    static string Global(char t, long x)
    {
        if (t == 'v' || t == 'x')
            return "g-";
        // JavaScript sees a small number in a reference as a number.
        if ((t == 'a' || t == 'e') && (x & 1) != 0)
            return "g" + ((int)x >> 1);
        if (t != 'f' && t != 'd')
            return "g" + Show(t, x);
        // smith.mjs cannot see whether a number is a float, so whole numbers look the same in both.
        double d = t == 'f' ? Bits.Float(x) : Bits.Double(x);
        return "g"
            + (
                double.IsNaN(d) ? "nan"
                : d == Math.Floor(d) && d >= -2147483648.0 && d < 2147483648.0 ? ((long)d).ToString()
                : "f"
            );
    }

    static string Why(Exception e)
    {
        if (!(e is WasmTrap w) || e.InnerException != null && !(e.InnerException is IndexOutOfRangeException))
            return "OF .NET " + e;
        if (w.Kind == TrapKind.Exception)
            return "exception";
        string m = w.Message;
        return m.StartsWith("unreachable") ? "unreachable"
            : m == "integer divide by zero" ? "zero"
            : m == "integer overflow" || m == "invalid conversion to integer" ? "overflow"
            : m == "unaligned atomic" ? "unaligned"
            : m == "out of bounds memory access" ? "memory"
            : m == "out of bounds table access" || m == "undefined element" ? "table"
            : m == "null structure reference"
            || m == "null array reference"
            || m == "null i31 reference"
            || m == "null reference"
            || m == "null function reference"
            || m == "null exception reference"
                ? "null"
            : m == "cast failure" ? "cast"
            : m == "out of bounds array access" ? "array"
            : m == "too much memory: an array" ? "large"
            : m == "uninitialized element" || m == "indirect call type mismatch" ? "call"
            : m == "call stack exhausted" ? "stack"
            : w.Kind + " " + m;
    }

    // An instance with everything that it imports, made anew. calls counts the calls of C# functions, whose results depend on it.
    public sealed class World
    {
        public Store Store;
        public Module Module;
        public Instance One;
        public List<Extern> All = new List<Extern>();
        public int Calls;
        public string Start;
        public Func<Function, Function> Swap;
        readonly long limit;
        readonly Limits limits;

        // The letters of smith/, which know more than Function.Signature: n is a reference that is never null.
        readonly string[] exports;

        public World(string[] p, Limits limits, Module module, byte[] state)
        {
            exports = p[2].Split(';');
            Store = new Store(limits);
            Module = module;
            limit = limits.Fuel;
            this.limits = limits;
            var imports = new Imports();
            string[] names = module.ImportNames,
                wants = p[1] == "" ? new string[0] : p[1].Split(';');
            for (int k = 0; k < wants.Length; k++)
            {
                string[] w = wants[k].Split(':');
                string module_ = names[k * 2],
                    name = names[k * 2 + 1];
                Extern x = null;
                if (w[0] == "f")
                {
                    string gives = w[2];
                    imports.Add(
                        module_,
                        name,
                        (w[1] + gives).IndexOfAny(new[] { 'a', 'k', 'n' }) >= 0 ? null : w[1] + ":" + gives,
                        c =>
                        {
                            Calls++;
                            var all = new long[gives.Length];
                            for (int j = 0; j < all.Length; j++)
                                all[j] = Value(gives[j], Calls + j);
                            return Paused.Give(c, all);
                        }
                    );
                    continue;
                }
                if (w[0] == "g")
                    x = new Global(Store, w[1][0], Value(w[1][0], k), w[2] == "1");
                else if (w[0] == "t")
                    x = new Table(Store, w[1][0], int.Parse(w[2]), w[3] == "" ? int.MaxValue : int.Parse(w[3]));
                else if (w[0] == "m")
                    x = new Memory(Store, int.Parse(w[1]), w[2] == "" ? 65536 : int.Parse(w[2]));
                else
                {
                    // Only a module can make a tag.
                    var b = new List<byte> { 0x60, (byte)w[1].Length };
                    foreach (char t in w[1])
                        b.Add(
                            (byte)(
                                t == 'i' ? 0x7F
                                : t == 'l' ? 0x7E
                                : t == 'f' ? 0x7D
                                : t == 'd' ? 0x7C
                                : t == 'v' ? 0x7B
                                : t == 'r' ? 0x70
                                : t == 'e' ? 0x6F
                                : 0x69
                            )
                        );
                    b.Add(0);
                    x = new Instance(
                        new Module(new Build().Add(1, b.ToArray()).Add(13, 0, 0).Add(7, "t", 4, 0).Bytes()),
                        null,
                        Store
                    ).Export("t");
                }
                imports.Add(module_, name, x);
                All.Add(x);
            }
            try
            {
                One =
#if !WASM_NO_SNAPSHOTS
                    state != null
                        ? Instance.FromState(state, module, imports, Store)
                        :
#endif
                        new Instance(module, imports, Store);
                Start = "starts";
            }
            catch (Exception e)
            {
                Start = Why(e);
                return;
            }
            foreach (string name in module.ExportNames)
                if (!(One.Export(name) is Function))
                    All.Add(One.Export(name));
        }

        public void Call(List<string> o)
        {
            int k = 0;
            foreach (string name in Module.ExportNames)
            {
                if (!(One.Export(name) is Function f))
                    continue;
                k++;
                if (Swap != null)
                    f = Swap(f);
                string s = f.Signature;
                int colon = s.IndexOf(':');
                if (s.IndexOf('v') >= 0 || s.IndexOf('x') >= 0 || exports[k - 1].Split(':')[0].IndexOf('n') >= 0)
                {
                    o.Add("-");
                    continue;
                }
                var takes = new long[colon];
                var results = new long[s.Length - colon - 1];
                for (int j = 0; j < colon; j++)
                    takes[j] = Value(s[j], k + j);
                Paused.Of(f, Store);
                try
                {
                    Paused.Call(f, takes, results, limit);
                    var shown = new string[results.Length];
                    for (int j = 0; j < shown.Length; j++)
                        shown[j] = Show(s[colon + 1 + j], results[j]);
                    o.Add(string.Join(" ", shown));
                }
                catch (Exception e)
                {
                    o.Add(Why(e));
                }
            }
        }

        public string State(List<string> o)
        {
            // A copy for C# has to fit beside what the store holds, and some modules fill their store. This one is not theirs.
            long bytes = limits.Bytes;
            limits.Bytes = long.MaxValue;
            foreach (Extern x in All)
                if (x is Memory m)
                {
                    int h = 17;
                    foreach (int w in MemoryMarshal.Cast<byte, int>(m.Read(0, (int)m.Size)))
                        h = unchecked((h ^ w) * 0x01000193 + (int)((uint)h >> 15));
                    o.Add("m" + (m.Size >> 16) + ":" + h);
                }
                else if (x is Table t)
                    o.Add("t" + t.Length);
                else if (x is Global g)
                    o.Add(Global(g.TypeName, g.Value));
            limits.Bytes = bytes;
            o.Add("c" + Calls);
            return string.Join("|", o);
        }
    }

#if !WASM_NO_PAUSE
    sealed class Side
    {
        public Instance One;
        public string[] Names,
            Want;
        public int Next;
        public Execution Runs;
        public int Number;
    }

    // Six modules in one store, each with a call that is paused; they go on in any order, with whole calls of other modules between. Each result has to be what the module gave alone: attack beside FILE. Those that import something stay out.
    public static int Beside(string file)
    {
        var random = new Random(7);
        bool missing = System.Environment.GetEnvironmentVariable("MISSING") != null;
        var lines = new List<string[]>();
        foreach (string line in File.ReadLines(file))
        {
            string[] p = line.Split('\t');
            if (p[1] == "" && p[3].StartsWith("starts") && p[3].IndexOf("stack") < 0 && !IsLarge(p[3]))
                lines.Add(p);
        }
        int wrong = 0,
            calls = 0,
            turns = 0,
            full = 0;
        for (int from = 0; from < lines.Count; from += 6)
        {
            var store = new Store(Wide);
            var sides = new List<Side>();
            for (int i = from; i < Math.Min(from + 6, lines.Count); i++)
            {
                try
                {
                    var module = new Module(Convert.FromBase64String(lines[i][0]));
                    sides.Add(
                        new Side
                        {
                            One = new Instance(module, null, store),
                            Names = module.ExportNames,
                            Want = lines[i][3].Split('|'),
                            Number = i,
                        }
                    );
                }
                catch (WasmTrap e) when (e.Kind == TrapKind.Limit || missing && e.Kind == TrapKind.Malformed)
                {
                    full++;
                }
            }
            while (sides.Count > 0)
            {
                Side s = sides[random.Next(sides.Count)];
                string got = null;
                Function f = null;
                int k = 0,
                    export = 0;
                // Its next function.
                for (; export < s.Names.Length; export++)
                    if (s.One.Export(s.Names[export]) is Function g && k++ == s.Next)
                    {
                        f = g;
                        break;
                    }
                if (f == null)
                {
                    sides.Remove(s);
                    continue;
                }
                string want = s.Want[k],
                    types = f.Signature;
                int colon = types.IndexOf(':');
                if (want == "-")
                {
                    s.Next++;
                    continue;
                }
                bool whole = s.Runs == null && random.Next(8) == 0;
                try
                {
                    var takes = new long[colon];
                    for (int j = 0; j < colon; j++)
                        takes[j] = Value(types[j], k + j);
                    long[] results = null;
                    if (whole)
                    {
                        results = new long[types.Length - colon - 1];
                        f.Call(takes, results);
                    }
                    else
                    {
                        s.Runs = s.Runs ?? f.Begin(takes);
                        turns++;
                        if (s.Runs.Run(random.Next(4) == 0 ? random.Next(20000) : random.Next(1, 300)))
                            results = s.Runs.Results;
                    }
                    if (results == null)
                        continue;
                    var shown = new string[types.Length - colon - 1];
                    for (int j = 0; j < shown.Length; j++)
                        shown[j] = Show(types[colon + 1 + j], results[j]);
                    got = string.Join(" ", shown);
                }
                catch (Exception e)
                {
                    got = Why(e);
                }
                s.Runs = null;
                s.Next++;
                calls++;
                if (got == want)
                    continue;
                // Together they have less memory than each had alone. Or it uses a part that is not in this build.
                if (got == "large" || got.StartsWith("Limit too much memory") || missing && got.StartsWith("Malformed"))
                {
                    full++;
                    sides.Remove(s);
                    continue;
                }
                if (++wrong <= 12)
                    Console.WriteLine(
                        "DIFFERS module "
                            + (s.Number + 1)
                            + " of those without imports, function "
                            + k
                            + "\n   alone  "
                            + Cut(want)
                            + "\n   beside "
                            + Cut(got)
                    );
                sides.Remove(s);
            }
        }
        Console.WriteLine(
            lines.Count
                + " modules, "
                + calls
                + " calls beside each other in "
                + turns
                + " turns, "
                + full
                + " had no room or lack a part, "
                + wrong
                + " wrong"
        );
        return wrong > 0 ? 1 : 0;
    }
#endif

    // So much fuel because a table.grow that fails costs up to 2^26 steps: see known.txt.
    static Limits Wide
    {
        get { return new Limits { Fuel = 40000000000, Registers = 1 << 18 }; }
    }

    static string Run(string[] p)
    {
        Module module;
        try
        {
            module = new Module(Convert.FromBase64String(p[0]));
        }
        catch (Exception e)
        {
            return "refused " + Why(e);
        }
        var world = new World(p, Wide, module, null);
        var o = new List<string> { world.Start };
        if (world.One != null)
            world.Call(o);
        return world.State(o);
    }

    // An array of more than a gigabyte: the core and V8 refuse it, each from another size on, and wasmtime often makes it.
    static bool IsLarge(string ends)
    {
        return Array.IndexOf(ends.Split('|'), "large") >= 0;
    }

    // What the core promises beyond the standard, on the same modules: attack more FILE.
    //   A state that was saved goes on in another store as the instance itself does. With any amount of fuel a call ends as it does without a limit, or at the limit, and the store works afterwards. Four threads can use one module, each in its own store.
    public static int More(string file)
    {
        int modules = 0,
            saved = 0,
            cannot = 0,
            wrong = 0,
            stopped = 0,
            full = 0;
        var random = new Random(1);
        Action<string, string, string> differs = (what, want, got) =>
        {
            if (++wrong <= 10)
                Console.WriteLine(
                    "DIFFERS module " + modules + ", " + what + "\n   want " + Cut(want) + "\n   got  " + Cut(got)
                );
        };
        foreach (string line in File.ReadLines(file))
        {
            string[] p = line.Split('\t');
            modules++;
            Module module;
            try
            {
                module = new Module(Convert.FromBase64String(p[0]));
            }
            catch (WasmTrap) when (System.Environment.GetEnvironmentVariable("MISSING") != null)
            {
                continue;
            }
            var world = new World(p, Wide, module, null);
            if (world.One == null)
                continue;
            var first = new List<string>();
            world.Call(first);
            byte[] state = null;
#if !WASM_NO_SNAPSHOTS
            try
            {
                state = world.One.Save();
            }
            catch (InvalidOperationException)
            {
                cannot++;
            }
            catch (Exception e)
            {
                differs("save", "a state", e.ToString());
            }
#endif
            if (state != null)
            {
                saved++;
                var second = new World(p, Wide, module, state) { Calls = world.Calls };
                if (second.One == null)
                    differs("continue", "starts", second.Start);
                else
                {
                    string x = world.State(new List<string>()),
                        y = second.State(new List<string>());
                    if (x != y)
                        differs("the state that came back", x, y);
                    var o1 = new List<string>();
                    var o2 = new List<string>();
                    world.Call(o1);
                    second.Call(o2);
                    x = world.State(o1);
                    y = second.State(o2);
                    if (x != y && (x + y).IndexOf("stack") < 0)
                        differs("calls after going on", x, y);
                }
            }
            // The fuel of a call: all that it needs is no more than Wide allows.
            for (int i = 0; i < 3; i++)
            {
                World small = null;
                // To make the instance costs fuel too.
                try
                {
                    small = new World(
                        p,
                        new Limits { Fuel = random.Next(1 << random.Next(4, 18)), Registers = 1 << 18 },
                        module,
                        null
                    );
                }
                catch (WasmTrap e) when (e.Kind == TrapKind.Limit)
                {
                    stopped++;
                    continue;
                }
                if (small.One == null)
                {
                    if (
                        !small.Start.StartsWith("Limit out of fuel")
                        && !small.Start.StartsWith("Limit too much memory: code")
                    )
                        differs("start with little fuel", "starts", small.Start);
                    else
                        stopped++;
                    continue;
                }
                var o = new List<string>();
                small.Call(o);
                for (int k = 0; k < o.Count; k++)
                {
                    if (o[k].StartsWith("Limit out of fuel"))
                    {
                        stopped++;
                        break;
                    }
                    if (o[k] != first[k])
                    {
                        if ((o[k] + first[k]).IndexOf("stack") < 0)
                            differs("a call with little fuel", first[k], o[k]);
                        break;
                    }
                }
                foreach (string s in o)
                    if (s.StartsWith("OF .NET"))
                        differs("little fuel", "a WasmTrap", s);
            }
            // Little memory: a call ends at the limit or goes on, whenever that comes, and the store is as good afterwards.
            for (int i = 0; i < 3; i++)
            {
                long most = random.Next(3000, 1 << random.Next(13, 21));
                World small = null;
                try
                {
                    small = new World(
                        p,
                        new Limits
                        {
                            Bytes = most,
                            Fuel = 20000000,
                            Registers = 1 << 14,
                        },
                        module,
                        null
                    );
                }
                catch (WasmTrap e) when (e.Kind == TrapKind.Limit) { }
                if (small == null || small.One == null)
                {
                    if (small != null && small.Start.StartsWith("OF .NET"))
                        differs("start with little memory", "a WasmTrap", small.Start);
                    continue;
                }
                var o = new List<string>();
                small.Call(o);
                small.Call(o);
                if (small.Store.BytesUsed > most)
                    differs("little memory", "at most " + most, small.Store.BytesUsed + "");
                foreach (string s in o)
                {
                    if (s.StartsWith("OF .NET"))
                    {
                        differs("little memory", "a WasmTrap", s);
                        break;
                    }
                    if (s.StartsWith("Limit too much"))
                    {
                        full++;
                        break;
                    }
                }
            }
            if (modules % 50 == 0)
            {
                string want = Run(p);
                var got = new string[4];
                var threads = new System.Threading.Thread[4];
                for (int i = 0; i < 4; i++)
                {
                    int n = i;
                    threads[i] = new System.Threading.Thread(
                        () =>
                        {
                            var w = new World(p, Wide, module, null);
                            var o = new List<string> { w.Start };
                            if (w.One != null)
                                w.Call(o);
                            got[n] = w.State(o);
                        },
                        16 << 20
                    );
                    threads[i].Start();
                }
                for (int i = 0; i < 4; i++)
                {
                    threads[i].Join();
                    if (got[i] != want)
                        differs("a thread", want, got[i]);
                }
            }
        }
        Console.WriteLine(
            modules
                + " modules, "
                + saved
                + " states saved and continued, "
                + cannot
                + " that refer to something outside, "
                + stopped
                + " calls stopped for fuel, "
                + full
                + " for memory, "
                + wrong
                + " wrong"
        );
        return wrong > 0 || modules == 0 ? 1 : 0;
    }

    public static int Main(string file)
    {
        int modules = 0,
            wrong = 0,
            calls = 0,
            deep = 0,
            other = 0,
            parts = 0;
        bool missing = System.Environment.GetEnvironmentVariable("MISSING") != null;
        var ends = new SortedDictionary<string, int>();
        foreach (string line in File.ReadLines(file))
        {
            string[] p = line.Split('\t');
            modules++;
            string got = Run(p),
                want = p[3];
            foreach (string s in want.Split('|'))
            {
                calls++;
                string key =
                    s == ""
                    || s[0] != (char)(s[0] | 32)
                    || s.Length > 1 && "gmtc".IndexOf(s[0]) >= 0 && (char.IsDigit(s[1]) || s[1] == (char)45)
                    || char.IsDigit(s[0])
                    || s[0] == (char)45
                    || s.IndexOf((char)32) > 0
                        ? "values"
                        : s;
                ends.TryGetValue(key, out int n);
                ends[key] = n + 1;
            }
            if (got == want)
                continue;
            // How deep calls go and how much memory there is are each engine's own.
            if (
                got.IndexOf("stack") >= 0
                || want.IndexOf("stack") >= 0
                || got.IndexOf("Limit too much memory") >= 0
                || IsLarge(got)
                || IsLarge(want)
            )
            {
                deep++;
                continue;
            }
            // A part that is not in this build: the module is refused, and nothing else.
            // Without the validator that shows at the first call.
            if (missing && got.IndexOf("Malformed ") >= 0)
            {
                parts++;
                continue;
            }
            // A type that V8 does not let JavaScript see. Or wasmtime made a tag with a type of the module, which C# cannot name.
            if (
                (want.IndexOf("LinkError") >= 0 || p[1].IndexOf("x:") >= 0) && got.StartsWith("Unlinkable")
                || want.StartsWith("refused") && want.IndexOf("TypeError") >= 0 && !got.StartsWith("refused")
            )
            {
                other++;
                continue;
            }
            if (++wrong <= 12)
                Console.WriteLine("DIFFERS module " + modules + "\n   V8   " + Cut(want) + "\n   core " + Cut(got));
        }
        Console.WriteLine(
            modules
                + " modules, "
                + calls
                + " things compared, "
                + wrong
                + " differ, "
                + deep
                + " end at a limit of an engine, "
                + other
                + " that JavaScript cannot link"
                + (missing ? ", " + parts + " use what is not in this build" : "")
                + Paused.Shown
        );
        string all = "";
        foreach (var e in ends)
            all += e.Key + " " + e.Value + ", ";
        Console.WriteLine("  " + Cut(all));
        return wrong > 0 || modules == 0 ? 1 : 0;
    }

    // Whether the core thinks of damaged modules as V8 does, and what those that it takes do: attack damage FILE [-off]. They run beside another instance, which must stay as it is. -off: without the validator, where only an exception of .NET and an endless loop are wrong.
    public static int Damage(string[] a)
    {
        bool check = a.Length < 3;
        int modules = 0,
            taken = 0,
            wrong = 0,
            parts = 0,
            calls = 0;
        long slowest = 0;
        var neighbour = new Module(
            new Build()
                .Type("i", "i")
                .Add(5, 0, 1)
                .Add(4, 0x70, 0, 4)
                .Add(6, 0x7F, 1, 0x41, 7, 0x0B)
                .Add(9, 0, 0x41, 1, 0x0B, 1, 0)
                .Function(0, null, 0x23, 0, 0x20, 0, 0x6A)
                .Export("f", 0, 0)
                .Export("t", 1, 0)
                .Export("m", 2, 0)
                .Export("g", 3, 0)
                .Bytes()
        );
        var watch = new System.Diagnostics.Stopwatch();
        var appeals = new List<string>();
        var lacking = new List<string>();
        foreach (string line in File.ReadLines(a[1]))
        {
            modules++;
            string[] p = line.Split('\t');
            byte[] b = Convert.FromBase64String(p[0]);
            string bad = null;
            watch.Restart();
            // A loop that nothing stops would hang here, so say where.
            var clock = new System.Threading.Timer(
                x =>
                {
                    Console.WriteLine("ENDLESS module " + x + ": " + p[0]);
                    System.Environment.Exit(3);
                },
                modules,
                20000,
                -1
            );
            try
            {
                Module module = null;
                string why = null;
                try
                {
                    module = new Module(b, check);
                }
                catch (WasmTrap e)
                {
                    why = e.InnerException != null ? "by " + e.InnerException : e.Message;
                }
                if (check && (module != null) != (p[1] == "1"))
                {
                    // V8 knows proposals that the core has not, and has other limits.
                    if (
                        module == null
                        && (
                            why.IndexOf("only ") >= 0
                            || why.IndexOf(" took out ") >= 0
                            || why == "malformed memop flags"
                            || why == "illegal opcode"
                            || why == "malformed value type"
                            || why == "malformed reference type"
                            || why.StartsWith("malformed type")
                            || why == "malformed block type"
                            || why.StartsWith("malformed tag")
                            || why.StartsWith("more than")
                        )
                    )
                    {
                        parts++;
                        lacking.Add(modules + "\t" + p[0] + "\t" + why);
                    }
                    else
                    {
                        appeals.Add((module == null ? "0" : "1") + "\t" + modules + "\t" + p[0] + "\t" + why);
                    }
                }
                else if (check && why != null && why.StartsWith("by "))
                    bad = why;
                if (module != null)
                {
                    taken++;
                    var store = new Store(
                        new Limits
                        {
                            Fuel = 100000,
                            Bytes = 16 << 20,
                            Registers = 1 << 14,
                            Depth = 500,
                        }
                    );
                    var other = new Instance(neighbour, null, store);
                    for (int i = 0; i < 65536; i += 977)
                        other.Memory[i] = (byte)i;
                    var imports = new Imports { MissingFunctionsTrap = true };
                    Instance one = null;
                    try
                    {
                        one = new Instance(module, imports, store);
                    }
                    catch (WasmTrap) { }
                    if (one != null)
                        foreach (string name in module.ExportNames)
                        {
                            if (!(one.Export(name) is Function f))
                                continue;
                            string s = f.Signature;
                            int k = 0;
                            for (int i = 0; s[i] != ':'; i++)
                                k += s[i] == 'v' ? 2 : 1;
                            calls++;
                            try
                            {
                                f.Call(new long[k]);
                            }
                            catch (WasmTrap e)
                            {
                                if (
                                    check
                                    && e.InnerException != null
                                    && !(e.InnerException is IndexOutOfRangeException)
                                )
                                    bad = e.InnerException.ToString();
                            }
                        }
                    if (check)
                    {
                        var t = (Table)other.Export("t");
                        bool same =
                            other.Memory.Pages == 1
                            && t.Length == 4
                            && t[0] == null
                            && t[2] == null
                            && t[1] == other.Function("f")
                            && other.Call("f", 5) == 12;
                        for (int i = 0; i < 65536; i++)
                            if (other.Memory[i] != (i % 977 == 0 ? (byte)i : 0))
                                same = false;
                        if (!same)
                            bad = "the neighbour changed";
                        if (store.BytesUsed > 16 << 20)
                            bad = "more memory than the limit";
                    }
                }
            }
            catch (Exception e)
            {
                bad = e.ToString();
            }
            clock.Dispose();
            slowest = Math.Max(slowest, watch.ElapsedMilliseconds);
            if (watch.ElapsedMilliseconds > 3000)
                bad = "took " + watch.ElapsedMilliseconds + " ms";
            if (bad != null && ++wrong <= 8)
                Console.WriteLine(
                    "WRONG module "
                        + modules
                        + " "
                        + Cut(bad)
                        + "\n  "
                        + (p[0].Length > 3000 ? p[0].Length + " letters" : p[0])
                );
        }
        // Where V8 and the core differ, a third one decides: damage.sh.
        File.WriteAllLines(a[1] + ".appeals", appeals);
        File.WriteAllLines(a[1] + ".parts", lacking);
        Console.WriteLine(
            modules
                + " damaged modules"
                + (check ? "" : ", not checked")
                + ", "
                + taken
                + " taken, "
                + calls
                + " calls, "
                + parts
                + " use parts that only V8 has, "
                + wrong
                + " wrong, the slowest took "
                + slowest
                + " ms"
        );
        return wrong > 0 || modules == 0 ? 1 : 0;
    }

    public static string Cut(string s)
    {
        return s.Length > 600 ? s.Substring(0, 600) + "..." : s;
    }
}
