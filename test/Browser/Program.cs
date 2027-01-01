// The counter that src/PocketWasm/Counter.cs writes into modules for a browser, looked at without a browser: the interpreter runs the result, and it can count for itself.
// browser [-damage SEED COUNT] FILE-OR-FOLDER...: .wasm, or what test/Random writes. Of each module that the counter takes:
//   1. The result and the glue are valid modules.
//   2. Whatever is called, it ends after so many steps of the interpreter as its counter allows, and a fixed number of times more. This is what may never be wrong: a browser cannot stop a module.
//   3. What it takes of memory and tables is what its second counter says, and never more than that allows.
//   4. It does what the module did before: results, traps, memory, variables with a name, calls of C#.
// All calls go through the glue of src/PocketWasm/Glue.cs, which the interpreter runs too: only the browser and its JavaScript are missing here.
// browser -write FILE OUT: only writes the counter into it, to look at.
// -damage: COUNT damaged ones of them, without the validator before the counter. A result that is valid still has to stop.
// test/Browser/attacks: modules with the export "attack" have to use up their steps, and those with "refused" may not be taken.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;

static class Program
{
    // The steps that a call gets, and how many of the interpreter's each may stand for. A function of 24 instructions that calls nothing is free, so a loop with one call in it pays for 2 and runs some 30. The counter itself takes up to 10 in each round.
    const long Steps = 20000,
        Times = 60;

    static int modules,
        taken,
        calls,
        ended,
        wrong,
        attacks,
        looks;
    static double most;
    static string worst = "";
    static readonly SortedDictionary<string, int> refused = new SortedDictionary<string, int>();

    static void Wrong(string what)
    {
        if (++wrong <= 20)
            Console.WriteLine("WRONG " + what);
    }

    static IEnumerable<(string name, byte[] bytes)> Files(string path)
    {
        if (Directory.Exists(path))
        {
            foreach (
                string f in Directory
                    .EnumerateFiles(path, "*.wasm", SearchOption.AllDirectories)
                    .OrderBy(x => x, StringComparer.Ordinal)
            )
                yield return (f.Substring(path.Length), File.ReadAllBytes(f));
            yield break;
        }
        if (path.EndsWith(".wasm"))
        {
            yield return (path, File.ReadAllBytes(path));
            yield break;
        }
        foreach (string line in File.ReadLines(path))
        {
            string[] p = line.Split('\t');
            for (int i = 2; i < p.Length && p[0] == "M"; i++)
                yield return ("seed " + p[1] + " " + i, Convert.FromBase64String(p[i]));
        }
    }

    static readonly List<string> log = new List<string>();

    // How many calls of C# may come. The one after them ends with an exception.
    static int before;

    static string Said(int number, FuncType type, Func<int, long> argument)
    {
        string said = number + ":";
        for (int k = 0; k < type.Params.Length; k++)
            said += " " + Bits.Clean(argument(k), type.Params[k]);
        return said;
    }

    // Every function that somebody asks for: it writes down what it got, and gives a number.
    static Imports Hosts(Module m)
    {
        var imports = new Imports();
        for (int i = 0; i < m.Imports.Length; i++)
        {
            Item one = m.Imports[i];
            int number = i;
            imports.Add(one.Module, one.Name, null, c =>
            {
                log.Add(Said(number, one.Function, c.Long));
                if (before-- == 0)
                    Fail.Trap("unreachable");
                for (int k = 1; k < one.Function.Results.Length; k++)
                    c.SetResult(k, number + k);
                return number;
            });
        }
        return imports;
    }

    // An instance with its glue. The game's memory is one here too.
    sealed class Far
    {
        const int Slots = 1 << 17,
            Registers = Slots + 4096,
            Free = Registers + 16384,
            More = 16384;

        // Where the free registers begin now: at Free, or so many bytes behind it.
        int free = Free;
        readonly Memory game;
        readonly Instance outward;
        public readonly Instance Guest;
        public long Ran,
            Took;
        public readonly Store Store = new Store(
            new Limits
            {
                Fuel = Steps * Times,
                Registers = 1 << 18,
                Depth = 1 << 14,
            }
        );

        public Far(Module made, Module m, Module[] glue)
        {
            game = new Memory(Store, 4, 65536);
            var table = new Table(Store, 'r', 2);
            // Rubbish where nobody may rely on 0.
            for (int at = Slots; at < Free + More + 16384; at += 4)
                game.WriteInt(at, unchecked((int)0xABCDABCD));
            var e = new Imports()
                .Add("e", "m", game)
                .Add("e", "t", table)
                .Add("e", "h", new Global(Store, 'i', 77))
                .Add("e", "a", new Global(Store, 'i', Slots))
                .Add("e", "b", "ii:i", c =>
                {
                    int k = c.Int(1);
                    FuncType type = m.Imports[k].Function;
                    if (c.Int(0) != 77)
                        Wrong("the glue names another instance");
                    if (Far500())
                        Wrong("no look at the stack before C# runs");
                    // After some calls as if there were no end of modules below.
                    this[Glue.Seen] = log.Count % 3 == 0 ? long.MaxValue : this[Glue.Steps] + log.Count % 5 * 200;
                    int at = (int)this[Glue.Top];
                    log.Add(Said(k, type, i => Long(at + i * 8)));
                    if (before-- == 0)
                        return 1;
                    // Each second time the store got an array with more registers meanwhile. What stood in the old one is of no use, and the results are in the new one.
                    if (log.Count % 2 == 0)
                    {
                        free = at = Free + Free - free + More;
                        this[Glue.Top] = free;
                        for (int i = 0; i < 64; i++)
                            Long(Free + Free - free + More + i * 8, unchecked((long)0xABCDABCDABCDABCD));
                    }
                    for (int i = 0; i < type.Results.Length; i++)
                        Long(at + i * 8, k + i);
                    // What C# takes of the steps has to reach the module.
                    this[Glue.Steps] -= 50;
                    Took += 50;
                    return 0;
                });
            var look = new Instance(glue[2], e, Store);
            if (look.Call("p", 32) != 0)
                Wrong("the look at the stack gives something");
            e.Add("e", "r", "i:l", c =>
            {
                if (c.Int(0) != 32 || !Far500())
                    Wrong("a look at the stack without a reason");
                looks++;
                return 0;
            });
            var inward = new Instance(glue[0], e, Store);
            Guest = new Instance(made, new Imports().Add("e", inward), Store);
            e.Add("g", Guest);
            outward = new Instance(glue[1], e, Store);
            table.Items[0] = outward.Export("save").Address;
            table.Items[1] = outward.Export("load").Address;
        }

        bool Far500()
        {
            return (ulong)(this[Glue.Seen] - this[Glue.Steps]) > 500;
        }

        long Long(int at)
        {
            return (uint)game.ReadInt(at) | (long)game.ReadInt(at + 4) << 32;
        }

        void Long(int at, long x)
        {
            game.WriteInt(at, (int)x);
            game.WriteInt(at + 4, (int)(x >> 32));
        }

        public long this[int slot]
        {
            get { return Long(Slots + slot * 8); }
            set { Long(Slots + slot * 8, value); }
        }

        public string Call(int k, FuncType type, long[] arguments, out bool dry)
        {
            this[Glue.Top] = free = Free;
            this[Glue.Seen] = this[Glue.Steps];
            for (int i = 0; i < arguments.Length; i++)
                Long(Registers + i * 8, arguments[i]);
            string end = End(outward.Function("c" + k), new long[] { Registers }, out dry);
            // Before another call gets new fuel.
            Ran = Steps * Times - Store.Fuel;
            bool good = end == "";
            if (!good)
                outward.Call("save");
            for (int i = 0; good && i < type.Results.Length; i++)
                end += Bits.Clean(Long(Registers + i * 8), type.Results[i]) + (i < type.Results.Length - 1 ? " " : "");
            if (this[Glue.Top] != free)
                Wrong("the glue changed where the free registers are");
            return end;
        }
    }

    // Names that stand for two imports: C# gives one function for both.
    static bool Twice(Module m)
    {
        return m.Imports.Select(x => x.Module + "\n" + x.Name).Distinct().Count() < m.Imports.Length;
    }

    static long Sum(Instance i)
    {
        long h = 17;
        if (i.Memory != null)
        {
            h = h * 31 + i.Memory.Size;
            for (long at = 0; at < i.Memory.Size; at += 65536)
                foreach (byte b in i.Memory.Read((int)at, (int)Math.Min(65536, i.Memory.Size - at)))
                    h = unchecked((h ^ b) * 0x100000001B3);
        }
        return h;
    }

    // What a call gave, or how it ended.
    static string End(Function f, long[] arguments, out bool dry)
    {
        dry = false;
        var results = new long[f.Type.Results.Length];
        try
        {
            f.Call(arguments, results);
            return string.Join(" ", results);
        }
        catch (WasmTrap e)
        {
            dry = e.Message == Fail.NoFuel;
            return e.Kind + " " + e.Message;
        }
    }

    static readonly long[] Edges =
    {
        0,
        1,
        -1,
        2,
        7,
        65535,
        65536,
        int.MaxValue,
        int.MinValue,
        long.MaxValue,
        1L << 32,
        0x4000000040000000,
    };

    // Why it may leave one of the official modules to the interpreter.
    static readonly string[] Reasons =
    {
        "it imports a ",
        "several memories",
        " 64 bits",
        "is shared",
        "a table of exceptions",
        "makes objects",
        " a reference or a vector",
        "a family of types",
        " an exception",
        "an exception h",
    };

    static void Look(string name, Module m, bool compare, Random random)
    {
        modules++;
        byte[] bytes;
        string why;
        try
        {
            bytes = Counter.Write(m, out why);
        }
        catch (Exception e)
        {
            // The counter must refuse a module it cannot take, never throw and end the process.
            Wrong(name + ": the counter threw instead of refusing: " + e.GetType().Name + ": " + e.Message);
            return;
        }
        if (bytes == null)
        {
            refused[why] = refused.TryGetValue(why, out int n) ? n + 1 : 1;
            // What it does not know in a good module is a fault here.
            if (
                compare
                && !m.ExportsByName.ContainsKey("refused")
                && !(name.StartsWith("/") && Reasons.Any(x => why.Contains(x)))
            )
                Wrong(name + " is not taken: " + why);
            return;
        }
        Module made;
        try
        {
            made = new Module(bytes);
        }
        catch (WasmTrap e)
        {
            // Without the validator before it: the browser says this too.
            if (compare)
                Wrong(name + ": the result is no valid module: " + e.Message);
            else
                refused["damaged, and the browser says so"] = refused.TryGetValue(
                    "damaged, and the browser says so",
                    out int n
                )
                    ? n + 1
                    : 1;
            return;
        }
        taken++;
        if (compare && m.ExportsByName.ContainsKey("refused"))
            Wrong(name + " is taken");
        Module[] glue;
        try
        {
            var writes = new Glue(false);
            glue = new[] { new Module(writes.Inward(m)), new Module(writes.Outward(m)), new Module(writes.Look()) };
        }
        catch (WasmTrap e)
        {
            Wrong(name + ": the glue is no valid module: " + e.Message);
            return;
        }
        int[] functions = Counter.Named(m, ExternKind.Function),
            globals = Counter.Named(m, ExternKind.Global);
        for (int k = 0; k < functions.Length; k++)
        for (int again = 0; again < (functions.Length > 40 ? 1 : 3); again++)
        {
            FuncType type = m.Items[0][functions[k]].Function;
            var arguments = new long[type.Params.Length];
            for (int i = 0; i < arguments.Length; i++)
            {
                arguments[i] = again == 0 ? i + 1 : Edges[random.Next(Edges.Length)];
                // The core refuses more than a type has room for.
                if (type.Params[i] == PocketWasm.Type.I32 || type.Params[i] == PocketWasm.Type.F32)
                    arguments[i] = (int)arguments[i];
            }
            bool attack =
                m.ExportsByName.ContainsKey("attack")
                && (m.Start >= 0 || (Name(m, functions[k]) ?? "").StartsWith("attack"));
            calls++;
            Far far;
            try
            {
                far = new Far(made, m, glue);
            }
            catch (WasmTrap e)
            {
                if (
                    compare
                    && !e.Message.StartsWith("out of bounds")
                    && !e.Message.StartsWith("memory too large")
                    && !e.Message.StartsWith("table too large")
                )
                    Wrong(name + ": no instance: " + e.Message);
                // Data that does not fit into the memory, for example. The same happens to the module as it was.
                continue;
            }
            before = again == 2 ? random.Next(4) : 1000;
            int calledUntil = before;
            log.Clear();
            string start = "";
            bool dry = false;
            far[Glue.Steps] = Steps;
            // Little for an attack, so that it wants more than there is.
            long may = attack ? 3 << 20 : 64 << 20,
                size = Taken(far.Guest);
            far[Glue.Left] = may;
            // The variables have what the module gave them, before C# changes one.
            for (int i = 0; i < globals.Length; i++)
                far[Glue.Variables + i] = Value(far.Guest, "g" + i);
            if (m.Start >= 0)
                start = far.Call(Array.IndexOf(functions, m.Start), m.Items[0][m.Start].Function, new long[0], out dry);
            long news = random.Next();
            for (int i = 0; i < globals.Length; i++)
                if (again > 0)
                    far[Glue.Variables + i] = news + i;
            string got = start != "" ? start : far.Call(k, type, arguments, out dry);
            long used = Steps - far[Glue.Steps],
                ran = far.Ran;
            bool stopped = far[Glue.Steps] < 0;
            if (may - far[Glue.Left] != Taken(far.Guest) - size || far[Glue.Left] < 0)
                Wrong(
                    name
                        + ", "
                        + k
                        + ": took "
                        + (Taken(far.Guest) - size)
                        + " bytes, and the counter counted "
                        + (may - far[Glue.Left])
                );
            if (stopped)
                ended++;
            if (used < far.Took)
                Wrong(name + ", " + k + ": C# took " + far.Took + " steps, and " + used + " are gone");
            if (dry)
                Wrong(
                    name
                        + ", "
                        + k
                        + "("
                        + string.Join(" ", arguments)
                        + "): "
                        + ran
                        + " steps ran, and the counter counted "
                        + used
                );
            else if (used >= 100 && (double)ran / used > most)
            {
                most = (double)ran / used;
                worst = name + ", function " + k;
            }
            string price = Name(m, functions[k]) ?? "";
            if (price.StartsWith("costs-"))
            {
                int least = int.Parse(price.Split('-')[1]);
                if (used < least || used > least + 100)
                    Wrong(name + ", " + price + ": the counter took " + used);
            }
            if (attack && !stopped)
                Wrong(name + ": an attack that ends, " + got + ". It has to run until the counter stops it");
            if (attack && stopped)
                attacks++;
            if (!compare || stopped || attack || Twice(m) || Name(m, functions[k]) == null)
                continue;
            // The same without a counter.
            string said = string.Join("\n", log);
            log.Clear();
            before = calledUntil;
            string want;
            Instance near = null;
            try
            {
                near = new Instance(
                    m,
                    Hosts(m),
                    new Store(new Limits { Fuel = Steps * Times * 2, Registers = 1 << 18 })
                );
                for (int i = 0; i < globals.Length; i++)
                    if (again > 0)
                        near.Store.Globals[near.Items[3][globals[i]].Address] = news + i;
                want = End(near.Function(Name(m, functions[k])), arguments, out dry);
            }
            catch (WasmTrap e)
            {
                want = e.Kind + " " + e.Message;
            }
            string where = name + ", " + k + "(" + string.Join(" ", arguments) + "): ";
            if (want != got)
                Wrong(where + "before " + want + ", with the counter " + got);
            else if (said != string.Join("\n", log))
                Wrong(where + "other calls of C#");
            else if (near != null && Sum(near) != Sum(far.Guest))
                Wrong(where + "another memory");
            for (int i = 0; near != null && i < globals.Length; i++)
                if (
                    Bits.Clean(near.Store.Globals[near.Items[3][globals[i]].Address], m.Items[3][globals[i]].Type)
                    != Bits.Clean(far[Glue.Variables + i], m.Items[3][globals[i]].Type)
                )
                    Wrong(where + "variable " + i + " differs");
        }
    }

    // Of memory, and of tables as the counter counts them.
    static long Taken(Instance i)
    {
        long r = i.Memory == null ? 0 : i.Memory.Size;
        foreach (Extern one in i.Items[1])
            r += ((Table)one).Length * 8L;
        return r;
    }

    static long Value(Instance i, string name)
    {
        return ((Global)i.Export(name)).Value;
    }

    // Null: only the module itself names it, as its start.
    static string Name(Module m, int function)
    {
        foreach (Item one in m.Exports)
            if (one.Kind == ExternKind.Function && one.At == function)
                return one.Name;
        return null;
    }

    // Instructions that no engine has today. Another one may know them tomorrow, and what stands behind them. So the counter has to refuse them: read with a wrong length, they could hide a loop.
    static void Unknown()
    {
        foreach (
            string op in new[]
            {
                "FB1F",
                "FB7F",
                "FC12",
                "FC13",
                "FC20",
                "FD9402",
                "FDFF03",
                "FE00",
                "FE1002",
                "FF",
                "E0",
                "E3",
                "C5",
                "D7",
                "16",
                "1D",
                "27",
                "0640",
                "0700",
                "09",
                "18",
                "19",
            }
        )
        {
            var code = new Made(16).Byte(0);
            for (int i = 0; i < op.Length; i += 2)
                code.Byte(Convert.ToInt32(op.Substring(i, 2), 16));
            code.Byte(0x0B);
            Made m = new Made(64)
                .Code("\0asm\u0001\0\0\0")
                .Section(1, new Made(8).Code("\u0001\u0060\0\0"))
                .Section(3, new Made(8).Code("\u0001\0"))
                .Section(10, new Made(16).U(1).Part(code));
            byte[] made = Counter.Write(new Module(m.Whole(), false), out string why);
            // Also not the try, catch and delegate of old browsers, which the core does not know.
            if (made != null || !why.Contains("is not known"))
                Wrong("the instruction " + op + ": " + (why ?? "taken"));
        }
    }

    // A module may not name the counters. The browser would let it, because they are there. Nor variables of a function that are the counter's.
    static void Counters()
    {
        foreach (
            string code in new[]
            {
                "\u0001\u0001\u007FB\0$\0\u000B",
                "\0#\0\u001A\u000B",
                "\0B\0!\0\u000B",
                "\u0001\u0001~B\0!\u0001\u000B",
            }
        )
        {
            Made m = new Made(64)
                .Code("\0asm\u0001\0\0\0")
                .Section(1, new Made(8).Code("\u0001\u0060\0\0"))
                .Section(3, new Made(8).Code("\u0001\0"))
                .Section(10, new Made(16).U(1).Part(new Made(16).Code(code)));
            if (Counter.Write(new Module(m.Whole(), false), out string why) != null || !why.Contains("not there"))
                Wrong("a module that names the counters: " + (why ?? "taken"));
        }
    }

    // A loop with a body of so many instructions, ten times round. Each has to be paid for: the interpreter leaves out those that do nothing, so its steps would not show it. And 1, 2 and 3 bytes for the number that is paid.
    static void Sizes()
    {
        for (int n = 1; n <= 40000; n = n < 300 ? n + 1 : n * 5 / 4)
        {
            // loop, n times nop, and again while ++x < 10.
            var code = new Made(n + 32).Code("\u0001\u0001\u007F\u0003\u0040");
            for (int i = 0; i < n; i++)
                code.Byte(1);
            code.Code("\u0020\0A\u0001j\"\0A\u000AH\u000D\0\u000B\u000B");
            Made whole = new Made(n + 64)
                .Code("\0asm\u0001\0\0\0")
                .Section(1, new Made(8).Code("\u0001\u0060\0\0"))
                .Section(3, new Made(8).Code("\u0001\0"))
                .Section(7, new Made(8).Code("\u0001\u0001a\0\0"))
                .Section(10, new Made(n + 32).U(1).Part(code));
            var m = new Module(whole.Whole());
            var made = new Module(Counter.Write(m, out _));
            var writes = new Glue(false);
            var far = new Far(
                made,
                m,
                new[] { new Module(writes.Inward(m)), new Module(writes.Outward(m)), new Module(writes.Look()) }
            );
            far[Glue.Steps] = 1 << 30;
            far[Glue.Left] = 1 << 20;
            string end = far.Call(0, m.Items[0][0].Function, new long[0], out _);
            long used = (1 << 30) - far[Glue.Steps];
            if (end != "" || used < 10 * n || used > 10 * (n + 10) + 10)
                Wrong("a loop of " + n + " instructions, ten times: " + end + ", the counter took " + used);
        }
    }

    // Modules the validator would reject, which reach the counter on a build without it (new Module(bytes, false), or WASM_NO_VALIDATOR).
    // An export or a start that names something not there must be refused, not throw: a module ends in a trap and in nothing else.
    static void Malformed()
    {
        var cases = new (string what, Made module)[]
        {
            (
                "an export of a function that is not there",
                new Made(64)
                    .Code("\0asm\u0001\0\0\0")
                    .Section(1, new Made(8).Code("\u0001\u0060\0\0"))
                    .Section(3, new Made(8).Code("\u0001\0"))
                    .Section(7, new Made(8).U(1).Name("a").Byte(0).U(5))
                    .Section(10, new Made(16).U(1).Part(new Made(8).Code("\0\u000B")))
            ),
            (
                "a start that is not there",
                new Made(64)
                    .Code("\0asm\u0001\0\0\0")
                    .Section(1, new Made(8).Code("\u0001\u0060\0\0"))
                    .Section(3, new Made(8).Code("\u0001\0"))
                    .Section(8, new Made(8).U(5))
                    .Section(10, new Made(16).U(1).Part(new Made(8).Code("\0\u000B")))
            ),
            (
                "an export of a variable that is not there",
                new Made(64)
                    .Code("\0asm\u0001\0\0\0")
                    .Section(1, new Made(8).Code("\u0001\u0060\0\0"))
                    .Section(3, new Made(8).Code("\u0001\0"))
                    .Section(7, new Made(8).U(1).Name("g").Byte(3).U(5))
                    .Section(10, new Made(16).U(1).Part(new Made(8).Code("\0\u000B")))
            ),
        };
        foreach (var one in cases)
        {
            Module parsed;
            try
            {
                parsed = new Module(one.module.Whole(), false);
            }
            catch (WasmTrap e)
            {
                // The reader sees a wrong export. A wrong start comes as far as the counter without the validator.
                if (one.what.Contains("start"))
                    Wrong(one.what + " is refused before the counter: " + e.Message);
                continue;
            }
            try
            {
                if (Counter.Write(parsed, out string why) != null || !why.Contains("not there"))
                    Wrong(one.what + ": " + (why ?? "taken"));
            }
            catch (Exception e)
            {
                Wrong("the counter threw on " + one.what + " instead of refusing: " + e.GetType().Name);
            }
        }
    }

    static int Main(string[] a)
    {
        Unknown();
        Counters();
        Sizes();
        Malformed();
        int from = 0,
            seed = 1,
            count = 0;
        if (a.Length > 2 && a[0] == "-damage")
        {
            seed = int.Parse(a[1]);
            count = int.Parse(a[2]);
            from = 3;
        }
        if (a.Length == 3 && a[0] == "-write")
        {
            byte[] made = Counter.Write(new Module(File.ReadAllBytes(a[1]), false), out string why);
            Console.WriteLine(why);
            if (made != null)
                File.WriteAllBytes(a[2], made);
            return made == null ? 1 : 0;
        }
        var random = new Random(seed);
        var good = new List<(string name, byte[] bytes)>();
        foreach (string path in a.Skip(from))
        foreach (var one in Files(path))
        {
            Module m;
            try
            {
                m = new Module(one.bytes);
            }
            catch (WasmTrap)
            {
                continue;
            }
            if (count > 0 && one.bytes.Length > 8)
                good.Add(one);
            else if (count == 0)
                Look(one.name, m, true, random);
        }
        for (int i = 0; i < count; i++)
        {
            var one = good[random.Next(good.Count)];
            var damaged = (byte[])one.bytes.Clone();
            for (int k = random.Next(1, 5); k > 0; k--)
                damaged[random.Next(8, damaged.Length)] = (byte)random.Next(256);
            Module m;
            try
            {
                m = new Module(damaged, false);
            }
            catch (WasmTrap)
            {
                continue;
            }
            Look(one.name + ", damaged " + i, m, false, random);
        }
        foreach (var one in refused)
            Console.WriteLine(one.Value + " not taken: " + one.Key);
        Console.WriteLine("a step stands for " + most.ToString("0.0") + " of the interpreter at most: " + worst);
        Console.WriteLine(
            modules
                + " modules, "
                + taken
                + " taken, "
                + calls
                + " calls, "
                + ended
                + " of them stopped by the counter, "
                + looks
                + " looks at the stack, "
                + (attacks > 0 ? attacks + " attacks, " : "")
                + wrong
                + " wrong"
        );
        return wrong > 0 || taken == 0 ? 1 : 0;
    }
}
