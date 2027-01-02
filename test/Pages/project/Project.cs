// A new project of Unity, on the stand-in: project.py. It begins as WasmSettings.Begin says, gets the ticks that a page or a sample names and no others, and then plays what stands there.
//   project ticks                    in: a line "tiny|a tick|another one" for each project. Out: its defines
//   project play PROJECT NAME...     PROJECT: the folder with Assets and Packages. NAME: what to play, one of Main. Works in the current folder.
// The symbol for each part of the project, such as FIRST_SCRIPT, is there when its C# is.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using PocketWasm;
using PocketWasm.Editor;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

static class Program
{
    static int wrong;
    static string project;

    static int Main(string[] a)
    {
        if (a[0] == "ticks")
        {
            for (string line; (line = Console.ReadLine()) != null; )
                Console.WriteLine(Ticks(line.Split('|')));
            return 0;
        }
        project = Path.GetFullPath(a[1]);
        Directory.CreateDirectory("persistent");
        Directory.CreateDirectory("cache");
        // Unity does it when it compiled: InitializeOnLoadMethod.
        typeof(WasmImporter).GetMethod("TellTicks", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        Scene.Import = Import;
        var all = new Dictionary<string, Action>
        {
            ["package"] = Package,
#if FIRST_SCRIPT
            ["first-script js"] = () => Script("shop.js", Engine("quickjs")),
#if UNITY_EDITOR
            ["first-script ts"] = () => Script("shop.ts", Engine("quickjs")),
#else
            // A build gets the text that the editor made of it.
            ["first-script ts"] = () => { },
#endif
            ["first-script lua"] = () => Script("shop.lua", Engine("lua")),
            ["first-script py"] = () => Script("shop.py", "Assets/python.wasm"),
#endif
#if FIRST_PLUGIN
            ["first-plugin c"] = () => Plugin("coins"),
            ["first-plugin rust"] = () => Plugin("coins-rust"),
#endif
#if ONE_CLASS
            ["one-class"] = OneClass,
#endif
#if SERVER
            ["server"] = Server,
#endif
#if FILES
            ["files"] = Files,
#endif
#if READY
            ["ready"] = Later,
#endif
#if SAMPLES
            ["Orbit"] = () => Sample<PocketWasm.Samples.OrbitSample>("The plugin starts"),
            ["Offer"] = () => Sample<PocketWasm.Samples.OfferSample>("A beginner: a handful of gems for 100 gold"),
            ["Event"] = Event,
            ["Wasi"] = () => Sample<PocketWasm.Samples.WasiSample>("Hello from "),
#endif
#if JAVASCRIPT
            ["JavaScript"] = JavaScript,
#endif
        };
        foreach (string name in a.Skip(2))
        {
            Scene.Clear();
            Debug.Lines.Clear();
            try
            {
                all[name]();
            }
            catch (Exception e)
            {
                Is(name, e.GetType().Name + ": " + e.Message, "no exception");
            }
        }
        return wrong == 0 ? 0 : 1;
    }

    static void Is(string what, string got, string wanted)
    {
        if (got == wanted)
        {
            Console.WriteLine("ok " + what);
            return;
        }
        wrong++;
        Console.WriteLine("WRONG " + what + ": " + got.Replace("\n", " ") + ", and not " + wanted.Replace("\n", " "));
    }

    // ---- the page of settings, as somebody uses it

    static string Ticks(string[] line)
    {
        PlayerSettings.Defines.Clear();
        Directory.CreateDirectory("ProjectSettings");
        File.Delete("ProjectSettings/WebAssembly.txt");
        // Unity calls it when the package is in the project.
        typeof(WasmSettings)
            .GetMethod("Begin", BindingFlags.Static | BindingFlags.NonPublic, null, System.Type.EmptyTypes, null)
            .Invoke(null, null);
        SettingsProvider page = WasmSettings.Page();
        Action look = () =>
        {
            EditorGUILayout.Shown.Clear();
            page.guiHandler("");
        };
        // 0 is Full. "new": what a new project has.
        if (line[0] == "full")
            EditorGUILayout.Choose = 0;
        look();
        look();
        foreach (string tick in line.Skip(1))
        {
            // A part of Full or Tiny shows with Custom only.
            if (!EditorGUILayout.Shown.Exists(x => x.StartsWith("[") && x.Substring(4).StartsWith(tick + " (")))
            {
                EditorGUILayout.Choose = 2;
                look();
                look();
            }
            string there = EditorGUILayout.Shown.Single(x =>
                x.StartsWith("[") && x.Substring(4).StartsWith(tick + " (")
            );
            if (there.StartsWith("[x]"))
                continue;
            EditorGUILayout.Click = tick + " (";
            look();
            EditorGUILayout.Click = null;
            look();
        }
        GUILayout.Press = "Apply: Unity compiles again";
        look();
        GUILayout.Press = null;
        return string.Join(";", PlayerSettings.Defines.TryGetValue("Android", out string[] all) ? all : new string[0]);
    }

    // ---- what is in the project

    static UnityEngine.Object Import(string path)
    {
        var asset = new AssetImportContext(path);
        new WasmImporter().OnImportAsset(asset);
        return asset.mainObject;
    }

    // Unity imports a file once and keeps what came of it. What the importer says is a line in the Console.
    static WasmFile Asset(string path)
    {
        return (WasmFile)Import(Path.Combine(project, path));
    }

    static string Engine(string name)
    {
        return "Packages/com.emindeniz99.pocketwasm/Engines/" + name + ".wasm";
    }

    static void Frames(int n)
    {
        for (int i = 0; i < n; i++)
            Scene.Frame();
    }

    static string Said()
    {
        string all = string.Join("\n", Debug.Lines);
        Debug.Lines.Clear();
        return all;
    }

    // Nobody touched anything yet, and Unity imports each file of the package, and those of the samples when somebody takes them.
    static void Package()
    {
        foreach (
            string file in Directory
                .GetFiles(Path.Combine(project, "Packages"), "*.wasm", SearchOption.AllDirectories)
                .OrderBy(x => x, StringComparer.Ordinal)
        )
        {
            Import(file);
            Is("comes in without a red line, " + Path.GetFileName(file), Said().Replace(project, ""), "");
        }
    }

#if FIRST_SCRIPT
    static void Script(string name, string engine)
    {
        var made = new GameObject();
        made.AddComponent<WasmBehaviour>().Asset = Asset(engine);
        TextAsset script;
#if UNITY_EDITOR
        if (name == "shop.ts")
        {
            UnityEditor.PackageManager.PackageInfo.Path = Path.Combine(project, "Packages/com.emindeniz99.pocketwasm");
            var asset = new AssetImportContext(Path.Combine(project, "Assets", name));
            new WasmTypeScript().OnImportAsset(asset);
            script = (TextAsset)asset.mainObject;
        }
        else
#endif
        script = new TextAsset { name = name, text = File.ReadAllText(Path.Combine(project, "Assets", name + ".txt")) };
        var one = made.AddComponent<ShopScripts>();
        one.Script = script;
        Frames(3);
        Is(
            "the first script, " + name,
            Said(),
            "the shop is open, you have 100 gold\none sword, 70 gold left\nno castle: not enough gold"
        );
        // "a script that never ends takes the engine back to here"
        var scripts = (ScriptHost)
            typeof(ShopScripts).GetField("scripts", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(one);
        for (int i = 0; i < 2; i++)
        {
            string said = "nothing";
            try
            {
                scripts.Run(
                    name == "shop.js" || name == "shop.ts" ? "for (;;);"
                    : name == "shop.lua" ? "while true do end"
                    : "while True: pass"
                );
            }
            catch (ScriptError e)
            {
                said = e.Message;
            }
            Is("a script that never ends, " + name, said.Split(':')[0], "the script was stopped");
            scripts.Run(script.text, script.name);
            Is(
                "and the next one, " + name,
                scripts.Call("buy", "sword", 30) + "",
                "one sword, " + (40 - i * 30) + " gold left"
            );
            Said();
        }
    }
#endif

#if FIRST_PLUGIN
    static void Plugin(string name)
    {
        var made = new GameObject();
        made.AddComponent<WasmBehaviour>().Asset = Asset("Assets/" + name + ".wasm");
        made.AddComponent<Game>();
        Frames(9);
        Is("the first plugin, " + name, Said(), "ouch: 3\ncoins left: -2\na coin came: -1\na coin came: 0");
    }
#endif

#if ONE_CLASS
    // The page gives the class to a plugin. This one is the plugin in C before, which asks for no gold.
    static void OneClass()
    {
        WasmBehaviour plugin = WasmBehaviour.Create(new GameObject(), Asset("Assets/coins.wasm"));
        plugin.Imports.Add("game", "show", "iif:", c => 0);
        new Wallet().AddTo(plugin.Imports);
        Frames(2);
        Is("one class for plugins", Said() + plugin.Call("hit", 2), "-2");
    }
#endif

#if SERVER
    static void Server()
    {
        UnityWebRequest.Server["https://example.com/coins.wasm"] = File.ReadAllBytes(
            Path.Combine(project, "../server/coins.wasm")
        );
        var one = new GameObject().AddComponent<Download>();
        // The Inspector fills in the key before Awake, which this stand-in cannot.
        one.GetComponent<WasmBehaviour>().PublicKey = File.ReadAllText(Path.Combine(project, "key.txt"));
        Frames(9);
        Is("a plugin from a server", Said().Split('\n')[0], "a coin came: 1");
    }
#endif

    static readonly string files = "Packages/com.emindeniz99.pocketwasm/Files/files.wasm";

#if FILES
    static void Files()
    {
        var scores = new GameObject().AddComponent<Scores>();
        scores.Program = Asset("Assets/scores.wasm");
        scores.Wasi = Asset("Packages/com.emindeniz99.pocketwasm/Samples~/Wasi/Resources/wasi.wasm");
        scores.Files = Asset(files);
        Frames(1);
        Is("a program with files", Said().Split('\n').Last(), "it ended with 0 and has scores.txt");
        Scene.Send(scores, "OnDestroy");
    }
#endif

#if READY
    static void Later()
    {
        var ready = new GameObject().AddComponent<Ready>(one =>
        {
            one.Plugin = WasmBehaviour.Create(new GameObject(), Asset("Assets/program.wasm"));
            one.Plugin.Files = Asset(files);
        });
        for (int i = 0; i < 1000 && Debug.Lines.Count == 0; i++)
        {
            System.Threading.Thread.Sleep(1);
            Scene.Frame();
        }
        Is("what a game has before anybody knows what comes", Said().Trim(), "program: start 1");
        Scene.Send(ready.Plugin, "OnDestroy");
    }
#endif

    // What a sample says first, and nothing in it is an error.
    static string Sample<T>(string wanted, int frames = 5)
        where T : Component, new()
    {
        new GameObject().AddComponent<T>();
        Frames(frames);
        string all = Said();
        Is(
            typeof(T).Name,
            all.Contains("Error: ") ? all
                : all.Contains(wanted) ? wanted
                : all,
            wanted
        );
        return all;
    }

#if SAMPLES
    static void Event()
    {
        Sample<PocketWasm.Samples.EventSample>("");
        Is("its windows", Scene.All.OfType<UnityEngine.UI.Text>().Any() + "", "True");
    }
#endif

#if JAVASCRIPT
    // Twice, as it says. The second start goes on from the device when the project has saved starts, and else the Console says which tick that is.
    static void JavaScript()
    {
        for (int i = 0; i < 2; i++)
        {
            Scene.Clear();
            var one = new GameObject().AddComponent<PocketWasm.Samples.JavaScriptSample>();
            // The editor puts it there when somebody adds the component.
            one.Engine = Asset(Engine("quickjs"));
            Frames(3);
            string all = Said();
            Is(
                "the sample JavaScript, start " + (i + 1),
                all.Contains("Error: ") ? all
                    : all.Contains("Ada, level 1 joins you for 60 gold") ? "Ada"
                    : all,
                "Ada"
            );
#if WASM_NO_SAVED_START && UNITY_EDITOR
            Is("it says what is missing", all.Contains("tick \"Saved starts\"") + "", "True");
#endif
#if !WASM_NO_SAVED_START
            Is("its start stays", all.Contains("QuickJS goes on from the device") + "", (i == 1) + "");
#endif
        }
    }
#endif
}
