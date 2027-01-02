// The rule on the front page of the website, in each of its languages, with the real windows and the real garden of the sample Event demo: what the player sees, and what a press on the button costs and gives.
//   rule files FOLDER                  what the game offers, for who writes: garden.wit, garden.d.ts and the others
//   rule NAME ENGINE.wasm SCRIPT ...   plays scripts, and a plugin where ENGINE is -
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;
using PocketWasm.Samples.Events;
using UnityEngine;
using UnityEngine.UI;

/// <summary>What the game calls in a compiled plugin.</summary>
[GuestExports("event")]
public sealed partial class EventPlugin
{
    public partial void OnEvent();

    public partial void OnWindow(int window, string part);
}

static class Program
{
    // The two numbers that the form on the page changes, and the coins that the player has.
    static readonly (int Under, int Low, int Coins)[] cases =
    {
        (1000, 60, 500),
        (1000, 60, 999),
        (1000, 60, 1000),
        (100, 60, 500),
        (1000, 110, 500),
        (100, 30, 99),
        (1000, 60, 59), // too few for the low price too
    };

    static int Main(string[] args)
    {
        if (args[0] == "files")
        {
            PocketWasm.Generated.GuestFiles.Write(args[1]);
            return 0;
        }
        string first = null;
        int bad = 0;
        for (int i = 0; i < args.Length; i += 3)
        {
            string said;
            try
            {
                said = string.Join(
                    "\n",
                    cases.Select(c => Play(args[i + 1], args[i + 2].Replace("UNDER", c.Under + "-" + c.Low), c.Coins))
                );
            }
            catch (Exception e)
            {
                said = e.ToString();
            }
            first ??= Wanted();
            bool isRight = said == first;
            bad += isRight ? 0 : 1;
            Console.WriteLine(
                isRight ? "ok " + args[i] : "WRONG " + args[i] + "\n" + said + "\n  and it should be\n" + first
            );
        }
        return bad == 0 ? 0 : 1;
    }

    // By the rule itself, and not by what one of the languages did.
    static string Wanted() =>
        string.Join(
            "\n",
            cases.Select(c =>
            {
                int price = c.Coins < c.Under ? c.Low : 120;
                bool buys = c.Coins >= price;
                return "Spring flowers, ×3, 3 tulips for you, Today, "
                    + price
                    + ": "
                    + (buys ? c.Coins - price : c.Coins)
                    + " coins, "
                    + (buys ? 3 : 0)
                    + " tulips";
            })
        );

    static string Play(string engine, string file, int coins)
    {
        Scene.Clear();
        var canvas = new GameObject("Canvas", typeof(RectTransform)).transform;
        var garden = new Garden();
        garden.Enter("new");
        garden.Pay(garden.Coins);
        if (coins > 0)
            garden.Give("coin", coins);
        GameObject[] prefabs = { GardenWindows.Offer() };
        if (engine != "-")
        {
            var script = new EventScript(
                new Module(File.ReadAllBytes(engine)),
                File.ReadAllText(file),
                garden,
                canvas,
                prefabs,
                20,
                text => throw new Exception("prints " + text),
                e => throw e
            );
            script.Ask("onEvent", "{}");
            script.Frame(0.1f);
            string seen = Seen();
            Press("buy");
            script.Frame(0.1f);
            return seen + Has(garden);
        }
        var windows = new PocketWasm.Samples.Windows(canvas) { Pictures = Pictures.Of };
        foreach (GameObject one in prefabs)
            windows.Give(one.name, one);
        // As the component WebAssembly gives a plugin what it asks for.
        var host = new GuestHost();
        Imports imports = Lowered.AddTo(
            new Services().AddTo(garden.AddTo(windows.AddTo(new Imports(), host), host))
        );
        var plugin = new Instance(
            new Module(File.ReadAllBytes(file)),
            imports,
            new Store(new Limits { Fuel = 20000000, Bytes = 64 << 20 })
        );
        if (plugin.Export("_initialize") != null)
            plugin.Call("_initialize");
        // Of Kotlin, which says there what the game can call.
        if (plugin.Export("_start") != null)
            Services.Run(plugin);
        var calls = new EventPlugin(plugin);
        calls.OnEvent();
        string shows = Seen();
        Press("buy");
        // The sample tells only scripts of a press. A game with plugins has these lines in its own class.
        const System.Reflection.BindingFlags inside =
            System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.Public
            | System.Reflection.BindingFlags.NonPublic;
        foreach (
            object one in (System.Collections.IEnumerable)windows.GetType().GetField("told", inside).GetValue(windows)
        )
            calls.OnWindow(
                (int)one.GetType().GetField("Window", inside).GetValue(one),
                (string)one.GetType().GetField("Part", inside).GetValue(one)
            );
        return shows + Has(garden);
    }

    static GameObject Part(string name)
    {
        GameObject window = Scene.Made.Single(o => o.name == "offer(Clone)" && o.activeInHierarchy);
        return Scene.Made.First(o => o.name == name && o.transform.IsIn(window.transform));
    }

    static string Seen() =>
        string.Join(
            ", ",
            new[] { "title", "count", "text", "time", "buy" }.Select(name =>
                Part(name).GetComponentInChildren<Text>(true).text
            )
        );

    static void Press(string name) => Part(name).GetComponent<Button>().onClick.Invoke();

    static string Has(Garden garden) => ": " + garden.Coins + " coins, " + garden.Has[2] + " tulips";
}
