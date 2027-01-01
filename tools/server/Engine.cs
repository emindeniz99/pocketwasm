// PocketWasm for a server that is not .NET: one question, one answer, both as bytes. README.md has the question and the answer.
// As a module of WebAssembly it has the exports room and ask, and wants nothing from outside. As a program of .NET it reads questions from a folder and writes the answers: the same code, to compare with.
// Whoever asks may be a stranger. So all that he can make long has an end here: steps, memory, and what comes out.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using PocketWasm;
using PocketWasm.Scripts;

// The other half is tools/run, which writes a value as the terminal and the page show it.
static partial class Program
{
    // The most characters of what a script prints, of its result, and of an error.
    const int MostText = 1 << 16,
        MostError = 4000,
        // The bytes of a question with its arguments that cost no steps, and the steps for each one more.
        ReadsFree = 2000,
        ForByte = 30;

    // The engines for scripts, read once. Nothing else stays from one question to the next: each script gets a new store.
    static readonly Dictionary<string, Module> engines = new Dictionary<string, Module>();

    static partial void Give(ScriptHost scripts) => scripts.Add(new Game());

    // A question is one line of JSON and, behind it, the bytes of the file.
    static string Answer(byte[] question, int length)
    {
        int line = Array.IndexOf(question, (byte)'\n', 0, length);
        JsonNode q = JsonNode.Parse(new ReadOnlySpan<byte>(question, 0, line));
        var file = new ReadOnlySpan<byte>(question, line + 1, length - line - 1);
        var limits = new Limits { Fuel = (long)(double)q["steps"], Bytes = (long)q["megabytes"] << 20 };
        var r = new JsonObject();
        if (q["tests"] != null)
            Event(q["tests"], file.ToArray(), limits, (long)(double)q["allSteps"], r);
        else
            Script(q, line, Encoding.UTF8.GetString(file), limits, r);
        // With these the same comes out again, here and in a game.
        foreach (string one in new[] { "clock", "seed", "steps", "megabytes" })
            if (q[one] != null)
                r[one == "steps" ? "limit" : one] = q[one].DeepClone();
        return r.ToJsonString();
    }

    // asked: the bytes of the question without the script.
    static void Script(JsonNode q, int asked, string text, Limits limits, JsonObject r)
    {
        double clock = (double)q["clock"];
        var scripts = new ScriptHost
        {
            Seed = (int)q["seed"],
            Clock = () => clock,
            // A game allows 16 MB, and lists of small values take many times as much in C#.
            MaxBytes = 1 << 20,
        };
        Give(scripts);
        var prints = new JsonArray();
        int room = MostText,
            dropped = 0;
        scripts.Printed += said =>
        {
            // Those that are dropped are only counted: a script can print a million line feeds again and again.
            var rest = said.AsSpan(0, said.EndsWith('\n') ? said.Length - 1 : said.Length);
            while (dropped == 0)
            {
                int end = rest.IndexOf('\n');
                ReadOnlySpan<char> one = end < 0 ? rest : rest.Slice(0, end);
                if ((room -= one.Length + 1) >= 0)
                    prints.Add((JsonNode)one.ToString());
                else
                    dropped++;
                if (end < 0)
                    return;
                rest = rest.Slice(end + 1);
            }
            dropped += rest.Count('\n') + 1;
        };
        r["prints"] = prints;
        long all = limits.Fuel;
        // The start of an engine is not the script's: QuickJS takes 0.7 million steps for it.
        limits.Fuel = 100000000;
        var store = new Store(limits);
        try
        {
            var engine = new Instance(Known((string)q["language"]), scripts.AddTo(new Imports()), store);
            engine.Call("_initialize");
            scripts.Start(engine);
            limits.Fuel = all;
            object result = scripts.Run(text, (string)q["name"]);
            if (q["function"] != null)
            {
                // Each call from C# has all steps again. Here the two share them.
                limits.Fuel = Math.Max(0, store.Fuel);
                // C# reads the arguments, and no step of the script does. Those of a usual call cost nothing.
                long reading = ReadsFree >= asked ? 0 : (asked - ReadsFree) * ForByte;
                if (reading > limits.Fuel)
                    throw new WasmTrap(
                        TrapKind.Limit,
                        "out of fuel: reading such long arguments takes more steps than are left"
                    );
                limits.Fuel -= reading;
                result = scripts.Call((string)q["function"], (object[])Value(q["arguments"]));
            }
            string written = result == null ? "none" : result as string ?? Written(result);
            r["text"] = Short(written, MostText);
            r["result"] = written.Length > MostText ? null : Node(result);
        }
        catch (ScriptError e)
        {
            r["error"] = Short("script: " + e.Message + (e.Calls == "" ? "" : "\n" + e.Calls.TrimEnd()), MostError);
        }
        catch (WasmTrap e)
        {
            r["error"] = Short(e.Report().TrimEnd(), MostError);
        }
        if (dropped > 0)
            r["dropped"] = dropped;
        r["steps"] = all - Math.Max(0, store.Fuel);
        r["kilobytes"] = store.BytesUsed / 1024;
    }

    // Plays the tests of an event as check.mjs and the panel do, with the same lines.
    static void Event(JsonNode tests, byte[] file, Limits limits, long all, JsonObject r)
    {
        try
        {
            var module = new Module(file);
            r["lines"] = Player.Play(
                tests,
                (game, steps) =>
                    new JzScript(module, game, new Limits { Fuel = steps, Bytes = limits.Bytes })
                    {
                        TimersWaiting = 200,
                    },
                all,
                MostText,
                limits.Fuel
            );
        }
        catch (WasmTrap e)
        {
            r["error"] = Short(e.Kind + ": " + e.Message, MostError);
        }
    }

    static Module Known(string language)
    {
        if (!engines.TryGetValue(language, out Module module))
        {
            using Stream from = typeof(Program).Assembly.GetManifestResourceStream(language + ".wasm");
            var bytes = new byte[from.Length];
            from.ReadExactly(bytes);
            engines[language] = module = new Module(bytes);
        }
        return module;
    }

    // Not in the middle of a letter that takes two characters.
    static string Short(string text, int most)
    {
        return text.Length <= most
            ? text
            : text.Substring(0, char.IsHighSurrogate(text[most - 1]) ? most - 1 : most) + "\u2026";
    }

    // From JSON, for a script.
    static object Value(JsonNode n)
    {
        if (n is JsonArray list)
        {
            var all = new object[list.Count];
            for (int i = 0; i < all.Length; i++)
                all[i] = Value(list[i]);
            return all;
        }
        if (n is JsonObject fields)
        {
            var all = new Dictionary<string, object>();
            foreach (var one in fields)
                all[one.Key] = Value(one.Value);
            return all;
        }
        return n == null ? null
            : n.GetValueKind() == System.Text.Json.JsonValueKind.Number ? (double)n
            : n.GetValueKind() == System.Text.Json.JsonValueKind.String ? (string)n
            : (object)(bool)n;
    }

    // And back. What JSON has not is null there, as in JavaScript: NaN, Infinity, bytes, an object of the game.
    static JsonNode Node(object value)
    {
        switch (value)
        {
            case bool good:
                return good;
            case double number:
                return double.IsFinite(number) ? number : null;
            case long whole:
                return whole;
            case string text:
                return text;
            case object[] list:
                var all = new JsonArray();
                foreach (object one in list)
                    all.Add(Node(one));
                return all;
            case Dictionary<string, object> fields:
                var made = new JsonObject();
                foreach (var one in fields)
                    made[one.Key] = Node(one.Value);
                return made;
            default:
                return null;
        }
    }

    static byte[] Bytes(byte[] question, int length)
    {
        string answer;
        try
        {
            answer = Answer(question, length);
        }
        catch (OutOfMemoryException)
        {
            answer = "{\"error\":\"the server has too little memory for this\"}";
        }
        // The rest is right, for a program wrote it.
        catch (System.Text.Json.JsonException)
        {
            answer = "{\"wrong\":\"the arguments or the tests are more than 60 deep in each other\"}";
        }
        catch (Exception e)
        {
            // Such as tests that are none. A server gets a sentence and not a broken engine.
            answer = new JsonObject
            {
                ["wrong"] = "the engine does not understand these arguments or tests: " + e.GetType().Name,
            }.ToJsonString();
        }
        return Encoding.UTF8.GetBytes(answer);
    }

#if WASI
    // Pinned, so that their place in the memory stays. The question goes into one, the answer comes out of the other.
    static byte[] asked = Pinned(1 << 16),
        answered = Pinned(1 << 16);

    static byte[] Pinned(int length) => GC.AllocateUninitializedArray<byte>(length, true);

    static int Place(byte[] bytes) => (int)Marshal.UnsafeAddrOfPinnedArrayElement(bytes, 0);

    /// <summary>Gives the place for a question of this length.</summary>
    [UnmanagedCallersOnly(EntryPoint = "room")]
    static int RoomFor(int length)
    {
        if (asked.Length < length)
            asked = Pinned(length);
        return Place(asked);
    }

    /// <summary>The question stands there. Gives the place of the answer: four bytes with its length, then the text.</summary>
    [UnmanagedCallersOnly(EntryPoint = "ask")]
    static int Ask(int length)
    {
        byte[] bytes = Bytes(asked, length);
        if (answered.Length < bytes.Length + 4)
            answered = Pinned(bytes.Length + 4);
        BitConverter.TryWriteBytes(answered, bytes.Length);
        bytes.CopyTo(answered, 4);
        return Place(answered);
    }
#else
    internal static byte[] Bytes(byte[] question) => Bytes(question, question.Length);
#endif
}

#if !WASI
// server FROM TO: answers each file NAME.ask of the first folder with NAME.json in the second one.
static class Server
{
    static void Main(string[] a)
    {
        foreach (string file in Directory.GetFiles(a[0], "*.ask"))
        {
            string name = Path.GetFileNameWithoutExtension(file) + ".json";
            File.WriteAllBytes(Path.Combine(a[1], name), Program.Bytes(File.ReadAllBytes(file)));
        }
    }
}
#endif
