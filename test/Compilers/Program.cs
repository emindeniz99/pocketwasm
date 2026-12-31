// Runs what other compilers made: compilers call FILE.wasm NAME [NUMBERS...], compilers info FILE.wasm, compilers compare FOLDER: what compile.mts wrote, against V8. jz FILE.wasm SCRIPTS: the compiler JZ. dart FILE.wasm: a program of dart2wasm.
// Ends with 1 when something differs.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;

static class Program
{
    // As js2's runner does it: the script, then what waits for promises, then what it printed.
    static string Run(byte[] file, out Store store)
    {
        store = new Store(new Limits { Fuel = 20000000000 });
        var instance = new Instance(new Module(file), null, store);
        string got = "";
        foreach (string name in new[] { "__module_init", "__drain_microtasks" })
        {
            if (instance.Export(name) == null)
                continue;
            try
            {
                instance.Call(name);
                got += "ok ";
            }
            catch (WasmTrap e)
            {
                got +=
                    (
                        e.Kind == TrapKind.Exception ? "exception"
                        : e.Kind == TrapKind.Trap && e.InnerException == null ? "trap"
                        : e.Message == "call stack exhausted" ? "stack"
                        : e.Kind + ": " + e.Message + " " + e.InnerException
                    ) + " ";
            }
        }
        if (instance.Export("__stdout_prepare") == null)
            return got;
        var printed = new StringBuilder(got);
        for (int i = 0, n = (int)Number(instance, "__stdout_prepare"); i < n; i++)
        {
            int c = (int)Number(instance, "__stdout_char", i) & 0xFFFF;
            if (c >= ' ' && c <= '~' && c != '\\')
                printed.Append((char)c);
            else
                printed.Append('\\').Append(c.ToString("x"));
        }
        return printed.ToString();
    }

    static double Number(Instance instance, string name, params long[] x)
    {
        Function f = instance.Function(name);
        if (x.Length > 0 && f.Signature[0] == 'd')
            x[0] = Bits.Of((double)x[0]);
        long r = f.Call(x);
        return f.Signature.EndsWith("d", StringComparison.Ordinal) ? Bits.Double(r) : r;
    }

    static int Compare(string folder)
    {
        int same = 0,
            differ = 0,
            imports = 0,
            tests = 0,
            pass = 0,
            here = 0,
            parser = 0;
        long most = 0,
            bytes = 0;
        var w = Stopwatch.StartNew();
        foreach (string list in Directory.GetFiles(folder, "list-*.txt"))
        foreach (string line in File.ReadAllLines(list))
        {
            string[] p = line.Split('\t');
            bool alike = true;
            if (p[1] == "skip")
                continue;
            tests++;
            for (int i = 2; i < p.Length; i += 2)
            {
                if (p[i + 1].StartsWith("imports", StringComparison.Ordinal))
                {
                    imports++;
                    alike = false;
                    Console.WriteLine(p[0] + " " + p[1] + " " + p[i + 1]);
                    continue;
                }
                byte[] file = File.ReadAllBytes(Path.Combine(folder, p[i]));
                bytes += file.Length;
                string got;
                Store store = null;
                try
                {
                    got = Run(file, out store);
                }
                catch (WasmTrap e)
                {
                    got = "does not start: " + e.Message;
                }
                if (store != null)
                    most = Math.Max(most, store.BytesUsed);
                if (got == p[i + 1])
                    same++;
                else
                {
                    differ++;
                    alike = false;
                    Console.WriteLine(p[i] + " " + p[0] + ": V8 " + p[i + 1] + ", here " + got);
                }
            }
            if (p[1] != "pass")
                continue;
            pass++;
            // js2 refuses a wrong program, and that is what the test wants.
            if (p.Length == 2)
                parser++;
            if (alike)
                here++;
        }
        Console.WriteLine(
            tests
                + " tests: "
                + pass
                + " pass in js2's runner on V8, "
                + here
                + " of them here, "
                + parser
                + " because js2 refuses the program; "
                + (same + differ)
                + " modules of "
                + bytes / Math.Max(1, same + differ) / 1024
                + " KB, "
                + same
                + " end as in V8, "
                + differ
                + " differ, "
                + imports
                + " more import something; at most "
                + most / 1024
                + " KB in a store; "
                + (w.ElapsedMilliseconds / Math.Max(1, same + differ))
                + " ms each"
        );
        return differ > 0 || same == 0 ? 1 : 0;
    }

    // The compiler JZ as a module of 41 MB compiles scripts; what it makes has to be, byte for byte, what it makes in V8. Then: where the memory is.
    static int Jz(string file, string[] scripts)
    {
        const long undefined = 0x7FF8000200000000,
            text = 0x7FF8000000000000 | 4L << 47;
        long Held()
        {
            return GC.GetTotalMemory(true);
        }
        var limits = new Limits
        {
            Fuel = long.MaxValue / 4,
            Bytes = 3L << 30,
            Registers = 1 << 20,
            Depth = 1 << 16,
        };
        int wrong = 0;
        long before = Held();
        var w = Stopwatch.StartNew();
        var module = new Module(File.ReadAllBytes(file));
        double read = w.Elapsed.TotalMilliseconds;
        long withFile = Held();
        w.Restart();
        var one = new Instance(module, new Imports { MissingFunctionsTrap = true }, new Store(limits));
        Console.WriteLine(
            "read and checked in "
                + read.ToString("F0")
                + " ms, started in "
                + w.Elapsed.TotalMilliseconds.ToString("F0")
                + " ms"
        );
        int Number(int at)
        {
            return BitConverter.ToInt32(one.Memory.Read(at, 4));
        }
        foreach (string script in scripts)
        {
            string source = File.ReadAllText(script);
            w.Restart();
            int at = (int)one.Call("__jz_alloc", 4 + source.Length * 2);
            one.Memory.Write(at, BitConverter.GetBytes(source.Length));
            one.Memory.Write(at + 4, Encoding.Unicode.GetBytes(source));
            long wasi = 0;
            for (int k = 0; k < 4; k++)
                wasi |= (long)"wasi"[k] << (k * 7);
            wasi |= 4L << 42;
            long r = one.Call(
                "compileSelf",
                text | (uint)(at + 4),
                undefined,
                undefined,
                undefined,
                text | (wasi >> 32 | 0x4000) << 32 | (uint)wasi,
                undefined,
                undefined
            );
            int from = (int)r,
                length = Number(from - 8);
            if (Number(from) != 0x6D736100)
            {
                length = Number(from);
                from = Number(from + 4);
            }
            byte[] made = one.Memory.Read(from, length).ToArray();
            double time = w.Elapsed.TotalMilliseconds;
            one.Call("__jz_clear");
            bool same = made.AsSpan().SequenceEqual(File.ReadAllBytes(script + ".v8.wasm"));
            if (!same)
                wrong++;
            Console.WriteLine(
                (same ? "ok     " : "FAILED ")
                    + Path.GetFileName(script)
                    + ": "
                    + made.Length
                    + " bytes in "
                    + time.ToString("F0")
                    + " ms"
                    + (same ? ", as in V8" : ", not as in V8")
            );
        }
        long all = Held();
        // Not for games: a look at the inside.
        var inside = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        long instructions = 0,
            functions = 0,
            translated = 0,
            code = 0,
            whole = 0,
            room = 0;
        var end = typeof(Function).GetField("End", inside);
        var start = typeof(Function).GetField("Start", inside);
        var list = typeof(Function).GetField("Code", inside);
        foreach (object f in (Array)typeof(Store).GetField("Functions", inside).GetValue(one.Store))
        {
            if (f == null)
                continue;
            functions++;
            int size = (int)end.GetValue(f) - (int)start.GetValue(f);
            whole += size;
            if (!(list.GetValue(f) is Array made))
                continue;
            translated++;
            instructions += made.Length;
            code += size;
        }
        foreach (object piece in (Array)typeof(Memory).GetField("Words", inside).GetValue(one.Memory))
            if (piece is int[] words)
                room += words.Length * 4L;
        string Mb(long x)
        {
            return (x / 1048576.0).ToString("F1") + " MB";
        }
        Console.WriteLine(
            "held: "
                + Mb(all - before)
                + ": the file and its tables "
                + Mb(withFile - before)
                + ", the module's memory "
                + Mb(room)
                + " of "
                + one.Memory.Pages / 16
                + " MB, translated code "
                + Mb(instructions * 16)
                + ", the rest "
                + Mb(all - withFile - room - instructions * 16)
        );
        Console.WriteLine(
            "translated: "
                + translated
                + " of "
                + functions
                + " functions, "
                + Mb(code)
                + " of their "
                + Mb(whole)
                + ": "
                + instructions
                + " instructions of 16 bytes, "
                + ((double)instructions * 16 / code).ToString("F1")
                + " bytes for each byte of the module"
        );
        return wrong;
    }

    // Dart's compiler expects a JavaScript engine: its texts are texts of the host. Here each is a string of C#, which the module refers to and which C# frees when the module forgets it.
    // The functions of "dart2wasm" have letters for names; these are the ones that Dart 3.14.5 gives for a.dart, of the 16 those that it calls.
    static void Dart(Module module)
    {
        var store = new Store();
        string Text(Call c, int i)
        {
            var s = store.Object(c.Long(i)) as string;
            if (s == null)
                throw new WasmTrap(TrapKind.Trap, "not a text");
            return s;
        }
        var imports = new Imports { MissingFunctionsTrap = true };
        string[] names = module.ImportNames;
        // Constant texts are imports whose names are what they say.
        for (int i = 0; i < names.Length; i += 2)
            if (names[i] == "")
                imports.Add("", names[i + 1], new Global(store, 'e', store.Reference(names[i + 1])));
        imports.Add("WebAssembly", "JSTag", new Tag(store, "e:"));
        imports.Add("dart2wasm", "B", null, c =>
        {
            Console.WriteLine(Text(c, 0));
            return 0;
        });
        imports.Add("dart2wasm", "C", null, c => store.Reference(c.Double(0).ToString("R")));
        imports.Add("dart2wasm", "H", null, c => store.Reference(Convert.ToString(c.Int(0), c.Int(1))));
        imports.Add("dart2wasm", "I", null, c => store.Reference(Convert.ToString(c.Long(0), c.Int(1))));
        imports.Add("dart2wasm", "K", null, c => 0);
        imports.Add("dart2wasm", "F", null, c => store.Reference("no stack"));
        imports.Add("wasm:js-string", "concat", null, c => store.Reference(Text(c, 0) + Text(c, 1)));
        imports.Add("wasm:js-string", "equals", null, c =>
            (string)store.Object(c.Long(0)) == (string)store.Object(c.Long(1)) ? 1 : 0
        );
        imports.Add("wasm:js-string", "test", null, c => store.Object(c.Long(0)) is string ? 1 : 0);
        imports.Add("wasm:js-string", "compare", null, c => Math.Sign(string.CompareOrdinal(Text(c, 0), Text(c, 1))));
        imports.Add("wasm:js-string", "length", null, c => Text(c, 0).Length);
        imports.Add("wasm:js-string", "charCodeAt", null, c => Text(c, 0)[c.Int(1)]);
        var instance = new Instance(module, imports, store);
        // The arguments of main: Dart wants some object, not null, and does not look at it here.
        instance.Call("$invokeMain", store.Reference(new string[0]));
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (a[0] == "compare")
            return Compare(a[1]);
        if (a[0] == "jz")
            return Jz(a[1], a[2..]);
        if (a[0] == "dart")
        {
            Dart(new Module(File.ReadAllBytes(a[1])));
            return 0;
        }
        var module = new Module(File.ReadAllBytes(a[1]));
        if (a[0] == "info")
        {
            string[] names = module.ImportNames;
            for (int i = 0; i < names.Length; i += 2)
                Console.WriteLine("import " + names[i] + "." + names[i + 1]);
            Console.WriteLine("exports " + string.Join(" ", module.ExportNames));
            return 0;
        }
        var w = Stopwatch.StartNew();
        var store = new Store(new Limits { Fuel = long.MaxValue / 2 });
        var imports = new Imports { MissingFunctionsTrap = true };
#if !WASM_NO_WASI
        new Wasi { Write = (stream, bytes) => Console.Write(Encoding.UTF8.GetString(bytes)) }.AddTo(imports, module);
#endif
        var instance = new Instance(module, imports, store);
        Console.WriteLine("starts in " + w.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
        Function f = instance.Function(a[2]);
        var arguments = new long[a.Length - 3];
        for (int i = 0; i < arguments.Length; i++)
            arguments[i] =
                f.Signature[i] == 'd' ? Bits.Of(double.Parse(a[3 + i]))
                : f.Signature[i] == 'e' ? 0
                : long.Parse(a[3 + i]);
        for (int round = 0; round < 4; round++)
        {
            w.Restart();
            try
            {
                long r = f.Call(arguments);
                Console.WriteLine(
                    f.Signature
                        + " "
                        + (f.Signature.EndsWith("d") ? Bits.Double(r).ToString("R") : r.ToString())
                        + " in "
                        + w.Elapsed.TotalMilliseconds.ToString("F1")
                        + " ms, "
                        + store.BytesUsed / 1024
                        + " KB"
                );
            }
            catch (WasmTrap e)
            {
                Console.WriteLine(e.Kind + ": " + e.Message + " " + e.InnerException);
#if !WASM_NO_TRACES
                Console.Write(e.Calls);
#endif
                break;
            }
        }
        return 0;
    }
}
