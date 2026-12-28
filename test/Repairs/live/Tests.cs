// fixes FOLDER: the lines of docs/repairs.md with the kit for a live game, on the stand-in for Unity. FOLDER has what publish.mjs made: live1, live2 and so on, each as the server has it at a time.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using LiveGame;
using UnityEngine;
using UnityEngine.Networking;
using WasmCore;

static class Tests
{
    const string Address = "https://example.com/1/",
        Home = "https://example.com/failed";
    static int good,
        bad;
    static string top;
    static readonly Shop shop = new Shop();
    static readonly Item sword = new Item { Name = "sword", Worth = 30 };

    static void Is(string what, object got, object wanted)
    {
        if (Equals(got + "", wanted + ""))
        {
            good++;
            return;
        }
        bad++;
        Console.WriteLine("WRONG " + what + "\n  got    " + got + "\n  wanted " + wanted);
    }

    static void Serve(int state)
    {
        UnityWebRequest.Server.Clear();
        UnityWebRequest.Server[Home] = new byte[0];
        foreach (string f in Directory.GetFiles(Path.Combine(top, "live" + state)))
            UnityWebRequest.Server[Address + Path.GetFileName(f)] = File.ReadAllBytes(f);
    }

    static LivePlugins live;

    static void Begin()
    {
        Scene.Clear();
        typeof(WasmBehaviour).GetField("marks", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, "");
        // A new process has no value in its static fields.
        typeof(MarkedMethods).GetField("ShopPrice", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, null);
        live = new GameObject().AddComponent<LivePlugins>();
        live.Address = Address;
        live.Reports = Home;
        Fixes fixes = new GameObject().AddComponent<Fixes>();
        fixes.Live = live;
        fixes.QuickJs = ScriptableObject.CreateInstance<WasmFile>();
        typeof(WasmFile)
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .First(f => f.FieldType == typeof(byte[]))
            .SetValue(fixes.QuickJs, File.ReadAllBytes(Path.Combine(top, "quickjs.wasm")));
        Frames();
    }

    static void Frames()
    {
        for (int i = 0; i < 9; i++)
            Scene.Frame();
    }

    static string Sent()
    {
        string all = string.Join(" | ", UnityWebRequest.Sent);
        UnityWebRequest.Sent.Clear();
        return all;
    }

    static int Main(string[] a)
    {
        if (a[0] == "files")
        {
            WasmCore.Generated.GuestFiles.Write(a[1]);
            return 0;
        }
        top = a[0];
#if PLUGIN
        // The same with the plugin in Rust of the page, and its Prepare.
        Serve(5);
        Begin();
        Begin();
        Is("a plugin repairs it", shop.Price(sword, 5), 1);
        Is("and leaves what was right", shop.Price(sword, 1), 20);
        Is("no report", Sent(), "");
        Serve(3);
        live.Look();
        Frames();
        Is("off", shop.Price(sword, 5), -20);
        Console.WriteLine("a plugin with the kit: " + good + " right, " + bad + " wrong");
        return bad == 0 ? 0 : 1;
#else
        Is("the code of the app", shop.Price(sword, 5), -20);
        Serve(1);
        Begin();
        Begin();
        Is("version 1 repairs it", shop.Price(sword, 5), 1);
        Is("and leaves what was right", shop.Price(sword, 1), 20);
        Is("no report", Sent(), "");
        Serve(2);
        Begin();
        Begin();
        Is("version 2 has a mistake: the code of the app", shop.Price(sword, 5), -20);
        string report = Sent();
        Is(
            "the team reads the line",
            report.Substring(0, Math.Max(0, report.LastIndexOf("    at "))),
            "{\"name\":\"fixes\",\"report\":\"error: Script\\nline: <anonymous> (fixes:1:39)\\n    at <anonymous> (fixes:1:39)\\n    at apply (native)\\n    at <anonymous> (repairs:2:103)\\n"
        );
        Frames();
        Is("and version 1 is back, in the same start", shop.Price(sword, 5), 1);
        Serve(3);
        live.Look();
        Frames();
        Is("off, while somebody plays", shop.Price(sword, 5), -20);
        Serve(4);
        Begin();
        Begin();
        Is("something else in its place", shop.Price(sword, 5), 1);
        Is("is a fault of that version", Sent().Contains("\"version\":3"), true);
        Console.WriteLine("repairs with the kit: " + good + " right, " + bad + " wrong");
        return bad == 0 ? 0 : 1;
#endif
    }
}
