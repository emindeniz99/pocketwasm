// The package for Unity on the stand-in of unity/Check: unity KNOWN PACKAGE UNITYMODULES MODULES. Works in the current folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;
using PocketWasm.Editor;
using PocketWasm.Samples;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Networking;

static class UnityPart
{
    static Tests t;
    static string game,
        ours;
    const string url = "https://example.com/plugin.wasm";

    static string Lines()
    {
        string all = string.Join(" | ", Debug.Lines);
        Debug.Lines.Clear();
        return all;
    }

    static void Frames(int n)
    {
        for (int i = 0; i < n; i++)
            Scene.Frame();
    }

    static WasmFile Asset(string path)
    {
        File.Copy(path, Path.Combine("Assets", Path.GetFileName(path)), true);
        var context = new AssetImportContext("Assets/" + Path.GetFileName(path));
        new WasmImporter().OnImportAsset(context);
        return (WasmFile)context.mainObject;
    }

    static void Add(WasmBehaviour b)
    {
        b.Imports.Add("game", "add", "ii:i", c => c.Int(0) + c.Int(1));
    }

    static WasmBehaviour Make(WasmFile file, string frame = "", string start = "")
    {
        WasmBehaviour b = WasmBehaviour.Create(new GameObject(), file);
        b.FrameFunction = frame;
        b.StartFunction = start;
        Add(b);
        return b;
    }

    static WasmBehaviour Signed(int lowest = 0)
    {
        var b = new GameObject().AddComponent<WasmBehaviour>();
        Add(b);
        b.Source = WasmSource.Url;
        b.Place = url;
        b.PublicKey = File.ReadAllText(Path.Combine(game, "key.txt"));
        b.SignedName = "plugin";
        b.LowestVersion = lowest;
        b.FrameFunction = "frame";
        return b;
    }

    static void Empty(bool folder)
    {
        Scene.Clear();
        UnityWebRequest.Asked = 0;
        foreach (string one in new[] { "Assets", "persistent" })
        {
            if (Directory.Exists(one))
                Directory.Move(one, one + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(one);
        }
        if (folder)
            Directory.CreateDirectory(Path.Combine("persistent", "wasm"));
    }

    static int Main(string[] a)
    {
        t = new Tests(a[0], "unity");
        game = a[2];
        ours = a[3];
        Empty(false);
        typeof(WasmImporter)
            .GetMethod("TellTicks", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
            .Invoke(null, null);
        Kept();
        Gone();
        Many();
        Prints();
        None();
        Saves(a[1]);
        Left(a[1]);
        Settings();
        Paused();
        Wide();
        Twice(a[1]);
        Noisy();
#if SAVED_START
        Starts();
#endif
        return t.Done();
    }

    static void Kept()
    {
        UnityWebRequest.Server[url] = File.ReadAllBytes(Path.Combine(game, "signed.wasm"));
        Signed();
        Frames(3);
        Scene.Clear();
        WasmBehaviour b = Signed();
        Frames(3);
        t.Same(
            "a signed module of a server stays on the device",
            "asked "
                + UnityWebRequest.Asked
                + " times, "
                + Directory.GetFiles("persistent", "*", SearchOption.AllDirectories).Length
                + " files",
            "asked 1 times, 1 files"
        );
        t.Check("and runs", b.Instance != null && Lines() == "", b.Error);

        // The folder is there: made by the game, or by a repaired component.
        Empty(true);
        Signed();
        Frames(3);
        b = Signed();
        Frames(3);
        t.Same("with a folder it stays", UnityWebRequest.Asked, 1);
        // No server any more: the kept one.
        UnityWebRequest.Server.Clear();
        b = Signed();
        Frames(3);
        t.Check("without a network", b.Instance != null, b.Error);
        // A newer one is wanted, and the download is broken: nothing is lost.
        foreach (
            byte[] file in new[]
            {
                null,
                new byte[0],
                File.ReadAllBytes(Path.Combine(game, "text.wasm")),
                File.ReadAllBytes(Path.Combine(game, "signed.wasm")).Take(200).ToArray(),
            }
        )
        {
            UnityWebRequest.Server[url] = file;
            b = Signed(6);
            Frames(3);
            t.Check(
                "a broken download is an error of the component",
                b.Instance == null
                    && b.Error != null
                    && b.Error.StartsWith("WebAssembly: plugin.wasm: could not load it"),
                b.Error
            );
            b = Signed();
            Frames(3);
            t.Check("and the one before is there", b.Instance != null, b.Error);
        }
        // The name of the kept file has a number of the server in it.
        string keptFile = Directory.GetFiles("persistent", "wasm-plugin-*.0").Single();
        // Another program has the kept file open. The server has it too.
        UnityWebRequest.Server[url] = File.ReadAllBytes(Path.Combine(game, "signed.wasm"));
        using (new FileStream(keptFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            b = Signed();
            Frames(3);
        }
        t.Check("a kept file that cannot be read is downloaded", b.Instance != null, b.Error);
        // A place where nobody may write: the module is good and came whole.
        Empty(true);
        foreach (int place in new[] { 0, 1 })
            Directory.CreateDirectory(Path.ChangeExtension(keptFile, "." + place));
        b = Signed();
        Frames(3);
        t.Same(
            "nothing could be kept",
            Directory.GetFiles("persistent", Path.GetFileNameWithoutExtension(keptFile) + ".*").Length,
            0
        );
        t.Check("a module that cannot be kept runs", b.Instance != null, b.Error);
    }

    static void Gone()
    {
        Empty(true);
        WasmBehaviour b = Signed();
        bool started = false;
        b.Started += x => started = true;
        Frames(1);
        UnityEngine.Object.Destroy(b);
        string end = Tests.End(() => Frames(3));
        t.Same("gone while it loads", end + started + Lines(), "False");
        // The object goes in the middle of a call of the module.
        b = Make(Asset(Path.Combine(game, "test.wasm")), "frame");
        b.Imports.Add("game", "add", "ii:i", c =>
        {
            UnityEngine.Object.Destroy(b.gameObject);
            return 5;
        });
        end = Tests.End(() => Frames(3));
        t.Same("gone inside a function of the game", end + Lines(), "");
        // Two at once, one goes.
        b = Signed();
        WasmBehaviour other = Signed();
        Frames(1);
        UnityEngine.Object.Destroy(b.gameObject);
        Frames(3);
        t.Check(
            "the other one with the same file goes on",
            other.Instance != null && other.Call("frames") > 0,
            other.Error
        );
    }

    static void Many()
    {
        Empty(true);
        WasmFile file = Asset(Path.Combine(game, "test.wasm"));
        var bytes = (byte[])file.Bytes.Clone();
        WasmBehaviour a = Make(file, "frame_third"),
            b = Make(file, "frame");
        Frames(10);
        t.Same(
            "one breaks and the other with the same file does not",
            b.Call("frames") + " " + (a.Error != null) + " " + Debug.Lines.Count(l => l.StartsWith("Error")),
            "10 True 1"
        );
        t.Same("the asset is as it was", bytes.SequenceEqual(file.Bytes), true);
        a = Make(file, "forever");
        a.MillisecondsPerFrame = 0.5f;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Frames(100);
        t.Check(
            "one that never ends takes its steps in each frame and no more",
            clock.ElapsedMilliseconds < 2000 && a.Error == null,
            clock.ElapsedMilliseconds + " ms " + a.Error
        );
    }

    static void Prints()
    {
        Empty(true);
        WasmBehaviour b = Make(Asset(Path.Combine(ours, "prints.wasm")), "frame");
        Frames(1);
        int lines = Debug.Lines.Count;
        Lines();
        t.Check(
            "what a module prints in a frame has an end",
            lines < 1000,
            lines + " calls of Debug.Log in one frame, with the usual 2 milliseconds"
        );
        foreach (string where in new[] { "start", "frame" })
        {
            Scene.Clear();
            b = Make(
                Asset(Path.Combine(ours, "lastwords.wasm")),
                where == "frame" ? where : "",
                where == "start" ? where : ""
            );
            Frames(2);
            string said = Lines();
            t.Check("the last words of a module that breaks: " + where, said.Contains("no gold mine"), said);
        }
    }

    static void None()
    {
        Empty(true);
        foreach (string file in new[] { "text.wasm", "invalid.wasm" })
        {
            WasmBehaviour b = Make(Asset(Path.Combine(game, file)), "frame");
            string end = Tests.End(() => Frames(3));
            t.Check("no module: " + file, end == "" && b.Instance == null && b.Error != null, end + b.Error);
        }
        WasmBehaviour none = Make(null, "frame");
        t.Check(
            "no file",
            Tests.End(() => Frames(3)) == "" && none.Error.Contains("the component has no file"),
            none.Error
        );
        string call = Tests.End(() => none.Call("x"));
        t.Check("a call before it is there", call.StartsWith("InvalidOperationException"), call);
    }

    // The object of the sample Event goes while its offer is open.
    static void Left(string package)
    {
        Empty(true);
        foreach (
            string f in Directory.GetFiles(Path.Combine(package, "Samples~", "Event"), "*", SearchOption.AllDirectories)
        )
            File.Copy(f, Path.Combine("Assets", Path.GetFileName(f)), true);
        Scene.Import = path =>
        {
            var context = new AssetImportContext(path);
            new WasmImporter().OnImportAsset(context);
            return context.mainObject;
        };
        var o = new GameObject("game");
        o.AddComponent<EventSample>();
        Frames(5);
        bool there = Scene.Made.Exists(x => x.name == "Event");
        UnityEngine.Object.Destroy(o);
        string end = Tests.End(() => Frames(5));
        t.Same(
            "the windows of the sample Event go with it",
            there + " " + Scene.Made.Exists(x => x.name == "Event") + end + Lines(),
            "True False"
        );
    }

    static WasmBehaviour Slow(string frame, Func<Call, long> wait = null, Func<Call, long> back = null)
    {
        WasmBehaviour b = WasmBehaviour.Create(new GameObject(), Asset(Path.Combine(ours, "pause.wasm")));
        b.Imports.Add("game", "wait", "i:i", c => wait == null ? 0 : wait(c))
            .Add("game", "back", "i:i", c => back == null ? 0 : back(c));
        b.FrameFunction = frame;
        // One piece of 20,000 steps in each frame, however fast the computer is.
        b.MillisecondsPerFrame = 0.0001f;
        return b;
    }

    // The function of a frame takes several frames, and the game does something else meanwhile.
    static void Paused()
    {
#if !WASM_NO_PAUSE
        Empty(true);
        WasmBehaviour b = Slow("slow");
        Frames(2000);
        long rounds = b.Call("rounds");
        t.Check(
            "a slow function of a frame goes on",
            b.Error == null && rounds > 5 && rounds < 30 && b.Call("sum") == rounds * 1000000,
            b.Error + rounds
        );
        t.Same("a call of the game meanwhile", b.Call("solve", 1000), 1000);
        // A game that runs its call itself, while the function of the frame is not at its end.
        b = Slow("slow");
        Frames(1);
        Execution solve = b.Instance.Begin("solve", 5000000);
        string end = "";
        for (int i = 0; i < 5000 && !solve.IsDone && end == ""; i++)
        {
            end = Tests.End(() =>
            {
                if (!solve.IsDone)
                    solve.Run(300000);
            });
            Frames(1);
        }
        // It waits for the call that began later, and goes on after it.
        Frames(2000);
        // The function of the frame may stand open now. Call of the component ends it first, and Call of the instance would be an error.
        rounds = b.Call("rounds");
        t.Check(
            "a long call of the game beside a slow function of the frame",
            b.Error == null && rounds > 5,
            b.Error + " " + rounds + " rounds, " + end
        );
        t.Check("and that call comes to its end", solve.IsDone && end == "", end);
        // What unity/README.md shows: the component runs it.
        b = Slow("slow");
        Frames(1);
        string told = "";
        b.Begin("solve", (call, error) => told += call.Result + " " + error?.Message + ";", 5000000);
        for (int i = 0; i < 5000 && told == ""; i++)
            Frames(1);
        t.Same("a long call that the component runs beside it", told, "5000000 ;");
        long before = b.Call("rounds");
        Frames(2000);
        rounds = b.Call("rounds");
        t.Check(
            "and the function of the frame goes on after it",
            b.Error == null && before > 0 && rounds > before + 5,
            b.Error + " " + before + " and then " + rounds + " rounds"
        );
        t.Same("the end is told once", told, "5000000 ;");

        Lines();
        Scene.Clear();
        // An answer that comes after the object is gone, from another thread, twice, or never.
        Pending later = null;
        b = Slow("waits", c =>
        {
            later = c.Later();
            return 0;
        });
        Frames(3);
        t.Same("it waits", b.Error + b.Call("rounds"), "0");
        later.Done(5);
        Frames(1);
        t.Same("the answer", b.Call("got") + " " + b.Call("rounds"), "5 1");
        Frames(1);
        Pending second = later;
        System.Threading.Tasks.Task.Run(() => second.Done(6)).Wait();
        Frames(1);
        t.Same("the answer of another thread", b.Call("got"), 11);
        t.Check("an answer twice", Tests.End(() => second.Done(6)).StartsWith("InvalidOperationException"));
        Frames(1);
        second = later;
        UnityEngine.Object.Destroy(b.gameObject);
        end = Tests.End(() =>
        {
            Frames(2);
            second.Done(1);
            Frames(2);
        });
        t.Same("the answer after the object is gone", end + Lines(), "");
        b = Slow("waits", c =>
        {
            later = c.Later();
            return 0;
        });
        Frames(50);
        t.Same("an answer that never comes", b.Error + b.Call("solve", 10), "10");
        t.Check("no state while it waits", Tests.End(() => b.Instance.Save()).StartsWith("InvalidOperationException"));
        // In a C# function that a function of the frame called: it cannot stop there, and must not wait.
        WasmBehaviour deep = null;
        deep = Slow("calls back", null, c => deep.Call("solve", 100000));
        Frames(1000);
        t.Check(
            "a call back in a later frame",
            deep.Error == null && deep.Call("got") == 100000,
            deep.Error + deep.Call("got")
        );
        deep = Slow(
            "calls back",
            c =>
            {
                c.Later();
                return 0;
            },
            c =>
            {
                deep.Instance.Call("waits");
                return 1;
            }
        );
        Frames(1000);
        t.Check(
            "waiting inside a call back is an error of the module",
            deep.Error != null && deep.Error.Contains("Trap"),
            deep.Error
        );
        b = Slow("breaks");
        Frames(1000);
        t.Same("one that breaks in a later frame", Debug.Lines.Count(l => l.Contains("could not call breaks")), 1);
        Lines();
#endif
    }

    // Lines Per Frame counts lines. One line has up to 10,000 letters.
    static void Wide()
    {
        Empty(true);
        Make(Asset(Path.Combine(ours, "prints-wide.wasm")), "frame");
        Frames(1);
        Lines();
        Frames(10);
        int letters = Debug.Lines.Sum(l => l.Length);
        Lines();
        t.Check(
            "what a module prints in a frame has an end, in letters too",
            letters < 10 * 100000,
            letters / 10 + " letters in each frame"
        );
    }

    // The game ends between deleting and moving, begins anew, and ends in the first write.
    static void Twice(string package)
    {
        Empty(true);
        string path = Path.Combine("persistent", "event-sample.json");
        const string saved = "{\"name\":\"A\",\"level\":3,\"coins\":55,\"bought\":[],\"things\":[]}";
        Func<int> coins = () =>
        {
            Scene.Clear();
            var windows = new EventWindows(new GameObject().AddComponent<WasmBehaviour>());
            return (int)
                new EventGame(new Player { coins = 1000 }, false, windows, (x, y) => { }).Functions["coins"](null);
        };
        File.WriteAllText(path + ".part", saved);
        int first = coins();
        // Save makes the file beside new, and has not written it.
        File.WriteAllText(path + ".part", "");
        t.Same("the saved player after two ends", first + " " + coins(), "55 55");
    }

    // An event of the server that writes lines without end.
    static void Noisy()
    {
        Empty(true);
        UnityWebRequest.Server["https://example.com/event.wasm"] = File.ReadAllBytes(Path.Combine(ours, "noisy.wasm"));
        var o = new GameObject("game");
        o.AddComponent<EventSample>().Address = "https://example.com/event.wasm";
        Frames(3);
        Lines();
        Frames(1);
        int lines = Debug.Lines.Count;
        Lines();
        UnityEngine.Object.Destroy(o);
        t.Check(
            "what the script of the sample Event prints in a frame has an end",
            lines < 1000,
            lines + " lines in one frame"
        );
    }

    // The page says that the ticks are for all platforms. A symbol that only another platform has is not seen.
    static void Settings()
    {
        PlayerSettings.Defines.Clear();
        PlayerSettings.Defines["iPhone"] = new[] { "WASM_NO_GC" };
        PlayerSettings.Defines["Android"] = new string[0];
        // Each project has it, and the page notes there that somebody chose.
        Directory.CreateDirectory("ProjectSettings");
        SettingsProvider page = WasmSettings.Page();
        EditorGUILayout.Choose = 2;
        page.guiHandler("");
        EditorGUILayout.Click = "Tail calls";
        page.guiHandler("");
        EditorGUILayout.Click = null;
        GUILayout.Press = "Apply: Unity compiles again";
        page.guiHandler("");
        GUILayout.Press = null;
        t.Same(
            "the ticks are for all platforms",
            string.Join(" ", PlayerSettings.Defines["iPhone"]),
            string.Join(" ", PlayerSettings.Defines["Android"])
        );
    }

    // The sample Event saves the player's coins: it writes beside, deletes the old file and moves the new one. The game ends between any two of these.
    static void Saves(string package)
    {
        Empty(true);
        string path = Path.Combine("persistent", "event-sample.json");
        foreach (string f in Directory.GetFiles(Path.Combine(package, "Samples~"), "*", SearchOption.AllDirectories))
            File.Copy(f, Path.Combine("Assets", Path.GetFileName(f)), true);
        Func<int> coins = () =>
        {
            Scene.Clear();
            var windows = new EventWindows(new GameObject().AddComponent<WasmBehaviour>());
            return (int)
                new EventGame(new Player { coins = 1000 }, false, windows, (x, y) => { }).Functions["coins"](null);
        };
        const string rich = "{\"name\":\"A\",\"level\":3,\"coins\":77,\"bought\":[],\"things\":[]}",
            less = "{\"name\":\"A\",\"level\":3,\"coins\":55,\"bought\":[],\"things\":[]}";
        string bad = "";
        File.WriteAllText(path, rich);
        if (coins() != 77)
            bad += "whole; ";
        File.WriteAllText(path + ".part", less.Substring(0, 20));
        if (coins() != 77)
            bad += "the new one is half written; ";
        File.WriteAllText(path + ".part", less);
        if (coins() != 77 && coins() != 55)
            bad += "the new one is written; ";
        File.Delete(path);
        int got = coins();
        if (got != 55)
            bad += "the old one is deleted: " + got + " coins; ";
        t.Same("the saved player of the sample Event", bad, "");
    }

#if SAVED_START
    static WasmBehaviour Started(WasmFile file, string function, string name = "")
    {
        WasmBehaviour b = Make(file);
        var saved = b.gameObject.AddComponent<WasmSavedStart>();
        saved.Functions = new[] { function };
        saved.FileName = name;
        return b;
    }

    static void Starts()
    {
        string folder = Application.temporaryCachePath;
        Empty(true);
        if (Directory.Exists(folder))
            Directory.Move(folder, folder + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        WasmFile file = Asset(Path.Combine(game, "test.wasm"));
        WasmBehaviour a = Started(file, "start");
        Frames(1);
        WasmBehaviour b = Started(file, "start");
        Frames(1);
        t.Same(
            "a saved start",
            a.Call("begun") + " " + b.Call("begun") + " " + b.GetComponent<WasmSavedStart>().WasRestored + Lines(),
            "101 101 True"
        );
        // The device has no place for the folder: a file has its name. A module that cannot be saved still runs.
        Directory.Move(folder, folder + Guid.NewGuid().ToString("N"));
        File.WriteAllText(folder, "a file");
        b = Started(file, "start");
        Frames(1);
        t.Check("a saved start without a place for its folder", b.Instance != null, b.Error);
        Lines();
        File.Delete(folder);
        Directory.CreateDirectory(folder);
        // An error at the first start is not saved, and the next one tries again.
        b = Started(Asset(Path.Combine(ours, "lastwords.wasm")), "start");
        Frames(1);
        t.Check("a first start that fails", b.Instance == null && b.Error.Contains("unreachable"), b.Error);
        t.Same("and saves nothing", Directory.GetFiles(folder).Length, 0);
    }
#endif
}
