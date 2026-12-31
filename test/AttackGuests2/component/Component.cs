// KNOWN PLUGIN1 PLUGIN2 PLUGIN3 PLUGIN4: a module of a server in Unity's component, and a new version of it that ends in a trap at its start. Then two versions of the app, with the files that sign.mjs named event-1 and event-2, as docs/new-version.md says. Works in the current folder.
using System;
using System.IO;
using System.Linq;
using PocketWasm;
using UnityEngine;
using UnityEngine.Networking;

static class Component_
{
    const string url = "https://example.com/event.wasm";

    static WasmBehaviour Start(int lowest)
    {
        Scene.Clear();
        UnityWebRequest.Asked = 0;
        var b = new GameObject().AddComponent<WasmBehaviour>();
        b.Imports.Add("game", "none", ":", c => 0);
        b.Source = WasmSource.Url;
        b.Place = url;
        b.SignedName = "event";
        b.LowestVersion = lowest;
        b.StartFunction = "start";
        for (int i = 0; i < 5; i++)
            Scene.Frame();
        return b;
    }

    static string Shown(WasmBehaviour b)
    {
        return b.Instance != null
            ? "version " + b.Instance.Call("version")
            : "nothing runs: " + b.Error?.Split('\n')[0];
    }

    // The app of version 2 has one function more, and its module calls that. api 0: one place and one name for both.
    static string Open(int app, int api, int lowest = 1)
    {
        Scene.Clear();
        UnityWebRequest.Asked = 0;
        var b = new GameObject().AddComponent<WasmBehaviour>();
        b.Imports.Add("game", "none", ":", c => 0);
        if (app == 2)
            b.Imports.Add("game", "gift", ":", c => 0);
        b.Source = WasmSource.Url;
        b.Place = "https://example.com/" + api + "/event.wasm";
        b.SignedName = api == 0 ? "event" : "event-" + api;
        b.LowestVersion = lowest;
        b.StartFunction = "start";
        for (int i = 0; i < 5; i++)
            Scene.Frame();
        return Shown(b) + ", asked " + UnityWebRequest.Asked;
    }

    // An empty phone: the stand-in has one folder.
    static void Phone()
    {
        foreach (string f in Directory.GetFiles("persistent"))
            File.Delete(f);
    }

    static void Release(Tests tests)
    {
        byte[] old = File.ReadAllBytes("event-1.1.wasm"),
            next = File.ReadAllBytes("event-2.1.wasm");
        UnityWebRequest.Server["https://example.com/1/event.wasm"] = old;
        UnityWebRequest.Server["https://example.com/2/event.wasm"] = next;
        Phone();
        tests.Same("the first app gets the first file", Open(1, 1), "version 1, asked 1");
        tests.Same("the player updates the app, and gets the file for it", Open(2, 2), "version 2, asked 1");
        // What the page says for the files of the first app.
        foreach (string f in Directory.GetFiles(Application.persistentDataPath, "wasm-event-1-*"))
            File.Delete(f);
        tests.Same(
            "only the files for the second app are left",
            string.Join(
                " ",
                Directory.GetFiles("persistent").Select(f => Path.GetFileName(f).Substring(0, 12)).Distinct()
            ),
            "wasm-event-2"
        );
        tests.Same("and has it at the next start", Open(2, 2), "version 2, asked 0");
        tests.Same("a store takes the app back: it asks for the first file again", Open(1, 1), "version 1, asked 1");
        Phone();
        tests.Same("a new player with the first app", Open(1, 1), "version 1, asked 1");
        // Somebody puts the file into the other folder.
        Phone();
        UnityWebRequest.Server["https://example.com/1/event.wasm"] = next;
        string said = Open(1, 1);
        tests.Check("the file for the second app in the folder of the first says so", said.Contains("event-2"), said);
        // One place and one name for both.
        Phone();
        UnityWebRequest.Server["https://example.com/0/event.wasm"] = File.ReadAllBytes("event.2.wasm");
        said = Open(1, 0);
        tests.Check(
            "one place for both apps: the first one says what it lacks",
            said.StartsWith("nothing runs") && said.Contains("gift"),
            said
        );
        // The phone has modules that this app refuses, one and then two, and the server has a good one by now.
        foreach (int kept in new[] { 1, 2 })
        {
            Phone();
            for (int v = 2; v < 2 + kept; v++)
            {
                UnityWebRequest.Server["https://example.com/0/event.wasm"] = File.ReadAllBytes("event." + v + ".wasm");
                tests.Same("an app that takes version " + v + " of " + kept, Open(2, 0, v), "version 2, asked 1");
            }
            UnityWebRequest.Server["https://example.com/0/event.wasm"] = File.ReadAllBytes("4.wasm");
            string first = Open(1, 0, 1 + kept),
                second = Open(1, 0, 1 + kept),
                third = Open(1, 0, 1 + kept);
            tests.Note(kept + " kept: " + first + " | " + second + " | " + third);
            tests.Check(
                "modules on the phone that the app refuses do not keep a good one out, " + kept,
                second.StartsWith("version 1") && third == "version 1, asked 0",
                second + " | " + third
            );
        }
        tests.Note(said);
    }

    static int Main(string[] a)
    {
        var tests = new Tests(a[0], "component");
        Directory.CreateDirectory("persistent");
        byte[] file(int version) => File.ReadAllBytes(a[version]);
        UnityWebRequest.Server[url] = file(1);
        tests.Same("version 1 from the server", Shown(Start(1)), "version 1");
        // A version on the server that nobody asks for: the next start takes what the device has.
        UnityWebRequest.Server[url] = file(3);
        tests.Same("version 1 from the device", Shown(Start(1)), "version 1");
        // The team raises the lowest version, by its configuration. The new one ends at its start.
        string first = Shown(Start(3));
        tests.Same("version 3 ends at its start: the one before runs", first, "version 1");
        // The team puts version 1 back on the server and into the configuration.
        UnityWebRequest.Server[url] = file(1);
        WasmBehaviour b = Start(1);
        tests.Check(
            "back to version 1",
            Shown(b) == "version 1",
            "the server was asked " + UnityWebRequest.Asked + " times, " + Shown(b)
        );
        b = Start(1);
        tests.Check("back to version 1 at the start after that", Shown(b) == "version 1", Shown(b));
        // The way out that is there: a file with a higher number.
        UnityWebRequest.Server[url] = file(4);
        tests.Same("version 1 again, signed as version 4", Shown(Start(4)), "version 1");
        Release(tests);
        return tests.Done();
    }
}
