// Runs what make.js wrote and compares with V8: random FILE [-v | -first] [-where] [-lowered]. -first: only until something differs. Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only. Ends with 1 when something differs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using PocketWasm;

static class Program
{
    static readonly List<string> log = new List<string>();

    static string Show(byte type, long x)
    {
        if (type == 0x7D && float.IsNaN(Bits.Float(x)) || type == 0x7C && double.IsNaN(Bits.Double(x)))
            return "nan";
        return type == 0x7D || type == 0x7F ? ((int)x).ToString() : x.ToString();
    }

    // The words of make.js. V8 says the same for a NaN and for a number that is too large.
    static string Reason(WasmTrap e)
    {
        string kind = Kind(e);
        if (lowered)
            return Plain(kind);
#if !WASM_NO_TRACES
        if (where && kind != "stack" && kind != "exception")
            return kind + "@" + Way(e.Calls);
#endif
        return kind;
    }

    // The modules went through tools/lower. An exception that nobody catches is a trap then, and traps have other reasons.
    static bool lowered;

    // Whether the last call ended because an exception wanted to leave its module.
    static bool left;

    static string Plain(string kind)
    {
        return kind != "" && kind[0] >= 'a' && kind != "stack" && !kind.StartsWith("nan", StringComparison.Ordinal)
            ? "trap"
            : kind;
    }

    // make.js wrote with the part "where" which functions a trap ended.
    static bool where;

    // "    at name (wasm:wasm-function[12]:0x1a2)" as 12:1a2.
    static string Way(string calls)
    {
        const string mark = "wasm-function[",
            cut = "    ... ";
        string r = "";
        int middle = calls.IndexOf(cut, StringComparison.Ordinal);
        if (middle >= 0)
        {
            int from = middle + cut.Length;
            return Way(calls.Substring(0, middle))
                + ",..."
                + calls.Substring(from, calls.IndexOf(' ', from) - from)
                + ","
                + Way(calls.Substring(from));
        }
        for (int at = 0; (at = calls.IndexOf(mark, at, StringComparison.Ordinal)) >= 0; )
        {
            at += mark.Length;
            int end = calls.IndexOf(']', at),
                line = calls.IndexOf('\n', at);
            string offset = calls.Substring(end + 1, line - end - 1).TrimEnd(')');
            r += (r == "" ? "" : ",") + calls.Substring(at, end - at) + offset.Replace("0x", "");
        }
        return r;
    }

    static string Kind(WasmTrap e)
    {
        // It can say more when a memory could not grow before.
        if (e.Message.StartsWith("unreachable", StringComparison.Ordinal))
            return "unreachable";
        switch (e.Message)
        {
            case "integer divide by zero":
                return "zero";
            case "integer overflow":
            case "invalid conversion to integer":
                return "overflow";
            case "out of bounds memory access":
            case "unaligned atomic":
                return "memory";
            case "expected shared memory":
                return "shared";
            case "out of bounds table access":
            case "undefined element":
                return "table";
            case "uninitialized element":
            case "indirect call type mismatch":
                return "call";
            case "null exception reference":
            case "null reference":
            case "null structure reference":
            case "null array reference":
            case "null i31 reference":
            case "null function reference":
                return "null";
            case "cast failure":
                return "cast";
            case "out of bounds array access":
                return "array";
            case "uncaught exception":
                return "exception";
            case "call stack exhausted":
                return "stack";
            default:
                return "?" + e.Message;
        }
    }

    static int Hash(ReadOnlySpan<int> words)
    {
        int h = 17;
        foreach (int w in words)
            h = unchecked((h ^ w) * 0x01000193 + (int)((uint)h >> 15));
        return h;
    }

    // As make.js counts the log: each byte is a word.
    static int HashText(string text)
    {
        var words = new int[text.Length];
        for (int i = 0; i < words.Length; i++)
            words[i] = text[i];
        return Hash(words);
    }

    static int wrong;
    static bool first;

    static void Differs(string what, string want, string got)
    {
        wrong++;
        if (first)
        {
            Console.WriteLine("differs");
            Environment.Exit(1);
        }
        if (wrong <= 20)
            Console.WriteLine(what + "\n  V8   " + want + "\n  here " + got);
    }

    // AGAIN: each group of modules a second time, with the same Module objects in a new store. The code that the first time made has to be right there.
    static readonly bool again = Environment.GetEnvironmentVariable("AGAIN") != null;
    static readonly Dictionary<string, Module> read = new Dictionary<string, Module>();

    static Module Read(string text)
    {
        if (!read.TryGetValue(text, out Module m))
        {
            m = new Module(Convert.FromBase64String(text));
            if (again)
                read[text] = m;
        }
        return m;
    }

    static IEnumerable<string> Lines(string file)
    {
        var group = new List<string>();
        foreach (string line in File.ReadLines(file))
        {
            if (line[0] == 'M' || line[0] == 'G')
            {
                foreach (string one in group)
                    yield return one;
                group.Clear();
                read.Clear();
            }
            if (again)
                group.Add(line);
            yield return line;
        }
        foreach (string one in group)
            yield return one;
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        first = a.Length > 1 && a[1] == "-first";
        where = Array.IndexOf(a, "-where") > 0;
        lowered = Array.IndexOf(a, "-lowered") > 0;
        int modules = 0,
            calls = 0,
            others = 0,
            between = 0;
        Instance[] pair = null;
        string seed = "";
        var numbers = new Dictionary<Function, string>();
        int inBrowser = 0;
#if WASM_BROWSER
        var all = new List<Instance>();
#endif
        foreach (string line in Lines(a[0]))
        {
            string[] p = line.Split('\t');
            if (p[0] == "M")
            {
                modules++;
                seed = p[1];
#if WASM_BROWSER
                foreach (Instance one in all)
                    one.Dispose();
                all.Clear();
#endif
                pair = null;
                try
                {
                    // V8 has room for more calls than the limits allow without being asked.
                    var store = new Store(new Limits { Registers = 1 << 18, Fuel = 100000000 });
                    var imports = Hosts();
                    numbers.Clear();
                    var made = new Instance[p.Length - 2];
                    for (int i = 0; i < made.Length; i++)
                    {
                        Module module = Read(p[2 + i]);
#if WASM_BROWSER
                        // The modules of "make.js alone", in the browser's own engine: test/Browser.
                        if (Browser.TryUse(module, out string why))
                            inBrowser++;
                        else if (wrong == 0)
                            Differs("seed " + seed, "the browser takes it", why);
#endif
                        made[i] = new Instance(module, imports, store);
#if WASM_BROWSER
                        all.Add(made[i]);
#endif
                        imports.Add("a", made[i]);
                        foreach (string name in made[i].Module.ExportNames)
                            if (name[0] == 'f')
                                numbers[made[i].Function(name)] = "ab"[i] + name.Substring(1);
                    }
                    pair = made;
                }
                catch (Exception e)
                {
                    Differs("seed " + seed, "takes it", e.ToString());
                }
                continue;
            }
            calls++;
            if (p[0] == "D")
            {
                others += Judge(p);
                continue;
            }
            if (p[0] == "G")
            {
                modules++;
                seed = p[1];
                pair = Objects(p[2]);
                continue;
            }
            if (pair == null)
                continue;
            if (p[0] == "H")
            {
                string got = Call(pair[0].Function(p[1]), p[2]);
                if (got == (lowered ? Plain(p[3]) : p[3]))
                    continue;
                Differs("seed " + seed + ", " + p[1] + "(" + p[2] + ")", p[3], got);
                pair = null;
                continue;
            }
            if (p[0] == "C")
            {
                // An exported function that may throw is not the same one that stands in a table.
                if (lowered)
                {
                    p[6] = "";
                    p[7] = System.Text.RegularExpressions.Regex.Replace(p[7], "[ab?][0-9]*", "f");
                }
                string got = Program1(pair, p, numbers),
                    want = (lowered ? Plain(p[3]) : p[3]) + "\t" + string.Join("\t", p, 4, p.Length - 4);
#if WASM_BROWSER
                // Firefox does not say of what.
                if (got.StartsWith("?index out of bounds\t") && (p[3] == "memory" || p[3] == "table"))
                    got = p[3] + got.Substring(got.IndexOf('\t'));
#endif
                if (got == want)
                    continue;
                // An exception of the other module does not come in, so nobody catches it, and the call ends there. In V8 it goes on, and may end later for another reason.
                if (lowered && p[1][0] == 'b' && left)
                {
                    between++;
                    pair = null;
                    continue;
                }
                string[] g = got.Split('\t'),
                    w = want.Split('\t'),
                    what =  { "result", "log", "globals", "memories", "tables" };
                string wants = "",
                    gives = "";
                for (int i = 0; i < 5; i++)
                    if (g[i] != w[i])
                    {
                        wants += what[i] + ": " + w[i] + "  ";
                        gives += what[i] + ": " + g[i] + "  ";
                    }
                Differs("seed " + seed + ", " + p[1] + "(" + p[2] + ")", wants, gives);
                // What follows in this module starts from another state.
                pair = null;
            }
            else
            {
                string got = Operation(pair[0], p),
                    result = lowered ? Plain(p[3]) : p[3],
                    want = p[0] == "O" ? result
                    : p[0] == "V" ? result + "\t" + p[6]
                    : result + "\t" + p[4];
                if (got != want)
                    Differs("operation " + line, want, got);
            }
        }
        Console.WriteLine(
            modules
                + " modules, "
                + calls
                + " calls, "
                + wrong
                + " differ"
                + Slices.Shown
                + (inBrowser > 0 ? ", " + inBrowser + " in the browser" : "")
                + (between > 0 ? "; " + between + " where one module catches what another one throws" : "")
                + (others > 0 ? "; " + others + " that V8 takes use something that is not in this build" : "")
        );
        return wrong > 0 || calls == 0 ? 1 : 0;
    }

    // A module of objects.js. h.c collects, h.e gives a reference to C# back.
    static Instance[] Objects(string module)
    {
#if !WASM_NO_GC || !WASM_NO_LOWERED && !WASM_NO_PIECES
        try
        {
            var store = new Store(new Limits { Registers = 1 << 18, Fuel = 1000000000 });
#if !WASM_NO_GC
            var known = new object();
#endif
            var imports = new Imports()
                .Add("h", "c", ":", c =>
                {
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
                    if (c.Caller.Export("lower.collect") is Function collect)
                        collect.Call();
#endif
#if !WASM_NO_GC
                    store.Collect();
                    return 0;
                })
                .Add("h", "e", "e:e", c => c.Long(0) == 0 ? store.Reference(known) : c.Long(0));
#else
                    return 0;
                })
                .Add("h", "e", "e:e", c => c.Long(0) == 0 ? 5 : c.Long(0));
#endif
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            Lowered.AddTo(imports);
#endif
            return new[] { new Instance(Read(module), imports, store) };
        }
        catch (Exception e)
        {
            Differs("objects", "takes it", e.ToString());
        }
#endif
        return null;
    }

    static Imports Hosts()
    {
        var imports = new Imports();
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
        Lowered.AddTo(imports);
#endif
        imports.Add("h", "i", "i:i", c =>
        {
            log.Add("i" + c.Int(0));
            return unchecked(c.Int(0) * 3 + 1);
        });
        imports.Add("h", "l", "l:l", c =>
        {
            log.Add("l" + c.Long(0));
            return unchecked(c.Long(0) * 3 + 1);
        });
        imports.Add("h", "f", "f:f", c =>
        {
            log.Add("f" + Show(0x7D, c.Long(0)));
            return Bits.Of(c.Float(0) / 2);
        });
        imports.Add("h", "d", "d:d", c =>
        {
            log.Add("d" + Show(0x7C, c.Long(0)));
            return Bits.Of(c.Double(0) / 2);
        });
        return imports;
    }

    static long[] Numbers(string text)
    {
        string[] words = text == "" ? new string[0] : text.Split(' ');
        var r = new long[words.Length];
        for (int i = 0; i < r.Length; i++)
            r[i] = long.Parse(words[i]);
        return r;
    }

    // Calls it, and says what came back or why nothing did.
    static string Call(Function f, string arguments)
    {
        left = false;
        try
        {
            string types = f.Signature.Substring(f.Signature.IndexOf(':') + 1);
            var results = new long[types.Length];
            Slices.Call(f, Numbers(arguments), results, 100000000);
            var shown = new StringBuilder();
            for (int i = 0; i < results.Length; i++)
                shown.Append(i == 0 ? "" : " ").Append(Show(TypeOf(types[i]), results[i]));
            return shown.ToString();
        }
        catch (WasmTrap e)
        {
#if !WASM_NO_TRACES
            left = e.Report().Contains("at lower.uncaught_exception (");
#endif
            return Reason(e)
                + (
                    e.InnerException == null || e.InnerException is IndexOutOfRangeException
                        ? ""
                        : " by " + e.InnerException
                );
        }
        catch (Exception e)
        {
            return e.ToString();
        }
    }

    static string Program1(Instance[] pair, string[] p, Dictionary<Function, string> numbers)
    {
        Instance one = pair[p[1][0] - 'a'],
            a = pair[0],
            b = pair[1];
        log.Clear();
        ((Global)one.Export("g0")).Value = 300;
        string result = Call(one.Function("f" + p[1].Substring(1)), p[2]);
        return string.Join(
            "\t",
            result,
            log.Count + ":" + HashText(string.Join(",", log)),
            Globals(a) + "/" + Globals(b),
            lowered ? "" : Memory(a) + "/" + Memory(b),
            a.Export("t0") == null
                ? ""
                : Items(a, "t0", numbers)
                    + "/"
                    + Items(a, "t1", numbers)
                    + "/"
                    + Items(b, "t0", numbers)
                    + "/"
                    + Items(b, "t1", numbers)
        );
    }

    static string Memory(Instance instance)
    {
        string r = "";
        foreach (string name in new[] { "m", "m1", "m2" })
            if (instance.Export(name) is Memory m)
                r += (r == "" ? "" : " ") + m.Pages + ":" + Hash(MemoryMarshal.Cast<byte, int>(m.Read(0, (int)m.Size)));
        return r;
    }

    static string Hex(ReadOnlySpan<byte> span)
    {
        // The compiler cannot index a ReadOnlySpan of Mono 6.8.
        byte[] bytes = span.ToArray();
        var r = new char[bytes.Length * 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            r[i * 2] = "0123456789abcdef"[bytes[i] >> 4];
            r[i * 2 + 1] = "0123456789abcdef"[bytes[i] & 15];
        }
        return new string(r);
    }

    static string Operation(Instance instance, string[] p)
    {
        Function f = instance.Function("f" + p[1]);
        if (p[0] == "O")
            return Call(f, p[2]);
        Memory m = instance.Memory;
        if (p[0] == "V")
        {
            m.Write(0, new byte[64]);
            for (int i = 0; i < 48; i++)
                m[i] = (byte)int.Parse(p[4].Substring(i * 2, 2), NumberStyles.HexNumber);
            string r = Call(f, p[2]),
                to = Hex(m.Read(48, 16));
            if (p[5] == "")
                return r + "\t" + to;
            int size = p[5] == "f32" ? 4 : 8;
            var lanes = new string[16 / size];
            for (int k = 0; k < lanes.Length; k++)
            {
                ReadOnlySpan<byte> one = m.Read(48 + k * size, size);
                lanes[k] =
                    (
                        size == 4
                            ? float.IsNaN(MemoryMarshal.Read<float>(one))
                            : double.IsNaN(MemoryMarshal.Read<double>(one))
                    )
                        ? "nan"
                        : Hex(one);
            }
            return r + "\t" + string.Join(" ", lanes);
        }
        for (int k = 0; k < 64; k++)
        {
            m[k] = (byte)(k * 37 + 129);
            m[65472 + k] = (byte)(k * 73 + 200);
        }
        return Call(f, p[2]) + "\t" + Hex(m.Read(0, 64)) + Hex(m.Read(65472, 64));
    }

    // Whether the validator thinks as V8 does. V8 knows more proposals: 1 when that is why it takes what the core refuses.
    static int Judge(string[] p)
    {
        if (p[3] == "?")
        {
            try
            {
                new Module(Convert.FromBase64String(p[2]));
            }
            catch (WasmTrap e) when (e.InnerException == null) { }
            return 0;
        }
        bool good = p[3] == "1";
        string why = "takes it";
        bool feature = false;
        try
        {
            new Module(Convert.FromBase64String(p[2]));
            if (good)
                return 0;
        }
        catch (WasmTrap e)
        {
            if (!good && e.InnerException == null)
                return 0;
            // V8 of Node 22 allows this after a jump; the standard and wasm-tools do not.
            if (good && e.Message == "type mismatch: the label takes no reference")
                return 0;
            why = e.Message + (e.InnerException == null ? "" : " by " + e.InnerException);
            feature =
                why.Contains("only ")
                || why.Contains(" took out ")
                || why.Contains(" needs a build with ")
                || why == "malformed memop flags"
                || why.StartsWith("illegal opcode", StringComparison.Ordinal)
                || why == "malformed value type"
                || why == "malformed reference type";
        }
        catch (Exception e)
        {
            why = e.ToString();
        }
        if (feature)
            return 1;
        // V8, also that of Node 24, goes on with the exact type of what br_on_cast_fail finds, where the standard names the one of the instruction: test/Spec/own/objects.wast.
        // So it takes a module now and then that is wrong, one of 50,000 damaged ones. Then wasm-tools is the judge.
        if (good && why.StartsWith("type mismatch", StringComparison.Ordinal) && IsWrong(p[2]))
            return 0;
        Differs("damaged module " + p[1] + "\t" + p[2], good ? "takes it" : "refuses it", why);
        return 0;
    }

    // Whether wasm-tools refuses it too. No when it is not there.
    static bool IsWrong(string module)
    {
        string file = Path.GetTempFileName();
        File.WriteAllBytes(file, Convert.FromBase64String(module));
        try
        {
            using (
                var judge = Process.Start(
                    new ProcessStartInfo("wasm-tools", "validate --features all " + file)
                    {
                        RedirectStandardError = true,
                    }
                )
            )
            {
                string said = judge.StandardError.ReadToEnd();
                judge.WaitForExit();
                return judge.ExitCode != 0 && said.Contains("type mismatch");
            }
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
        finally
        {
            File.Delete(file);
        }
    }

    static byte TypeOf(char c)
    {
        return (byte)(
            c == 'i' ? 0x7F
            : c == 'l' ? 0x7E
            : c == 'f' ? 0x7D
            : c == 'd' ? 0x7C
            : 0
        );
    }

    static string Globals(Instance instance)
    {
        var r = new StringBuilder();
        foreach (string name in instance.Module.ExportNames)
            if (name[0] == 'g')
            {
                var g = (Global)instance.Export(name);
                r.Append(r.Length > 0 ? " " : "").Append(Show(TypeOf(g.TypeName), g.Value));
            }
        return r.ToString();
    }

    static string Items(Instance instance, string name, Dictionary<Function, string> numbers)
    {
        var t = (Table)instance.Export(name);
        var r = new StringBuilder();
        for (int i = 0; i < t.Length; i++)
            r.Append(i > 0 ? " " : "")
                .Append(
                    t[i] == null ? "-"
                    : lowered ? "f"
                    : numbers.TryGetValue(t[i], out string n) ? n
                    : "?"
                );
        return r.ToString();
    }
}
