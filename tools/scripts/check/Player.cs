// Plays the tests of a script and writes what happened, one line of JSON for each event. check.mjs compares them.
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using PocketWasm;
using PocketWasm.Scripts;

sealed class Player
{
    readonly List<string> lines = new List<string>();

    // What is left for all tests together: steps, and characters of what they write. Who plays tests of strangers gives both an end.
    long steps;
    int room;

    sealed class Enough : Exception { }

    void Spend(long more)
    {
        if ((steps -= more) < 0 || room < 0)
            throw new Enough();
    }

    static JsonNode Wire(object v)
    {
        if (v is double d)
            return double.IsFinite(d) && !(d == 0 && double.IsNegative(d))
                ? JsonValue.Create(d)
                : new JsonObject
                {
                    ["number"] =
                        double.IsNaN(d) ? "NaN"
                        : d == 0 ? "-0"
                        : d > 0 ? "Infinity"
                        : "-Infinity",
                };
        if (v is byte[] b)
            return new JsonObject { ["bytes"] = Convert.ToBase64String(b) };
        return v is string s ? JsonValue.Create(s)
            : v is bool t ? JsonValue.Create(t)
            : null;
    }

    static object Plain(JsonNode n)
    {
        if (n == null)
            return null;
        if (n is JsonObject o)
        {
            if (o["bytes"] != null)
                return Convert.FromBase64String((string)o["bytes"]);
            switch ((string)o["number"])
            {
                case "NaN":
                    return double.NaN;
                case "-0":
                    return -0.0;
                case "Infinity":
                    return double.PositiveInfinity;
                default:
                    return double.NegativeInfinity;
            }
        }
        switch (n.GetValueKind())
        {
            case JsonValueKind.True:
                return true;
            case JsonValueKind.False:
                return false;
            case JsonValueKind.String:
                return (string)n;
            default:
                return (double)n;
        }
    }

    void Write(string what, params object[] values)
    {
        var all = new JsonArray { (JsonNode)what };
        foreach (object v in values)
        {
            // Before it is copied: a script can give a text as large as its memory.
            if (
                (
                    v is string s ? s.Length
                    : v is byte[] b ? b.Length
                    : 0
                ) > room
            )
                room = -1;
            if (room < 0)
                return;
            all.Add(Wire(v));
        }
        string line = all.ToJsonString();
        if ((room -= line.Length + 1) >= 0)
            lines.Add(line);
    }

    // Where the script was: compare.mjs knows the names of the files.
    void Where(string place)
    {
        if (place != null)
            Write("where", place);
    }

    /// <summary>Plays all tests and gives the lines.</summary>
    /// <param name="start">Makes a new script for these functions of the game.</param>
    /// <param name="steps">The steps for all tests together. The call that goes over it runs to its end.</param>
    /// <param name="room">The characters for all lines together.</param>
    public static string Play(
        JsonNode plan,
        Func<Dictionary<string, Func<object[], object>>, Script> start,
        long steps = long.MaxValue,
        int room = int.MaxValue
    )
    {
        var p = new Player { steps = steps, room = room };
        try
        {
            foreach (JsonNode test in plan["tests"].AsArray())
                p.Play(plan, test, start);
        }
        catch (Enough)
        {
            p.lines.Add(
                "[\"breaks\",\"Limit\",\"all tests together "
                    + (p.room < 0 ? "write too much" : "take too many steps")
                    + "\"]"
            );
        }
        return string.Join("\n", p.lines);
    }

    void Play(JsonNode plan, JsonNode test, Func<Dictionary<string, Func<object[], object>>, Script> start)
    {
        var asked = new Queue<object>();
        var game = new Dictionary<string, Func<object[], object>>();
        foreach (var one in test["game"].AsObject())
        {
            string name = one.Key;
            JsonArray answers = one.Value.AsArray();
            int count = 0,
                id = plan["later"][name] == null ? -1 : (int)plan["later"][name];
            game[name] = a =>
            {
                if (id >= 0)
                {
                    asked.Enqueue(a[id]);
                    a = (object[])a.Clone();
                    a[id] = null;
                }
                var event_ = new object[a.Length + 1];
                event_[0] = name;
                a.CopyTo(event_, 1);
                Write("game", event_);
                JsonNode r = answers.Count == 0 ? null : answers[Math.Min(count++, answers.Count - 1)];
                if (r is JsonObject o && o["error"] != null)
                    throw new Exception((string)o["error"]);
                return Plain(r);
            };
        }
        Script script = null,
            made = null;
        long before = 0,
            stopped = 0;
        double clock = (double)plan["clock"];
        void Try(Func<object> act)
        {
            try
            {
                object r = act();
                Write("gives", r);
            }
            catch (ScriptException e)
            {
                Write("throws", e.Name, e.Message);
                Where(e.Place);
            }
            catch (WasmTrap e)
            {
                Write("breaks", e.Kind.ToString(), e.Message);
                Where(script?.Place);
                // Nobody counted the steps of the call that ended here, nor those of the question for its place.
                stopped = 2 * (made?.MaxSteps ?? 0);
            }
            catch (InvalidOperationException e)
            {
                Write("breaks", "Stopped", e.Message);
            }
            long took = (script?.Steps ?? 0) - before;
            if (took != 0)
                Write("steps", (double)took);
            before += took;
            // And something for C#, also where no script runs.
            Spend(took + stopped + 1000);
            stopped = 0;
        }
        Spend(100000);
        Write("test", (string)test["name"]);
        Try(() =>
        {
            Script one = made = start(game);
            one.Log = (level, line) => Write("log", level, line);
            one.Unhandled = e =>
            {
                Write("unhandled", e.Name, e.Message);
                Where(e.Place);
            };
            one.Clock = () => clock + one.Time;
            one.Seed = (int?)plan["seed"];
            one.Start();
            script = one;
            return null;
        });
        foreach (JsonNode step in test["steps"].AsArray())
        {
            Write("step");
            if (script == null)
                break;
            if (step["call"] != null)
            {
                var a = new List<object>();
                foreach (JsonNode one in step["with"].AsArray())
                    a.Add(Plain(one));
                Try(() => script.Call((string)step["call"], a.ToArray()));
            }
            else if (step["wait"] != null) // In steps of a second, as a game does it: what one Advance may take has an end.
                Try(() =>
                {
                    double end = script.Time + (double)step["wait"];
                    while (script.Time < end)
                    {
                        Spend(1000);
                        script.Advance(Math.Min(1000, end - script.Time));
                    }
                    return null;
                });
            else if (asked.Count == 0)
                Write("breaks", "Test", "nobody asked");
            else
                Try(() =>
                {
                    script.Answer(asked.Dequeue(), Plain(step["answer"]));
                    return null;
                });
        }
    }
}
