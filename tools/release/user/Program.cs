using System;
using System.IO;
using PocketWasm;

// What release.sh runs with nothing but the package: a script in QuickJS calls a class of the program.
var scripts = new ScriptHost().Add(new Game());
var engine = new Instance(
    new Module(File.ReadAllBytes(args[0])),
    scripts.AddTo(new Imports()),
    new Store(new Limits { Fuel = 50_000_000, Bytes = 32 << 20 })
);
engine.Call("_initialize");
scripts.Start(engine);
scripts.Run("function f(x) { return game.add(x, 2) }", "script.js");
Console.WriteLine(scripts.Call("f", 40) + " " + Module.Parts.Split(' ')[0]);

[Guest("game")]
public partial class Game
{
    public int Add(int a, int b)
    {
        return a + b;
    }
}
