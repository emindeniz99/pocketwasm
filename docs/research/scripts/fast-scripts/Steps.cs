// Steps ENGINE.wasm GAMES: thousands of steps of each game, interpreted and as C#.
using System;
using System.Collections.Generic;
using System.IO;
using PocketWasm;

[Guest("game")]
public sealed partial class Game
{
    public double Add(double a, double b)
    {
        return a + b;
    }
}

static class P
{
    static void Main(string[] a)
    {
        foreach (bool fast in new[] { false, true })
        {
            var m = new Module(File.ReadAllBytes(a[0]));
            var h = new ScriptHost().Give(new Game());
            var s = new Store(new Limits { Fuel = long.MaxValue / 4 });
            var i = new Instance(m, new Wasi().AddTo(fast ? h.AddTo(new Imports()) : Plain(h), m), s);
            if (i.Export("_initialize") != null)
                i.Call("_initialize");
            h.First(i);
            long at = 0;
            var r = new List<string>();
            h.Printed += l =>
            {
                long now = s.Fuel;
                if (l != "go")
                    r.Add(l.Split(' ')[0] + " " + (at - now) / 1000);
                at = now;
            };
            h.Run(File.ReadAllText(a[1]));
            Console.WriteLine(
                (fast ? "as C#       " : "interpreted ")
                    + (m.Native != null)
                    + " "
                    + string.Join(" ", new HashSet<string>(r))
            );
        }
    }

    static Imports Plain(ScriptHost h)
    {
        var i = new Imports();
        h.AddTo(i);
        i.Looks = null;
        return i;
    }
}
