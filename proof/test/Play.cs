// The code of the models as a program, for disk.py: play|bag|keep|newest|hold|walk|share|race FOLDER ... It says each thing as soon as it is true, for it may end at any call.
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using EventSample;
using UnityEngine;
using PocketWasm;
using PocketWasm.Scripts;
using Module = PocketWasm.Module;

static class Play
{
    const BindingFlags all = BindingFlags.Instance | BindingFlags.NonPublic;

    static T Of<T>(DemoGame game, string name)
    {
        return (T)typeof(DemoGame).GetField(name, all).GetValue(game);
    }

    static void Say(string what)
    {
        Console.WriteLine(what);
        Console.Out.Flush();
    }

    // DemoGame with the event "race", which gives a reward for each name. shop/hat: the event "shop" takes its place first.
    static void Game(string folder, string module, string[] rewards)
    {
        Application.persistentDataPath = folder;
        var file = new WasmFile();
        typeof(WasmFile).GetField("bytes", all).SetValue(file, File.ReadAllBytes(module));
        var game = new DemoGame { module = file, anyTime = true };
        string text =
            "\"version\":1,\"functions\":[\""
            + string.Join("\",\"", new EventHost("a", game).Functions.Keys)
            + "\",\"giveItems\"],\"optional\":[\"giveItems\"]}";
        game.about = new TextAsset { text = "{\"name\":\"race\"," + text };
        typeof(DemoGame).GetMethod("Start", all).Invoke(game, null);
        string runs = "race";
        foreach (string one in rewards)
        {
            int slash = one.IndexOf('/');
            string wants = slash < 0 ? "race" : one.Substring(0, slash);
            // One that did not begin is tried again, as a game does that asks its server for the event.
            if (Of<EventHost>(game, "host") == null || wants != runs)
                game.Begin(
                    new Module(file.Bytes),
                    JsonUtility.FromJson<About>("{\"name\":\"" + (runs = wants) + "\"," + text)
                );
            if (Of<EventHost>(game, "host") == null)
                Say("no event: " + Of<string>(game, "wrong"));
            else
                Say(one + " " + Of<JzScript>(game, "script").Call("reward", one.Substring(slash + 1)));
        }
    }

    static void Bag(string folder)
    {
        Application.persistentDataPath = folder;
        var game = new DemoGame();
        string text = game.Load("demo.player");
        if (text == null)
            return;
        var owned = game.Read<Owned>(text);
        Say("coins " + owned.coins);
        Say("things " + owned.bag.Length);
        foreach (string one in owned.given)
            Say("has " + one.Replace("race/", "").Replace("reward/", ""));
    }

    // A module that says nothing but its version.
    static readonly byte[] Empty = { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0 };

    static int seen;

    static Loader Files(string folder)
    {
        return new Loader(folder, (name, version, file) =>
        {
            seen = version;
            return true;
        });
    }

    // Two threads answer the same question at the same moment, so many times. Gives how often both heard that they were the first.
    static int Race(int times)
    {
        // (import "" "ask" (func (result i32))) (export "ask")
        byte[] file =
        {
            0, 0x61, 0x73, 0x6D, 1, 0, 0, 0, 1, 5, 1, 0x60, 0, 1, 0x7F, 2, 8, 1, 0, 3, 0x61, 0x73, 0x6B, 0, 0, 3, 2, 1, 0, 7, 6, 1, 2, 0x67, 0x6F, 0, 1, 10, 6, 1, 4, 0, 0x10, 0, 0x0B,
        };
        Pending asked = null;
        var instance = new Instance(new Module(file), new Imports().Add("", "ask", ":i", c =>
        {
            asked = c.Later();
            return 0;
        }));
        int both = 0,
            first = 0;
        using (var start = new Barrier(3))
        using (var end = new Barrier(3))
        {
            for (int t = 0; t < 2; t++)
            {
                long answer = t + 1;
                new Thread(() =>
                {
                    for (int i = 0; i < times; i++)
                    {
                        start.SignalAndWait();
                        try
                        {
                            asked.Done(answer);
                            Interlocked.Increment(ref first);
                        }
                        catch (InvalidOperationException) { }
                        end.SignalAndWait();
                    }
                }) { IsBackground = true }.Start();
            }
            for (int i = 0; i < times; i++)
            {
                Execution call = instance.Begin("go");
                call.Run(1000);
                first = 0;
                start.SignalAndWait();
                end.SignalAndWait();
                if (first != 1)
                    both++;
                call.Run(1000);
            }
        }
        return both;
    }

    static int Main(string[] a)
    {
        switch (a[0])
        {
            case "play":
                Game(a[1], a[2], a[3].Split(','));
                return 0;
            case "bag":
                Bag(a[1]);
                return 0;
            case "keep":
                Files(a[1]).Keep("shop", int.Parse(a[2]), Empty);
                Say("kept " + a[2]);
                return 0;
            case "newest":
                Say(Files(a[1]).Find("shop") == null ? "none" : "newest " + seen);
                return 0;
            case "hold":
                Application.persistentDataPath = a[1];
                try
                {
                    new DemoGame().Load("x");
                    Say("has it");
                }
                catch (IOException)
                {
                    Say("is kept out");
                }
                Thread.Sleep(int.Parse(a[2]));
                return 0;
            case "walk":
                return Walk.All(a[1], int.Parse(a[2]), int.Parse(a[3]));
            case "share":
                return Share.All(a[1], int.Parse(a[2]), int.Parse(a[3]));
            case "race":
                int both = Race(int.Parse(a[1]));
                Say("race: both were first " + both + " times of " + a[1]);
                return both == 0 ? 0 : 1;
        }
        return 2;
    }
}
