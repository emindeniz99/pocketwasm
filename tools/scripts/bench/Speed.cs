// What a script costs a game: reading the module, starting it, calls with each kind of value. bench.sh starts it: values-jz.wasm values-scriptc.wasm offer.wasm
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using PocketWasm;
using PocketWasm.Scripts;

static class Program
{
    // The best of some rounds, in milliseconds.
    static double Best(Action act, int rounds)
    {
        double best = double.MaxValue;
        for (int i = 0; i < rounds; i++)
        {
            long t = Stopwatch.GetTimestamp();
            act();
            best = Math.Min(best, (Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency);
        }
        return best;
    }

    static Dictionary<string, Func<object[], object>> Game()
    {
        Func<object[], object> echo = a => a[0],
            none = a => null;
        var g = new Dictionary<string, Func<object[], object>>
        {
            ["later"] = none,
            ["nothing"] = none,
            ["playerName"] = a => "Ada",
            ["level"] = a => 9.0,
            ["coins"] = a => 1000.0,
            ["bought"] = a => "[]",
            ["ask"] = none,
        };
        foreach (string n in new[] { "number", "text", "truth", "maybe", "maybeNumber", "bytes", "thing", "list" })
            g[n] = echo;
        foreach (string n in new[] { "pay", "giveItems", "showOffer", "hideOffer" })
            g[n] = none;
        return g;
    }

    static void One(string name, string path, Func<Module, Script> make)
    {
        byte[] file = File.ReadAllBytes(path);
        Module module = null;
        Script s = null;
        Console.WriteLine(
            name
                + ": read and check "
                + Show(Best(() => module = new Module(file), 5))
                + " ms, start "
                + Show(Best(() => s = make(module), 5))
                + " ms"
        );
        if (name.StartsWith("offer"))
        {
            Script last = null;
            Console.WriteLine(
                "  first call of start "
                    + Show(
                        Best(
                            () =>
                            {
                                last = make(module);
                            },
                            1
                        )
                    )
                    + " + "
                    + Show(Best(() => last.Call("start", "{\"minutes\":60,\"discount\":25,\"minimumLevel\":5}"), 1))
                    + " ms, a second of its timer "
                    + Show(
                        Best(
                            () =>
                            {
                                for (int i = 0; i < 100; i++)
                                    last.Advance(1000);
                            },
                            10
                        ) * 10
                    )
                    + " µs"
            );
            return;
        }
        string text = "a text of 20 letters",
            thing = "{\"name\":\"Ada\",\"list\":[1,2,3],\"inner\":{\"on\":true}}";
        foreach (
            var (what, act) in new (string, Action)[]
            {
                ("number", () => s.Call("sendNumber", 1.5)),
                ("text", () => s.Call("sendText", text)),
                ("object", () => s.Call("sendThing", thing)),
                ("no value", () => s.Call("nothingAtAll")),
            }
        )
            Console.WriteLine(
                "  there and back through a function of the game, "
                    + what
                    + ": "
                    + Show(
                        Best(
                            () =>
                            {
                                for (int i = 0; i < 1000; i++)
                                    act();
                            },
                            20
                        )
                    )
                    + " µs"
            );
    }

    static string Show(double x)
    {
        return x.ToString("F2", CultureInfo.InvariantCulture);
    }

    static void Main(string[] a)
    {
        var limits = new Limits { Fuel = 1000000000, Bytes = 128 << 20 };
        One("JZ", a[0], m => new JzScript(m, Game(), limits));
        One("scriptc", a[1], m => new ScriptcScript(m, Game(), limits));
        One("offer with JZ", a[2], m => new JzScript(m, Game(), limits));
    }
}
