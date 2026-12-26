// The component for Unity with a server that is behind, a CDN that has an old file, a test server and a player who edits files: unity FOLDER KNOWN. Works in the current folder.
using System;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using WasmCore;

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
            string one = key ? "one.1.signed.wasm" : "one.wasm",
                two = key ? "two.2.signed.wasm" : "two.wasm";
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
            foreach (string file in Directory.GetFiles("persistent"))
                File.Delete(file);
            KeptFile.Write("persistent/wasm-plugin.0", 9, 2, File_("evil.wasm"));
            UnityWebRequest.Server[url] = File_(one);
            t.Same("a kept module that the player changed" + how, Start(1, key), "1");

            // A tester had the build for the test server on this phone.
            NewPhone();
            UnityWebRequest.Server["https://test.example.com/plugin.wasm"] = File_(
                key ? "evil.2.signed.wasm" : "evil.wasm"
            );
            Start(1, key, "https://test.example.com/plugin.wasm");
            t.Same("the store's build on a phone that had the one for the test server" + how, Start(1, key), "1");
        }
        NewPhone();
        t.Check("a key without a name takes nothing", Start(1, true, name: "").StartsWith("none"));
        UnityWebRequest.Server[url] = File_("one.wasm");
        t.Check("a key and a file without a signature", Start(1, true).StartsWith("none"));

        string code = File.ReadAllText(Path.Combine(folder, "WasmBehaviour.txt"));
        t.Check(
            "the component goes to no other server",
            code.Contains("redirectLimit"),
            "Unity follows 32 redirects: without a key an open redirect of your server is enough to bring another module"
        );
        return t.Done();
    }
}
