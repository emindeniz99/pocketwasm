// strip MODULE FILE.ts, or sucrase FILE.ts BUNDLE.js QUICKJS.wasm: how long it takes to make JavaScript of a file inside of PocketWasm, four times. strip.csproj beside it.
// BUNDLE.js has a global function strip(text) that asks sucrase; esbuild made it of three lines.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using PocketWasm;

static class Program
{
    static void Main(string[] a)
    {
        const long steps = 100000000000;
        if (a.Length > 2)
        {
            var scripts = new ScriptHost();
            var engine = new Instance(
                new Module(File.ReadAllBytes(a[2])),
                scripts.AddTo(new Imports()),
                new Store(new Limits { Fuel = steps, Bytes = 1 << 30 })
            );
            engine.Call("_initialize");
            scripts.Start(engine);
            string text = File.ReadAllText(a[0]);
            Time("library", engine, steps, () => scripts.Run(File.ReadAllText(a[1]), "sucrase.js"));
            for (int k = 0; k < 4; k++)
                Time("strip", engine, steps, () => scripts.Call("strip", text));
            return;
        }
        byte[] script = File.ReadAllBytes(a[1]);
        var watch = Stopwatch.StartNew();
        var module = new Module(File.ReadAllBytes(a[0]));
        Console.WriteLine("read and checked: " + watch.ElapsedMilliseconds + " ms");
        for (int k = 0; k < 4; k++)
        {
            var one = new Instance(module, new Imports(), new Store(new Limits { Fuel = steps, Bytes = 1 << 30 }));
            int at = (int)one.Call("room", script.Length);
            one.Memory.Write(at, script);
            Time("strip", one, steps, () => one.Call("strip", at, script.Length));
        }
    }

    static void Time(string what, Instance engine, long steps, Action run)
    {
        var watch = Stopwatch.StartNew();
        run();
        Console.WriteLine(
            what
                + ": "
                + watch.Elapsed.TotalMilliseconds.ToString("0.0")
                + " ms, "
                + ((steps - engine.Store.Fuel) / 1e6).ToString("0.0")
                + " million steps, "
                + (engine.Store.BytesUsed >> 10)
                + " KB"
        );
    }
}
