// What page/engine.js calls: the tests of a script, and one script that lives as long as the preview. Everything goes as JSON.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json.Nodes;
using PocketWasm;
using PocketWasm.Scripts;

static partial class Exports
{
    static JzScript script;
    static double clock;
    static readonly Dictionary<string, object> questions = new();

    static void Main() { }

    /// <summary>Asks the game of the preview: the name of a function and its arguments. time: how long the script has lived, in milliseconds. Gives {"gives": value} or {"error": text}.</summary>
    [JSImport("globalThis.game")]
    private static partial string Game(string name, string arguments, double time);

    [JSImport("globalThis.stands")]
    private static partial bool Stands(string name, string arguments);

    [JSImport("globalThis.log")]
    private static partial void Log(string level, string line, double time, string place);

    static Limits Limits(double fuel, double bytes) => new() { Fuel = (long)fuel, Bytes = (long)bytes };

    /// <summary>Plays tests as check.mjs does and gives the lines of Player.cs.</summary>
    [JSExport]
    internal static string Play(string plan, byte[] file, double fuel, double bytes)
    {
        Module module;
        try
        {
            module = new Module(file);
        }
        catch (WasmTrap e)
        {
            return "!" + e.Kind + ": " + e.Message;
        }
        return Player.Play(JsonNode.Parse(plan), (game, _) => new JzScript(module, game, Limits(fuel, bytes)));
    }

    /// <summary>Begins a script with the limits of the game. waits: the functions, with a space behind each, for which it can stand still.</summary>
    [JSExport]
    internal static string Open(byte[] file, string functions, string waits, double fuel, double bytes, double now)
    {
        script = null;
        clock = now;
        questions.Clear();
        return Try(() =>
        {
            var game = new Dictionary<string, Func<object[], object>>();
            foreach (string name in functions.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                bool may = (" " + waits).Contains(" " + name + " ");
                game[name] = a =>
                {
                    var all = new JsonArray();
                    foreach (object one in a)
                        all.Add(Node(one));
                    bool stands = may && Stands(name, all.ToJsonString());
                    object question = stands ? script.Wait() : null;
                    if (stands)
                    {
                        string id = "q" + questions.Count;
                        questions.Add(id, question);
                        all.Add((JsonNode)id);
                    }
                    JsonNode r = JsonNode.Parse(Game(name, all.ToJsonString(), script?.Time ?? 0));
                    if (r["error"] != null)
                        throw new InvalidOperationException((string)r["error"]);
                    return stands ? question : Value(r["gives"]);
                };
            }
            script = new JzScript(new Module(file), game, Limits(fuel, bytes))
            {
                MayWait = true,
                Log = (level, line) => Log(level, line, script?.Time ?? 0, null),
                Unhandled = e => Log("error", e.Name + ": " + e.Message, script?.Time ?? 0, e.Place),
            };
            script.Clock = () => clock + (script?.Time ?? 0);
            script.Start();
            return null;
        });
    }

    [JSExport]
    internal static string Call(string name, string arguments)
    {
        var a = new List<object>();
        foreach (JsonNode one in JsonNode.Parse(arguments).AsArray())
            a.Add(Value(one));
        return Try(() => script.Call(name, a.ToArray()));
    }

    [JSExport]
    internal static string Answer(string id, string value, string error)
    {
        JsonNode one = JsonNode.Parse(id);
        return Try(() =>
        {
            if (error != null)
                script.Refuse(questions[(string)one], error);
            else
                script.Answer(
                    one.GetValueKind() == System.Text.Json.JsonValueKind.String ? questions[(string)one] : (double)one,
                    Value(JsonNode.Parse(value))
                );
            return null;
        });
    }

    [JSExport]
    internal static string Advance(double milliseconds) =>
        Try(() =>
        {
            // In steps of a second, as a game does it: what one Advance may take has an end.
            for (double end = script.Time + milliseconds; script.Time < end; )
                script.Advance(Math.Min(1000, end - script.Time));
            return null;
        });

    // What came out of it, and the state of the script.
    static string Try(Func<object> act)
    {
        var r = new JsonObject();
        try
        {
            r["gives"] = Node(act());
        }
        catch (ScriptException e)
        {
            r["error"] = e.Name + ": " + e.Message;
            r["place"] = e.Place;
        }
        catch (WasmTrap e)
        {
            r["error"] = e.Kind + ": " + e.Message;
            r["place"] = script?.Place;
        }
        catch (ArgumentException e)
        {
            r["error"] = e.Message;
        }
        catch (InvalidOperationException e)
        {
            r["error"] = e.Message;
        }
        r["steps"] = script?.Steps ?? 0;
        r["waits"] = script?.IsWaiting ?? false;
        r["broken"] = script?.IsBroken ?? true;
        return r.ToJsonString();
    }

    static JsonNode Node(object v) =>
        v switch
        {
            null => null,
            bool b => JsonValue.Create(b),
            double d => double.IsFinite(d) ? JsonValue.Create(d) : JsonValue.Create(d.ToString()),
            string s => JsonValue.Create(s),
            byte[] b => JsonValue.Create("[" + b.Length + " bytes]"),
            _ => null,
        };

    static object Value(JsonNode n) =>
        n == null
            ? null
            : n.GetValueKind() switch
            {
                System.Text.Json.JsonValueKind.True => true,
                System.Text.Json.JsonValueKind.False => false,
                System.Text.Json.JsonValueKind.Number => (double)n,
                System.Text.Json.JsonValueKind.String => (string)n,
                _ => n.ToJsonString(),
            };
}
