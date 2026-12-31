// Runs what the tools of other languages make: languages run KIND FILE.wasm WANTED.txt [-plugin wasi.wasm FOLDER [-files FROM]] [ARGUMENTS...], languages read FILE.wasm...: which of them this build of the core takes. languages plugin LANGUAGE FILE.wasm: Plugin.cs. languages end FILE.wasm...: how each ends, languages hostile ROUNDS: Hostile.cs, languages numbers FILE [MOST]: what programs/numbers.mjs writes, and how many may differ.
// KIND: wasi, or the name of a language whose modules want functions of their own. Ends with 1 when the output is not the wanted one.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;
using PocketWasm.Languages;

static class Program
{
    static Module system;

    // plugins/files/files.wasm, or the file that FILES_WASM names.
    public static Module FileSystem([System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        return system = system
            ?? new Module(
                File.ReadAllBytes(
                    System.Environment.GetEnvironmentVariable("FILES_WASM")
                        ?? Path.Combine(Path.GetDirectoryName(here), "../../plugins/files/files.wasm")
                )
            );
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (a[0] == "read")
        {
            int refused = 0;
            for (int i = 1; i < a.Length; i++)
                try
                {
                    new Module(File.ReadAllBytes(a[i]));
                    Console.WriteLine(a[i] + "\tok");
                }
                catch (WasmTrap e)
                {
                    refused++;
                    Console.WriteLine(a[i] + "\t" + e.Kind + ": " + e.Message);
                }
            return refused == 0 ? 0 : 1;
        }
#if !WASM_NO_GC && !WASM_NO_EXCEPTIONS || !WASM_NO_LOWERED && !WASM_NO_PIECES
        if (a[0] == "hostile")
            return Hostile.Run(int.Parse(a[1]));
#endif
#if !WASM_NO_GC && !WASM_NO_EXCEPTIONS || !WASM_NO_LOWERED && !WASM_NO_PIECES
        if (a[0] == "plugin")
            return Plugin.Run(a[1], File.ReadAllBytes(a[2]));
#endif
        if (a[0] == "libraries")
            return Libraries.Run(a);
        if (a[0] == "numbers")
        {
            // Each line: read, a text and the bits of its number, or none. Or the bits of a number, how many digits, and what JavaScript writes: as a text, with toFixed, toExponential with and without digits, toPrecision.
            int lines = 0,
                differ = 0;
            foreach (string line in File.ReadLines(a[1]))
            {
                string[] p = line.Split(' ');
                if (p[0] == "read")
                {
                    double? number = Numbers.Parse(p[1]);
                    string its = number == null ? "none" : Bits.Of(number.Value).ToString();
                    lines++;
                    // More than MOST can ever be, which is for last digits.
                    if (its != p[2])
                    {
                        differ += 1000;
                        Console.WriteLine("WRONG " + line + ", got " + its);
                    }
                    continue;
                }
                double x = Bits.Double(long.Parse(p[0]));
                int digits = int.Parse(p[1]);
                string mine = string.Join(
                    " ",
                    p[0],
                    p[1],
                    Numbers.Text(x),
                    Numbers.Fixed(x, digits),
                    Numbers.Exponential(x, digits),
                    Numbers.Exponential(x),
                    Numbers.Precision(x, digits + 1)
                );
                lines++;
                if (mine != line && differ++ < 5)
                    Console.WriteLine("WRONG want " + line + "\n      got  " + mine);
                if (Numbers.Parse(p[2]) != x && differ++ < 5)
                    Console.WriteLine("WRONG read " + p[2]);
            }
            Console.WriteLine("numbers: " + lines + ", " + differ + " wrong");
            return differ <= (a.Length > 2 ? int.Parse(a[2]) : 0) ? 0 : 1;
        }
        if (a[0] == "end")
        {
            // One line for each file: how its program ends.
            for (int i = 1; i < a.Length; i++)
            {
                string how;
                try
                {
                    var module = new Module(File.ReadAllBytes(a[i]));
                    how = "Exit " + Wasi.Run(new Instance(module, new Wasi().AddTo(new Imports(), module)));
                }
                catch (WasmTrap e)
                {
                    how = e.Kind + ": " + e.Message;
                }
                Console.WriteLine(Path.GetFileNameWithoutExtension(a[i]) + " = " + how);
            }
            return 0;
        }
        // FOLDER is an empty one for the files of the program, FROM one with files that it finds there.
        string from = null;
        string kind = a[1],
            file = a[2],
            wanted = File.ReadAllText(a[3]).Replace("\r", ""),
            plugin = null,
            folder = null;
        int first = 4;
        if (a.Length > 4 && a[4] == "-plugin")
        {
            plugin = a[5];
            folder = a[6];
            first = 7;
        }
        if (first == 7 && a.Length > 7 && a[7] == "-files")
        {
            from = a[8];
            first = 9;
        }
        var arguments = new string[a.Length - first + 1];
        arguments[0] = "main";
        Array.Copy(a, first, arguments, 1, a.Length - first);

        var said = new MemoryStream();
        void Say(int stream, byte[] bytes)
        {
            said.Write(bytes, 0, bytes.Length);
        }
        var limits = new Limits { Fuel = 2000000000000, Bytes = 1L << 30 };
        var store = new Store(limits);
        string end = "";
        double read = 0,
            start = 0,
            run = 0;
        var watch = Stopwatch.StartNew();
        double Lap()
        {
            double t = watch.Elapsed.TotalMilliseconds;
            watch.Restart();
            return t;
        }
        try
        {
            byte[] bytes = File.ReadAllBytes(file);
            var module = new Module(bytes);
            read = Lap();
            var imports = new Imports { MissingFunctionsTrap = true };
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            Lowered.AddTo(imports);
#endif
            int code = 0;
            if (plugin != null)
            {
                var services = new Services
                {
                    Files = FileSystem(),
                    Arguments = arguments,
                    Environment = kind == "python" ? new[] { "PYTHONHOME=/" } : new string[0],
                    Folder = folder.Length > 0 ? folder : null,
                    IsReadOnly = false,
                    MaxBytes = 1 << 30,
                    Write = Say,
                };
                if (from != null)
                    foreach (string one in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
                        services.WriteFile(
                            one.Substring(from.Length).TrimStart('/').Replace('\\', '/'),
                            File.ReadAllBytes(one)
                        );
                Instance program = services.Start(module, new Module(File.ReadAllBytes(plugin)), limits: limits);
                store = program.Store;
                start = Lap();
                try
                {
                    code = Services.Run(program);
                }
                finally
                {
                    services.Close();
                }
            }
            else
            {
                new Wasi { Arguments = arguments, Write = Say }.AddTo(imports, module);
                Action<Instance> begin = Glue(kind, file, module, bytes, imports, ref store, limits, text =>
                    Say(1, Encoding.UTF8.GetBytes(text + "\n"))
                );
                var program = new Instance(module, imports, store);
                start = Lap();
                if (begin != null)
                    begin(program);
                else
                    code = Wasi.Run(program);
            }
            if (code != 0)
                end = "ends with " + code;
        }
        catch (WasmTrap e)
        {
            if (Environment.GetEnvironmentVariable("STACK") != null)
                Console.WriteLine(e);
            end = e.Kind + ": " + e.Message + (e.InnerException == null ? "" : " " + e.InnerException.Message);
        }
        run = Lap();
        string got = Encoding.UTF8.GetString(said.ToArray()).Replace("\r", "");
        bool good = got == wanted && end == "";
        Console.WriteLine(
            (good ? "ok" : "FAILED")
                + "\t"
                + kind
                + "\t"
                + Path.GetFileName(file)
                + "\t"
                + new FileInfo(file).Length
                + " bytes\tread "
                + read.ToString("F0")
                + "\tstart "
                + start.ToString("F0")
                + "\trun "
                + run.ToString("F0")
                + " ms\t"
                + (limits.Fuel - store.Fuel) / 1000
                + " k steps\t"
                + store.BytesUsed / 1024
                + " KB\t"
                + end
        );
        if (!good)
            Console.WriteLine(got.Length > 1500 ? got.Substring(0, 1500) : got);
        return good ? 0 : 1;
    }

    // What a language wants beside WASI, and how its program begins.
    static Action<Instance> Glue(
        string kind,
        string path,
        Module module,
        byte[] file,
        Imports imports,
        ref Store store,
        Limits limits,
        Action<string> print
    )
    {
        switch (kind)
        {
#if !WASM_NO_GC && !WASM_NO_EXCEPTIONS || !WASM_NO_LOWERED && !WASM_NO_PIECES
            case "dart":
                var dart = new Dart(limits) { Print = print };
                store = dart.Store;
                dart.AddTo(imports, module);
                return program =>
                {
                    dart.Run(program);
                    while (dart.IsWaiting)
                        dart.Update();
                };
            case "teavm":
                var java = new TeaVm(store) { Print = (text, error) => print(text) };
                java.AddTo(imports, module, file);
                return program => java.Run(program);
#endif
#if !WASM_NO_GC && !WASM_NO_EXCEPTIONS
            case "scala":
                ScalaJs.AddTo(imports, module, store, Path.ChangeExtension(path, ".js"), print);
                return program => { };
#endif
            case "assemblyscript":
                AssemblyScript.AddTo(imports, (text, error) => print(text));
                return program => program.Call("main");
            case "emscripten":
                new Emscripten().AddTo(imports, module);
                return null;
            case "moonbit":
                MoonBit.AddTo(imports, print);
                return null;
            default:
                return null;
        }
    }
}
