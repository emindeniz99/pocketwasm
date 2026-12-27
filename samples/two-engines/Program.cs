// One script, one game, two engines: the JavaScript engine in C#, and QuickJS as a module on this core. run.sh starts it: key.txt quickjs.wasm shop.js CACHE
// Ends with 1 when the two do not do the same.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using WasmCore;

static class Sample
{
    static double Milliseconds(Action f)
    {
        var w = Stopwatch.StartNew();
        f();
        return w.Elapsed.TotalMilliseconds;
    }

    static string Play(string name, Func<Game, Func<string, object>> start, string script)
    {
        Func<string, object> run = null;
        var game = new Game();
        string result = null,
            error = null,
            late = null;
        double first = Milliseconds(() => run = start(game)),
            all = Milliseconds(() => result = (string)run(script));
        try
        {
            run("game.log('last words'); nothing.at.all");
        }
        catch (ScriptError e)
        {
            error = e.Message;
        }
        double calls = Milliseconds(() => run("var n = 0; for (let i = 0; i < 20000; i++) n += game.random(3); n"));
        double work = Milliseconds(() => run("(function fib(n) { return n < 2 ? n : fib(n - 1) + fib(n - 2) })(22)"));
        double stop = Milliseconds(() =>
        {
            try
            {
                run("for (;;);");
            }
            catch (ScriptError e)
            {
                late = e.Message.Split(':')[0];
            }
        });
        string after = run("game.gold + 1") + "";
        Console.WriteLine(
            name
                + ": ready in "
                + first.ToString("F1")
                + " ms, script "
                + all.ToString("F1")
                + " ms, 20,000 calls of C# "
                + calls.ToString("F1")
                + " ms, fib(22) "
                + work.ToString("F1")
                + " ms, an endless loop ended after "
                + stop.ToString("F0")
                + " ms"
        );
        return string.Join("\n", game.Said) + "\n" + result + "\n" + error + "\n" + late + "\n" + after;
    }

    // Without a state it starts QuickJS and gives its state, for the next one.
    static Func<string, object> QuickJs(Game game, Module module, ref byte[] state)
    {
        ScriptHost scripts = new ScriptHost().Give(game);
        Imports imports = scripts.AddTo(new Imports());
        new Wasi().AddTo(imports, module);
        // Fuel: some tenths of a second. It is the same on each device, a time in milliseconds is not.
        var store = new Store(new Limits { Fuel = 200000000, Bytes = 64 << 20 });
        if (state != null)
        {
            scripts.Use(Instance.Continue(state, module, imports, store));
            // Where a script that never ends takes the engine back to.
            scripts.Remember();
            return code => scripts.Run(code);
        }
        var instance = new Instance(module, imports, store);
        instance.Call("_initialize");
        scripts.First(instance);
        state = instance.Save();
        scripts.Remember();
        return code => scripts.Run(code);
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string script = File.ReadAllText(a[2]);

        // A game has the public key in its code, asks its folder first, and downloads what is not there.
        var loader = new Loader(a[3], Signature.Of(Convert.FromBase64String(File.ReadAllText(a[0]))));
        Module quickjs = loader.Find("quickjs", 1) ?? loader.Keep("quickjs", 1, File.ReadAllBytes(a[1]));
        byte[] state = null;

        string own = Play("JavaScript engine in C#    ", game => new OwnEngine(game).Run, script);
        string module = Play("QuickJS on WasmCore        ", game => QuickJs(game, quickjs, ref state), script);
        string again = Play("QuickJS from a saved state ", game => QuickJs(game, quickjs, ref state), script);
        Console.WriteLine("\n" + own);
        if (own == module && own == again)
            return 0;
        Console.WriteLine("\nThe engines differ. QuickJS:\n" + module + "\n\nfrom a state:\n" + again);
        return 1;
    }
}
