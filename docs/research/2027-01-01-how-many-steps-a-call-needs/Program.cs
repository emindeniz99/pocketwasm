// ENGINE.wasm... SCRIPT...: the smallest Limits.Fuel with which each engine starts, and with which it then runs each script of its language once. To one in a hundred. Steps are the same on each device.
// dotnet run -c Release -- quickjs.wasm lua.wasm python.wasm library.js many.lua many.py
using System;
using System.IO;
using System.Linq;
using PocketWasm;

[Guest("game")]
public sealed partial class Game
{
    public int Gold { get; set; } = 1;
}

static class Program
{
    const long Most = 2000000000;

    static long Needs(Func<long, bool> passes)
    {
        long low = 0,
            high = Most;
        if (!passes(high))
            return -1;
        while (high - low > high / 100 + 1)
        {
            long middle = (low + high) / 2;
            if (passes(middle))
                high = middle;
            else
                low = middle;
        }
        return high;
    }

    static bool Ends(Action act)
    {
        try
        {
            act();
            return true;
        }
        catch (Exception e) when (e.ToString().Contains("out of fuel"))
        {
            return false;
        }
    }

    // As the component WebAssembly does it: each call has these steps for itself.
    static ScriptHost Start(Module module, Limits limits)
    {
        var scripts = new ScriptHost().Add(new Game());
        var store = new Store(limits);
        Imports imports = new Stacks(store).AddTo(scripts.AddTo(new Services().AddTo(new Imports())));
        var engine = new Instance(module, imports, store);
        if (engine.Export("_initialize") is Function first)
            first.Call();
        scripts.Start(engine);
        return scripts;
    }

    static Limits Of(long steps) => new Limits { Fuel = steps, Bytes = 256 << 20 };

    static void Main(string[] files)
    {
        foreach (string file in files.Where(x => x.EndsWith(".wasm")))
        {
            var module = new Module(File.ReadAllBytes(file));
            Console.WriteLine(Path.GetFileName(file) + ", its start: " + Needs(x => Ends(() => Start(module, Of(x)))));
            string end = file.Contains("lua") ? ".lua" : file.Contains("python") ? ".py" : ".js";
            foreach (string script in files.Where(x => x.EndsWith(end)))
            {
                string text = File.ReadAllText(script);
                long steps = Needs(x =>
                {
                    Limits limits = Of(Most);
                    ScriptHost scripts = Start(module, limits);
                    limits.Fuel = x;
                    return Ends(() => scripts.Run(text, "script"));
                });
                Console.WriteLine($"  {Path.GetFileName(script)}, {text.Length} letters: {steps}, {steps / text.Length} for each");
            }
        }
    }
}
