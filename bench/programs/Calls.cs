// calls ENGINE.wasm COUNT ROUNDS [NAME]: what a call between a script and C# costs: nanoseconds as the best of so many rounds, and steps, less an empty loop. calls.sh starts it.
// calls ENGINE.wasm games GAMES: milliseconds of each of the nine small games in the script GAMES, the best of three.
// With WASM_PROFILE: calls ENGINE.wasm GAMES OUT, for plugins/guests/profile.sh: in which functions of the engine the steps ran, half of them in the script GAMES and half in the calls.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using WasmCore;

[Guest]
public partial struct Spot
{
    public double X;
    public double Y;
    public string Name;
}

[Guest]
public sealed partial class Unit
{
    public int Hp { get; set; }
}

[Guest("game")]
public sealed partial class Game
{
    readonly Spot[] spots = new Spot[4];

    public Unit Ada { get; } = new Unit();

    public Game()
    {
        for (int i = 0; i < spots.Length; i++)
            spots[i].Name = "tree";
    }

    public void Nothing() { }

    public double Add(double a, double b)
    {
        return a + b;
    }

    public int Heal(Unit who, int points)
    {
        return who.Hp += points;
    }

    public string Say(string text)
    {
        return text;
    }

    public double Move(Spot to)
    {
        return to.X;
    }

    public Spot[] Spots()
    {
        return spots;
    }
}

static class Calls
{
    // The name, and the line that a script runs in a loop. "called" is the other way: C# calls a function of the script.
    static readonly string[] lines =
    {
        "empty",
        "nothing|game.nothing()",
        "number|x = game.add(i, 2)",
        "object|x = game.heal(ada, 1)",
        "text|x = game.say('hello world')",
        "record|x = game.move({ x: i, y: 2, name: 'tree' })",
        "records|x = game.spots()",
        "read|x = ada.hp",
        "write|ada.hp = i",
        "called",
    };

    static bool isLua;
    static ScriptHost scripts;
    static Instance instance;

    static void Prepare(string body)
    {
        scripts.Run(
            isLua
                ? "function called(a, b) return a end local ada = game.ada function f(n) local x for i = 1, n do "
                    + body.Replace("{ x: i, y: 2, name: 'tree' }", "{ x = i, y = 2, name = 'tree' }")
                    + " end end"
                : "globalThis.called = (a, b) => a; globalThis.f = function (n) { const ada = game.ada; let x; for (let i = 0; i < n; i++) { "
                    + body
                    + " } }; 1"
        );
    }

    static void Run(string name, int count)
    {
        if (name == "called")
            for (int i = 0; i < count; i++)
                scripts.Call("called", 1.5, 2.5);
        else
            scripts.Call("f", count);
    }

    static void Main(string[] a)
    {
        var module = new Module(File.ReadAllBytes(a[0]));
#if WASM_BROWSER
        if (!Browser.Use(module, out string why))
            Console.WriteLine("interpreted: " + why);
#endif
#if WASM_COMPILED && !WASM_FAST_JAVASCRIPT
        // calls.sh makes these classes.
        if (!Fastquickjs.Attach(module) && !Fastlua.Attach(module))
            Console.WriteLine("as C#: this is another file");
#endif
        isLua = Path.GetFileName(a[0]).StartsWith("lua");
        scripts = new ScriptHost().Give(new Game());
        instance = new Instance(
            module,
            new Wasi().AddTo(scripts.AddTo(new Imports()), module),
            new Store(new Limits { Fuel = long.MaxValue / 4 })
        );
        if (instance.Export("_initialize") != null)
            instance.Call("_initialize");
        scripts.First(instance);
#if WASM_PROFILE
        scripts.Printed += line => { };
        Dictionary<int, double> start = Profile();
        scripts.Run(File.ReadAllText(a[1]));
        Dictionary<int, double> games = Profile();
        foreach (string line in lines)
        {
            Prepare(line.Contains("|") ? line.Split('|')[1] : "");
            Run(line.Split('|')[0], 100000);
        }
        Dictionary<int, double> all = Profile();
        var parts = new Dictionary<int, double>();
        Part(parts, start, games);
        Part(parts, games, all);
        var order = new List<int>(parts.Keys);
        order.Sort((x, y) => parts[x] != parts[y] ? parts[y].CompareTo(parts[x]) : x - y);
        var r = new StringBuilder(instance.Profile().Split('\n')[0]).Append('\n');
        foreach (int f in order)
            if (parts[f] >= 1)
                r.Append(f).Append(' ').Append((long)parts[f]).Append('\n');
        File.WriteAllText(a[2], r.ToString());
    }

    static Dictionary<int, double> Profile()
    {
        var r = new Dictionary<int, double>();
        string[] lines = instance.Profile().Split('\n');
        // The first one says of which module the numbers are.
        foreach (string line in lines.Skip(1))
            if (line != "")
                r[int.Parse(line.Split(' ')[0])] = double.Parse(line.Split(' ')[1]);
        return r;
    }

    // What ran between two times, in millionths of it.
    static void Part(Dictionary<int, double> to, Dictionary<int, double> from, Dictionary<int, double> until)
    {
        double all = 0;
        foreach (var one in until)
            all += one.Value - (from.TryGetValue(one.Key, out double old) ? old : 0);
        foreach (var one in until)
            to[one.Key] =
                (to.TryGetValue(one.Key, out double had) ? had : 0)
                + (one.Value - (from.TryGetValue(one.Key, out double old) ? old : 0)) * 1e6 / all;
#else
        if (a[1] == "games")
        {
            Games(File.ReadAllText(a[2]));
            return;
        }
        int count = int.Parse(a[1]),
            rounds = int.Parse(a[2]);
        double empty = 0,
            emptySteps = 0;
#if UNITY_WEBGL
        // A browser compiles what is busy once more, and better, while it runs.
        foreach (string line in lines)
        {
            Prepare(line.Contains("|") ? line.Split('|')[1] : "");
            for (int i = 0; i < rounds; i++)
                Run(line.Split('|')[0], count);
        }
#endif
        foreach (string line in lines)
        {
            string name = line.Split('|')[0];
            if (a.Length > 3 && a[3] != name)
                continue;
            Prepare(line.Contains("|") ? line.Split('|')[1] : "");
            Run(name, 10);
            double best = double.MaxValue,
                steps = 0;
            for (int i = 0; i < rounds; i++)
            {
                long at = Stopwatch.GetTimestamp();
                Run(name, count);
                best = Math.Min(best, (Stopwatch.GetTimestamp() - at) * 1e9 / Stopwatch.Frequency / count);
                steps = (instance.Store.MostSteps - instance.Store.Fuel) / (double)(name == "called" ? 1 : count);
            }
            if (name == "empty")
            {
                empty = best;
                emptySteps = steps;
            }
            else if (name == "called")
                empty = emptySteps = 0;
            Console.WriteLine(name + " " + (best - empty).ToString("0") + " ns " + (steps - emptySteps).ToString("0") + " steps");
        }
#endif
    }

#if !WASM_PROFILE
    // The script prints "go", and then the name of the game with its result.
    static void Games(string script)
    {
        var best = new Dictionary<string, double>();
        long at = 0;
        scripts.Printed += line =>
        {
            double took = (Stopwatch.GetTimestamp() - at) * 1e3 / Stopwatch.Frequency;
            if (line != "go")
                best[line] = best.TryGetValue(line, out double had) ? Math.Min(had, took) : took;
            at = Stopwatch.GetTimestamp();
        };
        scripts.Run(script);
#if UNITY_WEBGL
        for (int i = 0; i < 2; i++)
            scripts.Run(isLua ? "do " + script + " end" : "{ " + script + " }");
#endif
        foreach (KeyValuePair<string, double> one in best)
            Console.WriteLine(one.Key.Split(' ')[0] + " " + one.Value.ToString("0.000") + " ms " + one.Key);
    }
#endif
}
