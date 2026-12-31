// Calls each function of plugins/languages from a module that has it with another type than its own and gives it anything: numbers at the edges, texts, other objects, null. Each call has to give a result or end in a WasmTrap.
#if !WASM_NO_GC && !WASM_NO_EXCEPTIONS || !WASM_NO_LOWERED && !WASM_NO_PIECES
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using PocketWasm;
using PocketWasm.Languages;
using Module = PocketWasm.Module;

static class Hostile
{
    static readonly long[] Numbers =
    {
        0,
        1,
        2,
        3,
        8,
        24,
        100,
        1000,
        65535,
        65536,
        1 << 24,
        int.MaxValue,
        -1,
        -2,
        -24,
        int.MinValue,
        long.MaxValue,
        long.MinValue,
    };
    static readonly double[] Fractions =
    {
        0,
        -0.0,
        1,
        1.5,
        -1e-7,
        1e21,
        1e300,
        5e-324,
        double.NaN,
        double.PositiveInfinity,
        double.NegativeInfinity,
        123456789.125,
    };

    public static int Run(int rounds)
    {
        int calls = 0,
            results = 0,
            wrong = 0;
        var random = new Random(1);
        foreach (string kind in new[] { "dart", "teavm", "assemblyscript", "emscripten", "moonbit" })
        {
            // Emscripten gives only what a module names.
            var names = new List<string>
            {
                "env\0invoke_iii",
                "env\0invoke_vj",
                "env\0__cxa_find_matching_catch_2",
                "env\0__cxa_find_matching_catch_4",
                "env\0__syscall_openat",
            };
            var none = new Imports();
            Add(kind, none, new Module(new Build().Bytes()), new Store());
            foreach (
                DictionaryEntry one in (IDictionary)
                    typeof(Imports).GetField("items", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(none)
            )
            {
                string key = (string)one.Key;
                int colon = key.IndexOf(':'),
                    length = int.Parse(key.Substring(0, colon));
                if (one.Value is Extern)
                    continue;
                names.Add(key.Substring(colon + 1, length) + "\0" + key.Substring(colon + 1 + length));
            }
            if (kind != "emscripten")
                names.RemoveRange(0, 5);
            foreach (string name in names)
                for (int round = 0; round < rounds; round++)
                {
                    calls++;
                    try
                    {
                        if (Once(kind, name.Split('\0'), random))
                            results++;
                    }
                    catch (WasmTrap) { }
                    catch (Exception e)
                    {
                        wrong++;
                        if (wrong < 20)
                            Console.WriteLine(
                                "WRONG "
                                    + kind
                                    + " "
                                    + name.Replace('\0', '.')
                                    + ": "
                                    + e.GetType().Name
                                    + " "
                                    + e.Message
                                    + e.StackTrace.Split('\n')[1]
                            );
                    }
                }
        }
        Console.WriteLine("hostile: " + calls + " calls, " + results + " with a result, " + wrong + " wrong");
        return wrong == 0 && results > calls / 20 ? 0 : 1;
    }

    static void Add(string kind, Imports imports, Module module, Store store)
    {
        if (kind == "dart")
            new Dart(new Limits { Fuel = 10000000 }).AddTo(imports, module);
        else if (kind == "teavm")
            new TeaVm(store).AddTo(imports, module, Encoding.ASCII.GetBytes("\"min\":1, \"dataSize\":0"));
        else if (kind == "assemblyscript")
            AssemblyScript.AddTo(imports, (text, error) => { });
        else if (kind == "emscripten")
            new Emscripten().AddTo(imports, module);
        else
            MoonBit.AddTo(imports, text => { });
    }

    static bool Once(string kind, string[] name, Random random)
    {
        string takes = "";
        int count = random.Next(6);
        // Mostly references where languages with garbage collection want them.
        string letters = kind == "dart" || kind == "teavm" ? "eeeeiiiiiid" : "iiiiil";
        for (int i = 0; i < count; i++)
            takes += letters[random.Next(letters.Length)];
        if (name[1] == "abort" || name[1].StartsWith("console", StringComparison.Ordinal))
            takes = "iiii".Substring(name[1] == "abort" ? 0 : 3);
        string gives = new[] { "", "i", "e", "d", "l" }[random.Next(5)];
        var code = new List<byte>();
        for (int i = 0; i < takes.Length; i++)
        {
            code.Add(0x20);
            code.Add((byte)i);
        }
        code.Add(0x10);
        code.Add(0);
        // A memory, a table with the import in it, and the functions that Emscripten's programs export, all as one that does nothing or gives 0.
        var b = new Build()
            .Type(takes, gives)
            .Type("", "i")
            .Type("ii", "")
            .Type("iii", "i")
            .Type("i", "i")
            .Type("i", "")
            .Add(2, name[0], name[1], 0, Build.U(0));
        b.Function(0, null, code.ToArray())
            .Function(1, null, 0x41, 0)
            .Function(2, null)
            .Function(3, null, 0x41, 0)
            .Function(4, null, 0x20, 0)
            .Function(5, null);
        b.Add(4, 0x70, 0, 4).Add(5, 0, 2).Add(9, 0, 0x41, 0, 0x0B, 2, 0, 1);
        b.Export("go", 0, 1)
            .Export("emscripten_stack_get_current", 0, 2)
            .Export("setThrew", 0, 3)
            .Export("__cxa_can_catch", 0, 4)
            .Export("__cxa_get_exception_ptr", 0, 5);
        foreach (
            string one in new[]
            {
                "_emscripten_stack_restore",
                "_emscripten_tempret_set",
                "__cxa_increment_exception_refcount",
                "__cxa_decrement_exception_refcount",
            }
        )
            b.Export(one, 0, 6);
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
        // What tools/lower puts into a module, here as any function. In the memory an array at 0 with four elements, one at 24 with almost all numbers that there are, and one at 100 with fewer than none.
        foreach (string one in new[] { "lower.array", "lower.hold", "lower.release" })
            if (random.Next(4) > 0)
                b.Export(one, 0, random.Next(2, 7));
        foreach (
            var one in new[]
            {
                (5, new byte[] { 4, 0, 0, 0 }),
                (29, new byte[] { 255, 255, 255, 127 }),
                (105, new byte[] { 0, 0, 0, 128 }),
            }
        )
            b.Add(11, 0, 0x41, Build.S(one.Item1), 0x0B, Build.U(4), one.Item2);
#endif
        var module = new Module(b.Export("__indirect_function_table", 1, 0).Export("memory", 2, 0).Bytes());
        var limits = new Limits { Fuel = 10000000, Bytes = 1 << 24 };
        var store = new Store(limits);
        var imports = new Imports();
        if (kind == "dart")
        {
            var dart = new Dart(limits);
            store = dart.Store;
            dart.AddTo(imports, module);
        }
        else
            Add(kind, imports, module, store);
        var instance = new Instance(module, imports, store);
        for (int turn = 0; turn < 3; turn++)
        {
            var arguments = new long[takes.Length];
            for (int i = 0; i < arguments.Length; i++)
                arguments[i] =
                    takes[i] == 'd' ? Bits.Of(Fractions[random.Next(Fractions.Length)])
                    : takes[i] == 'i' ? (int)Numbers[random.Next(Numbers.Length)]
                    : takes[i] == 'l' ? Numbers[random.Next(Numbers.Length)]
                    : store.Reference(Thing(random));
            try
            {
                instance.Call("go", arguments);
            }
            catch (WasmTrap) when (turn < 2) { }
        }
        return true;
    }

    static object Thing(Random random)
    {
        return random.Next(9) switch
        {
            0 => null,
            1 => new StringBuilder("text"),
            2 => 1.5,
            3 => 3,
            4 => new object(),
            5 => new string('a', 1 << 20),
            6 => "\ud800",
            7 => "",
            _ => "some text",
        };
    }
}
#endif
