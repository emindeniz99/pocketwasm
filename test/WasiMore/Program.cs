// wasi:config, wasi:keyvalue and wasi:logging with the files of plugins/components/host: wasimore WASI2.wasm KEEPS.wasm KEEPS.txt LIMITS.wasm LIMITS.txt HOARDS.wasm LIES. The programs are those of the folder rust, and lies.py makes the folder LIES. Ends with 1 when something is wrong.
// Also a program for il2cpp, so C# 9 and .NET Standard 2.1 only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PocketWasm;
using PocketWasm.Components;
#if WASM_CONVERTED
using PocketWasm.Converted;
#endif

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

    static int tests,
        wrong;

    static void Same(string got, string want, string what)
    {
        tests++;
        if (got == want)
            return;
        wrong++;
        Console.WriteLine("WRONG " + what + ": got\n" + got + "\nwant\n" + want);
    }

    static string Run(string plugin, string file, ComponentImports imports)
    {
        var said = new StringBuilder();
        var services = new Services
        {
            Files = FileSystem(),
            Arguments = new[] { "more" },
            Write = (stream, bytes) => said.Append(Encoding.UTF8.GetString(bytes)),
        };
#if WASM_CONVERTED
        byte[] tool = File.ReadAllBytes(Environment.GetEnvironmentVariable("CONVERTER"));
        var converter = new ComponentConverter(tool, File.ReadAllBytes(file), File.ReadAllBytes(plugin));
        while (!converter.Run(1000)) { }
        int code = new ComponentInstance(new ComponentModule(converter.Result), imports, services).RunProgram();
#else
        int code = ComponentInstance
            .Start(
                services,
                new ComponentFile(File.ReadAllBytes(file)),
                new[] { new ComponentFile(File.ReadAllBytes(plugin)) },
                imports
            )
            .RunProgram();
#endif
        services.Close();
        return said + (code == 0 ? "" : "ends with " + code);
    }

    // A component without WASI.
    static ComponentInstance Start(string file, ComponentImports imports, Store store = null)
    {
#if WASM_CONVERTED
        byte[] tool = File.ReadAllBytes(Environment.GetEnvironmentVariable("CONVERTER"));
        var converter = new ComponentConverter(tool, File.ReadAllBytes(file));
        while (!converter.Run(1000)) { }
        return new ComponentInstance(new ComponentModule(converter.Result), imports, (Services)null, store);
#else
        return new ComponentInstance(new ComponentFile(File.ReadAllBytes(file)), imports, store);
#endif
    }

    // What a program keeps of old values has to count, or to take nothing. It asks 2,000 times, with 60,000 bytes.
    static string Hoards(string file, string function)
    {
        ComponentImports imports = WasiKeyValue.AddTo(
            new ComponentImports(),
            new Dictionary<string, WasiValues> { [""] = new WasiValues() }
        );
        var store = new Store(new Limits { Bytes = 16 << 20 });
        ComponentInstance one = Start(file, imports, store);
        long before = GC.GetTotalMemory(true);
        one.Call(function, 2000u);
        long more = GC.GetTotalMemory(true) - before >> 20;
        GC.KeepAlive(one);
        return more < 20 ? "little" : more + " MB";
    }

    // A component of a stranger says itself which types it gives.
    static string Lie(string file)
    {
        var imports = new ComponentImports();
        WasiConfig.AddTo(imports, new Dictionary<string, string>());
        WasiKeyValue.AddTo(imports, new Dictionary<string, WasiValues> { [""] = new WasiValues() });
        string said = "";
        new WasiLogging((level, context, line) => said += " the game got level " + level).AddTo(imports);
        try
        {
            Start(file, imports).Call("run");
            return "no error" + said;
        }
        catch (Exception e)
        {
            return e.GetType().Name + said;
        }
    }

    static int Main(string[] a)
    {
        // The texts were checked by hand against the drafts: wasmtime 52 has an older one of wasi:keyvalue.
        var values = new WasiValues();
        values.Set("score", Encoding.UTF8.GetBytes("340"));
        string kept = values.Save();
        var imports = new ComponentImports();
        WasiConfig.AddTo(imports, new Dictionary<string, string> { ["speed"] = "1.5", ["title"] = "Grüße" });
        WasiKeyValue.AddTo(imports, new Dictionary<string, WasiValues> { [""] = values });
        Same(Run(a[0], a[1], imports), File.ReadAllText(a[2]), "settings and values");
        Same(
            Encoding.UTF8.GetString(values.Get("b")) + " " + values.Count + " " + values.HasChanged,
            "6 3 True",
            "what stays"
        );

        // Kept and loaded, and with each byte of it changed.
        string text = values.Save();
        var second = new WasiValues();
        Same(
            second.Load(text) + " " + (second.Save() == text) + " " + second.HasChanged + " " + (kept != text),
            "True True False True",
            "saved and loaded"
        );
        string small = second.Load("no") + " " + second.Count;
        second.MaxKeys = 2;
        Same(small + " " + second.Load(text) + " " + second.Count, "False 3 False 3", "a wrong text changes nothing");
        var random = new Random(1);
        for (int i = 0; i < 2000; i++)
        {
            char[] damaged = text.ToCharArray();
            damaged[random.Next(damaged.Length)] = (char)random.Next(300);
            tests++;
            try
            {
                new WasiValues().Load(new string(damaged));
            }
            catch (Exception e)
            {
                wrong++;
                Console.WriteLine("WRONG a damaged text: " + e);
            }
        }

        var log = new List<string>();
        var logging = new WasiLogging((level, context, line) => log.Add(level + context + ":" + line))
        {
            LinesInMinute = 5,
            LettersInLine = 8,
        };
        var fixedOne = new WasiValues();
        fixedOne.Set("x", new byte[3]);
        fixedOne.IsReadOnly = true;
        imports = logging.AddTo(new ComponentImports());
        WasiKeyValue.AddTo(
            imports,
            new Dictionary<string, WasiValues>
            {
                ["small"] = new WasiValues { MaxKeys = 3, MaxBytes = 1000 },
                ["fixed"] = fixedOne,
            }
        );
        Same(Run(a[0], a[3], imports) + string.Join("|", log), File.ReadAllText(a[4]), "limits");
        Same(Hoards(a[5], "values"), "little", "old values that a program keeps");
        Same(Hoards(a[5], "keys"), "little", "long keys that a program keeps");
        foreach (string file in Directory.GetFiles(a[6]))
            Same(Lie(file), "WasmTrap", "other types than the draft has: " + Path.GetFileName(file));
        Console.WriteLine("config, values and log: " + tests + " tests, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
