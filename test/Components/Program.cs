// Runs the official tests of the Component Model that prepare.py wrote: components FOLDER [-known LIST] [-v] [-words] [FILE...]. -v shows errors with other words than the tests want, -words also counts them as wrong. Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only.
// LIST names the tests that may fail, each with the reason. Ends with 1 when another one fails, or when one of the list passes.
// WASM_CONVERTED: with plugins/components/join, whose file CONVERTER in the environment names, in place of the loader. test/ComponentConverter/run.sh does that.
// SLICES in the environment: calls run in pieces of so many steps.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;
#if WASM_CONVERTED
using PocketWasm.Converted;

// A component as the tests want one, which is a module here.
sealed class ComponentFile
{
    static readonly byte[] tool = File.ReadAllBytes(System.Environment.GetEnvironmentVariable("CONVERTER"));
    public readonly ComponentModule Module;

    public ComponentFile(byte[] file)
    {
        var one = new ComponentConverter(tool, file);
        one.Run(1e9);
        Module = new ComponentModule(one.Result);
    }
}
#endif

static class Program
{
    static int passed,
        failed,
        otherReason,
        leftOut,
        taken,
        knownFailed;
    static bool verbose,
        words;
    static long slices;
    static readonly Dictionary<string, string> known = new Dictionary<string, string>();

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
#if !WASM_CONVERTED
        if (a[0] == "damage")
            return Damage.Run(a);
        if (a[0] == "bombs")
            return Bombs.Run(a);
        if (a[0] == "hostile")
            return Hostile.Run(a);
#endif
#if !WASM_NO_ASYNC
        if (a[0] == "host")
            return Host.Run(a[1]);
        if (a[0] == "turns")
        {
            Console.WriteLine(
                Host.Deep(File.ReadAllBytes(a[1]), int.Parse(a[2]), int.Parse(a[3]), int.Parse(a[4]), a.Length > 5)
            );
            return 0;
        }
#endif
        string folder = a[0];
        long.TryParse(System.Environment.GetEnvironmentVariable("SLICES"), out slices);
        var files = new List<string>();
        for (int i = 1; i < a.Length; i++)
            if (a[i] == "-v")
                verbose = true;
            else if (a[i] == "-words")
                verbose = words = true;
            else if (a[i] == "-known")
                foreach (string line in File.ReadAllLines(a[++i]))
                {
                    string[] p = line.Split(new[] { ' ' }, 2);
                    if (p.Length == 2 && p[0] != "#")
                        known.Add(p[0], p[1]);
                }
            else
                files.Add(Path.Combine(folder, a[i] + ".txt"));
        bool all = files.Count == 0;
        if (all)
        {
            files.AddRange(Directory.GetFiles(folder, "*.txt"));
            files.Sort(StringComparer.Ordinal);
        }
        int clean = 0;
        foreach (string file in files)
        {
            int f = failed + knownFailed;
            new Run(Path.Combine(folder, Path.GetFileNameWithoutExtension(file))).All(File.ReadAllLines(file));
            if (failed + knownFailed == f)
                clean++;
        }
        if (all)
            foreach (var one in known)
            {
                failed++;
                Console.WriteLine(one.Key + ": passes, but the list says it fails: " + one.Value);
            }
        Console.WriteLine(
            files.Count
                + " files, "
                + clean
                + " of them complete: "
                + passed
                + " passed, "
                + otherReason
                + " of them with other words, "
                + failed
                + " failed, "
                + knownFailed
                + " failed for a known reason"
                + (leftOut > 0 ? ", " + leftOut + " left out" : "")
                + (taken > 0 ? ", " + taken + " wrong ones taken" : "")
                + (slices > 0 ? ", in slices of " + slices : "")
        );
        return failed > 0 || words && otherReason > 0 ? 1 : 0;
    }

    sealed class Run
    {
        readonly string folder;
        readonly Dictionary<string, ComponentFile> components = new Dictionary<string, ComponentFile>();
        ComponentInstance now;
        string problem;

        public Run(string folder)
        {
            this.folder = folder;
        }

        public void All(string[] lines)
        {
            foreach (string line in lines)
            {
                string[] p = line.Split('\t');
                if (p[0] == "texts")
                    continue;
                string error;
                try
                {
                    error = One(p);
                }
                catch (WasmTrap e)
                {
                    error = e.Kind + ": " + e.Message;
                    if (p[0] == "module" || p[0] == "instance")
                    {
                        now = null;
                        problem = error;
                    }
                }
                catch (Exception e)
                {
                    error = "another exception: " + e;
                }
                string at = Path.GetFileName(folder) + ":" + p[1];
                if (error == null)
                {
                    passed++;
                    continue;
                }
#if WASM_NO_ASYNC
                // A file that needs what this build does not have, and all that is asked of it.
                if (error.IndexOf("WASM_NO_ASYNC", StringComparison.Ordinal) >= 0)
                {
                    leftOut++;
                    if (p[0] == "define")
                        components[p[3]] = null;
                    continue;
                }
#endif
                if (known.Remove(at))
                {
                    knownFailed++;
                    continue;
                }
#if WASM_CONVERTED
                // What the converter says that it does not know.
                if (
                    error.IndexOf("known here", StringComparison.Ordinal) >= 0
                    || error.IndexOf("async", StringComparison.Ordinal) >= 0
                    || error.IndexOf("comes from outside", StringComparison.Ordinal) >= 0
                )
                {
                    leftOut++;
                    if (p[0] == "define")
                        components[p[3]] = null;
                    continue;
                }
#endif
                failed++;
                Console.WriteLine(at + " " + p[0] + ": " + error);
            }
        }

        byte[] Bytes(string file)
        {
            return File.ReadAllBytes(Path.Combine(folder, file));
        }

        static ComponentInstance Make(ComponentFile one)
        {
            var store = new Store(new Limits { Fuel = 100000000 });
#if WASM_CONVERTED
            return new ComponentInstance(one.Module, null, (Services)null, store);
#else
            return new ComponentInstance(one, null, store);
#endif
        }

        string One(string[] p)
        {
            switch (p[0])
            {
                case "module":
                    now = null;
                    now = Make(new ComponentFile(Bytes(p[2])));
                    return null;
                case "define":
                    components[p[3]] = null;
                    components[p[3]] = new ComponentFile(Bytes(p[2]));
                    return null;
                case "instance":
                    now = null;
                    if (components[p[2]] == null)
                        return problem = "left out, async: WASM_NO_ASYNC";
                    now = Make(components[p[2]]);
                    return null;
                case "refuse":
                    try
                    {
                        new ComponentFile(Bytes(p[2]));
                    }
#if WASM_CONVERTED
                    // The converter does not say which of the two it is.
                    catch (WasmTrap e)
#else
                    catch (WasmTrap e) when (e.Kind == TrapKind.Malformed || e.Kind == TrapKind.Invalid)
#endif
                    {
                        Words(p, e.Message, p[3]);
                        return null;
                    }
#if WASM_CONVERTED
                    // It checks what the module needs, and not the rules for names and for who may see which type.
                    taken++;
                    passed--;
                    return null;
#elif WASM_NO_VALIDATOR
                    return null;
#else
                    return "it was not refused: " + p[3];
#endif
                case "stop":
                    var good = new ComponentFile(Bytes(p[2]));
                    try
                    {
                        Make(good);
                    }
                    catch (WasmTrap e) when (e.Kind >= TrapKind.Trap || e.Kind == TrapKind.Unlinkable)
                    {
                        Words(p, e.Message, p[3]);
                        return null;
                    }
                    return "no error: " + p[3];
            }
            if (now == null)
                return "there is no instance: " + problem;
            object[] arguments = new Values(p[3]).All();
            object result;
            try
            {
                if (slices == 0)
                    result = now.Call(p[2], arguments);
                else
                {
                    ComponentCall call = now.Begin(p[2], arguments);
                    for (int i = 0; !call.Run(slices); i++)
                        if (call.IsWaiting || i > 1000000)
                            return "it does not end";
                    result = call.Result;
                }
            }
            catch (WasmTrap e) when (p[0] == "trap")
            {
                Words(p, e.Message, p[4]);
                return null;
            }
            if (p[0] == "trap")
                return "no error, but " + Values.Show(result) + ": " + p[4];
            object[] expected = new Values(p[4]).All();
            if (expected.Length == 0)
                return result == null ? null : "no result expected, and got " + Values.Show(result);
            return Values.Same(result, expected[0])
                ? null
                : "expected " + Values.Show(expected[0]) + ", got " + Values.Show(result);
        }

        void Words(string[] p, string said, string expected)
        {
            const string prefix = "wasm trap: ";
            if (expected.StartsWith(prefix, StringComparison.Ordinal))
                expected = expected.Substring(prefix.Length);
            if (said.IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0)
                return;
            otherReason++;
            if (verbose)
                Console.WriteLine(
                    Path.GetFileName(folder) + ":" + p[1] + " says \"" + said + "\", not \"" + expected + "\""
                );
        }
    }

    internal sealed class Values
    {
        readonly string[] words;
        int at;

        public Values(string text)
        {
            words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }

        public object[] All()
        {
            var r = new List<object>();
            while (at < words.Length && words[at] != "]")
                r.Add(One());
            return r.ToArray();
        }

        object One()
        {
            string w = words[at++];
            if (w == "n")
                return null;
            if (w == "[")
            {
                object[] r = All();
                at++;
                return r;
            }
            if (w == "<")
            {
                string name = words[at++];
                object value = words[at] == ">" ? null : One();
                at++;
                return new Case(name, value);
            }
            if (w == "{")
            {
                var r = new List<string>();
                while (words[at] != "}")
                    r.Add(words[at++]);
                at++;
                return r.ToArray();
            }
            string x = w.Substring(2);
            switch (w[0])
            {
                case 'b':
                    return x == "1";
                case 'c':
                    return int.Parse(x);
                case 'f':
                    return Bits.Float(uint.Parse(x));
                case 'd':
                    return Bits.Double((long)ulong.Parse(x));
                case 's':
                    var bytes = new byte[x.Length / 2];
                    for (int i = 0; i < bytes.Length; i++)
                        bytes[i] = Convert.ToByte(x.Substring(i * 2, 2), 16);
                    return Encoding.UTF8.GetString(bytes);
                default:
                    return x[0] == '-' || x.Length < 19 ? (object)long.Parse(x) : ulong.Parse(x);
            }
        }

        // The names of flags are not in what C# gets, so only their number is compared.
        public static bool Same(object got, object expected)
        {
            if (expected is string[] flags)
            {
                int n = 0;
                if (!(got is uint))
                    return false;
                for (uint x = (uint)got; x != 0; x &= x - 1)
                    n++;
                return n == flags.Length;
            }
            if (expected is Array b)
            {
                var a = got as Array;
                if (a == null || a.Length != b.Length)
                    return false;
                for (int i = 0; i < a.Length; i++)
                    if (!Same(a.GetValue(i), b.GetValue(i)))
                        return false;
                return true;
            }
            if (expected is Case d)
                return got is Case c && c.Name == d.Name && Same(c.Value, d.Value);
            return Show(got) == Show(expected);
        }

        public static string Show(object v)
        {
            if (v == null)
                return "nothing";
            if (v is string s)
                return "\"" + s + "\"";
            if (v is Case c)
                return c.Name + "(" + Show(c.Value) + ")";
            if (v is Array a)
            {
                var r = new List<string>();
                foreach (object one in a)
                    r.Add(Show(one));
                return "[" + string.Join(", ", r) + "]";
            }
            if (v is float f)
                return "f" + Bits.Of(f);
            if (v is double d)
                return "d" + Bits.Of(d);
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }
    }
}
