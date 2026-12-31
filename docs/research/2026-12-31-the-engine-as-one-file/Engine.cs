// One question, one answer, both as bytes: PocketWasm for a server that is not .NET. README.md has the question and the answer.
// As a module of WebAssembly it has the exports room and ask, and may ask the server with the import game.call. As a program of .NET it reads questions from files and writes the answers: the same code, to compare with.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using PocketWasm;
using PocketWasm.Scripts;
using Kind = PocketWasm.Type;
using ValType = System.Int32;

// What scripts as text begin with: host.call("pay", JSON.stringify([5])) gives JSON.
[Guest("host")]
public sealed partial class Host
{
    internal Func<string, string, string> Asks;

    public string Call(string name, string arguments) => Asks(name, arguments);
}

static class Engine
{
    // The engines for scripts, read once, and how they stand after their start.
    static readonly Dictionary<string, Module> modules = new();
    static readonly Dictionary<string, byte[]> started = new();

    // A question is one line of JSON and, behind it, the bytes of the file.
    static string Answer(byte[] question, int length)
    {
        int line = Array.IndexOf(question, (byte)'\n', 0, length);
        JsonNode q = JsonNode.Parse(new ReadOnlySpan<byte>(question, 0, line < 0 ? length : line));
        byte[] file = line < 0 ? Array.Empty<byte>() : question.AsSpan(line + 1, length - line - 1).ToArray();
        var limits = new Limits
        {
            Fuel = (long)(double)(q["steps"] ?? 1e8),
            Bytes = (long)(double)(q["megabytes"] ?? 64.0) << 20,
        };
        if ((string)q["do"] == "tests")
        {
            var event_ = new Module(file);
            return Player.Play(q["plan"], game => new JzScript(event_, game, limits));
        }
        var r = new JsonObject { ["prints"] = new JsonArray(), ["calls"] = new JsonArray() };
        Store store = new Store(limits);
        try
        {
            r["result"] =
                (string)q["do"] == "plugin" ? Plugin(q, file, store, r) : Script(q, file, limits, ref store, r);
        }
        catch (ScriptError e)
        {
            r["error"] = "script: " + e.Message + (e.Calls == "" ? "" : "\n" + e.Calls.TrimEnd());
        }
        catch (WasmTrap e)
        {
            r["error"] = e.Report().TrimEnd();
        }
        r["steps"] = limits.Fuel - store.Fuel;
        r["kilobytes"] = store.BytesUsed / 1024;
        return r.ToJsonString();
    }

    // A function of the game: the server answers it, or the list in the question, or nobody does and it gives 0.
    static string Game(JsonNode q, JsonObject r, string name, string arguments)
    {
        ((JsonArray)r["calls"]).Add((JsonNode)(name + arguments));
        JsonNode given = q["game"]?[name];
        return given != null ? given.ToJsonString()
            : (bool?)q["live"] == true ? Border.Asks(name + "\n" + arguments)
            : "0";
    }

    static string Plugin(JsonNode q, byte[] file, Store store, JsonObject r)
    {
        var module = new Module(file) { Name = (string)q["name"] };
        string function = (string)q["function"];
        Item export = Array.Find(module.Exports, x => x.Kind == ExternKind.Function && x.Name == function);
        if (export == null)
            return "no function " + function;
        var type = module.Items[0][export.At].Function;
        JsonArray given = q["arguments"]?.AsArray() ?? new JsonArray();
        var values = new long[type.Params.Length];
        for (int i = 0; i < values.Length; i++)
            values[i] = Bits64(type.Params[i], (double)given[i]);
        var printed = (JsonArray)r["prints"];
        var wasi = new Wasi
        {
            Arguments = new[] { module.Name },
            Write = (_, bytes) => printed.Add((JsonNode)Encoding.UTF8.GetString(bytes)),
            Now = () => Nanoseconds(q),
            Random = bytes => Array.Fill(bytes, (byte)7),
        };
        Imports imports = wasi.AddTo(new Imports(), module);
        foreach (Item one in module.Imports)
            if (one.Kind == ExternKind.Function && !imports.CanImport(one.Module, one.Name))
                imports.Add(
                    one.Module,
                    one.Name,
                    null,
                    c =>
                    {
                        ValType[] types = one.Function.Params;
                        var said = new string[types.Length];
                        for (int i = 0; i < said.Length; i++)
                            said[i] = Say(types[i], c.Long(i));
                        string answer = Game(q, r, one.Name, "[" + string.Join(",", said) + "]");
                        ValType[] back = one.Function.Results;
                        return back.Length == 0
                            ? 0
                            : Bits64(back[0], double.Parse(answer, CultureInfo.InvariantCulture));
                    }
                );
        var instance = new Instance(module, imports, store);
        if (function == "_start")
            return "exit code " + Wasi.Run(instance);
        if (function != "_initialize" && instance.Export("_initialize") != null)
            instance.Call("_initialize");
        long result = instance.Call(function, values);
        return type.Results.Length == 0 ? "none" : Say(type.Results[0], result);
    }

    // The time and what luck begins with stand in the question: without them an answer is another one each time, and so are its steps.
    static long Nanoseconds(JsonNode q) => (long)((double)(q["clock"] ?? 1798804800000.0) * 1e6);

    static Imports Given(ScriptHost scripts, JsonNode q)
    {
        return scripts
            .AddTo(new Imports())
            .Add("guest", "seed", ":i", c => (int)(double)(q["seed"] ?? 7.0))
            .Add("guest", "time", "i:l", c => Nanoseconds(q));
    }

    static Module Known(string engine)
    {
        if (!modules.TryGetValue(engine, out Module module))
        {
            using Stream s = typeof(Engine).Assembly.GetManifestResourceStream(engine + ".wasm");
            var bytes = new byte[s.Length];
            s.ReadExactly(bytes);
            modules[engine] = module = new Module(bytes);
        }
        return module;
    }

    static ScriptHost Scripts(out Host host)
    {
        host = new Host();
        return new ScriptHost().Add(host);
    }

    // The engine as it stands behind its start: each check begins there, so none sees what another one left.
    static byte[] Started(string engine, JsonNode q)
    {
        if (started.TryGetValue(engine, out byte[] state))
            return state;
        ScriptHost scripts = Scripts(out _);
        var first = new Instance(Known(engine), Given(scripts, q), new Store(new Limits()));
        first.Call("_initialize");
        scripts.Start(first);
        return started[engine] = first.Save();
    }

    static string Script(JsonNode q, byte[] file, Limits limits, ref Store store, JsonObject r)
    {
        string engine = (string)q["do"];
        byte[] state = Started(engine, q);
        ScriptHost scripts = Scripts(out Host host);
        host.Asks = (name, arguments) => Game(q, r, name, arguments);
        var printed = (JsonArray)r["prints"];
        scripts.Printed += text => printed.Add((JsonNode)text);
        scripts.StartRestored(Instance.FromState(state, Known(engine), Given(scripts, q), store));
        store.Fuel = limits.Fuel;
        object result = scripts.Run(Encoding.UTF8.GetString(file), (string)q["name"]);
        if (q["function"] != null)
        {
            JsonArray given = q["arguments"]?.AsArray() ?? new JsonArray();
            var values = new object[given.Count];
            for (int i = 0; i < values.Length; i++)
                values[i] = Value(given[i]);
            result = scripts.Call((string)q["function"], values);
        }
        for (int i = 0; i < 100 && scripts.IsWaiting; i++)
            scripts.Update();
        return scripts.IsWaiting ? "waits" : Convert.ToString(result, CultureInfo.InvariantCulture);
    }

    static object Value(JsonNode n)
    {
        return n == null ? null
            : n.GetValueKind() == System.Text.Json.JsonValueKind.Number ? (double)n
            : n.GetValueKind() == System.Text.Json.JsonValueKind.String ? (string)n
            : (object)(bool)n;
    }

    static long Bits64(ValType type, double x)
    {
        return type == Kind.F64 ? Bits.Of(x)
            : type == Kind.F32 ? Bits.Of((float)x)
            : (long)x;
    }

    static string Say(ValType type, long value)
    {
        return type == Kind.F32 ? Bits.Float(value).ToString("R", CultureInfo.InvariantCulture)
            : type == Kind.F64 ? Bits.Double(value).ToString("R", CultureInfo.InvariantCulture)
            : type == Kind.I32 ? ((int)value).ToString()
            : value.ToString();
    }

    internal static byte[] Bytes(byte[] question, int length)
    {
        string answer;
        try
        {
            answer = Answer(question, length);
        }
        catch (Exception e)
        {
            // The question was wrong. A server must get a sentence and not a broken engine.
            answer = "wrong: " + e.GetType().Name + ": " + e.Message;
        }
        return Encoding.UTF8.GetBytes(answer);
    }
}

#if WASI
static class Border
{
    // Pinned, so that their place in the memory stays. room is what the server writes into: a question, or the answer to game.call.
    static byte[] room = GC.AllocateUninitializedArray<byte>(1 << 16, true),
        answer = GC.AllocateUninitializedArray<byte>(1 << 16, true);

    static int Place(byte[] bytes) => (int)Marshal.UnsafeAddrOfPinnedArrayElement(bytes, 0);

    [UnmanagedCallersOnly(EntryPoint = "room")]
    static int Room(int length)
    {
        if (room.Length < length)
            room = GC.AllocateUninitializedArray<byte>(length, true);
        return Place(room);
    }

    // For tools/started: both engines for scripts have started and run one line, and the file goes on from there.
    [UnmanagedCallersOnly(EntryPoint = "prepare")]
    static void Prepare()
    {
        foreach (string one in new[] { "quickjs", "lua" })
        {
            string line = one == "lua" ? "return 'a' .. 1" : "JSON.stringify({ a: `${1}` })";
            byte[] question = Encoding.UTF8.GetBytes("{\"do\":\"" + one + "\",\"name\":\"start\"}\n" + line);
            Engine.Bytes(question, question.Length);
        }
    }

    // The question stands in room. Gives the place of the answer: four bytes with its length, then the text.
    [UnmanagedCallersOnly(EntryPoint = "ask")]
    static int Ask(int length)
    {
        return Put(Engine.Bytes(room, length));
    }

    static int Put(byte[] bytes)
    {
        if (answer.Length < bytes.Length + 4)
            answer = GC.AllocateUninitializedArray<byte>(bytes.Length + 4, true);
        BitConverter.TryWriteBytes(answer, bytes.Length);
        bytes.CopyTo(answer, 4);
        return Place(answer);
    }

    [WasmImportLinkage]
    [DllImport("game", EntryPoint = "call")]
    static extern int Call(int place);

    internal static string Asks(string question)
    {
        int length = Call(Put(Encoding.UTF8.GetBytes(question)));
        return Encoding.UTF8.GetString(room, 0, length);
    }
}
#else
static class Border
{
    internal static string Asks(string question) => Program.Live(question);
}

static class Program
{
    // The stand-in for a live game, the same in each host.
    internal static string Live(string question) => question.Split('\n')[0] == "coins" ? "120" : "1";

    // times FOLDER: as host.mjs and Host.java. answers FOLDER TO: writes each answer.
    // serve: takes questions from standard input until it ends, each with its length in four bytes in front, and gives answers in the same way: for a server that would rather have a program beside it. A live game is not in it.
    static void Main(string[] a)
    {
        if (a[0] == "serve")
        {
            using Stream from = Console.OpenStandardInput(),
                to = Console.OpenStandardOutput();
            var length = new byte[4];
            while (from.ReadAtLeast(length, 4, false) == 4)
            {
                var question = new byte[BitConverter.ToInt32(length)];
                from.ReadExactly(question);
                byte[] answer = Engine.Bytes(question, question.Length);
                to.Write(BitConverter.GetBytes(answer.Length));
                to.Write(answer);
                to.Flush();
            }
            return;
        }
        string[] files = Directory.GetFiles(a[1], "*.ask");
        Array.Sort(files, StringComparer.Ordinal);
        foreach (string file in files)
        {
            byte[] q = File.ReadAllBytes(file);
            string name = Path.GetFileNameWithoutExtension(file);
            if (a[0] == "answers")
            {
                File.WriteAllBytes(Path.Combine(a[2], name + ".txt"), Engine.Bytes(q, q.Length));
                continue;
            }
            double first = 0,
                best = 1e9;
            var all = Stopwatch.StartNew();
            for (int i = 0; i < 40 && (i < 2 || all.ElapsedMilliseconds < 3000); i++)
            {
                var one = Stopwatch.StartNew();
                Engine.Bytes(q, q.Length);
                double ms = one.Elapsed.TotalMilliseconds;
                first = i == 0 ? ms : first;
                best = Math.Min(best, ms);
            }
            Console.WriteLine($"{name}\t{first:0.0}\t{best:0.0}");
        }
    }
}
#endif
