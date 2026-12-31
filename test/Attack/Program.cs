// Attacks on the core, by somebody who did not write it: attack hosts|slow|steps|memory [KNOWN]: hand-made modules, each against one promise of the core.
// attack programs ... and attack smith|more|damage ...: see Programs.cs and Smith.cs. attack signatures FILE: see signatures.mjs.
// attack objects FOLDER [KNOWN]: see Objects.cs. attack compiled FOLDER [KNOWN], attack deep FILE: see Compiled.cs.
// Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only. Ends with 1 when something is wrong that known.txt does not name, or when a known fault is gone.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

// Counts, and knows which faults are known.
sealed class Tests
{
    readonly Dictionary<string, string> known = new Dictionary<string, string>();
    readonly HashSet<string> seen = new HashSet<string>();
    int count,
        wrong,
        expected;

    // Each line of the file: a part of the program, the name of a test up to the first " | ", and the cause.
    public Tests(string file, string part)
    {
        if (file == null)
            return;
        foreach (string line in File.ReadAllLines(file))
#if WASM_NO_GC
            if (line.IndexOf("(only with GC)") < 0)
#else
            if (line.IndexOf("(only without GC)") < 0)
#endif
                if (
                    line.StartsWith(part + " ")
                    && line.IndexOf("abcd".GetHashCode() == Misbehave.OldHash("abcd") ? "(only .NET)" : "(only il2cpp)")
                        < 0
                )
                {
                    int bar = line.IndexOf(" | ");
                    known[line.Substring(part.Length + 1, bar - part.Length - 1)] = line.Substring(bar + 3);
                }
    }

    public void Note(string text)
    {
        Console.WriteLine(text);
    }

    public void Same(string name, string got, string want)
    {
        Check(name, got == want, "got " + got + ", want " + want);
    }

    public void Check(string name, bool good, string what)
    {
        count++;
        seen.Add(name);
        bool isKnown = known.ContainsKey(name);
        if (good && !isKnown)
            return;
        if (good)
        {
            wrong++;
            Console.WriteLine("REPAIRED " + name + ": take it out of known.txt");
            return;
        }
        if (isKnown)
        {
            expected++;
            Console.WriteLine("known " + name + ": " + what);
            return;
        }
        wrong++;
        Console.WriteLine("WRONG " + name + ": " + what);
    }

    public int Done()
    {
        Console.WriteLine(count + " tests, " + wrong + " wrong, " + expected + " known faults");
        return wrong > 0 || count == 0 ? 1 : 0;
    }
}

static class Program
{
    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (a[0] == "objects")
        {
            var o = new Tests(a.Length > 2 ? a[2] : null, "objects");
            Objects.All(a[1], o);
            return o.Done();
        }
        if (a[0] == "lines")
        {
            var l = new Tests(a.Length > 2 ? a[2] : null, "lines");
            Lines.All(a[1], l);
            return l.Done();
        }
        if (a[0] == "new")
        {
            var n = new Tests(a.Length > 1 ? a[1] : null, "new");
            New.All(n);
            return n.Done();
        }
#if INSIDE && WASM_PROPOSALS && !WASM_NO_GC
        if (a[0] == "inside")
            return Inside.NewFunctions(a[1]);
#endif
#if !WASM_NO_SERVICES
        if (a[0] == "plugin")
            return New.Plugin(a[1], 400000);
#endif
#if LANDINGS
        if (a[0] == "landings")
            return PocketWasm.Landings.Load(a);
#endif
        if (a[0] == "vectors")
            return New.Vectors(a[1]);
        if (a[0] == "compiled")
        {
            var c = new Tests(a.Length > 2 ? a[2] : null, "compiled");
            CompiledModules.All(a[1], c);
            return c.Done();
        }
        if (a[0] == "repairs")
        {
            var r = new Tests(a.Length > 1 ? a[1] : null, "repairs");
            Repairs.All(r);
            return r.Done();
        }
        if (a[0] == "peak")
            return Repairs.Peak(a[1], int.Parse(a[2]));
        if (a[0] == "deep")
            return CompiledModules.Deep(a[1]);
        if (a[0] == "programs")
            return Programs.Run(a);
        if (a[0] == "more")
            return Smith.More(a[1]);
#if !WASM_NO_PAUSE && !WASM_NO_STACKS && !WASM_NO_JOIN
        if (a[0] == "stacks")
        {
            var s = new Tests(a.Length > 2 ? a[2] : null, "stacks");
            Turns.All(a[1], s);
            return s.Done();
        }
#endif
#if !WASM_NO_PAUSE
        if (a[0] == "beside")
            return Smith.Beside(a[1]);
#endif
        if (a[0] == "damage")
            return Smith.Damage(a);
        if (a[0] == "smith")
            return Smith.Main(a[1]);
        if (a[0] == "signatures")
            return Signatures(a[1], a.Length > 2 ? a[2] : null);
        var tests = new Tests(a.Length > 1 ? a[1] : null, a[0]);
        Misbehave.Part(a[0], tests);
        return tests.Done();
    }

#if WASM_SIGNATURES
    static byte[] Hex(string s)
    {
        if (s == "-")
            return new byte[0];
        var r = new byte[s.Length / 2];
        for (int i = 0; i < r.Length; i++)
            r[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
        return r;
    }
#endif

    // The lines of signatures.mjs.
    static int Signatures(string file, string known)
    {
        int all = 0,
            wrong = 0;
#if WASM_SIGNATURES
        foreach (string line in File.ReadLines(file))
        {
            string[] p = line.Split(' ');
            byte[] data = Hex(p[2]);
            string got;
            try
            {
                got = PocketWasm.Ed25519.Check(Hex(p[0]), Hex(p[1]), data, data.Length) ? "1" : "0";
            }
            catch (Exception e)
            {
                got = e.GetType().Name;
            }
            all++;
            if (got != p[3] && ++wrong <= 10)
                Console.WriteLine("WRONG says " + got + ": " + (line.Length > 400 ? line.Substring(0, 400) : line));
        }
#endif
#if WASM_SIGNATURES
        // Files that the right key signed, each whole, cut everywhere and with one byte changed everywhere: a module or a WasmTrap.
        string[] files = File.ReadAllLines(Path.Combine(Path.GetDirectoryName(file), "loader.txt"));
        var loader = new PocketWasm.Loader("nowhere", PocketWasm.Signature.Of(Hex(files[0])));
        var tests = new Tests(known, "signatures");
        for (int i = 1; i < files.Length; i++)
        {
            string[] p = files[i].Split(' ');
            byte[] whole = Hex(p[1]);
            Func<byte[], string> read = b =>
            {
                try
                {
                    loader.Read("plugin", 3, b);
                    return "a module";
                }
                catch (PocketWasm.WasmTrap e)
                {
                    return e.Kind.ToString();
                }
                catch (Exception e)
                {
                    return e.GetType().Name;
                }
            };
            tests.Same("loader-" + p[0], read(whole), p[0] == "good" ? "a module" : "Malformed");
            if (p[0] != "good")
                continue;
            string bad = "";
            for (int k = 0; k < whole.Length; k++)
            {
                byte[] b = (byte[])whole.Clone();
                b[k] ^= 1;
                string s = read(b);
                Array.Resize(ref b, k);
                s += read(b);
                if (s != "MalformedMalformed")
                    bad += k + ":" + s + " ";
            }
            tests.Same("loader-damaged", bad, "");
        }
        if (tests.Done() != 0)
            wrong++;
#endif
        Console.WriteLine(all + " signatures, " + wrong + " wrong");
        return wrong > 0 || all == 0 ? 1 : 0;
    }
}
