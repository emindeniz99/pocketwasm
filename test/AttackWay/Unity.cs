// The component for Unity with a server that is behind, a CDN that has an old file, a test server and a player who edits files: unity FOLDER KNOWN. Works in the current folder.
using System;
using System.IO;
using PocketWasm;
using UnityEngine;
using UnityEngine.Networking;

static class Program
{
    static string folder;
    const string url = "https://example.com/plugin.wasm";

    static byte[] File_(string name)
    {
        return File.ReadAllBytes(Path.Combine(folder, name));
    }

    static int phones;

    static void NewPhone()
    {
        foreach (string one in new[] { "persistent", "cache" })
        {
            if (Directory.Exists(one))
                Directory.Move(one, one + phones++);
            Directory.CreateDirectory(one);
        }
    }

    /// <summary>One start of the game: what the module says, or what the Console shows.</summary>
    static string Start(int lowest, bool key, string place = url, string name = "plugin")
    {
        Scene.Clear();
        var b = new GameObject().AddComponent<WasmBehaviour>();
        b.Source = WasmSource.Url;
        b.Place = place;
        b.SignedName = name;
        b.LowestVersion = lowest;
        if (key)
            b.PublicKey = File.ReadAllText(Path.Combine(folder, "key.txt"));
        for (int i = 0; i < 3; i++)
            Scene.Frame();
        return b.Instance != null ? b.Call("who") + "" : "none: " + b.Error;
    }

    static int Main(string[] a)
    {
        folder = Path.GetFullPath(a[0]);
        var t = new Tests(a[1], "unity");
        foreach (bool key in new[] { false, true })
        {
            string how = key ? ", with a key" : ", without a key";
            string end = key ? ".signed.wasm" : ".wasm",
                one = "one.1" + end,
                two = "two.2" + end;
            NewPhone();
            UnityWebRequest.Server[url] = File_(one);
            t.Same("a module of a server" + how, Start(1, key), "1");

            // The new game wants version 2, and the server or a CDN still has version 1. "Until it is there, nothing runs."
            string early = Start(2, key);
            t.Check(
                "the old file under the new number" + how,
                early.StartsWith("none"),
                "module " + early + " runs as version 2"
            );
            UnityWebRequest.Server[url] = File_(two);
            t.Same("the new file comes when the server has it" + how, Start(2, key), "2");

            // The player puts another module into the place of the kept one.
            NewPhone();
            Start(1, key);
            string[] kept = Directory.GetFiles("persistent");
            t.Same("one file is kept" + how, kept.Length, 1);
            KeptFile.Write(kept[0], 9, Loader.Checked, File_("evil.wasm"));
            UnityWebRequest.Server[url] = File_(one);
            // Without a key nobody can tell, and unity/README.md says so.
            t.Same("a kept module that the player changed" + how, Start(1, key), key ? "1" : "666");

            // A tester had the build for the test server on this phone.
            NewPhone();
            UnityWebRequest.Server["https://test.example.com/plugin.wasm"] = File_("evil.2" + end);
            t.Same("the test server" + how, Start(1, key, "https://test.example.com/plugin.wasm"), "666");
            t.Same("the store's build on a phone that had the one for the test server" + how, Start(1, key), "1");
        }
        // What a file without a key says of itself.
        NewPhone();
        UnityWebRequest.Server[url] = File_("one.wasm");
        string silent = Start(1, false);
        t.Check(
            "a file that does not say its version, for version 1",
            silent.StartsWith("none") && silent.Contains("sign.mjs about"),
            silent
        );
        t.Same("and for any version", Start(0, false), "1");
        NewPhone();
        UnityWebRequest.Server[url] = File_("one.1.wasm");
        t.Check("a file with another name", Start(0, false, name: "other").StartsWith("none"));
        t.Same("a file that is not kept has no name to fit", Start(1, false, name: ""), "1");
        NewPhone();
        t.Check("a key without a name takes nothing", Start(1, true, name: "").StartsWith("none"));
        UnityWebRequest.Server[url] = File_("one.wasm");
        t.Check("a key and a file without a signature", Start(1, true).StartsWith("none"));

        t.Same("the component goes to no other server", UnityWebRequest.LastRedirects, 0);
        return t.Done();
    }
}
