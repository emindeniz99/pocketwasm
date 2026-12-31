// A game with a script engine. UNMARKED: without samples/repairs/Repairs.cs. size.sh measures what the marks add.
using System;
using System.IO;
using PocketWasm;
#if !UNMARKED
using LiveGame;
#endif

static class Size
{
    static int Main(string[] a)
    {
        Console.WriteLine("a game has this already");
        var scripts = new ScriptHost();
#if !UNMARKED
        var repairs = new Repairs(Many.List);
        repairs.Failed = (by, name, e) => Console.WriteLine(by);
        scripts.Add(repairs);
#endif
        scripts.Start(new Instance(new Module(File.ReadAllBytes(a[0])), scripts.AddTo(new Imports())));
#if UNMARKED
        scripts.Run(a[1]);
#else
        repairs.Run("r", scripts, a[1]);
#endif
        return (int)(double)scripts.Call(a[2], 1) + Many.All(1, 2);
    }
}
