// Runs the official tests that prepare.py wrote: spec FOLDER [-known LIST] [-v] [FILE...]. Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only.
// A command that needs a proposal that is not in this build is left out, and counted by the proposal.
// So is one that needs a module that was left out.
// LIST names the tests that may fail, each with the reason. Ends with 1 when another one fails, or when one of the list passes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;

static class Program
{
    static readonly HashSet<string> Has = new HashSet<string>
    {
#if !WASM_NO_SIMD
        "simd",
#endif
#if !WASM_NO_EXCEPTIONS
        "exceptions",
#endif
#if !WASM_NO_TAIL_CALLS
        "tail-call",
#endif
#if !WASM_NO_MEMORIES
        "memory64",
        "multi-memory",
        "custom-page-sizes",
        "memory-control",
#endif
#if !WASM_NO_RELAXED_SIMD
        "relaxed-simd",
#endif
#if !WASM_NO_FUNCTION_REFERENCES
        "function-references",
#endif
#if WASM_PROPOSALS
        "compact-import-section",
        "wide-arithmetic",
#endif
#if !WASM_NO_GC
        "gc",
#endif
#if WASM_ATOMICS
        "threads",
#endif
    };

    static string folder;
    static bool verbose,
        table,
        lowered;
    static int passed,
        failed,
        otherReason,
        knownFailed,
        inBrowser;

    // By file and line: why it may fail.
    static readonly Dictionary<string, string> known = new Dictionary<string, string>();
    static readonly SortedDictionary<string, int> leftOut = new SortedDictionary<string, int>(StringComparer.Ordinal);

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        folder = a[0];
        var files = new List<string>();
        for (int i = 1; i < a.Length; i++)
            if (a[i] == "-v")
                verbose = true;
            else if (a[i] == "-table")
                table = true;
            // The modules went through tools/lower: an object is a number, null is -1, an exception that leaves the module is a trap, and traps have the words of the smaller core.
            else if (a[i] == "-lowered")
                lowered = true;
            else if (a[i] == "-known")
                Known(a[++i]);
            else
                files.Add(Path.Combine(folder, a[i] + ".txt"));
        if (files.Count == 0)
        {
            files.AddRange(Directory.GetFiles(folder, "*.txt"));
            files.Sort(StringComparer.Ordinal);
        }
        int all = 0,
            clean = 0;
        foreach (string file in files)
        {
            int p = passed,
                f = failed,
                o = otherReason,
                k = knownFailed;
            var before = new Dictionary<string, int>(leftOut);
            int left = Sum();
            string name = Path.GetFileNameWithoutExtension(file);
            try
            {
                new Run(name).All(File.ReadAllLines(file));
            }
            catch (Exception e)
            {
                failed++;
                Console.WriteLine(name + ": " + e);
            }
            all++;
            left = Sum() - left;
            if (failed == f && left == 0)
                clean++;
            if (table)
            {
                var why = new List<string>();
                foreach (var one in leftOut)
                {
                    before.TryGetValue(one.Key, out int n);
                    if (one.Value > n)
                        why.Add(one.Value - n + " " + one.Key);
                }
                Console.WriteLine(
                    "| "
                        + name
                        + " | "
                        + (passed - p)
                        + " | "
                        + (otherReason - o)
                        + " | "
                        + (knownFailed - k)
                        + " | "
                        + (failed - f)
                        + " | "
                        + string.Join(", ", why)
                        + " |"
                );
            }
            if (verbose || failed > f)
                Console.WriteLine(
                    name
                        + ": "
                        + (passed - p)
                        + " passed, "
                        + (failed - f)
                        + " failed, "
                        + left
                        + " left out, "
                        + (otherReason - o)
                        + " refused with other words"
                );
        }
        if (all > 1)
            foreach (var one in known)
            {
                failed++;
                Console.WriteLine(one.Key + ": passes, but the list says it fails: " + one.Value);
            }
        foreach (var one in leftOut)
            Console.WriteLine("left out, " + one.Key + ": " + one.Value);
        Console.WriteLine(
            all
                + " files, "
                + clean
                + " of them complete: "
                + passed
                + " passed, "
                + otherReason
                + " refused with other words, "
                + failed
                + " failed, "
                + knownFailed
                + " failed for a known reason, "
                + Sum()
                + " left out"
                + Slices.Shown
                + (inBrowser > 0 ? ", " + inBrowser + " modules in the browser" : "")
        );
        return failed > 0 ? 1 : 0;
    }

    // A line: the version, FILE:LINE, the reason.
    static void Known(string list)
    {
        foreach (string line in File.ReadAllLines(list))
        {
            string[] p = line.Split(new[] { ' ' }, 3);
#if WASM_NO_MEMORIES
            if (p.Length == 3 && p[2].EndsWith("several memories", StringComparison.Ordinal))
                continue;
#endif
            if (p.Length == 3 && p[0] != "#" && folder.TrimEnd('/').EndsWith(p[0], StringComparison.Ordinal))
                known.Add(p[1], p[2]);
        }
    }

    static int Sum()
    {
        int n = 0;
        foreach (var one in leftOut)
            n += one.Value;
        return n;
    }

    sealed class Run
    {
        readonly string file;
        readonly Store store = new Store(new Limits { Bytes = 1L << 30, Fuel = 2000000000 });

        // What a thread sees, and the threads around it. A store runs one thing at a time, so a thread runs where it starts: one of the orders that the standard allows.
        // Where it waits it is paused, and goes on at the "wait" for it.
        Imports imports = new Imports();
        Dictionary<string, Instance> instances = new Dictionary<string, Instance>();
        readonly Stack<object[]> around = new Stack<object[]>();
        readonly Dictionary<string, Action> later = new Dictionary<string, Action>();
        string thread;
        readonly Dictionary<string, Module> modules = new Dictionary<string, Module>();

        // Modules that were left out, by the names that others import them by.
        readonly Dictionary<string, string> absentImports = new Dictionary<string, string>();

        // Why the last module, or the one with a name, is not here.
        readonly Dictionary<string, string> absent = new Dictionary<string, string>();
        string line;

        public Run(string file)
        {
            this.file = file;
            Give();
        }

        void Give()
        {
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            Lowered.AddTo(imports);
#endif
            HostFunction nothing = call => 0;
            imports
                .Add("spectest", "print", ":", nothing)
                .Add("spectest", "print_i32", "i:", nothing)
                .Add("spectest", "print_i64", "l:", nothing)
                .Add("spectest", "print_f32", "f:", nothing)
                .Add("spectest", "print_f64", "d:", nothing)
                .Add("spectest", "print_i32_f32", "if:", nothing)
                .Add("spectest", "print_f64_f64", "dd:", nothing);
            imports
                .Add("spectest", "global_i32", new Global(store, 'i', 666))
                .Add("spectest", "global_i64", new Global(store, 'l', 666))
                .Add("spectest", "global_f32", new Global(store, 'f', Bits.Of(666.6f)))
                .Add("spectest", "global_f64", new Global(store, 'd', Bits.Of(666.6)));
            imports
                .Add("spectest", "table", new Table(store, 'r', 10, 20))
                .Add("spectest", "memory", new Memory(store, 1, 2));
#if !WASM_NO_MEMORIES
            var table64 = new Build().Add(4, 0x70, 5, 10, 20).Export("table64", 1, 0).Bytes();
            imports.Add("spectest", "table64", new Instance(new Module(table64), null, store).Export("table64"));
#endif
        }

        // All of a file, so that no page has too many of them.
        void Dispose()
        {
#if WASM_BROWSER
            foreach (Instance one in made)
                one.Dispose();
#endif
        }

        readonly List<Instance> made = new List<Instance>();

        Instance New(Module m)
        {
            var one = new Instance(m, imports, store);
            made.Add(one);
            return one;
        }

        void Fails(string why)
        {
            if (known.Remove(file + ":" + line))
            {
                knownFailed++;
                return;
            }
            failed++;
            Console.WriteLine(file + ":" + line + ": " + why);
        }

        static void LeaveOut(string why)
        {
            leftOut.TryGetValue(why, out int n);
            leftOut[why] = n + 1;
        }

        static string Name(string s)
        {
            if (s.IndexOf('%') < 0)
                return s;
            var r = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
                if (s[i] != '%')
                    r.Append(s[i]);
                else
                {
                    r.Append(char.ConvertFromUtf32(int.Parse(s.Substring(i + 1, 6), NumberStyles.HexNumber)));
                    i += 6;
                }
            return r.ToString();
        }

        // A module that needs a part which is not in this build says the name of the part, and nothing else happens.
        void Lacks(string name)
        {
            try
            {
                new Module(File.ReadAllBytes(Path.Combine(folder, file, name)));
            }
            catch (WasmTrap e) when (e.Message.IndexOf("WASM_", StringComparison.Ordinal) >= 0) { }
        }

        Module Read(string name)
        {
            var m = new Module(File.ReadAllBytes(Path.Combine(folder, file, name)));
#if WASM_BROWSER
            // Whatever the browser takes runs there: test/Browser.
            if (Browser.TryUse(m, out string why))
                inBrowser++;
            else if (verbose)
                Console.WriteLine(file + ":" + line + ": not in the browser: " + why);
#endif
            return m;
        }

        public void All(string[] lines)
        {
            foreach (string text in lines)
            {
                string[] f = text.Split('\t');
                line = f[1];
                if (f[0] == "texts")
                {
                    for (int i = int.Parse(f[1]); i > 0; i--)
                        LeaveOut("about the text format");
                    continue;
                }
                try
                {
                    One(f);
                }
                catch (WasmTrap e)
                {
                    Fails(f[0] + " ended in " + e.Kind + ": " + e.Message);
                }
            }
            Dispose();
        }

        void One(string[] f)
        {
            switch (f[0])
            {
                case "module":
                case "define":
                    {
                        string name = Name(f[3]),
                            missing = "";
                        foreach (string need in f[4].Split(','))
                            if (need != "" && !Has.Contains(need))
                                missing += (missing == "" ? "" : ", ") + need;
                        if (f[0] == "module")
                        {
                            instances[""] = null;
                            if (name != "")
                                instances[name] = null;
                        }
                        // wasm-tools does not say so.
                        if (file == "return_call_ref" && !Has.Contains("tail-call") && !lowered)
                            missing = "tail-call";
                        absent[""] = absent[name] = missing;
                        if (missing != "")
                        {
                            // tools/lower makes no file of what it cannot make simple.
                            if (!lowered || File.Exists(Path.Combine(folder, file, f[2])))
                                Lacks(f[2]);
                            LeaveOut(missing);
                            return;
                        }
                        Module module = modules[""] = modules[name] = Read(f[2]);
                        string[] names = module.ImportNames;
                        for (int i = 0; i < names.Length; i += 2)
                            if (absentImports.TryGetValue(names[i], out string why))
                            {
                                absent[""] = absent[name] = why;
                                LeaveOut(why);
                                return;
                            }
                        if (f[0] == "module")
                            instances[""] = instances[name] = New(modules[""]);
                        passed++;
                    }
                    break;
                case "instance":
                    {
                        string name = Name(f[2]),
                            module = Name(f[3]);
                        absent[name] = absent[module];
                        if (absent[module] != "")
                        {
                            LeaveOut(absent[module]);
                            return;
                        }
                        instances[""] = instances[name] = New(modules[module]);
                        passed++;
                    }
                    break;
                case "register":
                    {
                        string name = Name(f[3]);
                        if (absent[name] != "")
                        {
                            LeaveOut(absent[name]);
                            absentImports[Name(f[2])] = absent[name];
                            return;
                        }
                        if (instances[name] == null)
                        {
                            Fails("no instance");
                            return;
                        }
                        absentImports.Remove(Name(f[2]));
                        if (instances[name] == null)
                        {
                            Fails("no instance");
                            return;
                        }
                        imports.Add(Name(f[2]), instances[name]);
                        passed++;
                    }
                    break;
                case "refuse":
                    Refuse(f);
                    break;
                case "thread":
                    {
                        // A module that was left out is left out there too.
                        string shared = Name(f[3]);
                        Instance one = shared == "" ? null : instances[shared];
                        around.Push(new object[] { imports, instances, thread });
                        thread = Name(f[2]);
                        imports = new Imports();
                        Give();
                        instances = new Dictionary<string, Instance>();
                        if (shared != "")
                            instances[shared] = one;
                    }
                    break;
                case "end":
                    {
                        object[] one = around.Pop();
                        imports = (Imports)one[0];
                        instances = (Dictionary<string, Instance>)one[1];
                        thread = (string)one[2];
                    }
                    break;
                case "wait":
                    if (later.TryGetValue(Name(f[2]), out Action rest))
                    {
                        later.Remove(Name(f[2]));
                        rest();
                    }
                    break;
                default:
                    {
                        string name = Name(f[2]);
                        if (absent[name] != "")
                        {
                            LeaveOut(absent[name]);
                            return;
                        }
                        if (instances[name] == null)
                        {
                            Fails("no instance");
                            return;
                        }
                        Action(f, instances[name]);
                    }
                    break;
            }
        }

        void Refuse(string[] f)
        {
#if WASM_NO_VALIDATOR
            if (f[3] == "invalid" || f[3] == "malformed")
            {
                known.Remove(file + ":" + line);
                LeaveOut("the validator");
                return;
            }
#endif
#if WASM_SWITCHING
            if (f[4] == "non-empty tag result type")
            {
                LeaveOut("a tag may have results with WASM_SWITCHING");
                return;
            }
#endif
            try
            {
                Module m = Read(f[2]);
                if (f[3] == "unlinkable" || f[3] == "uninstantiable")
                    new Instance(m, imports, store);
                Fails("not refused, " + f[3] + ": " + f[4]);
            }
            catch (WasmTrap e)
            {
                // The check is there to say no by itself, not to stumble. In a run outside of the memory .NET says no.
                if (
                    e.InnerException != null
                    && !(e.InnerException is IndexOutOfRangeException && f[3] == "uninstantiable")
                )
                {
                    Fails("stumbles: " + e.InnerException);
                    return;
                }
                TrapKind kind =
                    f[3] == "malformed" ? TrapKind.Malformed
                    : f[3] == "invalid" ? TrapKind.Invalid
                    : f[3] == "unlinkable" ? TrapKind.Unlinkable
                    : TrapKind.Trap;
                if (e.Kind == kind && (lowered || Alike(e.Message, f[4])))
                {
                    passed++;
                    return;
                }
                otherReason++;
                if (verbose)
                    Console.WriteLine(
                        file + ":" + line + ": refused, " + e.Kind + " " + e.Message + "; expected " + f[3] + " " + f[4]
                    );
            }
        }

        static bool Alike(string ours, string theirs)
        {
            return ours.StartsWith(theirs, StringComparison.Ordinal)
                || theirs.StartsWith(ours, StringComparison.Ordinal);
        }

        void Action(string[] f, Instance instance)
        {
            string field = Name(f[3]);
            string[] arguments = f[4] == "" ? new string[0] : f[4].Split(' '),
                expected = f[0] == "return" || f[0] == "get"
                    ? f[5] == ""
                        ? new string[0]
                        : f[5].Split(' ')
                    : null;
            var results = new long[expected == null ? 2048 : expected.Length * 2];
            if (f[0] == "get")
                results[0] = ((Global)instance.Export(field)).Value;
            else
            {
                var given = new List<long>();
                foreach (string one in arguments)
                    given.AddRange(Value(one));
                try
                {
#if (WASM_ATOMICS || !WASM_NO_LOWERED && !WASM_NO_PIECES) && !WASM_NO_PAUSE
                    if (thread != null)
                    {
                        Execution x = instance.Function(field).Begin(given.ToArray());
                        Action end = () =>
                        {
                            if (!x.Run(1000000))
                                Fails(field + " does not end");
                            else if (expected != null)
                                Compare(field, f[4], expected, x.Results);
                        };
                        if (!x.Run(1000000) && x.IsWaiting)
                            later.Add(thread, end);
                        else
                            end();
                        return;
                    }
#endif
                    Slices.Call(instance.Function(field), given.ToArray(), results, 10000000000);
                }
                catch (WasmTrap e)
                {
                    TrapKind kind =
                        f[0] == "trap" ? TrapKind.Trap
                        : f[0] == "exhaustion" ? TrapKind.Limit
                        : TrapKind.Exception;
                    if (f[0] == "return" || f[0] == "action")
                        Fails(field + " ended in " + e.Kind + ": " + e.Message);
#if WASM_BROWSER
                    // Each browser has words of its own.
                    else if (e.Kind == kind && kind == TrapKind.Trap && !Alike(e.Message, f[5]))
                        otherReason++;
#endif
                    else if (
                        lowered
                            ? e.Kind != kind && (kind == TrapKind.Limit || e.Kind != TrapKind.Trap)
                            : e.Kind != kind || !Alike(e.Message, f[5])
                    )
                        Fails(field + " ended in " + e.Kind + ": " + e.Message + "; expected " + f[0] + " " + f[5]);
                    else
                        passed++;
                    return;
                }
            }
            if (expected == null && f[0] != "action")
            {
                Fails(field + " returned; expected " + f[0] + " " + f[5]);
                return;
            }
            Compare(field, f[4], expected, results);
        }

        void Compare(string field, string given, string[] expected, long[] results)
        {
            int at = 0;
            for (int i = 0; expected != null && i < expected.Length; i++)
            {
                bool good = false;
                foreach (string one in expected[i].Split('|'))
                    good |= Matches(one, results[at], results[at + 1 < results.Length ? at + 1 : at]);
                if (!good)
                {
                    Fails(
                        field
                            + "("
                            + given
                            + ") gave "
                            + results[at].ToString("X")
                            + " "
                            + results[at + 1].ToString("X")
                            + "; expected "
                            + expected[i]
                    );
                    return;
                }
                at += expected[i].StartsWith("v:", StringComparison.Ordinal) ? 2 : 1;
            }
            passed++;
        }

        long[] Value(string text)
        {
            string[] p = text.Split(':');
            if (p[0] != "v")
                return new[] { Number(p[0], p[1]) };
            var r = new long[2];
            string[] lanes = p[2].Split(',');
            int bits = 128 / lanes.Length;
            for (int i = 0; i < lanes.Length; i++)
            {
                long x = Number(p[1], lanes[i]);
                if (bits < 64)
                    x &= (1L << bits) - 1;
                r[i * bits / 64] |= x << i * bits % 64;
            }
            return r;
        }

        // The types whose references tools/lower makes numbers.
        static bool IsObject(string type)
        {
            return type.EndsWith("ref", StringComparison.Ordinal)
                && type != "externref"
                && type != "funcref"
                && type != "nullexternref"
                && type != "nullfuncref";
        }

        long Number(string type, string text)
        {
            if (lowered && IsObject(type) && (text == "null" || type.StartsWith("null", StringComparison.Ordinal)))
                return -1;
            if (text == "null" || type.StartsWith("null", StringComparison.Ordinal))
                return 0;
            // 0 is null, so the numbers of the tests move by one.
#if !WASM_NO_GC
            if (type == "externref" || type == "anyref")
                return store.Reference(text);
#else
            if (type == "externref")
                return long.Parse(text) + 1;
#endif
            if (type == "i64" || type == "f64")
                return text[0] == '-' ? long.Parse(text) : (long)ulong.Parse(text);
            return text[0] == '-' ? int.Parse(text) : (int)uint.Parse(text);
        }

        bool Matches(string want, long low, long high)
        {
            string[] p = want.Split(':');
            if (p[0] != "v")
                return One(p[0], p[1], low);
            string[] lanes = p[2].Split(',');
            int bits = 128 / lanes.Length;
            for (int i = 0; i < lanes.Length; i++)
            {
                long x = i * bits < 64 ? low : high;
                x >>= i * bits % 64;
                if (bits == 32)
                    x = (int)x;
                else if (bits == 16)
                    x = (short)x;
                else if (bits == 8)
                    x = (sbyte)x;
                string type = p[1];
                if (bits < 32 ? Number(type, lanes[i]) << 64 - bits != x << 64 - bits : !One(type, lanes[i], x))
                    return false;
            }
            return true;
        }

        bool One(string type, string want, long got)
        {
            if (lowered && type == "refnull")
                return got == 0 || (int)got == -1;
            if (lowered && IsObject(type))
                return (int)got == -1 == (want == "null" || type.StartsWith("null", StringComparison.Ordinal));
#if !WASM_NO_GC
            if (type.EndsWith("ref", StringComparison.Ordinal) && want != "any" && want != "null")
                return (string)store.Object(got) == want;
            if (type == "i31ref")
                return (got & 1) != 0;
            if (type == "structref" || type == "arrayref")
                return (int)got > 0 && (got & 1) == 0;
#endif
            if (type == "refnull" || type.StartsWith("null", StringComparison.Ordinal))
                return got == 0;
            switch (want)
            {
                case "any":
                    return got != 0 || !type.EndsWith("ref", StringComparison.Ordinal);
                case "null":
                    return got == 0;
                case "nc":
                    return type == "f32"
                        ? ((int)got & 0x7FFFFFFF) == 0x7FC00000
                        : (got & long.MaxValue) == 0x7FF8000000000000;
                case "na":
                    return type == "f32"
                        ? ((int)got & 0x7FC00000) == 0x7FC00000
                        : (got & 0x7FF8000000000000) == 0x7FF8000000000000;
                default:
                    return Number(type, want) == got;
            }
        }
    }
}
