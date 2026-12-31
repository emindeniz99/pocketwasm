// test FOLDER: what TypeScript.cs makes of the scripts beside this file, printed as test.mjs prints it, and then what QuickJS does with them. FOLDER is tools/typescript.
using System;
using System.IO;
using PocketWasm;

static class Program
{
    static int Main(string[] a)
    {
        string test = Path.Combine(a[0], "test"),
            engines = Path.Combine(a[0], "../../plugins/guests/engines");
        var types = new TypeScript(File.ReadAllBytes(Path.Combine(a[0], "typescript.wasm")));
        string good = types.Strip(File.ReadAllText(Path.Combine(test, "good.ts")), "good.ts");
        Console.Write(good);
        foreach (string line in File.ReadAllLines(Path.Combine(test, "wrong.txt")))
            try
            {
                Console.WriteLine(line + "\nRIGHT " + types.Strip(line.Replace("\\n", "\n"), "a.ts"));
            }
            catch (ScriptError e)
            {
                Console.WriteLine(line + "\n" + e.Message);
            }

        var scripts = new ScriptHost();
        var engine = new Instance(
            new Module(File.ReadAllBytes(Path.Combine(engines, "quickjs.wasm"))),
            scripts.AddTo(new Imports())
        );
        engine.Call("_initialize");
        scripts.Start(engine);
        scripts.Run("globalThis.game = {}");
        scripts.Run(good, "good.ts");
        Console.WriteLine("it runs: " + scripts.Call("buy", "sword", 30, 1, 2) + ", " + scripts.Call("wide", 2, 3));
        scripts.Run(types.Strip(File.ReadAllText(Path.Combine(test, "late.ts")), "late.ts"), "late.ts");
        try
        {
            scripts.Call("hit", "Ada");
        }
        catch (ScriptError e)
        {
            Console.WriteLine(e.Message);
        }
        // A script that nests deeper than the module can follow is an error as others.
        try
        {
            types.Strip("let a = " + new string('[', 100000) + new string(']', 100000), "deep.ts");
        }
        catch (ScriptError e)
        {
            Console.WriteLine(e.Message.Substring(0, 44));
        }
        foreach (string name in new[] { "a.ts", "a.TS.txt", "a.d.ts", "game.d.ts.txt", "a.js", "a.ts.js" })
            Console.WriteLine(name + " " + TypeScript.Is(name));
        return 0;
    }
}
