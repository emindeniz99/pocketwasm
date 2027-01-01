// run FILE [FUNCTION [ARGUMENT...]] [-steps MILLIONS] [-memory MB] [-clock MILLISECONDS] [-seed NUMBER]: calls one function of a plugin or a script and says what happened, one fact in a line. README.md has examples.
// FILE is a module, .wasm, or a script, .js, .ts or .lua. TypeScript loses its types first, and nobody checks them here. Without FUNCTION: what is in the file, and nothing runs but the text of a script. Functions of the game that a module wants are written down and give 0.
// Ends with 0, with 1 when the module or the script failed, with 2 when the question was wrong.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;
using Kind = PocketWasm.Type;
using ValType = System.Int32;

static partial class Program
{
    static long steps = 100_000_000;
    static int megabytes = 64;

    // What a script needs to do the same again: without them, the clock of this device and others each time.
    static double? clock;
    static int? seed;

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var words = new List<string>();
        for (int i = 0; i < a.Length; i++)
            if (a[i] == "-steps" && i + 1 < a.Length && double.TryParse(a[i + 1], out double millions))
                (steps, i) = ((long)(millions * 1e6), i + 1);
            else if (a[i] == "-memory" && i + 1 < a.Length && int.TryParse(a[i + 1], out int most))
                (megabytes, i) = (most, i + 1);
            else if (a[i] == "-clock" && i + 1 < a.Length && double.TryParse(a[i + 1], out double time))
                (clock, i) = (time, i + 1);
            else if (a[i] == "-seed" && i + 1 < a.Length && int.TryParse(a[i + 1], out int first))
                (seed, i) = (first, i + 1);
            else
                words.Add(a[i]);
        if (words.Count == 0 || !File.Exists(words[0]))
            return Wrong(
                words.Count == 0
                    ? "run FILE.wasm|FILE.js|FILE.ts|FILE.lua [FUNCTION [ARGUMENT...]] [-steps MILLIONS] [-memory MB] [-clock MILLISECONDS] [-seed NUMBER]"
                    : "there is no file " + words[0]
            );
        string function = words.Count > 1 ? words[1] : null;
        string[] arguments = words.Skip(2).ToArray();
        try
        {
            string ending = Path.GetExtension(words[0]);
            return ending == ".js" || ending == ".ts" || ending == ".lua"
                ? Script(words[0], ending == ".lua" ? "lua.wasm" : "quickjs.wasm", function, arguments)
                : Plugin(words[0], function, arguments);
        }
        catch (ScriptError e)
        {
            EndLine();
            Console.WriteLine("error: script: " + e.Message + (e.Calls == "" ? "" : "\n" + e.Calls.TrimEnd()));
        }
        catch (WasmTrap e)
        {
            EndLine();
            Console.WriteLine("error: " + e.Report().TrimEnd());
        }
        return 1;
    }

    static int Wrong(string why)
    {
        Console.WriteLine("wrong: " + why);
        return 2;
    }

    static Limits Room(long steps)
    {
        return new Limits { Fuel = steps, Bytes = (long)megabytes << 20 };
    }

    static int Plugin(string file, string function, string[] arguments)
    {
        var module = new Module(File.ReadAllBytes(file)) { Name = Path.GetFileNameWithoutExtension(file) };
        Item found = module.Exports.FirstOrDefault(x => x.Kind == ExternKind.Function && x.Name == function);
        if (function == null || found == null)
        {
            foreach (Item one in module.Imports)
                Console.WriteLine("wants: " + one.Module + "." + one.Name + Shape(one));
            foreach (Item one in module.Exports)
                Console.WriteLine("has: " + one.Name + Shape(Whole(module, one)));
            return function == null ? 0 : Wrong("no function " + function);
        }
        found = Whole(module, found);
        ValType[] types = found.Function.Params;
        if (types.Length != arguments.Length)
            return Wrong(function + Shape(found) + " takes " + types.Length + " arguments, not " + arguments.Length);
        var values = new long[types.Length];
        for (int i = 0; i < types.Length; i++)
            if (!Read(types[i], arguments[i], out values[i]))
                return Wrong("argument " + (i + 1) + " is no " + Named(types[i]) + ": " + arguments[i]);

        var wasi = new Wasi
        {
            Arguments = new[] { module.Name },
            Write = (_, bytes) => Print(Encoding.UTF8.GetString(bytes)),
        };
        Imports imports = wasi.AddTo(new Imports(), module);
        foreach (Item one in module.Imports.Where(x => x.Kind == ExternKind.Function))
            if (!imports.CanImport(one.Module, one.Name))
                imports.Add(one.Module, one.Name, null, c => Told(one, c));
        var instance = new Instance(module, imports, new Store(Room(steps)));
        if (function != "_initialize" && function != "_start" && instance.Export("_initialize") != null)
            instance.Call("_initialize");
        if (function == "_start")
        {
            int code = Wasi.Run(instance);
            EndLine();
            Console.WriteLine("result: exit code " + code);
        }
        else
        {
            long result = instance.Call(function, values);
            EndLine();
            ValType[] results = found.Function.Results;
            Console.WriteLine("result: " + (results.Length == 0 ? "none" : Say(results[0], result)));
        }
        Costs(instance.Store);
        return 0;
    }

    // A game in front of the scripts, for who compiles this file with one: tools/page.
    static partial void Give(ScriptHost scripts);

    static int Script(string file, string engineFile, string function, string[] arguments)
    {
        string engines = Path.Combine(AppContext.BaseDirectory, "engines"),
            name = Path.GetFileName(file),
            text = File.ReadAllText(file);
        if (TypeScript.Is(name))
            text = new TypeScript(File.ReadAllBytes(Path.Combine(engines, "typescript.wasm"))).Strip(text, name);
        var scripts = new ScriptHost { Seed = seed };
        if (clock != null)
            scripts.Clock = () => clock.Value;
        Give(scripts);
        scripts.Printed += text => Print(text.EndsWith('\n') ? text : text + "\n");
        // The start of the engine is not the script's: QuickJS takes 0.7 million steps for it.
        Limits limits = Room(100_000_000);
        var engine = new Instance(
            new Module(File.ReadAllBytes(Path.Combine(engines, engineFile))),
            scripts.AddTo(new Imports()),
            new Store(limits)
        );
        engine.Call("_initialize");
        scripts.Start(engine);
        limits.Fuel = steps;
        object result = scripts.Run(text, name);
        if (function != null)
        {
            result = scripts.Call(function, arguments.Select(Value).ToArray());
        }
        // Tasks that wait for nothing of a game end within some turns.
        for (int i = 0; i < 100 && scripts.IsWaiting; i++)
            scripts.Update();
        if (scripts.IsWaiting)
            Console.WriteLine("waits: the script waits for an answer that does not come here");
        Console.WriteLine("result: " + (result == null ? "none" : result as string ?? Written(result)));
        Costs(engine.Store);
        return 0;
    }

    // As a script writes it, lists and objects too.
    static string Written(object value)
    {
        return value == null ? "null"
            : value is bool good ? (good ? "true" : "false")
            : value is string text ? "\"" + text + "\""
            : value is object[] list ? "[" + string.Join(", ", list.Select(Written)) + "]"
            : value is Dictionary<string, object> fields
                ? "{" + string.Join(", ", fields.Select(x => x.Key + ": " + Written(x.Value))) + "}"
            : value.ToString();
    }

    static void Costs(Store store)
    {
        Console.WriteLine($"cost: {steps - store.Fuel} steps, {store.BytesUsed / 1024} KB of memory");
    }

    // A program can write one line in many pieces.
    static string begun = "";

    static void Print(string text)
    {
        string[] lines = (begun + text).Split('\n');
        begun = lines[lines.Length - 1];
        foreach (string line in lines.Take(lines.Length - 1))
            Console.WriteLine("prints: " + line);
    }

    static void EndLine()
    {
        if (begun != "")
            Print("\n");
    }

    // The game is not here: its functions say what they got.
    static long Told(Item one, Call c)
    {
        var said = new List<string>();
        ValType[] types = one.Function.Params;
        for (int i = 0; i < types.Length; i++)
        {
            said.Add(Say(types[i], c.Long(i)));
            if (i > 0 && types[i] == Kind.I32 && types[i - 1] == Kind.I32 && Text(c, i - 1) is string text)
                said.Add("which is the text \"" + text + "\"");
        }
        Console.WriteLine($"calls: {one.Module}.{one.Name}({string.Join(", ", said)}), and gets 0");
        return 0;
    }

    // Two numbers that are the place and the length of a text, when what stands there can be read.
    static string Text(Call c, int i)
    {
        try
        {
            string text = c.Int(i + 1) is int length && length > 0 && length <= 1000 && c.Int(i) > 0 ? c.Text(i) : null;
            return text == null || text.Any(x => char.IsControl(x) && x != '\n' && x != '\t' || x == '\uFFFD')
                ? null
                : text.Replace("\n", "\\n");
        }
        catch (WasmTrap)
        {
            return null;
        }
    }

    // An export says only which one it is.
    static Item Whole(Module module, Item export)
    {
        return module.Items[(int)export.Kind][export.At];
    }

    static string Shape(Item one)
    {
        return one.Kind == ExternKind.Function
            ? "("
                + string.Join(", ", one.Function.Params.Select(Named))
                + ")"
                + (
                    one.Function.Results.Length == 0
                        ? ""
                        : " -> " + string.Join(", ", one.Function.Results.Select(Named))
                )
            : ", a " + one.Kind.ToString().ToLowerInvariant();
    }

    static string Named(ValType type)
    {
        return type == Kind.I32 ? "i32"
            : type == Kind.I64 ? "i64"
            : type == Kind.F32 ? "f32"
            : type == Kind.F64 ? "f64"
            : type == Kind.V128 ? "v128"
            : "reference";
    }

    static object Value(string text)
    {
        return double.TryParse(text, out double number) ? (object)number
            : text == "true" ? true
            : text == "false" ? false
            : text;
    }

    static bool Read(ValType type, string text, out long value)
    {
        value = 0;
        if (type == Kind.F32 && float.TryParse(text, out float single))
            value = Bits.Of(single);
        else if (type == Kind.F64 && double.TryParse(text, out double number))
            value = Bits.Of(number);
        else
            return (type == Kind.I32 || type == Kind.I64)
                && long.TryParse(text, out value)
                && (type == Kind.I64 || value >= int.MinValue && value <= uint.MaxValue);
        return true;
    }

    static string Say(ValType type, long value)
    {
        return type == Kind.F32 ? Bits.Float(value).ToString("R")
            : type == Kind.F64 ? Bits.Double(value).ToString("R")
            : type == Kind.I32 ? ((int)value).ToString()
            : value.ToString();
    }
}
