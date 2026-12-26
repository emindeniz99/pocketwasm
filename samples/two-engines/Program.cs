// One script, one list of C# functions, two engines: the JavaScript engine in C#, and QuickJS as a module on this core. run.sh starts it: key.txt quickjs.wasm shop.js CACHE
// Ends with 1 when the two do not do the same.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using WasmCore;
using WasmCore.Samples;

static class Sample
{
    static double Milliseconds(Action f)
    {
        var w = Stopwatch.StartNew();
        f();
        return w.Elapsed.TotalMilliseconds;
    }

    static string Play(string name, Func<IScripts> start, string script)
    {
        IScripts engine = null;
        var game = new Game();
        string result = null,
            error = null,
            late = null;
        double first = Milliseconds(() =>
            {
                engine = start();
                game.GiveTo(engine);
            }),
            run = Milliseconds(() => result = (string)engine.Run(script));
        try
        {
            engine.Run("log('last words'); nothing.at.all");
        }
        catch (ScriptError e)
        {
            error = e.Message;
        }
        double calls = Milliseconds(() => engine.Run("var n = 0; for (let i = 0; i < 20000; i++) n += random(3); n"));
        double work = Milliseconds(() =>
            engine.Run("(function fib(n) { return n < 2 ? n : fib(n - 1) + fib(n - 2) })(22)")
        );
        double stop = Milliseconds(() =>
        {
            try
            {
                engine.Run("for (;;);");
            }
            catch (ScriptError e)
            {
                late = e.Message;
            }
        });
        string after = engine.Run("gold() + 1") + "";
        Console.WriteLine(
            name
                + ": ready in "
                + first.ToString("F1")
                + " ms, script "
                + run.ToString("F1")
                + " ms, 20,000 calls of C# "
                + calls.ToString("F1")
                + " ms, fib(22) "
                + work.ToString("F1")
                + " ms, an endless loop ended after "
                + stop.ToString("F0")
                + " ms"
        );
        return string.Join("\n", game.Log) + "\n" + result + "\n" + error + "\n" + late + "\n" + after;
    }

    // Without a state it starts QuickJS and gives its state, for the next one.
    static QuickJs QuickJs(Module module, ref byte[] state)
    {
        var scripts = new QuickJs();
        Imports imports = scripts.AddTo(new Imports { MissingFunctionsTrap = true });
        new Wasi().AddTo(imports, module);
        // Fuel: some tenths of a second. It is the same on each device, a time in milliseconds is not.
        var store = new Store(new Limits { Fuel = 200000000, Bytes = 64 << 20 });
        if (state != null)
        {
            scripts.Use(Instance.Continue(state, module, imports, store));
            return scripts;
        }
        var instance = new Instance(module, imports, store);
        instance.Call("_initialize");
        scripts.First(instance);
        state = instance.Save();
        return scripts;
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string script = File.ReadAllText(a[2]);

        // A game has the public key in its code, asks its folder first, and downloads what is not there.
        var loader = new Loader(a[3], Signature.Of(Convert.FromBase64String(File.ReadAllText(a[0]))));
        Module quickjs = loader.Find("quickjs", 1) ?? loader.Keep("quickjs", 1, File.ReadAllBytes(a[1]));
        byte[] state = null;

        string own = Play("JavaScript engine in C#    ", () => new OwnEngine(), script);
        string module = Play("QuickJS on WasmCore        ", () => QuickJs(quickjs, ref state), script);
        string again = Play("QuickJS from a saved state ", () => QuickJs(quickjs, ref state), script);
        Console.WriteLine("\n" + own);
        if (own == module && own == again)
            return 0;
        Console.WriteLine("\nThe engines differ. QuickJS:\n" + module + "\n\nfrom a state:\n" + again);
        return 1;
    }
}
