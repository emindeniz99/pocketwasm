// KNOWN PLUGIN1 PLUGIN2 PLUGIN3: a module of a server in Unity's component, and a new version of it that ends in a trap at its start. Works in the current folder.
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;
using WasmCore;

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
        tests.Check("version 3 ends at its start", first.StartsWith("nothing runs"), first);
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
        return tests.Done();
    }
}
