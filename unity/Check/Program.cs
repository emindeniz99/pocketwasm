// Plays the package on UnityStub.cs: the component with each source, what goes wrong and what the Console says then, the importer, the page of settings, the samples.
// check PACKAGE MODULES: the staged package and what make.sh made. Works in the current folder. What a tick changes stands in #if here too.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using PocketWasm;
using PocketWasm.Editor;
using PocketWasm.Samples;
using PocketWasm.Samples.Games;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

static class Program
{
    static int bad,
        good;
    static string modules;

    static void Is(string what, object got, object wanted)
    {
        if (Equals(got + "", wanted + ""))
        {
            good++;
            return;
        }
        bad++;
        Console.WriteLine("FAILED " + what + "\n  got    " + got + "\n  wanted " + wanted);
    }

    // What only the editor and a build for development say.
    static string Field(string text)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        return text;
#else
        return "";
#endif
    }

    static string Kept(string name, int version)
    {
        return Field(
            "WebAssembly: "
                + name
                + ".wasm: takes version "
                + version
                + ", which this device kept, and does not ask the server. A higher Lowest Version makes it ask"
        );
    }

    static string Lines()
    {
        string all = string.Join(" | ", Debug.Lines);
        Debug.Lines.Clear();
        return all;
    }

    static void Frames(int n)
    {
        for (int i = 0; i < n; i++)
            if (spread > 0)
                Spread();
            else
                Scene.Frame();
    }

    // Above 0 the starts take many frames, and all frames of a start count as one: so most tests hold for both ways.
    static float spread;
    static int spreadFrames;

    static void Spread()
    {
        FieldInfo starting = typeof(WasmBehaviour).GetField("starting", BindingFlags.Instance | BindingFlags.NonPublic),
            away = typeof(WasmBehaviour).GetField("away", BindingFlags.Instance | BindingFlags.NonPublic);
        Func<bool> isOnTheWay = () =>
            Scene.All.OfType<WasmBehaviour>().Any(b => starting.GetValue(b) != null || away.GetValue(b) != null);
        foreach (WasmBehaviour b in Scene.All.OfType<WasmBehaviour>())
            b.StartMillisecondsPerFrame = spread;
        Scene.Frame();
        var watch = Stopwatch.StartNew();
        while (isOnTheWay())
        {
            if (watch.Elapsed.TotalSeconds > 20)
                throw new TimeoutException(
                    "after 20 seconds a start is still on its way: "
                        + string.Join(
                            ", ",
                            Scene
                                .All.OfType<WasmBehaviour>()
                                .Select(b =>
                                    b.enabled
                                    + " starting "
                                    + Inside(starting.GetValue(b))
                                    + " away "
                                    + Inside(away.GetValue(b))
                                )
                        )
                );
            System.Threading.Thread.Sleep(away.GetValue(Scene.All.OfType<WasmBehaviour>().Last()) != null ? 1 : 0);
            Scene.Frame();
            spreadFrames++;
        }
    }

    // The fields that say how far a start is.
    static string Inside(object o)
    {
        return o == null
            ? "none"
            : string.Join(
                " ",
                o.GetType()
                    .GetFields()
                    .Where(f => f.FieldType == typeof(bool) || f.FieldType == typeof(string))
                    .Select(f => f.Name + "=" + f.GetValue(o))
            );
    }

    // Load() without the field is done when it returns.
    static void Loads(WasmBehaviour one)
    {
        one.Load();
        if (spread > 0)
            Frames(1);
    }

    // One that is there plays on while another one starts over many frames.
    static long AtLeast(long wanted, long frames)
    {
        return spread > 0 && frames > wanted ? wanted : frames;
    }

    static UnityEngine.Object Import(string path)
    {
        var asset = new AssetImportContext(path.Replace('\\', '/'));
#if UNITY_EDITOR && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        if (path.EndsWith(".ts"))
            new WasmTypeScript().OnImportAsset(asset);
        else
#endif
        new WasmImporter().OnImportAsset(asset);
        return asset.mainObject;
    }

    // An asset of the project, as the importer makes it.
    static WasmFile Asset(string name)
    {
        File.Copy(Path.Combine(modules, name + ".wasm"), Path.Combine("Assets", name + ".wasm"), true);
        return (WasmFile)Import("Assets/" + name + ".wasm");
    }

    static WasmBehaviour Make(string name, string frame = "", string start = "")
    {
        WasmBehaviour b = WasmBehaviour.Create(new GameObject(), Asset(name));
        b.FrameFunction = frame;
        b.StartFunction = start;
        b.Imports.Add("game", "add", "ii:i", c => c.Int(0) + c.Int(1));
        return b;
    }

    static void Tests()
    {
        foreach (
            Action test in new Action[]
            {
                Runs,
                Steps,
                Wrong,
                Limited,
                FromFile,
                Signed,
                FromUrl,
#if !WASM_NO_URL && !WASM_NO_LOADER
                NewVersions,
#endif
                Prints,
                Alone,
                Keeps,
                Deep,
                Rests,
                Again,
                Asks,
                Connects,
                Disturbed,
                Happens,
                Parts,
                Translated,
                Joins,
                Later,
                Continues,
                Anew,
                Listeners,
                Copies,
                Versions,
                Hints,
                Changes,
#if !WASM_NO_PAUSE
                Begins,
#endif
                InBrowser,
                SavedStarts,
                Imports,
                Page,
                Guests,
#if UNITY_EDITOR && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
                Typed,
#endif
            }
        )
        {
            // They look at the settings of a new project.
            if (spread > 0 && (test.Method.Name == nameof(Parts) || test.Method.Name == nameof(Page)))
                continue;
            Scene.Clear();
            try
            {
                test();
            }
            catch (Exception e)
            {
                Is(test.Method.Name + (spread > 0 ? ", over many frames" : ""), e, "no exception");
            }
        }
    }

    static int Main(string[] a)
    {
        string package = Path.GetFullPath(a[0]);
        modules = Path.GetFullPath(a[1]);
        // The package as a project has it.
        string inProject = "Packages/com.emindeniz99.pocketwasm/Engines";
        Directory.CreateDirectory(inProject);
        foreach (string file in Directory.GetFiles(Path.Combine(package, "Engines"), "*.wasm"))
            File.Copy(file, Path.Combine(inProject, Path.GetFileName(file)), true);
        UnityEditor.PackageManager.PackageInfo.Path = package;
        foreach (string folder in new[] { "Assets", "persistent", "cache" })
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
        }
        typeof(WasmImporter).GetMethod("TellTicks", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null); // Unity does it: InitializeOnLoadMethod
        Scene.Import = Import;
        Tests();
        // Once more, with starts that take many frames.
        spread = 0.05f;
        foreach (string folder in new[] { "persistent", "cache" })
        {
            Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
        }
        Tests();
        spread = 0;
        Is("starts took many frames", spreadFrames > 50, "True");
        try
        {
            Slowly();
        }
        catch (Exception e)
        {
            Is("Slowly", e, "no exception");
        }
        foreach (string file in Directory.GetFiles(Path.Combine(package, "Samples~"), "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine("Assets", Path.GetFileName(file)), true);
        Samples();
        try
        {
            WasiBothWays();
        }
        catch (Exception e)
        {
            Is("WASI", e, "no exception");
        }
        try
        {
            JavaScript();
        }
        catch (Exception e)
        {
            Is("JavaScript", e, "no exception");
        }
        try
        {
            Games();
        }
        catch (Exception e)
        {
            Is("ScriptGames", e, "no exception");
        }
        try
        {
            OpenWindows();
        }
        catch (Exception e)
        {
            Is("OpenWindows", e, "no exception");
        }
        try
        {
            OpenEvents();
        }
        catch (Exception e)
        {
            Is("OpenEvents", e, "no exception");
        }
        // Also with Tiny: the tools take exceptions out of an event.
        foreach (Action test in new Action[] { Event, EventFromServer })
            try
            {
                test();
            }
            catch (Exception e)
            {
                Is(test.Method.Name, e, "no exception");
            }
        Speed();
        Console.WriteLine((bad == 0 ? "PASS: " : "FAIL: ") + good + " good, " + bad + " bad");
        return bad == 0 ? 0 : 1;
    }

    // A server that plays a plugin again gives it the clock and the random bytes of the player: docs/script-host.md has these lines.
    static void Again()
    {
#if !WASM_NO_SERVICES
        string play(bool isOurs)
        {
            WasmBehaviour plugin = Make("chance");
            long millisecondsOfYours = 1767225600000;
            if (isOurs)
            {
                uint x = 1234; // the seed
                plugin.Imports.Add("app", "time", "i:l", c => millisecondsOfYours * 1000000); // nanoseconds, for both clocks
                plugin.Imports.Add("app", "random", "ii:", c =>
                {
                    c.Spend(c.Int(1)); // the plugin says how many bytes
                    for (int i = 0; i < c.Int(1); i++)
                        c.Memory[c.Int(0) + i] = (byte)((x = x * 1664525 + 1013904223) >> 24);
                    return 0;
                });
            }
            Frames(2);
            string said = plugin.Call("random") + " " + plugin.Call("random") + " " + plugin.Call("time", 0);
            // Clock 1 counts from some moment.
            said += " " + plugin.Call("time", 1);
            foreach (string far in isOurs ? new[] { "all", "beyond" } : new string[0])
                try
                {
                    said += " " + plugin.Call(far);
                }
                catch (WasmTrap e)
                {
                    said += " " + e.Kind;
                }
            return said;
        }
        Is("a plugin has another chance each time", play(false) != play(false), true);
        string first = play(true);
        Is("with that of the game the same", play(true), first);
        Is("and its clocks", first.Contains(" 1767225600000000000 1767225600000000000 Trap Trap"), true);
#endif
    }

    static void Runs()
    {
        WasmBehaviour b = Make("test", "frame", "start");
        int started = 0;
        b.Started += x =>
        {
            started++;
            Is("Started comes when it runs", x == b && b.Instance != null, true);
        };
        Is("not before its Start", b.Instance == null && b.Error == null, true);
        try
        {
            b.Call("frames");
            Is("a call too early", "no exception", "");
        }
        catch (InvalidOperationException e)
        {
            Is("a call too early", e.Message, "test is not loaded yet: use Started");
        }
        Frames(3);
        Is(
            "_initialize, start, three frames, once",
            b.Call("begun") + " " + b.Call("frames") + " " + started,
            "101 3 1"
        );
        foreach (var (frame, seconds) in new[] { ("frame_float", "0.5"), ("frame_double", "0.5") })
        {
            b = Make("test", frame);
            Frames(2);
            Is(frame + " gets the seconds", Bits.Float(b.Call("seconds")).ToString(), seconds);
        }
        Is("nothing in the Console", Lines(), "");
    }

    static void Wrong()
    {
        WasmBehaviour b = Make("test", "frame_third");
        Frames(6);
        Is(
            "an error in a frame, once",
            Lines(),
            "Error: WebAssembly: test: could not call frame_third, which is not called any more: Trap: unreachable"
#if !WASM_NO_TRACES
                + "\n    at test:wasm-function[8]:0x1c6"
#endif
        );
        Is("the rest still works", b.Call("frames"), 3);
        b = Make("test", "frame_wrong");
        Frames(2);
        Is(
            "a wrong signature",
            Lines(),
            "Error: WebAssembly: test: could not call frame_wrong: it has the signature i:. A function for each frame takes nothing, or the seconds as float or double"
        );
        Is("and no instance", b.Instance == null && b.Error.EndsWith("double"), true);
        Make("test", "", "nobody");
        Frames(1);
        Is(
            "no such function",
            Lines(),
            "Error: WebAssembly: test: could not call nobody: Unlinkable: the module exports no function nobody. See Module.ExportNames"
                + Field(
                    " | Warning: WebAssembly: test: it exports memory, _initialize, start, begun, frame, frame_float, frame_double, frame_wrong, frame_third, frames, seconds, forever, frame_long, loop, grow"
                )
        );
        Make("test", "", "loop");
        Frames(1);
        Is(
            "a start function that takes numbers, without lines from inside of the engine",
            Lines(),
            "Error: WebAssembly: test: could not call loop: it has the signature i:i. A start function takes nothing"
        );
        // Few steps: over many frames each one gives the processor away, and beside other tests that is slow.
        Make("test", "", "forever").MillionStepsForLongWork = 5;
        Frames(1);
        Is(
            "a start function without an end",
            Lines().Split('\n')[0],
            spread > 0
                ? "Error: WebAssembly: test: could not call forever: Limit: out of fuel: one call took more than Million Steps For Long Work of the component. Look for an endless loop, and raise the number if there is none."
                : "Error: WebAssembly: test: could not call forever: Limit: out of fuel: more steps than Limits.Fuel. An endless loop?"
                    + Field(" At the start and for Begin that is Million Steps For Long Work")
        );
        WasmBehaviour.Create(new GameObject(), Asset("test"));
        Frames(1);
        Is(
            "a function that the game does not give",
            Lines(),
            "Error: WebAssembly: test: could not start it: Unlinkable: unknown import: game.add. Imports.Add has to give it as \"ii:i\""
                + Field(", in Awake: the module starts in Start. Or is the module for a newer version of the game?")
        );
        WasmBehaviour.Create(new GameObject(), Asset("guest"));
        Frames(1);
        Is(
            "a class of the game that nobody gave",
            Lines(),
            "Error: WebAssembly: guest: could not start it: Unlinkable: unknown import: guest:shop/shop.gold. "
#if WASM_GUESTS
                + "A class of the game with [Guest] gives it, with AddTo. If it did, the plugin is for another version of the class"
                + Field(". Call AddTo in Awake: the module starts in Start")
#else
                + "Imports.Add has to give it as \":i\""
                + Field(
                    ". It wants a class of the game: Project Settings > WebAssembly has the tick \"One class for all guests\""
                )
#endif
        );
        WasmBehaviour listened = Make("test");
        listened.Started += x => throw new InvalidOperationException("shop:2:8: a mistake");
        Frames(1);
        Is(
            "a mistake of the game in Started is not one of the module",
            (listened.Instance != null) + Lines(),
            "TrueError: WebAssembly: test: could not end what the game does in Started: shop:2:8: a mistake"
        );
#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        Make("test").Started += x => throw new ScriptError("shop:2:8: a mistake", "    at open (shop:2:8)\n");
        Frames(1);
        Is(
            "one of a script comes with the calls of the script",
            Lines(),
            "Error: WebAssembly: test: could not end what the game does in Started: shop:2:8: a mistake\n    at open (shop:2:8)"
        );
#endif
        WasmBehaviour small = Make("test");
        small.MemoryMegabytes = 0;
        Frames(1);
        Is(
            "too little memory names the field",
            Lines().EndsWith(Field(". Limits.Bytes is Memory Megabytes of the component")),
            true
        );
        small = Make("test");
        small.Imports.Add("game", "add", "i:i", c => 0);
        Frames(1);
        Is(
            "a function of another type",
            Lines(),
            "Error: WebAssembly: test: could not start it: Unlinkable: incompatible import type: game.add. Imports.Add has to give it as \"ii:i\""
                + Field(". Is the module for another version of the game?")
        );
        new GameObject().AddComponent<WasmBehaviour>();
        Frames(1);
        Is("no file", Lines(), "Error: WebAssembly: no file: could not load it: the component has no file");
        b = WasmBehaviour.Create(new GameObject(), Asset("test"));
        b.FrameFunction = "frame";
        b.Imports.Add("game", "add", "ii:i", c => throw new InvalidCastException("mine"));
        Frames(2);
        string said = Lines();
        Is(
            "an exception of the game's own function",
            said.StartsWith(
                "Error: WebAssembly: test: could not call frame, which is not called any more: System.InvalidCastException: mine"
            ) && said.Contains("\n"),
            true
        );
        try
        {
            b.Call("grow", 1, 2);
            Is("for Call the caller gets the error", "no exception", "");
        }
        catch (WasmTrap e)
        {
            Is("for Call the caller gets the error", e.Message + Lines(), "the function takes 1 arguments and got 2");
        }
    }

    // Much for what may take long, and little for a call that the game waits for.
    static void Steps()
    {
        // Some 75 million steps, and 15.
        const int much = 100000000,
            little = 20000000;
        WasmBehaviour b = Make("test");
        Func<Func<long>, string> ends = call =>
        {
            try
            {
                return call() != 0 ? "done" : "0";
            }
            catch (WasmTrap e)
            {
                return e.Kind + "";
            }
        };
        string atStart = "",
            late = "";
        b.Started += x => atStart = ends(() => x.Call("loop", much)) + " " + ends(() => x.Instance.Call("loop", much));
        Frames(1);
        Is("the usual numbers", b.MillionSteps + " " + b.MillionStepsForLongWork, "20 500");
        Is("what the game does in Started may take long", atStart, "done done");
        Is("a call later may not", ends(() => b.Call("loop", much)), "Limit");
        Is("also one of the game itself", ends(() => b.Instance.Call("loop", much)), "Limit");
        Is("an honest one may", ends(() => b.Call("loop", little)), "done");
        b.Started += x => late = ends(() => x.Instance.Call("loop", much));
        Is("who listens later has as much", late + " " + ends(() => b.Instance.Call("loop", much)), "done Limit");
#if !WASM_NO_PAUSE
        // Another script begins it, and a third one calls the module in the same frame.
        string begun = "",
            beside = "";
        b.MillisecondsPerFrame = 2000;
        b.Begin(
            "loop",
            (call, error) =>
            {
                begun = error == null && call.Steps > 20000000 ? "done" : call.Steps + "";
                beside = ends(() => b.Instance.Call("loop", much));
            },
            much
        );
        for (int i = 0; i < 100 && begun == ""; i++)
            Frames(1);
        Is("a call over many frames may take long, and none beside it", begun + " " + beside, "done Limit");
        b.Begin("forever", null);
        b.MillisecondsPerFrame = 0.0001f;
        Frames(1);
        Is("nor while it stands in the middle", b.Instance.Store.MaxSteps, 20000000L);
        b.Load();
        Frames(1);
        Lines();
#endif
        // Another number counts from the next frame on, for the calls of the game itself too.
        b.MillionSteps = 100;
        Frames(1);
        Is("a higher number", ends(() => b.Instance.Call("loop", much)), "done");
        b.MillionSteps = WasmBehaviour.NoLimit;
        Frames(1);
        Is(
            "no limit",
            ends(() => b.Call("loop", much)) + " " + (b.Instance.Store.MaxSteps > 1000000000000000000),
            "done True"
        );
        b = Make("test", "", "start");
        b.MillionSteps = b.MillionStepsForLongWork = WasmBehaviour.NoLimit;
        b.StartMillisecondsPerFrame = 1;
        // Another thread may read it, and has to wait for a processor.
        for (int i = 0; i < 5000 && b.Instance == null; i++)
        {
            System.Threading.Thread.Sleep(1);
            Frames(1);
        }
        Is("no limit for a start", (b.Instance != null) + " " + Lines(), "True ");
        // A Started that throws leaves the number of every other call.
        b = Make("test");
        b.Started += x => throw new NotSupportedException("of the game");
        try
        {
            Frames(1);
        }
        catch (NotSupportedException) { }
        Frames(1);
        Lines();
        Is("after an error in Started", ends(() => b.Instance.Call("loop", much)), "Limit");
    }

    static void Limited()
    {
        WasmBehaviour b = Make("test");
        b.MillionSteps = 3;
        Frames(1);
        var watch = Stopwatch.StartNew();
        try
        {
            b.Call("forever");
            Is("an endless loop ends", "it did not", "");
        }
        catch (WasmTrap e)
        {
            Is("an endless loop ends", e.Kind, TrapKind.Limit);
        }
        Is("and soon", watch.ElapsedMilliseconds < 3000, true);
        Is("the next call has new steps", b.Call("loop", 100000) != 0, true);
        b = Make("test", "forever");
        b.MillisecondsPerFrame = 0.0001f; // one piece of 20,000 steps
#if !WASM_NO_PAUSE
        // To look into the module while it runs.
        b.Started += x => x.Instance.Store.AnyOrder = true;
#endif
        Frames(2);
#if !WASM_NO_PAUSE
        Is("an endless frame does not end", Lines(), "");
        long first = b.Call("frames");
        Frames(4);
        long then = b.Call("frames");
        Is(
            "it goes on for one piece in each frame",
            first > 500 && first <= 20000 && then > first * 2 && then < first * 6 ? "" : first + " " + then,
            ""
        );
        b = Make("test", "forever");
        b.MillisecondsPerFrame = 0.0001f;
        b.MillionSteps = 0.1f;
        Frames(4);
        Is("a call of 100,000 steps goes on in the fifth frame", Lines(), "");
        Frames(3);
        Is(
            "and an endless one ends there",
            Lines()
                .StartsWith(
                    "Error: WebAssembly: test: could not call forever, which is not called any more: Limit: out of fuel: one call took more than Million Steps"
                ),
            true
        );
        Is("the module can be called", b.Call("loop", 1000) != 0, true);
        // A call of the game does not come into the middle of one for a frame, which could stand in malloc.
        b = Make("test", "frame_long");
        b.MillisecondsPerFrame = 0.0001f;
        Frames(2);
        Execution mine = b.Instance.Begin("loop", 100000);
        Is("a call that a game makes itself waits", mine.IsWaiting && !mine.Run(1000), true);
        Is("Call ends the one for the frame first", b.Call("frames"), 1L);
        Is("and then its own turn comes", mine.Run(10000000), true);
        Frames(100);
        long done = b.Call("frames");
        Is("the function goes on with the next frame", done > 2 && done < 60 ? Lines() : done + "", "");
        b = Make("test", "forever");
        b.MillisecondsPerFrame = 0.0001f;
        b.MillionSteps = 3;
        Frames(2);
        Is("a call after an endless one", b.Call("loop", 1000) != 0, true);
        Is(
            "which ends for good",
            Lines().StartsWith("Error: WebAssembly: test: could not call forever, which is not called any more: Limit"),
            true
        );
        Frames(2);
        Is("in one line", Lines(), "");
        // The time, and not the steps: a slow phone draws its frames too.
        b = Make("test", "forever");
        b.MillisecondsPerFrame = 20;
        b.MillionSteps = 500;
        Frames(1);
        watch.Restart();
        Frames(3);
        Is("three frames of 20 ms", watch.ElapsedMilliseconds >= 60 && watch.ElapsedMilliseconds < 600, true);
        Is("and no error", Lines(), "");
        // 0: the game waits for the whole call.
        b = Make("test", "frame_long");
        b.MillisecondsPerFrame = 0;
        Frames(10);
        Is("0 milliseconds: all in one frame", b.Call("frames"), 10L);
        b = Make("test", "forever");
        b.MillisecondsPerFrame = 0;
        b.MillionSteps = 3;
        Frames(1);
        Is("and an endless one ends in it", Lines().Contains("one call took more than Million Steps"), true);
#else
        string said = Lines();
        Is(
            "an endless frame ends",
            said.StartsWith("Error: WebAssembly: test: could not call forever, which is not called any more: Limit: ")
                && !said.Contains("|"),
            true
        );
        long rounds = b.Call("frames");
        Is("after a million steps, not those of a call", rounds > 50000 && rounds <= 1000000 ? "" : rounds + "", "");
#endif
        b = Make("test");
        b.MemoryMegabytes = 4;
        Frames(1);
        long most = 0;
        while (b.Call("grow", 1) != -1 && most < 1000)
            most++;
        Is("memory ends at 4 MB", most > 50 && most < 64, true);
        b = Make("test");
        b.MemoryMegabytes = 0;
        Frames(1);
        Is("no memory at all", Lines().StartsWith("Error: WebAssembly: test: could not start it: Limit: "), true);
    }

    static WasmBehaviour From(WasmSource source, string place, string key = "", string name = null, int version = 0)
    {
        var b = new GameObject().AddComponent<WasmBehaviour>();
        b.Source = source;
        b.Place = place;
        b.PublicKey = key;
        b.SignedName = name ?? (key.Length > 0 ? "plugin" : "");
        b.LowestVersion = version;
        b.FrameFunction = "frame";
        b.Imports.Add("game", "add", "ii:i", c => c.Int(0) + c.Int(1));
        return b;
    }

    static void FromFile()
    {
        File.Copy(Path.Combine(modules, "test.wasm"), Path.Combine("persistent", "here.wasm"));
        WasmBehaviour b = From(WasmSource.File, "here.wasm"),
            whole = From(WasmSource.File, Path.Combine(modules, "test.wasm"));
        Frames(2);
        Is(
            "a file by its name and by its path",
            AtLeast(2, b.Call("frames"))
                + " "
                + AtLeast(2, whole.Call("frames"))
                + " "
                + b.ModuleName
                + " "
                + whole.ModuleName,
            "2 2 here.wasm test.wasm"
        );
        From(WasmSource.File, "missing.wasm");
        Frames(1);
        Is(
            "a file that is not there",
            Lines().StartsWith("Error: WebAssembly: missing.wasm: could not load it: Could not find "),
            true
        );
        From(WasmSource.File, Path.Combine(modules, "text.wasm"));
        Frames(1);
        Is(
            "a file that is no module",
            Lines(),
            "Error: WebAssembly: text.wasm: could not load it: Malformed: magic header not detected: no .wasm file. A web page, zipped, text?"
        );
        From(WasmSource.File, Path.Combine(modules, "invalid.wasm"));
        Frames(1);
#if WASM_NO_VALIDATOR
        Is(
            "a wrong module without the validator",
            Lines().StartsWith("Error: WebAssembly: invalid.wasm: could not "),
            true
        );
#else
        Is(
            "a wrong module from outside is checked",
            Lines().StartsWith("Error: WebAssembly: invalid.wasm: could not load it: Invalid: "),
            true
        );
#endif
    }

    static string Key()
    {
        return File.ReadAllText(Path.Combine(modules, "key.txt"));
    }

    static void Signed()
    {
        string signed = Path.Combine(modules, "signed.wasm");
        WasmBehaviour b = From(WasmSource.File, signed, Key());
        Frames(1);
#if WASM_SIGNATURES
        Is("a signed file", b.Call("frames") + Lines(), "1");
        foreach (
            var (what, file, key, name, version, says) in new[]
            {
                ("a file without a signature", "test.wasm", Key(), "plugin", 0, "the module is not signed"),
                ("for another name", "signed.wasm", Key(), "other", 0, "the module is signed for another name"),
                ("too old", "signed.wasm", Key(), "plugin", 6, "the module is signed for version 5"),
                (
                    "another key",
                    "signed.wasm",
                    Convert.ToBase64String(new byte[32]),
                    "plugin",
                    0,
                    "the signature is wrong"
                ),
            }
        )
        {
            b = From(WasmSource.File, Path.Combine(modules, file), key, name, version);
            Frames(1);
            Is(
                what,
                Lines() + (b.Instance == null),
                "Error: WebAssembly: " + file + ": could not load it: Malformed: " + says + "True"
            );
        }
        From(WasmSource.File, signed, "abc");
        Frames(1);
        Is(
            "a key that is none",
            Lines().StartsWith("Error: WebAssembly: signed.wasm: could not load it: System.FormatException"),
            true
        );
#else
        Is(
            "a key without the part that checks it",
            Lines() + (b.Instance == null),
            "Error: WebAssembly: signed.wasm: could not load it: signatures are not in this game: Project Settings > WebAssembly, tick \"Signed modules\"True"
        );
#endif
    }

    static void FromUrl()
    {
        const string url = "https://example.com/a/plugin.wasm?v=5";
        UnityWebRequest.Server[url] = File.ReadAllBytes(Path.Combine(modules, "signed.wasm"));
        WasmBehaviour b = From(WasmSource.Url, url);
        Frames(3);
#if !WASM_NO_URL
        Is("from a server", b.Call("frames") > 0 && b.ModuleName == "plugin.wasm" && Lines() == "", true);
        From(WasmSource.Url, "https://example.com/none.wasm");
        Frames(3);
        Is(
            "a server without it",
            Lines(),
            "Error: WebAssembly: none.wasm: could not load it: HTTP/1.1 404 Not Found: https://example.com/none.wasm"
        );
        b = From(WasmSource.Url, "http://example.com/plugin.wasm");
        Frames(1);
        const string refused =
            "WebAssembly: plugin.wasm: could not load it: Insecure connection not allowed: http://example.com/plugin.wasm";
        Is("an address that Unity refuses", Lines() + (b.Error == refused), "Error: " + refused + "True");
        UnityEngine.Object.Destroy(b);
        Frames(1);
        b = From(WasmSource.Url, url);
        b.Started += x => Is("gone while it loads", "started", "");
        Frames(1);
        UnityEngine.Object.Destroy(b);
        Frames(3);
        Is("gone while it loads", b.Instance == null, true);
        Is("a time for a download", UnityWebRequest.LastTimeout, 300);
        Is("and no other server", UnityWebRequest.LastRedirects, 0);
        UnityWebRequest.Slow = true;
        UnityWebRequest.Server["https://example.com/large.wasm"] = new byte[50000000];
        b = From(WasmSource.Url, "https://example.com/large.wasm");
        b.MaxDownloadMegabytes = 3;
        int frames = 0;
        while (b.Error == null && frames < 100)
        {
            Frames(1);
            frames++;
        }
        Is(
            "one that is too large ends early",
            (frames < 8) + Lines(),
            "TrueError: WebAssembly: large.wasm: could not load it: it has more than 3 MB, the most that this component downloads: https://example.com/large.wasm"
        );
        UnityWebRequest.Slow = false;
        UnityWebRequest.Server["https://example.com/large.wasm"] = new byte[70000000];
        b = From(WasmSource.Url, "https://example.com/large.wasm");
        Frames(3);
        Is("one that is too large and comes at once", Lines().Contains("it has more than 64 MB"), true);
#if !UNITY_WEBGL || UNITY_EDITOR
        // A network that swallows all, and one that is slow: 10 seconds pass in a frame.
        Time.Step = 10;
        UnityWebRequest.IsSilent = true;
        b = From(WasmSource.Url, url);
        Frames(3);
        Is("nothing came yet", b.Error == null, true);
        Frames(3);
        Is(
            "nothing came",
            Lines(),
            "Error: WebAssembly: plugin.wasm: could not load it: nothing came in 30 seconds: " + url
        );
        b = From(WasmSource.Url, url);
        b.TimeoutSeconds = 0;
        Frames(9);
        Is("without a limit it waits", b.Error == null, true);
        UnityEngine.Object.Destroy(b);
        Frames(1);
        UnityWebRequest.IsSilent = false;
        UnityWebRequest.Slow = true;
        UnityWebRequest.Server["https://example.com/large.wasm"] = new byte[9000000];
        b = From(WasmSource.Url, "https://example.com/large.wasm");
        b.MemoryMegabytes = 1;
        Frames(8);
        Is("one that comes slowly is not given up", b.Error == null, true);
        Frames(4);
        Is("and is there in the end", Lines().Contains("nothing came"), false);
        Is("and was read", b.Error != null, true);
        // The connection dies without a word while the app sleeps. Half of the file is there.
        Scene.Clear();
        b = From(WasmSource.Url, "https://example.com/large.wasm");
        b.MemoryMegabytes = 1;
        Frames(4);
        UnityWebRequest.Asked = 0;
        Scene.Return(true);
        UnityWebRequest.IsSilent = true;
        Scene.Return();
        Frames(3);
        Is("after a sleep it has its 30 seconds", UnityWebRequest.Asked, 0);
        Frames(3);
        UnityWebRequest.IsSilent = false;
        Is("then it is asked for anew", UnityWebRequest.Asked, 1);
        Frames(12);
        Is("and is there", Lines().Contains("nothing came") + " " + (b.Error != null), "False True");
        UnityWebRequest.Slow = false;
        Time.Step = 0.25f;
#endif
#if !WASM_NO_LOADER
#if WASM_SIGNATURES
        string key = Key();
#else
        string key = "";
#endif
        b = From(WasmSource.Url, url, "", "");
        Frames(3);
        Is("one without a name is not kept", Directory.GetFiles("persistent", "wasm*").Length, 0);
        UnityWebRequest.Asked = 0;
        b = From(WasmSource.Url, url, key, "plugin");
        Frames(3);
        Is("from a server, to keep", (b.Call("frames") > 0) + " " + UnityWebRequest.Asked, "True 1");
        b = From(WasmSource.Url, url, key, "plugin");
        Frames(3);
        Is("the next time from the device", (b.Call("frames") > 0) + " " + UnityWebRequest.Asked, "True 1");
        b = From(WasmSource.Url, url, key, "plugin", 6);
        Frames(3);
#if WASM_SIGNATURES
        Is(
            "a newer one is asked for",
            UnityWebRequest.Asked + Lines(),
            "2"
                + Kept("plugin", 5)
                + Field(" | ")
                + "Error: WebAssembly: plugin.wasm: could not load it from https://example.com/a/plugin.wasm?v=5: Malformed: the module is signed for version 5"
        );
        b = From(WasmSource.Url, url, Convert.ToBase64String(new byte[32]));
        Frames(3);
        Is(
            "one on the device that another key signed",
            UnityWebRequest.Asked + Lines(),
            "3Error: WebAssembly: plugin.wasm: could not load it from https://example.com/a/plugin.wasm?v=5: Malformed: the signature is wrong"
        );
#else
        // Without a key too: the server still has the old file, so nothing runs and nothing is kept.
        Is(
            "a newer one is asked for",
            UnityWebRequest.Asked + Lines(),
            "2"
                + Kept("plugin", 5)
                + Field(" | ")
                + "Error: WebAssembly: plugin.wasm: could not load it from https://example.com/a/plugin.wasm?v=5: it is version 5, and Lowest Version is 6"
        );
#endif
        string kept = Directory.GetFiles("persistent", "wasm-plugin-*").Single();
        byte[] whole = File.ReadAllBytes(kept);
        File.WriteAllBytes(kept, whole.Take(300).ToArray());
        UnityWebRequest.Asked = 0;
        b = From(WasmSource.Url, url, key, "plugin");
        Frames(3);
        Is("one that is cut off comes again", (b.Call("frames") > 0) + " " + UnityWebRequest.Asked + Lines(), "True 1");
        // Nobody may write there: the module is good and came whole.
        foreach (string place in new[] { ".0", ".1" })
            Directory.CreateDirectory(Path.ChangeExtension(kept, null).Replace("plugin", "other") + place);
        UnityWebRequest.Server[url] = File.ReadAllBytes(Path.Combine(modules, "test.wasm"));
        b = From(WasmSource.Url, url, "", "other");
        Frames(3);
        string said = Lines();
        Is(
            "one that cannot be kept runs",
            (b.Call("frames") > 0)
                + " "
                + (
                    said.StartsWith(
                        "Warning: WebAssembly: plugin.wasm: could not keep it on the device, so the next start loads it again: "
                    ) && !said.Contains(" | ")
                ),
            "True True"
        );
#endif
#else
        Is(
            "no server in this game",
            Lines() + (b.Instance == null),
            "Error: WebAssembly: plugin.wasm: could not load it: modules from a server are not in this game: Project Settings > WebAssembly, tick \"Modules from a server\"True"
        );
#endif
    }

#if !WASM_NO_URL && !WASM_NO_LOADER
    // A team sends version 3, and it does not start. What the player has then, now and at the next starts, and how the team goes back.
    static void NewVersions()
    {
        const string url = "https://example.com/event.wasm";
        byte[] file(int version) => File.ReadAllBytes(Path.Combine(modules, "event" + version + ".wasm"));
        string[] all(string end) => Directory.GetFiles("persistent", end);
        int started = 0,
            marks = 0;
        string trial = null;
        Func<int, int, WasmBehaviour> go = (lowest, highest) =>
        {
            Scene.Clear();
            Lines();
            UnityWebRequest.Asked = started = 0;
            var b = new GameObject().AddComponent<WasmBehaviour>();
            (b.Source, b.Place, b.SignedName) = (WasmSource.Url, url, "event");
            (b.LowestVersion, b.HighestVersion, b.StartFunction, b.FrameFunction) = (lowest, highest, "start", "frame");
            b.Imports.Add("game", "seen", ":", c =>
            {
                trial = all("trial-*")[0]; // it is there before the module runs
                marks = all("trial-*").Length;
                return 0;
            });
            b.Started += x => started++;
            Frames(5);
            return b;
        };
        Func<WasmBehaviour, string> runs = b =>
            (b.Instance == null ? "nothing" : b.Call("version") + "") + ", asked " + UnityWebRequest.Asked;
        // The game itself ended in a trial of these versions, and it begins anew.
        Action<int[]> dies = versions =>
        {
            foreach (int version in versions)
                File.Create(trial.Replace(trial.Split('-')[1], version + "wasm")).Dispose();
            typeof(WasmBehaviour).GetField("marks", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, "");
        };

        UnityWebRequest.Server[url] = file(1);
        Is("version 1", runs(go(1, 0)) + all("*wasm-event-*").Length, "1, asked 11");
        UnityWebRequest.Server[url] = file(3);
        WasmBehaviour three = go(3, 0);
        Is("version 3 ends at its start: the one before runs", runs(three), "1, asked 1");
        Scene.Return(true);
        Is("and hears that the app goes away, for the error is not its own", three.Call("told"), 1);
        Is("and 3 keeps its mark until that one has started", marks + " " + all("trial-*").Length, "2 0");
        string[] said = Lines().Split(" | ");
        Is(
            "and the Console has both",
            said[0].Split('\n')[0] + (three.Error == said[0].Substring(7)) + said[1] + said.Length,
            "Error: WebAssembly: event.wasm: could not call start: Trap: unreachableTrue"
                + "Warning: WebAssembly: event.wasm: version 3 did not start, so version 1 runs2"
        );
        Is("the next start asks again", runs(go(3, 0)), "1, asked 1");
        Is("the team goes back", runs(go(1, 0)) + Lines(), "1, asked 0" + Kept("event", 1));
        Scene.Clear();
        three = new GameObject().AddComponent<WasmBehaviour>();
        (three.Source, three.Place, three.SignedName) = (WasmSource.Url, url, "event");
        three.Imports.Add("game", "seen", ":", c => 0);
        three.Started += x => throw new InvalidOperationException("shop:2:8: a mistake");
        Frames(1);
        Is(
            "a mistake of the game in Started of a kept one",
            (three.Instance != null) + three.Error,
            "TrueWebAssembly: event.wasm: could not end what the game does in Started: shop:2:8: a mistake"
        );
        Lines();
        UnityWebRequest.Server[url] = file(4);
        Is("version 4 ends in its first frame", runs(go(4, 0)) + ", started " + started, "1, asked 1, started 2");
        UnityWebRequest.Server[url] = file(5);
        Is("version 5 is good, and the one before stays", runs(go(5, 0)) + all("*wasm-event-*").Length, "5, asked 12");
        Is("the next start has it", runs(go(5, 0)) + Lines(), "5, asked 0" + Kept("event", 5));
        Is("with Highest Version the team takes it back without a new number", runs(go(1, 1)), "1, asked 0");
        Is("and forward again", runs(go(1, 0)), "5, asked 0");

        const string ended = "Error: WebAssembly: event.wasm: could not start it: version ";
        dies(new[] { 5 });
        Is(
            "the game ended in the start of 5: once without it",
            runs(go(5, 0)) + Lines(),
            "1, asked 0"
                + Kept("event", 5)
                + Field(" | ")
                + ended
                + "5 ended the last time. The next start tries it again"
                + " | Warning: WebAssembly: event.wasm: version 5 did not start, so version 1 runs"
        );
        Is("then again", all("trial-*").Length + runs(go(5, 0)), "05, asked 0");
        dies(new[] { 5, 1 });
        three = go(5, 0);
        Is(
            "it ended in the one before too: the server gives 5 again, which is not started: once with nothing",
            runs(three) + three.Error.Contains("version 5 ended the last time"),
            "nothing, asked 1True"
        );
        Is("then again, too", all("trial-*").Length + runs(go(5, 0)), "05, asked 0");
        UnityWebRequest.Server[url] = file(6);
        dies(new[] { 6 });
        Is("it ended in one that the server gave", runs(go(6, 0)), "5, asked 1");
        dies(new[] { 6 });
        UnityWebRequest.Server[url] = file(5);
        Is("and then the server has another one", runs(go(6, 0)), "nothing, asked 1");
        Is("which is wanted", runs(go(5, 0)), "5, asked 0");
        dies(new int[0]);
        foreach (string left in all("trial-*"))
            File.Delete(left);
        Scene.Clear();
        var again = new GameObject().AddComponent<WasmBehaviour>();
        var beside = new GameObject().AddComponent<WasmBehaviour>();
        foreach (WasmBehaviour b in new[] { again, beside })
        {
            (b.Source, b.Place, b.SignedName, b.StartFunction) = (WasmSource.Url, url, "event", "start");
            b.Imports.Add("game", "seen", ":", c => 0);
            // Unity calls Start of both before Update of the first.
            Scene.Send(b, "Start");
            b.HasStarted = true;
        }
        Frames(1);
        Is(
            "two of them in one frame",
            again.Call("version") + " " + beside.Call("version") + Lines(),
            "5 5" + Kept("event", 5) + Field(" | ") + Kept("event", 5)
        );
        again = new GameObject().AddComponent<WasmBehaviour>();
        (again.Source, again.Place, again.SignedName) = (WasmSource.Url, url, "event");
        again.Imports.Add("game", "seen", ":", c => 0);
        again.Started += x => UnityEngine.Object.Destroy(x);
        Frames(1);
        Is("an object that goes in the middle of a trial", all("trial-*").Length, 0);

        // A phone puts the app to the back before the player can end it, and that is no fault of the version.
        again = new GameObject().AddComponent<WasmBehaviour>();
        (again.Source, again.Place, again.SignedName) = (WasmSource.Url, url, "event");
        again.Imports.Add("game", "seen", ":", c => 0);
        int marked = -1;
        again.Started += x =>
        {
            Scene.Return(true);
            marked = all("trial-*").Length;
        };
        Frames(1);
        Is("the app goes to the back in the middle of a trial", marked, 0);

        // A kept one that does not start any more, such as after an update of the app.
        string name = Path.GetFileName(all("wasm-event-*").First());
        name = name.Substring(0, name.Length - 2);
        var loader = new Loader("persistent", null);
        loader.Keep(name, 6, file(6));
        Is("the kept one ends: the one before, and nobody is asked", runs(go(1, 0)), "5, asked 0");
        foreach (string left in all("*wasm-event-*"))
            File.Delete(left);
        loader.Keep(name, 6, file(6));
        UnityWebRequest.Server[url] = file(1);
        Is("the kept one ends, and there is none before: the server", runs(go(1, 0)), "1, asked 1");
        Is("and what it gave stays", runs(go(1, 0)) + Lines(), "1, asked 0" + Kept("event", 1));
        foreach (string left in all("*wasm-event-*"))
            File.Delete(left);
        loader.Keep(name, 5, file(5));
        UnityWebRequest.Server[url] = file(5);
        dies(new[] { 5 });
        three = go(5, 0);
        Is(
            "the game ended in the only one, and the server has the same: it does not run now",
            runs(three)
                + three.Error.EndsWith("version 5 ended the last time. The next start tries it again")
                + all("trial-*").Length,
            "nothing, asked 1True0"
        );
        Is("and at the next start it does", runs(go(5, 0)), "5, asked 0");
        foreach (string left in all("*wasm-event-*"))
            File.Delete(left);
        loader.Keep(name, 4, file(4));
        UnityWebRequest.Server[url] = file(6);
        Is(
            "two tries and not a third",
            runs(go(1, 0)) + ", started " + started + ", " + Lines().Split(" | ").Length,
            "nothing, asked 1, started 2, " + (2 + Field(".").Length)
        );
        // Version 2 asks the game for the next one in the middle of its frame. That one is on trial then, and the call of version 2 says nothing about it.
        foreach (string left in all("*wasm-event-*"))
            File.Delete(left);
        loader.Keep(name, 2, file(2));
        loader.Keep(name, 4, file(4));
        Scene.Clear();
        three = new GameObject().AddComponent<WasmBehaviour>();
        (three.Source, three.Place, three.SignedName) = (WasmSource.Url, url, "event");
        (three.HighestVersion, three.FrameFunction) = (2, "frame");
        three.Imports.Add("game", "seen", ":", c =>
        {
            if (three.HighestVersion == 2)
            {
                three.HighestVersion = 0;
                three.Load();
            }
            return 0;
        });
        Frames(4);
        Is("a bad version that the old one asked for", three.Call("version"), 2);
        UnityWebRequest.Server[url] = file(5);
        foreach (string left in all("*wasm-event-*"))
            File.Delete(left);
        Is(
            "a server with one above Highest Version",
            runs(go(1, 1)) + Lines(),
            "nothing, asked 1Error: WebAssembly: event.wasm: could not load it from https://example.com/event.wasm: it is version 5, and Highest Version is 1"
        );
        // A module that does nothing in its frames was good when the first one is over.
        Scene.Clear();
        three = new GameObject().AddComponent<WasmBehaviour>();
        (three.Source, three.Place, three.SignedName) = (WasmSource.Url, url, "event");
        three.Imports.Add("game", "seen", ":", c => 0);
        Frames(4);
        Is("kept without a Frame Function", all("*wasm-event-*").Length + " " + all("trial-*").Length, "1 0");
        // What the device keeps belongs to the server, on whichever path the game asks it.
        Lines();
        foreach (
            string place in new[] { "https://example.com/other/path/event.wasm", "https://test.example.com/event.wasm" }
        )
        {
            UnityWebRequest.Server[place] = file(1);
            UnityWebRequest.Asked = 0;
            three = new GameObject().AddComponent<WasmBehaviour>();
            (three.Source, three.Place, three.SignedName) = (WasmSource.Url, place, "event");
            three.Imports.Add("game", "seen", ":", c => 0);
            Frames(4);
            Is("kept for " + place, runs(three), place.Contains("test") ? "1, asked 1" : "5, asked 0");
            UnityWebRequest.Server.Remove(place);
        }
        // Its first frame takes longer than one of the game, and nobody knows yet how it ends.
        foreach (string left in all("*wasm-event-*"))
            File.Delete(left);
        Scene.Clear();
        UnityWebRequest.Server[url] = file(7);
        three = new GameObject().AddComponent<WasmBehaviour>();
        (three.Source, three.Place, three.SignedName) = (WasmSource.Url, url, "event");
        (three.FrameFunction, three.MillisecondsPerFrame) = ("frame", 0.0001f);
        three.Imports.Add("game", "seen", ":", c => 0);
        Frames(4);
        Is(
            "in the middle of its first frame",
            all("wasm-event-*").Length + " " + all("trial-*").Length + three.Error,
            "0 1"
        );
        foreach (string left in all("*wasm-event-*"))
            File.Delete(left);
        Scene.Clear();
    }
#endif

    static void Prints()
    {
        WasmBehaviour b = Make("wasi", "", "_start");
        Frames(1);
#if !WASM_NO_WASI
        Is("what a program prints", Lines(), "wasi: one | wasi: twö | Warning: wasi: threebad");
        // Somebody who only drops the file on the component saw an empty Console.
        Make("wasi");
        Frames(1);
        Is(
            "a program that nothing starts",
            Lines(),
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            "Warning: WebAssembly: wasi: it is a program with a main, and nothing starts it. Write _start into Start Function"
#else
            ""
#endif
        );
        b = Make("wasi");
        b.Started += x => Lines();
        Frames(1);
        Is("a program for the C# of the game", Lines(), "");
        b = Make("wasi", "_start");
        b.LinesPerFrame = 1;
        Frames(3);
        Is(
            "no more lines in a frame than allowed",
            Lines(),
            "wasi: one | Error: WebAssembly: wasi: could not call _start, which is not called any more: Exit: the program ended itself with 0 | Warning: wasi: 2 more lines in one frame are not shown. Lines Per Frame of the component is the limit"
        );
        Make("exit3", "", "_start");
        Frames(1);
        Is(
            "a program that ends with 3",
            Lines().EndsWith("Error: WebAssembly: exit3: could not call _start: Exit: the program ended itself with 3"),
            true
        );
        Make("nofile", "", "_start");
        Frames(1);
        Is(
            "a program that wanted a file",
            Lines(),
            "Error: WebAssembly: nofile: could not call _start: Exit: the program ended itself with 1"
                + Field(
                    " | Warning: WebAssembly: nofile: did it want a file? It has no file system. settings.md of the package, Files of a program, says how to give it one"
                )
        );
#elif UNITY_EDITOR || DEVELOPMENT_BUILD
		Is("without WASI", Lines(), "Error: WebAssembly: wasi: could not start it: Unlinkable: unknown import: wasi_snapshot_preview1.fd_write. This is WASI: take the class Wasi or Services. plugins/languages/alone of the repository puts it into the program, or Project Settings > WebAssembly has the tick \"WASI\"");
#else
        Is(
            "without WASI",
            Lines(),
            "Error: WebAssembly: wasi: could not start it: Unlinkable: unknown import: wasi_snapshot_preview1.fd_write. This is WASI: take the class Wasi or Services"
        );
#endif
    }

    // A program that asks for nothing but what the component has by itself, as alone.mjs makes them: it prints, and a stack of its own goes on in the middle.
    static void Alone()
    {
#if !WASM_NO_SERVICES && !WASM_NO_STACKS
        Make("alone", "", "_start");
        Frames(1);
        Is("a program that a server brings", Lines(), "alone: one | alone: two");
        // The game's own function goes before that of the component.
        WasmBehaviour b = Make("alone", "", "_start");
        string own = "";
        b.Imports.Add("app", "move", "iiiil:i", c => (own += c.Text(1)).Length);
        Frames(1);
        Is("with a function of the game", own + Lines(), "one\ntwo\n");
        b = Make("ends", "", "_start");
        b.LinesPerFrame = 1;
        Frames(2);
        Is(
            "no more lines of it than allowed, and one without an end",
            Lines(),
            "ends: one | Warning: ends: 2 more lines in one frame are not shown. Lines Per Frame of the component is the limit"
        );
        Make("ends", "", "file");
        Frames(1);
        Is(
            "one that wants a file, and its last words",
            Lines(),
            "Warning: ends: two | ends: three | Error: WebAssembly: ends: could not call file: Exit: the program ended itself with 1"
                + Field(
                    " | Warning: WebAssembly: ends: did it want a file? It has no file system. settings.md of the package, Files of a program, says how to give it one"
                )
        );
        // A trap has nothing to do with a file, and a game with a Make knows what it gives.
        Make("ends", "", "breaks");
        Frames(1);
        Is("a trap", Lines().Contains("did it want a file"), false);
        Make("ends", "", "file").Make = (module, imports, store) => new Instance(module, imports, store);
        Frames(1);
        Is("a program with a Make", Lines().Contains("did it want a file"), false);
        // One that only ends, and one that asks for a file with functions of the game.
        Make("leaves", "", "_start");
        Frames(1);
        Is(
            "a program that only ends",
            Lines(),
            "Error: WebAssembly: leaves: could not call _start: Exit: the program ended itself with 2"
        );
        b = Make("nofile", "", "_start");
        b.Imports.Add("wasi_snapshot_preview1", "path_open", null, c => 44);
        b.Imports.Add("wasi_snapshot_preview1", "proc_exit", null, c =>
            throw new WasmTrap(TrapKind.Exit, "the program ended itself", null, c.Int(0))
        );
        Frames(1);
        Is("WASI from the game", Lines().Contains("the program ended itself with 1"), true);
        Make("ends", "", "long");
        Frames(1);
        Is("a line without an end is cut", Lines().Split('|').Length, 2);
#endif
    }

    // A folder for each plugin, from the component: what stays, what a kill loses, who has which, and what the Console says when it does not work.
    static void Keeps()
    {
#if !WASM_NO_SERVICES && !WASM_NO_FILES
        string[] on(string name) =>
            Directory.GetFiles("persistent", name + ".*").Select(Path.GetFileName).OrderBy(x => x).ToArray();
        WasmBehaviour plugin(string asset, Action<WasmBehaviour> with = null)
        {
            WasmBehaviour one = Make(asset);
            with?.Invoke(one);
            Frames(2);
            return one;
        }
        void end(WasmBehaviour one)
        {
            UnityEngine.Object.Destroy(one.gameObject);
            Frames(1);
        }
        void lose(WasmBehaviour one)
        {
            const BindingFlags inside = BindingFlags.Instance | BindingFlags.NonPublic;
            object services = typeof(WasmBehaviour).GetField("services", inside).GetValue(one);
            foreach (FileStream file in (FileStream[])typeof(Services).GetField("disk", inside).GetValue(services))
                file?.Dispose();
        }
        // The system ends the app without a word, and lets go of its files.
        void kill()
        {
            foreach (WasmBehaviour one in Scene.All.OfType<WasmBehaviour>())
                lose(one);
            Scene.Clear();
        }
        // Of the folder, which is no open number then, and of the file in it.
        const int noFolder = -8,
            noFile = -44;

        // One with no file system, as nobody gave the module.
        WasmBehaviour b = plugin("keeps");
        Is(
            "no file system",
            b.Call("keep", 1) + " " + b.Call("kept") + " " + on("files-*").Length,
            noFolder + " " + noFolder + " 0"
        );
        end(b);
        // It brings one. Nobody wrote a line of C# for it.
        b = plugin("keeps-own");
        Is("an empty folder", b.Call("kept"), noFile);
        Is("it writes", b.Call("keep", 7) + " " + b.Call("shut"), "1 0");
        end(b);
        b = plugin("keeps-own");
        Is("the next start has it", b.Call("kept"), 7);
        Is("on the device", string.Join(" ", on("files-*")), "files-keeps-own.0 files-keeps-own.1 files-keeps-own.2");
        // What it closed outlives a kill, and what it wrote without that only when the app went to the background before. 0: the new file is there, and empty.
        kill();
        b = plugin("keeps-own");
        Is("killed after it closed the file", b.Call("kept"), 7);
        b.DeleteFiles();
        b.Call("keep", 8);
        kill();
        b = plugin("keeps-own");
        Is("killed in the front", b.Call("kept"), 0);
        b.DeleteFiles();
        b.Call("keep", 9);
        Scene.Return(true);
        kill();
        b = plugin("keeps-own");
        Is("killed in the background", b.Call("kept"), 9);
        b.Call("keep", 10);
        end(b);
        b = plugin("keeps-own");
        Is("a scene that ends closes it", b.Call("kept"), 10);
        b.Call("keep", 11);
        Loads(b);
        Is("and so does another start", b.Call("kept"), 11);

        // A second one of the same plugin at the same time has no files, and the Console says so.
        Lines();
        WasmBehaviour second = plugin("keeps-own");
        long got = second.Call("kept");
        Frames(1);
        string says = Lines();
        Is("two at once", got < 0 && got != noFolder && got != noFile, true);
        Is(
            "and the Console says it",
            says.Split('|').Length
                + " "
                + says.StartsWith("Warning: WebAssembly: keeps-own: the files in ")
                + " "
                + says.Contains("files-keeps-own."),
            "1 True True"
        );
        Is("the first one goes on", b.Call("kept"), 11);
        end(second);
        second = plugin("keeps-own", x => x.FolderName = "Another One");
        Is("with a name of its own", second.Call("kept") + " " + on("files-another-one").Length, noFile + " 3");
        end(second);

        // The game or the player deletes it, while it runs and when it does not.
        b.Call("keep", 12);
        Is(
            "deleted while it runs",
            b.DeleteFiles() + " " + on("files-keeps-own").Length + " " + b.Call("kept"),
            "True 0 " + noFile
        );
        Is("what it had open is closed", b.Call("keep", 13) < 0 && b.Call("shut") < 0, true);
        Is("and it goes on", b.Call("keep", 13), 1);
        end(b);
        void fresh()
        {
            foreach (string one in on("files-*"))
                File.Delete("persistent/" + one);
        }
        fresh();
        b = plugin("keeps-own");
        Is("deleted when it does not run", b.Call("kept"), noFile);
        end(b);
        fresh();

        // The file system of the game, and a name for each way.
        File.Copy(Path.Combine(modules, "files.wasm"), "Assets/files.wasm", true);
        var system = (WasmFile)Import("Assets/files.wasm");
        void named(string what, string wanted, Action<WasmBehaviour> with)
        {
            b = plugin("keeps", x =>
            {
                x.Files = system;
                with(x);
            });
            Is(
                what,
                b.Call("keep", 1) + " " + string.Join(" ", on("files-*")),
                "1 " + wanted + ".0 " + wanted + ".1 " + wanted + ".2"
            );
            end(b);
            fresh();
        }
        named("the name of the asset", "files-keeps", x => { });
        named("a name that the game gives", "files-my-saves-2", x => x.FolderName = "My_Saves{2");
        foreach (string file in new[] { "shop.2.wasm", "Shop.3.wasm" })
        {
            File.Copy(Path.Combine(modules, "keeps.wasm"), "persistent/" + file, true);
            named("the same for each version: " + file, "files-shop", x =>
            {
                x.Source = WasmSource.File;
                x.Place = file;
            });
            File.Delete("persistent/" + file);
        }
        named("the name that it is signed for", "files-event", x => x.SignedName = "event");

        // How much, and none.
        b = plugin("keeps-own", x => x.FolderMegabytes = 1);
        Is("a megabyte", b.Call("fill", 900000) + " " + b.Call("fill", 1100000), "900000 -51");
        end(b);
        fresh();
        b = plugin("keeps-own", x => x.FolderMegabytes = 0);
        Is("none", b.Call("kept") + " " + on("files-keeps-own").Length, noFolder + " 0");
        end(b);
        // A module that opens no files makes none, also when the game has a file system.
        b = Make("leaves", "", "_start");
        b.Files = system;
        Frames(1);
        Is("one that only prints", on("files-*").Length, 0);
        end(b);

        // A device that refuses: the plugin hears an error, the game goes on, and one line says why.
        Lines();
        Directory.CreateDirectory("persistent/files-keeps-own.0");
        b = plugin("keeps-own");
        Is("a device that refuses", b.Call("keep", 1) < 0, true);
        Frames(1);
        Is("says why", Lines().StartsWith("Warning: WebAssembly: keeps-own: the files in "), true);
        b.LinesPerFrame = 0;
        b.Call("keep", 1);
        Is("no more lines than the component allows", Lines(), "");
        Is("nor can it be deleted", b.DeleteFiles(), false);
        end(b);
        Directory.Delete("persistent/files-keeps-own.0");
        // It refuses when the app goes: the game hears it in the Console, and nothing else ends.
        b = plugin("keeps-own");
        b.Call("keep", 1);
        lose(b);
        Lines();
        Scene.Return(true);
        Is(
            "what does not get there",
            Lines().StartsWith("Warning: WebAssembly: keeps-own: what it wrote is not on the disk: "),
            true
        );
        end(b);
        // A program that has files and ends with an error did not look for a file system.
        b = Make("ends", "", "file");
        b.Files = system;
        Frames(1);
        Is("no hint for one that has files", Lines().Contains("did it want a file"), false);
        end(b);
        Lines();
        fresh();
#endif
    }

    // How deep a module may go into itself: the numbers of the component.
    static void Deep()
    {
        string into(int calls, Action<WasmBehaviour> with)
        {
            WasmBehaviour b = Make("deep");
            with(b);
            Frames(1);
            try
            {
                return b.Call("deep", calls) + "";
            }
            catch (WasmTrap e)
            {
                return e.Message;
            }
        }
        const string no = "call stack exhausted";
        Is("as deep as at first", into(8000, b => { }) + " " + into(9000, b => { }), "8000 " + no);
        Is("the game allows more", into(300000, b => (b.Depth, b.Registers) = (400000, 4000000)), "300000");
        Is(
            "one of the two alone",
            into(300000, b => b.Depth = 400000) + ", " + into(300000, b => b.Registers = 4000000),
            no + ", " + no
        );
        Is("less", into(100, b => b.Depth = 50), no);
        Is("more steps than a number can have", into(100, b => b.MillionSteps = 1e13f), 100);
        Lines();
        Make("deep", "", "down");
        Frames(1);
        Is(
            "what the Console says",
            Lines().Split('\n')[0],
            "Error: WebAssembly: deep: could not call down: Limit: "
                + no
                + Field(
                    ". Look for a function that calls itself without an end. If there is none, raise Depth and Registers of the component"
                )
        );
        Is(
            "it counts as memory",
            into(300000, b => (b.Depth, b.Registers, b.MemoryMegabytes) = (1 << 30, 1 << 30, 2))
                .Contains("Limits.Bytes"),
            true
        );
        Lines();
    }

    // app.sleep: the plugin waits and the game goes on, and where a call cannot wait it ends at once.
    static void Rests()
    {
#if !WASM_NO_SERVICES && !WASM_NO_PAUSE
        const long ms = 1000000;
        var watch = new Stopwatch();
        int until(Func<bool> done)
        {
            int count = 0;
            for (; !done() && watch.Elapsed.TotalSeconds < 20; count++)
            {
                Scene.Frame();
                System.Threading.Thread.Sleep(1);
            }
            return count;
        }
        WasmBehaviour b = Make("rests", "frame");
        Frames(2);
        long before = b.Call("frames"),
            first = 0,
            second = 0;
        watch.Restart();
        b.Begin("nap", (call, error) => first = watch.ElapsedMilliseconds, 60 * ms);
        b.Begin("nap", (call, error) => second = watch.ElapsedMilliseconds, 20 * ms);
        int frames = until(() => first > 0 && second > 0);
        Is("two sleep, as long as they said", first >= 55 && second >= 15 && first < 5000, true);
        Is("the game goes on meanwhile", frames > 5 && b.Call("frames") - before > 5, true);
        watch.Restart();
        Is("a call that cannot wait", b.Call("nap", 3600000 * ms) + " " + (watch.ElapsedMilliseconds < 1000), "1 True");
        bool isDone = false;
        b.Begin("nap", (call, error) => isDone = error == null, 0);
        b.Begin("nap", (call, error) => isDone &= error == null, -5);
        Frames(1);
        Is("no time is no wait", isDone, true);
        // What hears of the app cannot wait either: the system gives it a moment.
        watch.Restart();
        Scene.Return(true);
        Scene.Return(false);
        Is("nor when the app goes", b.Call("heard") + " " + (watch.ElapsedMilliseconds < 1000), "3 True");
        // Its end, in the middle of a sleep.
        string end = "";
        b.Begin("nap", (call, error) => end += error?.Message, 3600000 * ms);
        Frames(2);
        Loads(b);
        Frames(2);
        Is(
            "one that sleeps and starts anew",
            end + " " + (b.Call("frames") > 0) + Lines(),
            "rests is loaded anew True"
        );
        end = "";
        b.Begin("nap", (call, error) => end += error?.Message, 3600000 * ms);
        Frames(2);
        UnityEngine.Object.Destroy(b.gameObject);
        Frames(2);
        Is("one that sleeps and ends", end + Lines(), "rests is gone");
        // In the function of each frame, and at the start when that may take frames.
        b = Make("rests", "slow");
        Frames(1);
        watch.Restart();
        frames = until(() => b.Call("frames") >= 3);
        Is("each frame sleeps 20 ms", frames > 3 && watch.ElapsedMilliseconds >= 35, true);
        UnityEngine.Object.Destroy(b.gameObject);
        foreach (float each in new[] { 0, 2f })
        {
            b = Make("rests", "", "start");
            b.StartMillisecondsPerFrame = each;
            bool hasStarted = false;
            b.Started += x => hasStarted = true;
            watch.Restart();
            until(() => hasStarted);
            Is("a start that sleeps, " + each, watch.ElapsedMilliseconds >= 40, each > 0);
            UnityEngine.Object.Destroy(b.gameObject);
            Scene.Frame();
        }
        Is("without a word", Lines(), "");
#endif
    }

    // What happens to the app, for a module that has a function for it: docs/doors.md.
    static void Happens()
    {
        var heard = new List<long>();
        Func<string> all = () =>
        {
            string text = string.Join(" ", heard);
            heard.Clear();
            return text;
        };
        Func<string, WasmBehaviour> make = name =>
        {
            foreach (WasmBehaviour old in Scene.All.OfType<WasmBehaviour>().ToArray())
                UnityEngine.Object.Destroy(old);
            Frames(1);
            all();
            WasmBehaviour one = Make(name);
            one.Imports.Add("game", "heard", "i:", c =>
            {
                heard.Add(c.Int(0));
                return 0;
            });
            one.Imports.Add("game", "again", ":", c =>
            {
                one.Load();
                return 0;
            });
            one.Imports.Add("game", "ask", ":i", c => 7);
            return one;
        };
        WasmBehaviour b = make("hears");
        Scene.Return();
        Frames(2);
        Scene.Return();
        Is("Unity says at the start that the app is in front", all(), "");
        Scene.Return(true);
        Is("it goes to the background", all(), "1");
        Scene.Return();
        Is("it is back", all(), "2");
        Application.RunShort();
        Is("memory is short", all(), "3");
        Loads(b);
        Is("another one takes its place", all(), "4");
        b.Call("leave");
        Frames(1);
        Is("one that asked for that itself", all(), "");
        UnityEngine.Object.Destroy(b);
        Frames(1);
        Application.RunShort();
        Is("its object goes", all(), "4");
        Is("and nothing is said", Lines(), "");

        // A name as components have them, and a function that means something else.
        b = make("hears-2");
        Frames(2);
        Scene.Return(true);
        Is("app-event", all(), "1");
        b = make("hears-3");
        Frames(2);
        Scene.Return(true);
        Is("another type", all() + b.Error + Lines(), "");

        // 20 million steps, and what the game calls itself has its own limit after it.
        const string no = "Error: WebAssembly: hears: could not call app_event, which is not called any more: ";
        b = make("hears");
        b.FrameFunction = "frame";
        b.MillionSteps = 500;
        Frames(2);
        b.Call("mode", 2, 1);
        Scene.Return(true);
        long turns = b.Instance.Call("turns");
        Is("one without an end", turns > 1000000 && turns < 20000000, true);
        Is("and the Console", Lines().StartsWith(no + "Limit: out of fuel") && b.Error != null, true);
        heard.Clear();
        b.Instance.Call("work", turns * 2);
        Is("and the game's own call", all(), "200");
        b.Call("mode", 0, 1);
        Scene.Return();
        Is("after its error it hears no more", all(), "");
        Frames(1);
        Is("and its frames go on", all(), "100");
        b = make("hears");
        Frames(2);
        b.Call("mode", 1, 1);
        Loads(b);
        Is("an error in the last call", Lines().Split('\n')[0] + (b.Instance != null), no + "Trap: unreachableTrue");
        b.MillionSteps = 0.001f;
        b.Call("mode", 2, 1);
        Scene.Return(true);
        Is("a plugin with fewer steps", b.Call("turns") < 1000, true);
        Lines();
        b = make("hears");
        b.FrameFunction = "breaks";
        Frames(2);
        Scene.Return(true);
        Is("after another error", all(), "");
        Lines();

#if !WASM_NO_PAUSE
        // Calls that stand in the middle of their work.
        b = make("hears");
        Pending asked = null;
        b.Imports.Add("game", "ask", ":i", c =>
        {
            asked = c.Later();
            return 0;
        });
        b.FrameFunction = "frame";
        b.MillisecondsPerFrame = 0.001f;
        Frames(2);
        b.Call("mode", 0, 100000);
        Frames(1);
        heard.Clear();
        Frames(1);
        Scene.Return(true);
        Is("the frame ends first", all(), "100 1");
        Scene.Return();
        Is("and it is back", all(), "2");
        b.FrameFunction = "";
        Loads(b);
        heard.Clear();
        int over = 0;
        // So little time for a frame that a call does not begin in each one.
        Action begins = () =>
        {
            while (!b.Instance.Begin("turns").IsWaiting)
                Frames(1);
        };
        b.Begin("work", (call, error) => over++, 100000);
        begins();
        Scene.Return(true);
        Scene.Return();
        Application.RunShort();
        Is("a call of Begin stands in the middle", over + all(), "0");
        for (int i = 0; i < 1000 && over == 0; i++)
            Frames(1);
        Frames(2);
        Is("it hears that it is back when that is over, once", all(), "200 2");
        b.Begin("ask", null);
        while (asked == null)
            Frames(1);
        Scene.Return(true);
        Is("a call that waits for the game holds nothing up", all(), "1");
        asked.Done(300);
        while (heard.Count == 0)
            Frames(1);
        Is("and goes on", all(), "300");
        b.Begin("work", null, 100000);
        begins();
        UnityEngine.Object.Destroy(b);
        Frames(1);
        Is("no last call in the middle of another", all() + Lines(), "");
#endif
        Scene.Clear();
    }

    // Downloads that something else gets in the way of: the app sleeps, the device refuses, the name is none.
    static void Disturbed()
    {
#if !WASM_NO_URL && !WASM_NO_LOADER
        const string url = "https://example.com/event.wasm";
        byte[] file = File.ReadAllBytes(Path.Combine(modules, "event5.wasm")),
            next = File.ReadAllBytes(Path.Combine(modules, "event1.wasm"));
        Action<WasmBehaviour, bool> sleeps = (one, isPaused) =>
            typeof(WasmBehaviour)
                .GetMethod("OnApplicationPause", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(one, new object[] { isPaused });
        Func<string, string, WasmBehaviour> from = (place, name) =>
        {
            WasmBehaviour one = From(WasmSource.Url, place, "", name);
            one.Imports.Add("game", "seen", ":", c => 0);
            return one;
        };
        // The network went while the app slept: it asks once more by itself.
        UnityWebRequest.Server[url] = file;
        UnityWebRequest.IsDown = true;
        UnityWebRequest.Asked = 0;
        WasmBehaviour b = from(url, "");
        b.Load();
        sleeps(b, true);
        sleeps(b, false);
        UnityWebRequest.IsDown = false;
        Frames(4);
        Is("a download over a sleep", (b.Instance != null) + " " + UnityWebRequest.Asked + " " + Lines(), "True 2 ");
        // A name that no file can have.
        b = from(url, "Not a name");
        Frames(3);
        Is("a name that cannot be kept", b.Error != null && b.Error.Contains("a name has small letters"), true);
        Lines();
        // An address without a folder is the server too.
        UnityWebRequest.Server["https://example.com"] = file;
        b = from("https://example.com", "event");
        Frames(3);
        string kept = Directory.GetFiles("persistent", "*wasm-event-*").Select(Path.GetFileName).Single();
        Is("kept from a short address", (b.Instance != null) + " " + kept.Contains("wasm-event-"), "True True");
        // Where its mark would stand there is a folder: it runs without one.
        string mark = "persistent/trial-1" + kept.Substring(0, kept.LastIndexOf('.'));
        foreach (string left in Directory.GetFiles("persistent", "*wasm-event-*"))
            File.Delete(left);
        Directory.CreateDirectory(mark + "/x");
        UnityWebRequest.Server["https://example.com"] = next;
        b = from("https://example.com", "event");
        Frames(3);
        Is("a device that takes no mark", (b.Instance != null) + " " + Lines(), "True ");
        Directory.Delete(mark, true);
        foreach (string left in Directory.GetFiles("persistent", "*wasm-event-*"))
            File.Delete(left);
        UnityWebRequest.Server.Remove("https://example.com");
        UnityWebRequest.Server.Remove(url);
        Scene.Clear();
#endif
    }

    // A module with a connection of its own, to a server in this program: to those of the field Servers, and it ends with the module.
    static void Connects()
    {
#if !WASM_NO_SERVICES && !WASM_NO_PAUSE && WASM_SOCKETS && !UNITY_WEBGL
        var server = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        server.Start();
        int port = ((System.Net.IPEndPoint)server.LocalEndpoint).Port,
            ended = 0;
        var echoes = new System.Threading.Thread(() =>
        {
            try
            {
                for (; ; System.Threading.Interlocked.Increment(ref ended))
                    using (System.Net.Sockets.Socket one = server.AcceptSocket())
                        try
                        {
                            var b = new byte[10];
                            for (int count; (count = one.Receive(b)) > 0; )
                                one.Send(b, 0, count, System.Net.Sockets.SocketFlags.None);
                        }
                        // It went without reading its answer.
                        catch (System.Net.Sockets.SocketException) { }
            }
            catch (System.Net.Sockets.SocketException) { }
        })
        {
            IsBackground = true,
        };
        echoes.Start();
        // Frames until this is so, or for some seconds.
        void Until(Func<bool> done)
        {
            for (int i = 0; i < 3000 && !done(); i++)
            {
                Frames(1);
                System.Threading.Thread.Sleep(1);
            }
        }
        WasmBehaviour Talks(string[] servers, out string came)
        {
            WasmBehaviour b = Make("connects");
            if (servers != null)
                b.Servers = servers;
            string said = null;
            b.Started += x =>
                x.Begin("talk", (call, error) => said = error != null ? error.Message : call.Result + "", port);
            Until(() => said != null);
            came = said + " " + Lines();
            return b;
        }
        foreach (string way in new[] { "gone", "anew" })
        {
            WasmBehaviour b = Talks(null, out string came);
            Is("a module connects by itself", came, "4 ");
            int before = System.Threading.Volatile.Read(ref ended);
            if (way == "gone")
                UnityEngine.Object.Destroy(b.gameObject);
            else
                b.Load();
            Until(() => System.Threading.Volatile.Read(ref ended) > before);
            Is("its connection ends with it, " + way, System.Threading.Volatile.Read(ref ended) - before, 1);
            // The one that began anew has talked again.
            if (way == "anew")
                UnityEngine.Object.Destroy(b.gameObject);
            Frames(1);
            Lines();
        }
        Talks(new[] { "127.0.0.1:" + port }, out string listed);
        Is("to one of the list", listed, "4 ");
        string no = "-10013 Warning: WebAssembly: connects: the module may not send this: the server 127.0.0.1:" + port;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        no += ". Servers of the component does not have it: write its name there, or * for any";
#endif
        foreach (string[] servers in new[] { new string[0], new[] { "api.example.com", "https://127.0.0.1" } })
        {
            Talks(servers, out string refused);
            Is("to one that is not on the list", refused, no);
        }
        server.Stop();
        Scene.Clear();
#elif !WASM_NO_SERVICES && !WASM_NO_PAUSE
        WasmBehaviour b = Make("connects");
        string said = "";
        b.Started += x => x.Begin("talk", (call, error) => said = call.Result + "", 80);
        Frames(3);
        Is("a game without sockets", said + " " + Lines(), "-52 ");
#endif
    }

    // A module that asks a server by itself: only those of the field Servers.
    static void Asks()
    {
#if !WASM_NO_SERVICES && !WASM_NO_PAUSE
        Func<string[], string> gold = servers =>
        {
            WasmBehaviour b = Make("asks");
#if !WASM_NO_HTTP && !WASM_NO_URL
            b.Servers = servers;
#endif
            string said = "it did not end";
            b.Started += x => x.Begin("gold", (call, error) => said = error != null ? error.Message : call.Result + "");
            Frames(9);
            return said + " " + Lines();
        };
#if !WASM_NO_HTTP && !WASM_NO_URL
        UnityWebRequest.Server["https://api.example.com/gold"] = System.Text.Encoding.UTF8.GetBytes("12 gold\n");
        UnityWebRequest.Cookies.Clear();
        // Cookies go before the request, when its head is there, and at the end.
        Is(
            "a module asks a server of the list",
            gold(new[] { "other.example.com", "api.example.com" })
                + " | "
                + UnityWebRequest.LastHeaders
                + " | "
                + UnityWebRequest.LastRedirects
                + " | "
                + string.Join(" ", UnityWebRequest.Cookies),
            "200 asks: 12 gold | x-a: b | 0 | api.example.com api.example.com api.example.com"
        );
        // A component that nobody touched asks any server, and one from a scene of before keeps its empty list.
        WasmBehaviour fresh = Make("asks");
        string answered = "";
        WasmBehaviour other = Make("test");
        Frames(1);
        Is(
            "the network is there before the first request of a module that can ask, and beside no other",
            Scene.All.Count(c => c is UnityHttp && c.gameObject == fresh.gameObject)
                + " "
                + Scene.All.Count(c => c is UnityHttp && c.gameObject == other.gameObject),
            "1 0"
        );
        fresh.Begin("gold", (call, error) => answered = call.Result + "");
        Frames(9);
        Is(
            "a component that nobody touched",
            string.Join(",", fresh.Servers) + " " + answered + " " + Lines(),
            "* 200 asks: 12 gold"
        );
        UnityWebRequest.Asked = 0;
        string where = "";
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        where = ". Servers of the component does not have it: write its name there, or * for any";
#endif
        string no =
            "-16 Warning: WebAssembly: asks: the module may not send this: the server https://api.example.com"
            + where
            + " 0";
        Is("without a list", gold(new string[0]) + " " + UnityWebRequest.Asked, no);
        Is("one that is not on it", gold(new[] { "example.com" }) + " " + UnityWebRequest.Asked, no);
        Is("any without TLS", gold(new[] { "http://*" }) + " " + UnityWebRequest.Asked, no);
        WasmBehaviour plain = Make("asks");
        Frames(1);
        plain.Http.Refused("the server http://a.example");
        Is(
            "one without TLS says what would let it out",
            Lines(),
            "Warning: WebAssembly: asks: the module may not send this: the server http://a.example"
                + where.Replace("or * for any", "or http://* for any without TLS")
        );
        // A new line in the Inspector is empty.
        string line = "";
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        line =
            "Warning: WebAssembly: asks: a line of Servers is no server and allows nothing: \"\". Write api.example.com, or api.example.com:8443, or * for any";
#endif
        Is(
            "an empty line",
            gold(new[] { "", "http://" }) + " " + UnityWebRequest.Asked,
            no.Replace("-16 ", "-16 " + (line.Length > 0 ? line + " | " : ""))
        );
        Is(
            "an empty line beside a server",
            gold(new[] { "api.example.com", "" }),
            "200 " + (line.Length > 0 ? line + " | " : "") + "asks: 12 gold"
        );
        // One that is refused again and again has the room of its own lines, and no more.
        WasmBehaviour often = Make("asks");
        often.LinesPerFrame = 10;
        Frames(1);
        for (int i = 0; i < 1000; i++)
            often.Http.Refused("this");
        Is("refused again and again, in the component", Debug.Lines.Count + "", "10");
        Lines();
        Frames(1);
        Is(
            "and how often",
            Lines(),
            "Warning: asks: 990 more lines in one frame are not shown. Lines Per Frame of the component is the limit"
        );
        // What a module does not want any more ends in the network too: closed, loaded anew, or gone with its object.
        UnityWebRequest.Server["https://api.example.com/gold"] = new byte[9000000];
        UnityWebRequest.Slow = true;
        UnityWebRequest.Aborted = 0;
        foreach (string way in new[] { "closed", "anew", "gone" })
        {
            WasmBehaviour slow = Make("asks");
            slow.Servers = new[] { "api.example.com" };
            slow.HttpRules.BytesReceived = 9000000;
            Frames(1);
            slow.Begin("gold", (call, error) => { });
            Frames(2);
            if (way == "closed")
                slow.Http.Clear();
            else if (way == "anew")
                slow.Load();
            else
                UnityEngine.Object.Destroy(slow.gameObject);
            Frames(2);
            Is("stopped: " + way, UnityWebRequest.Aborted + "", "1");
            UnityWebRequest.Aborted = 0;
        }
        // The network that a game made itself, on an object of its own, which goes away while the module stays.
        WasmBehaviour stays = Make("asks");
        UnityHttp mine = UnityHttp.Make(
            new GameObject(),
            new HttpRules { Hosts = new[] { "api.example.com" }, BytesReceived = 9000000 }
        );
        mine.Http.AddTo(stays.Imports);
        Frames(1);
        stays.Begin("gold", (call, error) => { });
        Frames(2);
        UnityEngine.Object.Destroy(mine.gameObject);
        Frames(2);
        Is("stopped with the network of the game", UnityWebRequest.Aborted + "", "1");
        UnityWebRequest.Aborted = 0;
        UnityWebRequest.Slow = false;
        UnityWebRequest.Server["https://api.example.com/gold"] = System.Text.Encoding.UTF8.GetBytes("12 gold\n");
        Lines();
        // The same component starts its module anew.
        WasmBehaviour twice = Make("asks");
        twice.Servers = new[] { "api.example.com" };
        Frames(1);
        Loads(twice);
        long came = 0;
        twice.Begin("gold", (call, error) => came = call.Result);
        Frames(9);
        Is(
            "after a second start",
            came + " " + Scene.All.Count(c => c is UnityHttp && c.gameObject == twice.gameObject),
            "200 1"
        );
        Lines();
        UnityWebRequest.IsDown = true;
        Is("without a network", gold(new[] { "api.example.com" }), "-4 ");
        UnityWebRequest.IsDown = false;
        Sends();
        UnityWebRequest.Server.Remove("https://api.example.com/gold");
#else
        Is("a game that asks no servers", gold(null), "-52 ");
#endif
#endif
    }

#if !WASM_NO_SERVICES && !WASM_NO_PAUSE && !WASM_NO_HTTP && !WASM_NO_URL
    // UnityHttp alone, as C# of a game has it: what goes to Unity, and what comes back.
    static void Sends()
    {
        UnityHttp net = UnityHttp.Make(new GameObject(), new HttpRules { Hosts = new[] { "api.example.com" } });
        Func<int, bool, string, string> ask = (code, isDown, value) =>
        {
            (UnityWebRequest.Code, UnityWebRequest.IsDown) = (code, isDown);
            WasiResponse came = null;
            net.Send(
                new WasiRequest
                {
                    Method = "POST",
                    Url = "https://api.example.com/" + (code == 404 ? "none" : "gold"),
                    Headers = new[] { "x-a", value, "x-none", "" },
                    Body = new byte[] { 65, 66 },
                    MaxBytes = code == 201 ? 3 : 100,
                    Seconds = 0.2,
                },
                x => came = x
            );
            Frames(3);
            (UnityWebRequest.Code, UnityWebRequest.IsDown) = (0, false);
            return came.Error != HttpError.None
                ? came.Error + ""
                : came.Status + " " + came.Body.Length + " " + string.Join(",", came.Headers);
        };
        UnityWebRequest.Sent.Clear();
        UnityWebRequest.Headers["x-b"] = "c";
        UnityWebRequest.Headers["x-u"] = "ü";
        Is("an answer with headers", ask(0, false, "b"), "200 8 x-b,c");
        Is(
            "what was sent",
            UnityWebRequest.Sent[0] + " " + UnityWebRequest.LastHeaders + " " + UnityWebRequest.LastTimeout,
            "AB x-a: b 1"
        );
        UnityWebRequest.Headers.Clear();
        Is("a page that is not there", ask(404, false, "b"), "404 0 ");
        Is("longer than allowed", ask(201, false, "b"), "AnswerTooLong");
        // Unity says of an answer that sends the program elsewhere that it is an error.
        Is(
            "elsewhere",
            string.Join(" ", new[] { 301, 302, 303, 307, 308, 309 }.Select(x => ask(x, true, "b").Split(' ')[0])),
            "301 302 303 307 308 Terminated"
        );
        UnityWebRequest.Cookies.Clear();
        net.KeepsCookies = true;
        net.Before = (q, request) => request.SetRequestHeader("x-key", "secret");
        ask(0, false, "b");
        Is(
            "a key that the module does not see, and cookies that stay",
            UnityWebRequest.LastHeaders + " " + UnityWebRequest.Cookies.Count,
            "x-a: b, x-key: secret 0"
        );
        Lines();
        Is("a header that Unity refuses", ask(0, false, "a(b"), "ProtocolError");
        Is(
            "and says so",
            Lines(),
            "Warning: Unity does not send a request of a plugin, for the header x-a: Header value contains invalid characters"
        );
        // An address that the rules take and Unity does not: an exception here would come out of the call of the module.
        HttpError odd = HttpError.None;
        net.Send(
            new WasiRequest
            {
                Method = "GET",
                Url = "https://[:::]/",
                Headers = new string[0],
                Seconds = 1,
            },
            x => odd = x.Error
        );
        Is(
            "an address that Unity refuses",
            odd + " " + Lines().Split(':')[1],
            "ProtocolError  Unity does not send a request of a plugin, for the address"
        );
        // The same for a request of a game's own C#: Stop ends it, and it answers.
        UnityWebRequest.Slow = true;
        UnityWebRequest.Server["https://api.example.com/gold"] = new byte[9000000];
        var long_ = new WasiRequest
        {
            Method = "GET",
            Url = "https://api.example.com/gold",
            Headers = new string[0],
            MaxBytes = 9000000,
            Seconds = 30,
        };
        odd = HttpError.None;
        net.Send(long_, x => odd = x.Error);
        Frames(1);
        long_.Stop();
        Frames(1);
        UnityWebRequest.Slow = false;
        Is("a request that the game stops", odd + " " + (long_.Stop == null), "Unavailable True");
        // An answer that the program takes as it comes: the head, each piece in the frame of its arrival, and the end or what broke it off.
        net.KeepsCookies = false;
        foreach (string end in new[] { "ends", "breaks", "stops", "is too much" })
        {
            UnityWebRequest.Live = new Queue<byte[]>();
            UnityWebRequest.Headers["x-b"] = "c";
            var parts = new List<string>();
            var live = new WasiRequest
            {
                Method = "GET",
                Url = "https://api.example.com/gold",
                Headers = new string[0],
                MaxBytes = 100,
                Seconds = 5,
                Part = x =>
                {
                    parts.Add(
                        x.Status + string.Join("=", x.Headers) + ":" + System.Text.Encoding.UTF8.GetString(x.Body)
                    );
                    return false;
                },
            };
            net.Send(live, x => parts.Add("end " + x.Error));
            string frames = UnityWebRequest.LastTimeout + " ";
            Action frame = () =>
            {
                Frames(1);
                frames += string.Join(" ", parts) + "; ";
                parts.Clear();
            };
            UnityWebRequest.Cookies.Clear();
            frame();
            frame();
            frame();
            frames += UnityWebRequest.Cookies.Count + " ";
            UnityWebRequest.Live.Enqueue(new byte[] { 65, 66 });
            UnityWebRequest.Live.Enqueue(new byte[] { 67 });
            frame();
            frame();
            UnityWebRequest.Live.Enqueue(new byte[end == "is too much" ? 101 : 0]);
            if (end == "breaks")
                UnityWebRequest.IsDown = true;
            else if (end == "stops")
                live.Stop();
            else if (end == "ends")
                UnityWebRequest.Live = null;
            frame();
            frame();
            UnityWebRequest.IsDown = false;
            UnityWebRequest.Live = null;
            // The head is complete in the frame behind the one that has its first line. Then its cookies go too.
            Is(
                "an answer in pieces that " + end,
                frames,
                "0 ; 200x-b=c:; ; 1 0:ABC; ; "
                    + (
                        end == "ends" ? "end None"
                        : end == "is too much" ? "end AnswerTooLong"
                        : "end Terminated"
                    )
                    + "; ; "
            );
        }
        // Nothing in the first frame, and then the head and its body at once.
        UnityWebRequest.Live = new Queue<byte[]>();
        UnityWebRequest.IsSilent = true;
        string atOnce = "";
        net.Send(
            new WasiRequest
            {
                Method = "GET",
                Url = "https://api.example.com/gold",
                Headers = new string[0],
                MaxBytes = 100,
                Seconds = 5,
                Part = x =>
                {
                    atOnce += x.Status + ":" + x.Body.Length + " ";
                    return true;
                },
            },
            x => atOnce += x.Error
        );
        Frames(2);
        atOnce += "| ";
        UnityWebRequest.IsSilent = false;
        UnityWebRequest.Live.Enqueue(new byte[3]);
        Frames(1);
        UnityWebRequest.Live = null;
        Frames(1);
        Is("the head and the body in one frame", atOnce, "| 200:0 0:3 None");
        UnityWebRequest.Headers.Clear();
        net.Http.Refused("this");
        Is("what the rules refuse", Lines(), "Warning: a plugin may not send this: this");
        for (int i = 0; i < 150; i++)
            net.Http.Refused(i < 50 ? new string('a', 200) : "b");
        int written = Debug.Lines.Count;
        Debug.Lines.Clear();
        Frames(1);
        Is(
            "refused again and again",
            written + " " + Lines(),
            "50 Warning: and 100 more that a plugin may not send, in one frame"
        );
        net.Http.Refused("this");
        Is("and in the next frame", Lines(), "Warning: a plugin may not send this: this");
        Scene.Clear();
    }
#endif

    // A module that needs a part: it runs with the part, and without it the importer says which tick is missing.
    static void Parts()
    {
        foreach (
            var (name, symbol, call, result) in new[]
            {
                (
                    "simd",
                    "WASM_NO_SIMD",
#if !WASM_NO_SIMD
                    5,
                    54
#else
                    -1,
                    0
#endif
                ),
                (
                    "tail",
                    "WASM_NO_TAIL_CALLS",
#if !WASM_NO_TAIL_CALLS
                    100000,
                    7
#else
                    -1,
                    0
#endif
                ),
                (
                    "exceptions",
                    "WASM_NO_EXCEPTIONS",
#if !WASM_NO_EXCEPTIONS
                    0,
                    0
#else
                    -1,
                    0
#endif
                ),
            }
        )
        {
            WasmBehaviour b = WasmBehaviour.Create(new GameObject(), Asset(name));
            string said = Lines();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (call < 0)
                Is(
                    name + " without its tick",
                    said,
                    "Import error: Assets/"
                        + name
                        + ".wasm: Malformed: the module needs a part that "
                        + symbol
                        + " took out of this build. It is the tick \""
                        + Array.Find(WasmSettings.Parts, p => p.Symbol == symbol).Name
                        + "\" in Project Settings > WebAssembly"
                );
#endif
            if (call < 0)
                continue;
            Frames(1);
            Is(name + " with its tick", said + Lines() + (call > 0 ? b.Call("f", call) : 0), result);
        }
    }

    // A module of tools/lower with objects of its own.
    static void Translated()
    {
        WasmBehaviour b = WasmBehaviour.Create(new GameObject(), Asset("translated"));
        string said = Lines();
        Frames(1);
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
        b.Call("churn", 100);
        Is("translated, with its tick", said + Lines() + b.Call("keep", 10) + " " + b.Call("sum"), "110 110");
#elif UNITY_EDITOR
        Is(
            "translated, without its tick, at the import",
            said,
            "Import error: Assets/translated.wasm: Unlinkable: the module was translated by tools/lower, and WASM_NO_LOWERED took what it needs out of this build. It is the tick \"Translated modules\" in Project Settings > WebAssembly"
        );
        Is(
            "and in the game",
            Lines(),
            "Error: WebAssembly: translated: could not start it: Unlinkable: unknown import: lower.clean. Imports.Add has to give it as \"iii:i\". tools/lower translated it: it needs the tick \"Translated modules\" in Project Settings > WebAssembly"
        );
#else
        Is(
            "translated, without its tick",
            Lines(),
            "Error: WebAssembly: translated: could not start it: Unlinkable: unknown import: lower.clean. Imports.Add has to give it as \"iii:i\""
        );
#endif
    }

    // What a server may send to a game that is out: the game wrote nothing for either.
    static void Later()
    {
#if !WASM_NO_STACKS
        WasmBehaviour tasks = WasmBehaviour.Create(new GameObject(), Asset("tasks"));
        Frames(1);
        Is("a plugin that brings tasks", tasks.Call("run"), 1234);
#endif
#if !WASM_NO_LOWERED && !WASM_NO_PIECES && !WASM_NO_PAUSE
        WasmBehaviour b = WasmBehaviour.Create(new GameObject(), Asset("threads"));
        Frames(1);
        Is("a program for threads", b.Call("lock") + " " + b.Call("lock"), "0 1");
        string said = "";
        b.Begin("sleep", (call, error) => said = error != null ? error.Message : "" + call.Result);
        for (int i = 0; i < 2000 && said == ""; i++)
        {
            Frames(1);
            System.Threading.Thread.Sleep(1);
        }
        Is("and a wait of it, over some frames", said, "2");
#endif
    }

    static void Continues()
    {
#if !WASM_NO_SNAPSHOTS
        WasmBehaviour b = Make("test", "frame", "start");
        Frames(5);
        byte[] state = b.Instance.Save();
        b = Make("test", "frame");
        b.Make = (module, imports, store) => Instance.FromState(state, module, imports, store);
        Frames(2);
        Is("goes on from a saved state", b.Call("begun") + " " + b.Call("frames"), "101 7");
#endif
    }

    // A game loads a module again.
    // A module that makes code while it runs, in a game without a line of C# for it.
    static void Joins()
    {
        WasmBehaviour make(string frame = "", string start = "")
        {
            WasmBehaviour one = Make("joins1", frame, start);
            one.Imports.Add("game", "ask", ":i", c => 41);
            return one;
        }
        // A language that came later, and translates its programs on the device. Without the part it walks through them.
        WasmBehaviour b = Make("language", "frame", "play");
        Frames(100);
        string said = Lines();
        Is(
            "a language that translates, " + said,
            said.Contains(
#if WASM_NO_JOIN
                "language: this app joins nothing, so it walks"
#else
                " times as fast"
#endif
            )
                + " "
                + (b.Call("rounds") >= 99)
                + " "
                + b.Call("wrong")
                + b.Error,
            "True True 0"
        );
        b = make();
        Frames(1);
#if WASM_NO_JOIN
        Is("without the part a module hears that", b.Call("has") + " " + (int)b.Call("plus") + Lines(), "0 -52");
#else
        Is("a module that joins one", b.Call("has") + " " + b.Call("plus") + " " + b.Call("call", 3, 10), "1 1 15");
        Is("and what it joined uses the functions of the game", b.Call("asks") + " " + b.Call("call", 4, 0), "2 42");
        Is("and lets go", b.Call("leave", 1) + Ends(() => b.Call("call", 3, 10)) + b.Call("call", 4, 0), "0Trap42");
        b = make();
        b.Joins = false;
        Frames(1);
        Is("the switch of the component", b.Call("has") + " " + (int)b.Call("plus") + Lines(), "0 -52");

        // In each frame, for an hour at 60: nothing stays.
        b = make("frame");
        Scene.Frame();
        Frames(10);
        long sum = b.Call("sum"),
            used = b.Instance.Store.BytesUsed;
        const int hour = 216000;
        for (int i = 0; i < hour; i++)
            Scene.Frame();
        Is(
            "a module that joins in each frame for an hour",
            (b.Instance.Store.BytesUsed - used) + " " + (b.Call("sum") - sum) + b.Error,
            "0 " + hour * 5
        );

        // A second load begins anew, also in the middle of a function that was joined.
        int asked = 0;
        b = make("", "prepare");
        b.Imports.Add("game", "ask", ":i", c =>
        {
            if (++asked == 1)
                b.Load();
            return 41;
        });
        Frames(1);
        b.Call("asks");
        Instance before = b.Instance;
        Is("a joined function in which the game loads another module", b.Call("call", 4, 0), 42);
        Frames(1);
        Is(
            "that one begins anew",
            (b.Instance != before) + " " + b.Call("asks") + " " + b.Call("call", 4, 0) + b.Error,
            "True 2 42"
        );

#if !WASM_NO_PAUSE
        // One that waits for the game in a joined function while the function for each frame joins others, and lets go of it.
        b = make("frame");
        Pending answer = null;
        b.Imports.Add("game", "ask", ":i", c =>
        {
            answer = c.Later();
            return 0;
        });
        Frames(1);
        long id = b.Call("asks");
        string got = "";
        b.Begin("call", (call, error) => got += error == null ? call.Result + "" : error.Message, 4, 0);
        Frames(3);
        Is("a joined function that waits stays", b.Call("leave", id), 1);
        sum = b.Call("sum");
        Frames(50);
        answer.Done(41);
        Frames(2);
        Is(
            "and goes on with its own code",
            got + " " + (b.Call("sum") - sum) + " " + b.Call("leave", 0) + b.Error,
            "42 260 0"
        );
        // The same, and its component goes: nobody goes on.
        foreach (bool isLoaded in new[] { true, false })
        {
            b.Call("asks");
            got = "";
            b.Begin("call", (call, error) => got += error == null ? call.Result + "" : error.Message, 4, 0);
            Frames(2);
            Pending old = answer;
            if (isLoaded)
                Loads(b);
            else
                UnityEngine.Object.Destroy(b.gameObject);
            Frames(2);
            string late = "";
            try
            {
                old.Done(41);
            }
            catch (Exception e)
            {
                late = e.GetType().Name;
            }
            Is(
                "a module that ends while a joined function waits, " + isLoaded,
                got + " " + late,
                "joins1 " + (isLoaded ? "is loaded anew" : "is gone") + " " + late
            );
        }
#endif

#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        // The first start joined something, and a state has none of it: so each start is a first one, and says why.
        for (int i = 0; i < 2; i++)
        {
            b = make();
            var s = b.gameObject.AddComponent<WasmSavedStart>();
            s.Functions = new[] { "prepare" };
            Frames(1);
            Is(
                "a saved start of a module that joined something, " + i,
                s.WasRestored + " " + b.Call("call", 3, 10) + Lines(),
                "False 15Warning: WebAssembly: joins1: could not save its start, so the next one takes as long: the module joined others to itself, and a state has only its own things. It has to let them go first"
            );
        }
#endif
#if !WASM_NO_URL && !WASM_NO_LOADER
        // A new version joins in its first frame and ends, so the one before starts in its place, with nothing of it.
        const string url = "https://example.com/joins.wasm";
        foreach (int version in new[] { 1, 2 })
        {
            UnityWebRequest.Server[url] = File.ReadAllBytes(Path.Combine(modules, "joins" + version + ".wasm"));
            Scene.Clear();
            Lines();
            b = From(WasmSource.Url, url, "", "joins", version);
            b.Imports.Add("game", "ask", ":i", c => 41);
            Frames(version == 1 ? 3 : 5);
        }
        Is(
            "a version that joined something and ended, and the one before",
            b.Call("plus")
                + " "
                + b.Call("call", 3, 10)
                + " "
                + Lines().Contains("version 2 did not start, so version 1 runs"),
            "1 15 True"
        );
#endif
#endif
        Lines();
    }

#if !WASM_NO_JOIN
    static string Ends(Action a)
    {
        try
        {
            a();
            return "";
        }
        catch (WasmTrap e)
        {
            return e.Kind + "";
        }
    }
#endif

    static void Anew()
    {
        Scene.Clear();
        Lines();
        int started = 0;
        WasmBehaviour b = Make("test", "frame", "start");
        b.Started += x => started++;
        Frames(3);
        b.Load();
        Frames(1);
        Is("again from the front", b.Call("frames") + " " + started + Lines(), "1 2");
        b = Make("test", "none");
        Frames(1);
        bool failed = b.Error != null;
        b.FrameFunction = "frame";
        b.Load();
        Frames(1);
        Is("after an error", failed + " " + b.Error + b.Call("frames"), "True 1");
        b = Make("test", "frame");
        b.Load();
        started = 0;
        b.Started += x => started++;
        Frames(2);
        // Who listens then hears of it at once, and not a second time.
        Is("before its Start", b.Call("frames") + " " + started, "2 1");
#if !WASM_NO_WASI
        Lines();
        b = Make("wasi", "", "_start");
        Frames(1);
        string once = Lines();
        Loads(b);
        Is("a program again", Lines(), once);
#endif
#if !WASM_NO_URL
        const string url = "https://example.com/late.wasm";
        b = From(WasmSource.Url, url);
        Frames(3);
        UnityWebRequest.Server[url] = File.ReadAllBytes(Path.Combine(modules, "test.wasm"));
        Scene.Return();
        Frames(3);
        Is("a download that failed, when the app comes back", AtLeast(3, b.Call("frames")) + b.Error, "3");
        UnityWebRequest.Asked = 0;
        Scene.Return();
        b.Load();
        b.Load();
        Frames(3);
        Is("two at a time: only the last counts", UnityWebRequest.Asked + " " + b.Call("frames") + b.Error, "2 3");
#endif
#if !WASM_NO_PAUSE
        b = Make("calls", "frame");
        int calls = 0;
        b.Imports.Add("game", "ask", ":i", c =>
        {
            if (++calls == 1)
                b.Load();
            return 1;
        });
        b.FrameFunction = "again";
        Frames(2);
        // The rest of the call of before is gone with its instance.
        Is("from its own call for a frame", calls + " " + b.Error, "2 ");
#endif
        Lines();
    }

    static void Listeners()
    {
        int started = 0;
        Action<WasmBehaviour> count = x => started++;
        WasmBehaviour b = Make("test");
        b.Started += count;
        b.Started += count;
        b.Started -= count;
        Frames(1);
        b.Started += null;
        Is("one who listens no more, and nobody who listens later", started + Lines(), "1");
        // A module that did not start says so to who calls it, and Start does not load it again.
        b = Make("test", "none");
        b.Load();
        string said = Lines();
        Frames(1);
        try
        {
            b.Call("frames");
            Is("a call of a module that did not start", "no exception", "");
        }
        catch (InvalidOperationException e)
        {
            Is("a call of a module that did not start", "Error: " + e.Message == said.Split(" | ")[0], true);
        }
        Is("it is not loaded a second time", Lines(), "");
        // A start function that ends the program: with 0 all is well.
        foreach (int code in new[] { 0, 3 })
        {
            b = WasmBehaviour.Create(new GameObject(), Asset("test"));
            b.StartFunction = "frame";
            b.Imports.Add("game", "add", "ii:i", c =>
                throw new WasmTrap(TrapKind.Exit, "the program ended itself", null, code)
            );
            Frames(1);
            Is(
                "a start function that ends with " + code,
                (b.Instance != null) + Lines(),
                code == 0
                    ? "True"
                    : "FalseError: WebAssembly: test: could not call frame: Exit: the program ended itself with 3"
            );
        }
        b = WasmBehaviour.Create(new GameObject(), Asset("test"));
        b.StartFunction = "frame";
        b.Imports.Add("game", "add", "ii:i", c => throw new InvalidCastException("mine"));
        Frames(1);
        Is(
            "an exception of the game in a start function",
            Lines().StartsWith("Error: WebAssembly: test: could not call frame: System.InvalidCastException: mine"),
            true
        );
    }

    // All copies of an asset share one module, and nothing else.
    static void Copies()
    {
        WasmFile file = Asset("test");
        WasmBehaviour Copy(string frame = "frame", int by = 1)
        {
            WasmBehaviour made = WasmBehaviour.Create(new GameObject(), file);
            made.FrameFunction = frame;
            made.Imports.Add("game", "add", "ii:i", c => c.Int(0) + c.Int(1) * by);
            return made;
        }
        WasmBehaviour a = Copy();
        Frames(3);
        WasmBehaviour b = Copy("frame", 10);
        Frames(2);
        Is(
            "two copies have one module",
            a.Instance.Module == b.Instance.Module && b.Instance.Module == file.Module,
            true
        );
        Is(
            "and each its own state and its own functions of the game",
            AtLeast(5, a.Call("frames")) + " " + b.Call("frames"),
            "5 20"
        );
        // The same bytes in two assets: a trap says which one it was.
        File.Copy("Assets/test.wasm", "Assets/other.wasm", true);
        var other = (WasmFile)Import("Assets/other.wasm");
        WasmBehaviour c = WasmBehaviour.Create(new GameObject(), other);
        c.Imports.Add("game", "add", "ii:i", x => x.Int(0) + x.Int(1));
        Frames(1);
        Is("the same bytes in two assets", c.Instance.Module == a.Instance.Module, false);
#if !WASM_NO_TRACES
        foreach (WasmBehaviour one in new[] { c, a })
            try
            {
                one.Call("frame_third");
                one.Call("frame_third");
                one.Call("frame_third");
            }
            catch (WasmTrap e)
            {
                Is("where it trapped", e.Calls.Contains("at " + one.ModuleName + ":"), true);
            }
#endif
#if !WASM_NO_PAUSE
        // One that ends in the middle of a call leaves nothing to the others.
        WasmBehaviour d = Copy("");
        Frames(1);
        d.Begin("forever", null);
        Frames(2);
        UnityEngine.Object.Destroy(d.gameObject);
        b = Copy();
        Frames(2);
        Is("after a copy that was stopped in the middle", b.Call("frames") + " " + b.Call("begun"), "2 100");
#endif
#if !WASM_NO_SNAPSHOTS
        byte[] state = b.Instance.Save();
        Frames(3);
        a = Copy();
        Frames(1);
        a.Instance.Restore(state);
        Frames(1);
        c = Copy();
        Frames(1);
        Is(
            "a copy whose state was restored, the one before it and the one after it",
            AtLeast(4, a.Call("frames")) + " " + AtLeast(8, b.Call("frames")) + " " + c.Call("frames"),
            "4 8 1"
        );
#endif
        // An import in the editor puts other bytes into the same object. Who runs stays with the old ones.
        a = Copy("");
        Frames(1);
        PocketWasm.Module old = a.Instance.Module;
        file.bytes = Asset("newer").bytes;
        b = Copy("");
        Frames(1);
        Is("another version of the asset", b.Call("loop", 3) + " " + a.Call("loop", 3), "7 29824");
        Is("who runs has its module", a.Instance.Module == old && b.Instance.Module != old, true);
#if WASM_BROWSER
        b = Copy("");
        b.Make = (module, imports, store) => new Instance(module, imports, store);
        Frames(1);
        Is("a Make in a game with the browser's engine has its own", b.Instance.Module == file.Module, false);
#endif
        file.bytes = new byte[] { 1, 2, 3 };
        file.isChecked = false;
        foreach (int time in new[] { 1, 2 })
            try
            {
                Is("a file that is no module, time " + time, file.Module, "an error");
            }
            catch (WasmTrap e)
            {
                Is("a file that is no module, time " + time, e.Kind, "Malformed");
            }
        Is("nothing in the Console", Lines(), "");
    }

    // Files say their version and their name, also without a signature.
    static void Versions()
    {
#if !WASM_NO_LOADER
        Func<string, string, int, int, string> load = (file, name, lowest, highest) =>
        {
            var b = new GameObject().AddComponent<WasmBehaviour>();
            (b.Source, b.Place) = (WasmSource.File, Path.Combine(modules, file + ".wasm"));
            (b.SignedName, b.LowestVersion, b.HighestVersion) = (name, lowest, highest);
            b.Imports.Add("game", "seen", ":", c => 0).Add("game", "add", "ii:i", c => 0);
            Frames(1);
            string start = "Error: WebAssembly: " + file + ".wasm: could not load it: ",
                said = Lines();
            return said.StartsWith(start) ? said.Substring(start.Length) : (b.Instance != null) + said;
        };
        Is("version 5 where 5 is the lowest and the highest", load("event5", "event", 5, 5), "True");
        Is("without a name", load("event5", "", 0, 0), "True");
        Is("too new", load("event5", "event", 0, 4), "it is version 5, and Highest Version is 4");
        Is("too old", load("event5", "event", 6, 0), "it is version 5, and Lowest Version is 6");
        Is("another name", load("event5", "shop", 0, 0), "the file says that it is \"event\" and not \"shop\"");
        Is("no version, and none is asked for", load("test", "event", 0, 0), "True");
        Is(
            "no version where one is asked for",
            load("test", "event", 1, 0),
            "Lowest Version is 1, and the file does not say its version: node tools/sign.mjs about NAME VERSION IN.wasm OUT.wasm"
        );
#endif
    }

    // What the Console says besides, in the editor and in a build for development.
    static void Hints()
    {
        foreach (
            var (file, says, hint) in new[]
            {
#if WASM_NO_SIMD
                (
                    "simd",
                    "the module needs a part that WASM_NO_SIMD took out of this build",
                    ". Project Settings > WebAssembly has a tick for each part"
                ),
#endif
                (
                    "component",
                    "unknown binary version: a component, for ComponentFile and WASM_COMPONENTS",
#if WASM_COMPONENTS
                    ". This field takes modules: start a component in C#, with new ComponentFile(file.Bytes)"
#else
                    ". Project Settings > WebAssembly has the tick \"Component Model\", or make a module of it when you publish it: docs/publish-component.md"
#endif
                ),
            }
        )
        {
            From(WasmSource.File, Path.Combine(modules, file + ".wasm"));
            Frames(1);
            Is(
                "a hint for " + file,
                Lines(),
                "Error: WebAssembly: " + file + ".wasm: could not load it: Malformed: " + says + Field(hint)
            );
        }
        // A program with a main that nothing calls, and the ways to call it.
        const string start =
            "Warning: WebAssembly: program: it is a program with a main, and nothing starts it. Write _start into Start Function";
        WasmBehaviour.Create(new GameObject(), Asset("program"));
        Frames(1);
        Is("a main that nothing calls", Lines(), Field(start));
        WasmBehaviour.Create(new GameObject(), Asset("program")).FrameFunction = "_start";
        Frames(2);
        Is("a main as the function for a frame", Lines(), "");
        WasmBehaviour.Create(new GameObject(), Asset("program")).Started += x => x.Call("_start");
        Frames(1);
        Is("a main that the game calls", Lines(), "");
        // A module without _initialize whose first start has nothing to do.
        var saves = WasmBehaviour.Create(new GameObject(), Asset("program")).gameObject.AddComponent<WasmSavedStart>();
        Frames(1);
#if WASM_NO_SNAPSHOTS || WASM_NO_SAVED_START
        const string never =
            "Warning: WebAssembly: program: saved starts are not in this game, so it begins from the front each time. Project Settings > WebAssembly has the tick \"Saved starts\"";
        Is("a saved start of nothing", saves.WasRestored + Lines(), "False" + Field(never));
#else
        Is("a saved start of nothing", saves.WasRestored + Lines(), "False");
#endif
        WasmBehaviour.Create(new GameObject(), Asset("names")).StartFunction = "none";
        Frames(1);
        string said = Lines();
        Is(
            "many long names are cut",
            said.Contains("it exports a name of twenty 10, ")
                + " "
                + said.EndsWith(" ...")
                + " "
                + (said.Split(" | ").Last().Length < 600),
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            "True True True"
#else
            "False False True"
#endif
        );
    }

    // What somebody changes while the game plays.
    static void Changes()
    {
#if UNITY_EDITOR
        WasmBehaviour b = Make("test", "frame");
        Frames(2);
        b.FrameFunction = "frame_float";
        Frames(1);
        const string changed =
            "Warning: WebAssembly: test: Frame Function has changed and counts from the next Load(), or press Play again";
        Is("another Frame Function, once", Lines(), changed);
        b.FrameFunction = "frame_double";
        Frames(1);
        Is("and not for each letter", Lines() + b.Call("frames"), "4");
        // One that failed since has no function to compare.
        b = Make("test", "frame");
        Frames(1);
        b.StartFunction = "none";
        Loads(b);
        b.FrameFunction = "frame_float";
        Lines();
        Frames(1);
        Is("another Frame Function after an error", Lines(), "");
        // "Recompile And Continue Playing": Unity makes a new object, which has only what it can save.
        const BindingFlags own = BindingFlags.Instance | BindingFlags.NonPublic;
        b = Make("test", "frame");
        FieldInfo loaded = typeof(WasmBehaviour).GetField("hasLoaded", own),
            same = typeof(WasmBehaviour).GetField("isSame", own);
        Frames(1);
        MethodInfo enable = typeof(WasmBehaviour).GetMethod("OnEnable", own);
        enable.Invoke(b, null);
        Is("switched off and on", Lines(), "");
        bool isSaved = loaded.GetCustomAttribute<NonSerializedAttribute>() == null && (bool)loaded.GetValue(b);
        same.SetValue(b, false);
        enable.Invoke(b, null);
        Is(
            "the code was compiled anew",
            isSaved + Lines(),
            "TrueWarning: WebAssembly: test: the code was compiled while the game played, and the module is gone: press Play again"
        );
#endif
        // The function for a frame has the game load another module, and throws then: that is not about the other one.
        WasmBehaviour one = WasmBehaviour.Create(new GameObject(), Asset("test"));
        one.FrameFunction = "frame";
        int calls = 0;
        one.Imports.Add("game", "add", "ii:i", c =>
        {
            if (++calls > 1)
                return 5;
            one.Load();
            throw new InvalidCastException("mine");
        });
        try
        {
            Frames(1);
            Is("an exception behind Load", "none", "");
        }
        catch (TargetInvocationException e)
        {
            Is("an exception behind Load", e.InnerException.Message, "mine");
        }
        Frames(1);
        Is("the new one has its frames", one.Error + one.Call("frames") + Lines(), "5");
#if !WASM_NO_PAUSE
        // The same, and the other one does not start. The rest of the call is gone with its module.
        one = Make("calls", "again");
        one.MillisecondsPerFrame = 0.0001f;
        one.Imports.Add("game", "ask", ":i", c =>
        {
            one.StartFunction = "none";
            one.Load();
            return 0;
        });
        Frames(3);
        string said = Lines();
        Is(
            "a module that does not start, from the call of another one",
            (one.Instance == null)
                + " "
                + said.StartsWith("Error: WebAssembly: calls: could not call none")
                + said.Contains("not called any more"),
            "True TrueFalse"
        );
        // A function for a frame that waits for the game lets a call in.
        one = Make("calls", "ask");
        Pending asks = null;
        one.Imports.Add("game", "ask", ":i", c =>
        {
            asks = c.Later();
            return 0;
        });
        Frames(2);
        Is("a call beside one that waits", one.Call("count") + Lines() + (asks != null), "0True");
#endif
    }

#if !WASM_NO_PAUSE
    // A window begins a call that takes many frames, and goes.
    static void Begins()
    {
        Func<string, WasmBehaviour> calls = frame =>
        {
            Scene.Clear();
            Lines();
            WasmBehaviour b = Make("calls", frame);
            b.Imports.Add("game", "ask", ":i", c =>
            {
                asked = c.Later();
                return 0;
            });
            b.MillisecondsPerFrame = 1000;
            return b;
        };
        string said = "";
        Action<Execution, Exception> say = (call, error) => said += call.Result + " " + error?.Message + "; ";
        Func<Action, string> end = act =>
        {
            try
            {
                act();
                return "";
            }
            catch (Exception e)
            {
                return e.Message;
            }
        };
        Func<int> done = () =>
        {
            int frames = 0;
            for (; said == "" && frames < 5000; frames++)
                Frames(1);
            return frames;
        };
        const int large = 3000000;

        WasmBehaviour one = calls("frame");
        Is("before the start", end(() => one.Begin("solve", say, 5)), "calls is not loaded yet: use Started");
        Frames(1);
        Is("a function that is not there", end(() => one.Begin("none", say)).Length > 0, "True");
        one.Begin("solve", say, 5);
        one.Begin("solve", null, 5);
        Is("nothing runs before the next frame", said, "");
        Frames(1);
        Is("a short one", said + Lines(), "5 ; ");

        said = "";
        one.Begin("solve", say, large);
        one.MillisecondsPerFrame = 0.2f;
        Frames(1);
        Is(
            "nobody else enters while it stands in the middle",
            end(() => one.Call("count")).Contains("a paused call stands in the middle of its work"),
            "True"
        );
        Is("it takes many frames, and not more than its time in each", done() > 3, "True");
        Is("its result", said, large + " ; ");
        said = "";
        long count = one.Call("count") + 1; // the first of these frames
        one.Begin("solve", null, large);
        Frames(2);
        one.MillisecondsPerFrame = 1000;
        one.Begin("solve", (call, error) => said = call.Result + one.Call("count") - count + "", 7);
        Frames(1);
        // The function for a frame waited, so it is called before the next one begins.
        Is("the next one does not go in front", said, "");
        Frames(1);
        Is("and comes behind", said + Lines(), "8");

        said = "";
        one.Begin("fail", say);
        one.Begin("solve", say, 2);
        Frames(1);
        Is(
            "one that fails, and the next",
            said + Lines().Split('\n')[0],
            "0 unreachable; 2 ; Error: WebAssembly: calls: could not call fail: Trap: unreachable"
        );
        said = "";
        one.MillionStepsForLongWork = 1;
        one.MillisecondsPerFrame = 0.2f;
        one.Begin("solve", say, large);
        Is("the steps are for all of its frames", done() > 0, "True");
        Is(
            "and an error",
            said.Contains("one call took more than Million Steps For Long Work of") && Lines().Contains("call solve"),
            "True"
        );
        Is("the others go on", end(() => one.Call("count")), "");

        // One that waits for the game lets the others in.
        said = "";
        one.MillionStepsForLongWork = 500;
        one.MillisecondsPerFrame = 1000;
        one.Begin("ask", say);
        Frames(1);
        one.Begin("solve", say, 3);
        count = one.Call("count");
        Frames(1);
        Is("while one waits", said + (one.Call("count") - count), "3 ; 1");
        asked.Done(8);
        Frames(1);
        Is("the answer", said, "3 ; 8 ; ");

        said = "";
        one.MillisecondsPerFrame = 0.2f;
        one.Begin("solve", say, large);
        one.Begin("solve", say, 1);
        Frames(1);
        UnityEngine.Object.Destroy(one.gameObject);
        Is("its component goes", said + end(() => one.Call("count")) + Lines(), "0 calls is gone; 0 calls is gone; ");

        // The module asks the game in the middle of such a call, and the game loads it anew, or takes it away.
        foreach (bool goes in new[] { false, true })
        {
            one = calls("frame");
            bool isFirst = true;
            one.Imports.Add("game", "ask", ":i", c =>
            {
                if (isFirst && goes)
                    UnityEngine.Object.Destroy(one.gameObject);
                else if (isFirst)
                    one.Load();
                isFirst = false;
                return 0;
            });
            said = "";
            Frames(1);
            one.Begin("again", say);
            one.Begin("solve", say, 4);
            Frames(1);
            string why = goes ? "is gone" : "is loaded anew";
            Is("its component " + why + " in a call", said + Lines(), "0 calls " + why + "; 0 calls " + why + "; ");
            if (!goes)
                Is("and the new one has its frames", AtLeast(0, one.Call("count")) + one.Error, "0");
        }

        // As a coroutine whose window has closed.
        one = calls("frame");
        Frames(1);
        one.Instance.Begin("solve", large).RunFor(0.1);
        Frames(30);
        Is(
            "a call that nobody runs any more",
            Lines(),
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            "Warning: WebAssembly: calls: frame is not called, because a call that another script began stands in the middle of its work for 5 seconds. Use Begin of this component, which goes on when the object of the script ends"
#else
            ""
#endif
        );
        // One that this component began and that waits for the same is no other script that goes on.
        one = calls("frame");
        Frames(1);
        one.Instance.Begin("solve", large).RunFor(0.1);
        one.Begin("solve", say, 3);
        Frames(30);
        Is(
            "a call that nobody runs any more, in front of one of the component",
            Lines().Split(". ")[0],
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            "Warning: WebAssembly: calls: frame is not called, because a call that another script began stands in the middle of its work for 5 seconds"
#else
            ""
#endif
        );
        // Who hears of the end of a call begins the next one, which waits for the next frame.
        one = calls("frame");
        Frames(1);
        said = "";
        one.Begin("solve", (call, error) => one.Begin("solve", say, 3), 1);
        Frames(1);
        Is("a call that begins at the end of another one", said, "");
        Frames(1);
        Is("comes with the next frame", said + Lines(), "3 ; ");
        // Who hears of the end of a call throws, or takes the component away.
        one = calls("frame");
        Frames(1);
        said = "";
        one.Begin("solve", (call, error) => throw new InvalidCastException("mine"), 1);
        one.Begin("solve", say, 2);
        Frames(1);
        Is("an exception in done", said + Lines().Split('\n')[0], "2 ; Exception: mine");
        said = "";
        one.Begin("solve", (call, error) => UnityEngine.Object.Destroy(one.gameObject), 1);
        one.Begin("solve", say, 2);
        Frames(1);
        Is("the component goes in done", said + Lines(), "0 calls is gone; ");
        one = calls("frame");
        Frames(1);
        one.MillisecondsPerFrame = 0.01f;
        one.Begin("solve", say, large);
        Frames(30);
        Is("no word when it is its own", Lines(), "");
        Scene.Clear();
    }

    static Pending asked;
#endif

    // A start that takes many frames.
    static void Slowly()
    {
        Func<string, float, WasmBehaviour> slow = (start, milliseconds) =>
        {
            Scene.Clear();
            Lines();
            WasmBehaviour b = Make("slow", "frame", start);
            b.StartMillisecondsPerFrame = milliseconds;
            b.Imports.Add("game", "ask", ":i", c => 0);
            return b;
        };
        // How many frames it takes. Up to 20,000, and the other thread may wait for a processor.
        Func<Func<bool>, int> until = isDone =>
        {
            int frames = 1;
            for (Frames(1); !isDone() && frames < 20000; frames++)
            {
                System.Threading.Thread.Sleep(frames % 5 == 0 ? 1 : 0);
                Frames(1);
            }
            return frames;
        };
        Func<WasmBehaviour, int> goes = b => until(() => b.Instance != null || b.Error != null);
        int started = 0;
#if !WASM_NO_PAUSE
        WasmBehaviour one = slow("start", 0.2f);
        one.Started += b => started++;
        Frames(1);
        Is("after one frame it is on its way", (one.Instance == null) + one.Error + started, "True0");
        Is("a call that comes too early", Message(() => one.Call("count")), "slow is not loaded yet: use Started");
        int frames = goes(one);
        Is("a start in " + frames + " frames", frames > 5, "True");
        Is(
            "all of it was done once, and the first frame came behind it",
            one.Call("count") + " " + started + Lines(),
            "1101 1"
        );
        Frames(2);
        Is("and then it plays", one.Call("count"), 1103);
        one = slow("start", 0);
        Frames(1);
        Is("without the field one frame is enough", one.Call("count"), 1101);

        // All frames of a start have the steps of one call together.
        one = slow("start", 0.2f);
        one.MillionStepsForLongWork = 1;
        goes(one);
        Is(
            "more than Million Steps",
            one.Error.Split('.')[0],
            "WebAssembly: slow: could not start it: Limit: out of fuel: one call took more than Million Steps For Long Work of the component"
        );
        one = slow("breaks", 0.2f);
        goes(one);
        Is(
            "one that fails late",
            one.Error.Split('\n')[0],
            "WebAssembly: slow: could not call breaks: Trap: unreachable"
        );

        // It waits for the game, as a call with Begin can.
        one = slow("start", 0.2f);
        Pending asks = null;
        one.Imports.Add("game", "ask", ":i", c =>
        {
            asks = c.Later();
            return 0;
        });
        until(() => asks != null);
        Frames(20);
        Is("a start that waits", (one.Instance == null) + one.Error, "True");
        asks.Done(5);
        goes(one);
        Is("and goes on", one.Call("count"), 1106);

        // Its end, and another beginning, in the middle.
        one = slow("start", 0.2f);
        one.Started += b => started++;
        Frames(2);
        started = 0;
        one.Load();
        goes(one);
        Is("loaded anew in the middle", one.Call("count") + " " + started + Lines(), "1101 1");
        one = slow("start", 0.2f);
        one.Started += b => started++;
        Frames(2);
        UnityEngine.Object.Destroy(one.gameObject);
        Frames(50);
        Is("gone in the middle", started + " " + (one.Instance == null) + Lines(), "1 True");
#endif
        // Its own function of the game asks for that.
        foreach (float milliseconds in new[] { 0, 0.2f })
        foreach (bool fails in new[] { false, true })
        {
            WasmBehaviour b = slow("start", milliseconds);
            int asked = 0;
            started = 0;
            b.Started += x => started++;
            b.Imports.Add("game", "ask", ":i", c =>
            {
                if (asked++ > 0)
                    return asked;
                b.Load();
                if (fails)
                    throw new InvalidCastException("mine");
                return 0;
            });
            goes(b);
            Is(
                "loaded anew by itself, " + milliseconds + " " + fails,
                b.Call("count") + " " + started + b.Error + Lines(),
                "1103 1"
            );
        }

        // What the game does itself over many frames, or in one. It fails, or its object is gone or off, in the middle.
        foreach (float milliseconds in new[] { 0.2f, 0 })
        foreach (string how in new[] { "to its end", "fails", "gone", "off" })
        {
            WasmBehaviour b = slow("start", milliseconds);
            int steps = 0;
            started = 0;
            b.Started += x => started++;
            b.StartStep = (x, left) =>
            {
                Is("the time of a frame", milliseconds == 0 ? left > 1e9 : left < 0.21, "True");
                x.Call("frame");
                if (++steps == 2 && how == "fails")
                    throw new InvalidCastException("mine");
                return steps == 3;
            };
            until(() => steps >= 2);
            if (how == "gone")
                UnityEngine.Object.Destroy(b.gameObject);
            if (how == "off")
            {
                b.enabled = false;
                Frames(5);
                Is("off, it waits", steps + " " + started, "2 0");
                b.enabled = true;
            }
            if (how == "gone")
                Frames(20);
            else
                goes(b);
            bool isGood = how == "to its end" || how == "off";
            Is(
                "a start of the game, " + milliseconds + " " + how,
                steps
                    + " "
                    + started
                    + " "
                    + (isGood ? b.Call("count") - steps + "" : b.Instance + "")
                    + Lines().Split('\n')[0],
                isGood ? "3 1 1101"
                    : how == "gone" ? "2 0 "
                    : "2 0 Error: WebAssembly: slow: could not start it: System.InvalidCastException: mine"
            );
        }

        // In WebGL it is on its way then, for there is no other thread, and Start of the component comes after it.
        WasmBehaviour early = slow("start", 1000);
        int made = 0;
        early.Make = (module, imports, store) =>
        {
            made++;
            return new Instance(module, imports, store);
        };
        early.Load();
        goes(early);
        Is("Load before Start of the component starts it once", made, 1);

        // On another thread, also what is wrong there.
        File.Copy(Path.Combine(modules, "slow.wasm"), Path.Combine("persistent", "slow.wasm"), true);
        foreach (string file in new[] { "slow.wasm", "none.wasm", "text.wasm" })
        {
            WasmBehaviour b = slow("start", 1000);
            (b.Source, b.Place) = (WasmSource.File, file == "text.wasm" ? Path.Combine(modules, file) : file);
            b.Load();
#if UNITY_WEBGL && !UNITY_EDITOR
            Is(
                "a page has no other thread",
                typeof(WasmBehaviour).GetField("away", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(b)
                    == null,
                "True"
            );
#else
            Is("nothing is there at once", (b.Instance == null) + b.Error, "True");
#endif
            goes(b);
            Is(
                "read on another thread, " + file,
                b.Error == null ? b.Call("count") + Lines() : Lines().Split(": ")[3] + b.Instance,
                file == "slow.wasm" ? "1101" : "could not load it"
            );
        }
#if !UNITY_WEBGL || UNITY_EDITOR
        WasmBehaviour gone = slow("start", 1000);
        (gone.Source, gone.Place) = (WasmSource.File, "slow.wasm");
        started = 0;
        gone.Started += x => started++;
        Frames(1);
        UnityEngine.Object.Destroy(gone.gameObject);
        for (int i = 0; i < 50; i++)
        {
            System.Threading.Thread.Sleep(1);
            Frames(1);
        }
        Is("gone while another thread reads", started + Lines(), "0");
        // The game takes another module in the meantime.
        gone = slow("start", 1000);
        (gone.Source, gone.Place) = (WasmSource.File, "slow.wasm");
        started = 0;
        gone.Started += x => started++;
        gone.Load();
        gone.Source = WasmSource.Asset;
        gone.Load();
        System.Threading.Thread.Sleep(50);
        goes(gone);
        Is("another one while a thread reads", started + " " + gone.Call("count") + Lines(), "1 1101");
#if !WASM_NO_URL
        foreach (bool reads in new[] { true, false })
        {
            gone = slow("start", 0.2f);
            started = 0;
            gone.Started += x => started++;
            Frames(1);
            if (reads)
                gone.Load();
            else
                for (int i = 0; i < 20; i++)
                {
                    System.Threading.Thread.Sleep(1);
                    Frames(1);
                }
            (gone.Source, gone.Place) = (WasmSource.Url, "https://example.com/never.wasm");
            gone.Load();
            System.Threading.Thread.Sleep(50);
            Frames(100);
            Is(
                "a download while a start " + (reads ? "reads" : "stands"),
                started + " " + gone.Error?.Split(": ")[3],
                "0 HTTP/1.1 404 Not Found"
            );
        }
#endif
#endif

#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        // The first start goes on over many frames and is saved behind them, and the next one has them behind it.
        foreach (float milliseconds in new[] { 0.2f, 0 })
            for (int i = 0; i < 2; i++)
            {
                WasmBehaviour b = slow("start", milliseconds);
                var s = b.gameObject.AddComponent<WasmSavedStart>();
                s.FileName = milliseconds == 0 ? "at-once" : "slowly";
                int steps = 0;
                b.StartStep = (x, left) =>
                {
                    Is("nothing is saved before", Directory.GetFiles("cache", "wasm-" + s.FileName + ".*").Length, 0);
                    Is("its time", left < 0.21 || milliseconds == 0 && left > 1e9, "True");
                    x.Call("frame");
                    return ++steps == 3 || milliseconds == 0;
                };
                goes(b);
                Is(
                    "a start that goes on in C#, " + milliseconds + " " + i,
                    s.WasRestored + " " + steps + " " + (b.Call("count") - steps) + Lines(),
                    i == 0
                        ? "False " + (milliseconds == 0 ? 1 : 3) + " 1101"
                        : "True 0 " + (1101 + (milliseconds == 0 ? 1 : 3))
                );
            }
        // A first start that does not come to its end leaves no file.
        foreach (string how in new[] { "fails", "gone" })
        {
            WasmBehaviour b = slow("start", 0.2f);
            b.gameObject.AddComponent<WasmSavedStart>().FileName = how;
            int steps = 0;
            b.StartStep = (x, left) =>
            {
                if (++steps == 2 && how == "fails")
                    throw new InvalidCastException("mine");
                return steps == 3;
            };
            until(() => steps >= 2);
            if (how == "gone")
                UnityEngine.Object.Destroy(b.gameObject);
            Frames(20);
            Is(
                "a first start that " + how,
                steps + " " + Directory.GetFiles("cache", "wasm-" + how + ".*").Length + Lines().Split('\n')[0],
                "2 0"
                    + (
                        how == "fails"
                            ? "Error: WebAssembly: slow: could not start it: System.InvalidCastException: mine"
                            : ""
                    )
            );
        }
        // Its object goes while the other thread looks for the file.
        WasmBehaviour looked = slow("start", 0.2f);
        looked.gameObject.AddComponent<WasmSavedStart>().FileName = "slowly";
        started = 0;
        looked.Started += x => started++;
        Frames(2);
        UnityEngine.Object.Destroy(looked.gameObject);
        System.Threading.Thread.Sleep(20);
        Frames(20);
        Is("gone while a thread looks for the file", started + Lines(), "0");
        // Another module comes instead, at once or over frames, while the thread has the state of the first one or still looks for it.
        foreach (float milliseconds in new[] { 0, 0.2f })
            for (int waits = 1; waits < 7; waits++)
                foreach (int loads in new[] { 1, 3 })
                {
                    // Its state is there from the first of the two, and the other module writes over it.
                    WasmBehaviour b = slow("", 0);
                    b.gameObject.AddComponent<WasmSavedStart>().FileName = "changes";
                    goes(b);
                    b = slow("start", 0.2f);
                    b.gameObject.AddComponent<WasmSavedStart>().FileName = "changes";
                    for (int i = 0; i < waits; i++)
                    {
                        Frames(1);
                        System.Threading.Thread.Sleep(5);
                    }
                    (b.Asset, b.StartFunction, b.StartMillisecondsPerFrame) = (Asset("test"), "", milliseconds);
                    for (int i = 0; i < loads; i++)
                        b.Load();
                    goes(b);
                    Is(
                        "another module while a thread has the file of the first, "
                            + milliseconds
                            + " "
                            + waits
                            + " "
                            + loads,
                        b.Error + (b.Instance?.Export("begun") != null) + Lines(),
                        "True"
                    );
                }
        // What is wrong before that thread, and when it saves, is told once.
        foreach (string name in new[] { null, "a\0b" })
        {
            WasmBehaviour b = slow("start", 0.2f);
            b.gameObject.AddComponent<WasmSavedStart>().FileName = name;
            goes(b);
            Frames(3);
            Is(
                "a file name that cannot be, " + (name == null),
                (b.Instance == null) + " " + b.Error?.Split(": ")[2] + Lines().Split(" | ").Length,
                "True could not start it1"
            );
        }
#endif
        Scene.Clear();
    }

    static string Message(Action act)
    {
        try
        {
            act();
            return "";
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }

    // The example of unity/settings.md, which says there how to give a module to a browser. Here is none, so it has to change nothing.
    static void InBrowser()
    {
#if WASM_BROWSER
        WasmBehaviour behaviour = Make("test", "frame", "start");
        behaviour.Make = (module, imports, store) =>
        {
            if (!Browser.TryUse(module, out string why))
                Debug.Log("interpreted: " + why);
            var instance = new Instance(module, imports, store);
            if (instance.Export("_initialize") is Function start)
                start.Call();
            return instance;
        };
        Frames(5);
        behaviour.Instance.Dispose();
        Frames(1);
        Is(
            "a module for a browser, where none is",
            behaviour.Call("begun")
                + " "
                + behaviour.Call("frames")
                + " "
                + Browser.Runs(behaviour.Instance)
                + " "
                + Lines().Contains("this is no browser"),
            "101 6 False True"
        );
#endif
    }

    static void SavedStarts()
    {
        int firsts = 0;
        Func<int, string, string> start = (version, name) =>
        {
            WasmBehaviour b = Make("test", "frame");
            var s = b.gameObject.AddComponent<WasmSavedStart>();
            s.Version = version;
            s.FileName = name;
            s.Functions = new[] { "start" };
            s.First = x =>
            {
                firsts++;
                Is("the functions come first", x.Call("begun"), 101);
                x.Call("frame");
                x.Call("frame");
            };
            firsts = 0;
            Frames(3);
            return b.Call("begun") + " " + b.Call("frames") + " " + firsts + " " + s.WasRestored + Lines();
        };
        // Two calls of the first part, and three frames.
        const string first = "101 5 1 False";
#if !WASM_NO_SNAPSHOTS
        const string on = "101 5 0 True";
        Is("a first start and a second", start(1, "") + "," + start(1, ""), first + "," + on);
        Is("another version", start(2, "") + "," + start(2, ""), first + "," + on);
        Is("another name", start(2, "b") + "," + start(2, ""), first + "," + on);
        string file = Directory.GetFiles("cache", "wasm-test.first.*").Single();
        File.WriteAllBytes(file, File.ReadAllBytes(file).SkipLast(9).ToArray());
        Is("a file that is cut off", start(2, "") + "," + start(2, ""), first + "," + on);
        // What looks at a state can refuse it, as ScriptHost.StartRestored does after an update of the app.
        foreach (bool isRight in new[] { true, false, true })
        {
            WasmBehaviour b = Make("test", "frame");
            var s = b.gameObject.AddComponent<WasmSavedStart>();
            s.FileName = "looked";
            s.First = x => x.Call("frame");
            int looks = 0;
            s.Restored = x =>
            {
                looks++;
                if (!isRight)
                    throw new WasmTrap(TrapKind.Unlinkable, "of another game");
            };
            bool there = Directory.GetFiles("cache", "wasm-looked.first.*").Length > 0;
            Frames(1);
            Is(
                "a state that somebody looks at, " + isRight,
                s.WasRestored + " " + looks + Lines(),
                (there && isRight) + " " + (there ? 1 : 0)
            );
        }
        Is(
            "a folder that is not there",
            // The hint is for whoever writes the game. A finished one has the words of .NET, with the path too.
            System.Text.RegularExpressions.Regex.IsMatch(
                start(1, "none/test"),
                "^"
                    + System.Text.RegularExpressions.Regex.Escape(
                        first + "Warning: WebAssembly: test: could not save its start, so the next one takes as long: "
                    )
                    + "(make the folder first: there is none for |Could not find a part of the path ).*none/"
            ),
            true
        );
#else
        string told = Field(
            "Warning: WebAssembly: test: saved starts are not in this game, so it begins from the front each time. Project Settings > WebAssembly has the tick \"Saved starts\""
        );
        Is(
            "without saved states each start is a first one, and the component says so once",
            start(1, "") + "," + start(1, ""),
            first + told + "," + first + told
        );
#endif
        WasmBehaviour wrong = Make("test");
        wrong.gameObject.AddComponent<WasmSavedStart>().Functions = new[] { "nobody" };
        // What it says when the build has no saved starts.
        Lines();
        Frames(1);
        Is(
            "an error of the first start",
            (wrong.Instance == null) + Lines(),
            "TrueError: WebAssembly: test: could not start it: Unlinkable: the module exports no function nobody. See Module.ExportNames"
                + Field(
                    " | Warning: WebAssembly: test: it exports memory, _initialize, start, begun, frame, frame_float, frame_double, frame_wrong, frame_third, frames, seconds, forever, frame_long, loop, grow"
                )
        );
    }

    static void Imports()
    {
        Is(
            "the ticks and the version of the package are known to Unity",
            AssetDatabase.Known["PocketWasm/ticks"],
            WasmSettings.Compiled + typeof(PocketWasm.Module).Module.ModuleVersionId + ""
        );
        WasmFile file = Asset("test");
        Is(
            "a good file",
            Lines() + file.name + file.Bytes.Length,
            "test" + new FileInfo(Path.Combine(modules, "test.wasm")).Length
        );
        Asset("text");
        Is(
            "a file that is no module",
            Lines(),
            "Import error: Assets/text.wasm: Malformed: magic header not detected: no .wasm file. A web page, zipped, text?"
        );
        file = Asset("component");
#if WASM_COMPONENTS
        Is("a component", Lines() + new ComponentFile(file.Bytes).ExportNames[0], "say");
        Is(
            "the Inspector of a component",
            WasmFileInspector.Describe(file),
            "1 KB, a component: new ComponentFile(file.Bytes) in C#\nExports: say\nImports: log"
        );
#else
        Is(
            "a component without its tick",
            Lines(),
            "Import error: Assets/component.wasm: Malformed: unknown binary version: a component, for ComponentFile and WASM_COMPONENTS. It is the tick \"Component Model\" in Project Settings > WebAssembly"
        );
#endif
        file = Asset("invalid");
#if WASM_NO_VALIDATOR
        Is("no validator", Lines() + file.isChecked, "False");
#else
        Is(
            "a wrong module",
            Lines().StartsWith("Import error: Assets/invalid.wasm: Invalid: ") && !file.isChecked,
            true
        );
        Is("a checked one is not checked again", Asset("test").isChecked, true);
        // The mark says whether the component checks it. A wrong module that has it does what it likes.
        foreach (bool isChecked in new[] { false, true })
        {
            file = Asset("invalid");
            Lines();
            file.isChecked = isChecked;
            WasmBehaviour.Create(new GameObject(), file);
            Frames(1);
            Is("a wrong module, checked " + isChecked, Lines().Contains("could not load it: Invalid: "), !isChecked);
        }
#endif
        // A field that does nothing for this source is not there.
        var b = new WasmBehaviour();
        var shown = new WasmBehaviourInspector { target = b };
        foreach (
            var (source, hidden) in new[]
            {
                (
                    WasmSource.Asset,
                    "Place PublicKey SignedName LowestVersion HighestVersion TimeoutSeconds MaxDownloadMegabytes"
                ),
                (WasmSource.File, "Asset TimeoutSeconds MaxDownloadMegabytes"),
                (WasmSource.Url, "Asset"),
            }
        )
        {
            b.Source = source;
            shown.OnInspectorGUI();
            Is(
                "the Inspector of the component, " + source,
                string.Join(
                    " ",
                    Array.ConvertAll(
                        Array.FindAll(typeof(WasmBehaviour).GetFields(), f =>
                            !UnityEditor.Editor.Drawn.Contains(f.Name)
                        ),
                        f => f.Name
                    )
                ),
                hidden
            );
        }
        string text = WasmFileInspector.Describe(Asset("test"));
        Is(
            "the Inspector",
            text.Contains(" KB\nExports: memory, _initialize, start, ") && text.EndsWith("\nImports: game.add"),
            true
        );
    }

    static void Page()
    {
        const string tiny =
            "WASM_NO_SIMD WASM_NO_RELAXED_SIMD WASM_NO_EXCEPTIONS WASM_NO_TAIL_CALLS WASM_NO_FUNCTION_REFERENCES WASM_NO_GC WASM_NO_MEMORIES WASM_NO_WASI WASM_NO_SNAPSHOTS WASM_NO_SAVED_START";
        // The line that makes Tiny the choice of a new project, turned and not turned. One that has chosen keeps it, also when that was Full.
        Directory.CreateDirectory("ProjectSettings");
        Func<bool, string> begins = isTiny =>
        {
            WasmSettings.Begin(isTiny);
            return PlayerSettings.Defines.TryGetValue("Android", out string[] all) ? string.Join(" ", all) : "-";
        };
        Is("a new project with Full", begins(false) + File.Exists("ProjectSettings/WebAssembly.txt"), "-False");
        Is("with Tiny", begins(true), tiny);
        Is(
            "the ticks are on the disk before the file that says so",
            AssetDatabase.Saved,
            PlayerSettings.Defines.Count + " False"
        );
        PlayerSettings.Defines.Clear();
        Is("Full, by choice", begins(true), "-");
        File.Delete("ProjectSettings/WebAssembly.txt");
        PlayerSettings.Defines["Android"] = new[] { "WASM_NO_WASI", "MINE" };
        PlayerSettings.Defines["iPhone"] = new[] { "WASM_NO_WASI" };
        begins(true);
        Is("one that has some of the symbols", begins(true).Contains("WASM_NO_SIMD"), false);
        PlayerSettings.Defines.Clear();
        SettingsProvider page = WasmSettings.Page();
        PlayerSettings.Defines["Android"] = new[] { "MINE" };
        Action look = () =>
        {
            EditorGUILayout.Shown.Clear();
            page.guiHandler("");
        };
        Action<string> tick = name =>
        {
            EditorGUILayout.Click = name;
            page.guiHandler("");
            EditorGUILayout.Click = null;
            look();
        };
        Action apply = () =>
        {
            GUILayout.Press = "Apply: Unity compiles again";
            page.guiHandler("");
            GUILayout.Press = null;
            look();
        };
        Func<string, string> on = target =>
            PlayerSettings.Defines.TryGetValue(target, out string[] all) ? string.Join(" ", all) : "-";
        Func<string, bool> shows = line => EditorGUILayout.Shown.Exists(l => l.StartsWith(line));
        Action<int> choose = k =>
        {
            EditorGUILayout.Choose = k;
            page.guiHandler("");
            look();
        };
        look();
        Is(
            "Full has all but the seven extras, and two questions about servers",
            shows("WebAssembly in the game: Full (")
                + " "
                + shows("[x]")
                + " "
                + shows("[ ] Signed modules (")
                + " "
                + shows("[ ] One class for all guests (")
                + " "
                + shows("[ ] Component Model (")
                + " "
                + shows("[ ] Programs for threads (")
                + " "
                + shows("[ ] Sockets (")
                + " "
                + shows("[ ] The browser's engine (")
                + " "
                + shows("[ ] Modules as C# (")
                + " "
                + EditorGUILayout.Shown.Count(l => l.StartsWith("[")),
            "True True True True True True True True True 9"
        );
        choose(1);
        Is("nothing before Apply", on("Android") + on("iPhone"), "MINE-");
        apply();
        Is(
            "Tiny on all platforms",
            on("Android") + "," + on("iPhone") + "," + on("WebGL"),
            "MINE " + tiny + "," + tiny + "," + tiny
        );
        Is("Tiny stays chosen", shows("WebAssembly in the game: Tiny ("), true);
        tick("Modules from a server");
        apply();
        Is(
            "Tiny for a game that asks no servers",
            shows("WebAssembly in the game: Tiny (") + " " + on("iPhone"),
            "True " + tiny + " WASM_NO_URL WASM_NO_HTTP"
        );
        tick("Requests of modules");
        apply();
        Is("one brings the other", on("iPhone"), tiny);
        choose(2);
        Is("Custom opens the ticks", shows("[x] Validator (") + " " + shows("[ ] SIMD ("), "True True");
        tick("SIMD");
        tick("WASI");
        tick("WASI");
        tick("Signed modules");
        apply();
        Is("Custom", on("iPhone"), tiny.Replace("WASM_NO_SIMD ", "") + " WASM_SIGNATURES");
        tick("Relaxed SIMD");
        tick("Objects");
        tick("SIMD");
        apply();
        Is(
            "a part goes with the one that it needs",
            on("iPhone")
                .Split(' ')
                .OrderBy(x => x)
                .SequenceEqual(
                    (tiny.Replace("WASM_NO_FUNCTION_REFERENCES WASM_NO_GC ", "") + " WASM_SIGNATURES")
                        .Split(' ')
                        .OrderBy(x => x)
                )
                ? ""
                : on("iPhone"),
            ""
        );
        Is("Custom by its ticks", shows("WebAssembly in the game: Custom"), true);
        PlayerSettings.Defines["iPhone"] = new[] { "WASM_NO_WASI", "THEIRS" };
        tick("Tail calls");
        apply();
        Is(
            "what one platform had of its own goes",
            string.Join(" ", on("iPhone").Split(' ').Where(x => x.StartsWith("WASM")).OrderBy(x => x))
                == string.Join(" ", on("Android").Split(' ').Where(x => x.StartsWith("WASM")).OrderBy(x => x))
                && on("iPhone").Contains("THEIRS"),
            true
        );
        // What is inside of an extra shows with it, and its symbol leaves it out.
        bool before = shows("[x] Async in components");
        tick("Component Model");
        bool then = shows("[x] Async in components");
        tick("Async in components");
        apply();
        string all = on("Android");
        Is(
            "async in components",
            before + " " + then + " " + all.Contains("WASM_COMPONENTS") + " " + all.Contains("WASM_NO_ASYNC"),
            "False True True True"
        );
        tick("Async in components");
        tick("Component Model");
        tick("One class for all guests");
        tick("One class for all guests");
        apply();
        // Translated modules want memory in pieces.
        choose(1);
        choose(2);
        tick("Memory in pieces");
        apply();
        all = on("Android");
        string some = all.Contains("WASM_NO_LOWERED") + " " + all.Contains("WASM_NO_PIECES");
        tick("Translated modules");
        apply();
        all = on("Android");
        Is(
            "translated modules",
            some + " " + all.Contains("WASM_NO_LOWERED") + " " + all.Contains("WASM_NO_PIECES"),
            "True True False False"
        );
        choose(0);
        tick("Signed modules");
        apply();
        Is("Full again", on("Android") + "," + on("iPhone"), "MINE,THEIRS");
        foreach (string symbol in WasmSettings.Parts.Select(p => p.Symbol).Append("FULL").Append("TINY").Append("WEB"))
            Is(symbol + " is measured", WasmSizes.Of(symbol, true) >= 0 && WasmSizes.Of(symbol, false) >= 0, true);
        PlayerSettings.Stripping = ManagedStrippingLevel.High;
        look();
        Is(
            "what Tiny saves, for this project's level",
            shows(
                "Tiny saves "
                    + ((WasmSizes.Of("FULL", true) - WasmSizes.Of("TINY", true)) / 1000.0).ToString("0.0")
                    + " KB of download. It leaves out SIMD, Relaxed SIMD, "
            ),
            true
        );
    }

    // One class for all guests: the generator of the package runs for this program.
    static void Guests()
    {
#if WASM_GUESTS && !WASM_NO_GUEST_PLUGINS
        WasmBehaviour b = Make("guest");
        new Shop { Gold = 21 }.AddTo(b.Imports);
        Frames(1);
        Is("a class with [Guest]", b.Call("twice"), 42);
#if !WASM_NO_JOIN
        b = Make("guest-joins");
        new Shop { Gold = 21 }.AddTo(b.Imports);
        Frames(1);
        Is("and what a guest joined to itself is a part of it", b.Call("both") + b.Error, 21021);
        b = Make("guest-joins-other");
        new Shop { Gold = 21 }.AddTo(b.Imports);
        Frames(1);
        Is("but not with a memory of its own", Ends(() => b.Call("both")) + b.Error, "Trap");
#endif
#if UNITY_EDITOR
        GuestFilesTests();
#endif
#endif
    }

#if UNITY_EDITOR && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
    // A script in TypeScript is a text for JavaScript in Unity.
    static void Typed()
    {
        File.WriteAllText(
            "Assets/shop.ts",
            "interface Item { price?: number }\r\nconst items: Record<string, Item> = { sword: { price: 30 } }\r\n"
                + "function price(name: string): number {\r\n  const item: Item = items[name]!; return item.price as number\r\n}"
        );
        var asset = (TextAsset)Import("Assets/shop.ts");
        Is("its name", asset.name + Lines(), "shop");
        var scripts = new ScriptHost();
        var engine = new Instance(
            new PocketWasm.Module(File.ReadAllBytes("Packages/com.emindeniz99.pocketwasm/Engines/quickjs.wasm")),
            scripts.AddTo(new Imports())
        );
        engine.Call("_initialize");
        scripts.Start(engine);
        scripts.Run(asset.text, asset.name);
        Is("it runs", scripts.Call("price", "sword"), 30);
        Is(
            "a mistake has its place",
            Failure(() => scripts.Call("price", "bow")),
            "shop:4:43: TypeError: cannot read property 'price' of undefined"
        );
        // More than types: Unity says it at once, and the game again.
        File.WriteAllText("Assets/kinds.ts", "let a: number = 1\nenum Kind { sword }\nconst b = <number>a");
        asset = (TextAsset)Import("Assets/kinds.ts");
        string both = Lines();
        Is(
            "an enum",
            both,
            "Import error: Assets/kinds.ts:2:1: an enum is more than a type, so it cannot be taken away. Write const Kind = { sword: 1, shield: 2 }, or a type such as \"sword\" | \"shield\""
                + " | Import error: Assets/kinds.ts:3:11: <Kind>value cannot be taken away. Write value as Kind"
        );
        Is(
            "and in the game",
            Failure(() => scripts.Run(asset.text, asset.name)),
            both.Split(new[] { " | Import" }, 0)[0].Replace("Import error: Assets/kinds.ts", "kinds")
        );
        // Types alone stay as they are, and are no mistake.
        File.WriteAllText("Assets/game.d.ts", "declare enum Kind { sword }\ndeclare const game: { gold: number }");
        Is("types alone", ((TextAsset)Import("Assets/game.d.ts")).text + Lines(), File.ReadAllText("Assets/game.d.ts"));
        // Who imports it: this package only where nobody else does.
        string chosen(string path)
        {
            System.Type one = AssetDatabase.GetImporterOverride(path);
            return (one == null ? "nobody" : one.Name) + " " + AssetDatabase.Chosen;
        }
        AssetDatabase.Chosen = 0;
        AssetPostprocessor.Changed("Assets/shop.ts", "Assets/kinds.ts", "Assets/shop.js.txt", "Packages/other/a.ts");
        Is("a new file", chosen("Assets/shop.ts"), "WasmTypeScript 2");
        Is("one of a package", chosen("Packages/other/a.ts"), "nobody 2");
        AssetPostprocessor.Changed("Assets/shop.ts");
        Is("once", chosen("Assets/shop.ts"), "WasmTypeScript 2");
        AssetDatabase.Overrides["Assets/shop.js.txt"] = typeof(WasmTypeScript);
        AssetPostprocessor.Moved("Assets/shop.js.txt");
        Is("no longer one", chosen("Assets/shop.js.txt"), "nobody 2");
        AssetDatabase.Overrides.Clear();
        AssetDatabase.Defaults[".ts"] = typeof(string);
        AssetPostprocessor.Changed("Assets/shop.ts");
        Is("another package has them", chosen("Assets/shop.ts"), "nobody 2");
        AssetDatabase.Defaults.Clear();
        Directory.CreateDirectory("Assets/folder.ts");
        AssetPostprocessor.Changed("Assets/folder.ts");
        Is("a folder", chosen("Assets/folder.ts"), "nobody 2");
        Directory.Delete("Assets/folder.ts");
    }

    static string Failure(Action run)
    {
        try
        {
            run();
            return "nothing";
        }
        catch (ScriptError e)
        {
            return e.Message;
        }
    }
#endif

#if UNITY_EDITOR && WASM_GUESTS
    // The files for editors of code: a folder once, and then each compile that changes something.
    static void GuestFilesTests()
    {
        const string chosen = "ProjectSettings/WebAssemblyGuests.txt";
        Directory.CreateDirectory("ProjectSettings");
        Func<string, string> names = folder =>
            string.Join(" ", Directory.GetFiles(folder, "shop.*").Select(Path.GetFileName).OrderBy(x => x));
        WasmGuests.Compiled();
        WasmGuests.Write();
        Is("no folder, no files", Lines() + File.Exists(chosen), "False");
        Directory.CreateDirectory("scripts");
        EditorUtility.Folder = Path.GetFullPath("scripts");
        WasmGuests.Write();
        Is(
            "says where",
            Lines(),
            "WebAssembly: What app 2.1 offers to scripts stands in scripts/apps/2.1 and changes with your classes. Put it into git: later apps compare with it"
                + " | WebAssembly: the files for scripts and plugins are in scripts. Unity writes them again when your classes change"
        );
        Is("files for guests", names("scripts"), "shop.d.lua shop.d.ts shop.kt shop.pyi shop.wit");
        Is("the settings have the way from the project", File.ReadAllLines(chosen).Last(), "scripts");
        Is(
            "scripts in Python know each class",
            File.ReadAllText("scripts/__builtins__.pyi").Contains("from shop import *"),
            true
        );
        // A compile that changes nothing writes nothing, also when git made other line ends.
        string types = File.ReadAllText("scripts/shop.d.ts");
        File.WriteAllText("scripts/shop.d.ts", types.Replace("\n", "\r\n"));
        foreach (string one in Directory.GetFiles("scripts"))
            File.SetLastWriteTimeUtc(one, new DateTime(2020, 1, 1));
        WasmGuests.Compiled();
        Is(
            "a compile without a change",
            Lines() + Directory.GetFiles("scripts").Count(f => File.GetLastWriteTimeUtc(f).Year != 2020),
            "0"
        );
        // The class has another member now.
        string[] all = PocketWasm.Generated.GuestFiles.All;
        int at = Array.IndexOf(all, "shop.d.ts") + 1;
        string before = all[at];
        all[at] = before.Replace("gold", "silver");
        AssetDatabase.IsWorker = true;
        WasmGuests.Compiled();
        Is(
            "a process that only imports writes nothing",
            Lines() + File.ReadAllText("scripts/shop.d.ts").Contains("silver"),
            "False"
        );
        AssetDatabase.IsWorker = false;
        WasmGuests.Compiled();
        Is("a compile with one", Lines(), "WebAssembly: your classes have changed, and so have shop.d.ts in scripts");
        Is("has it", File.ReadAllText("scripts/shop.d.ts"), all[at]);
        // And another name.
        int[] places = Enumerable
            .Range(0, all.Length / 2)
            .Select(i => 2 * i)
            .Where(i => all[i].StartsWith("shop."))
            .ToArray();
        foreach (int i in places)
            all[i] = all[i].Replace("shop.", "store.");
        WasmGuests.Compiled();
        Is(
            "files whose class is gone",
            Lines(),
            "Warning: WebAssembly: shop.d.lua, shop.d.ts, shop.kt, shop.pyi, shop.wit in scripts belong to a class that this game no longer has. Delete them: a script that uses it looks right in an editor and fails in the game"
                + " | WebAssembly: your classes have changed, and so have __builtins__.pyi, store.d.lua, store.d.ts, store.kt, store.pyi, store.wit in scripts"
        );
        File.WriteAllText("scripts/mine.d.ts", "declare const mine: number;");
        WasmGuests.Compiled();
        Is("says it once", Lines(), "");
        // A file of the same name that somebody wrote stays, and the others come.
        foreach (string one in new[] { "store.d.ts", "store.pyi" })
            File.WriteAllText("scripts/" + one, "declare const store: any;");
        File.Delete("scripts/store.wit");
        for (int i = 0; i < 2; i++)
            WasmGuests.Compiled();
        Is(
            "a file that somebody wrote",
            Lines()
                + " "
                + File.ReadAllText("scripts/store.d.ts")
                + File.ReadAllText("scripts/store.pyi")
                + File.Exists("scripts/store.wit"),
            "Error: WebAssembly: store.d.ts, store.pyi in scripts are not from Unity, for \"Made from\" does not stand at their top, so they stay as they are. Give yours other names, and choose Tools > WebAssembly > Write Files For Guests"
                + " | WebAssembly: your classes have changed, and so have store.wit in scripts declare const store: any;declare const store: any;True"
        );
        File.Delete("scripts/store.d.ts");
        File.Delete("scripts/store.pyi");
        foreach (int i in places)
            all[i] = all[i].Replace("store.", "shop.");
        all[at] = before;
        // Below Assets a .kt file would be a part of an Android app.
        Directory.CreateDirectory("Assets/Scripts");
        EditorUtility.Folder = Path.GetFullPath("Assets/Scripts");
        AssetDatabase.Refreshed = 0;
        WasmGuests.Write();
        Is(
            "below Assets",
            EditorUtility.From
                + " "
                + names("Assets/Scripts")
                + " "
                + File.ReadAllLines(chosen).Last()
                + " "
                + (EditorApplication.delayCall == AssetDatabase.Refresh)
                + " "
                + Lines().EndsWith(". Those for Kotlin are not, for Unity would build them into an Android app"),
            Path.GetFullPath("scripts") + " shop.d.lua shop.d.ts shop.pyi shop.wit Assets/Scripts True True"
        );
        EditorApplication.delayCall = null;
        // The folder is gone.
        Directory.Delete("Assets/Scripts", true);
        WasmGuests.Compiled();
        WasmGuests.Compiled();
        Is(
            "without the folder",
            Lines() + Directory.Exists("Assets/Scripts"),
            "Warning: WebAssembly: the folder Assets/Scripts for the files of scripts and plugins is not there. Choose another one in Project Settings > WebAssembly, or stop writing them thereFalse"
        );
        // The page of settings.
        Func<string, string> press = button =>
        {
            GUILayout.Press = button;
            EditorGUILayout.Shown.Clear();
            WasmSettings.Page().guiHandler("");
            GUILayout.Press = null;
            EditorApplication.CallbackFunction later = EditorApplication.delayCall;
            EditorApplication.delayCall = null;
            later?.Invoke();
            return EditorGUILayout.Shown.Single(l => l.StartsWith("Files that tell"));
        };
        Is(
            "the page",
            press("Stop writing them")
                .EndsWith("in Assets/Scripts. Unity writes them after each compile that changes them."),
            true
        );
        Is("the page, stopped", press("Choose their folder").EndsWith("nobody has chosen a folder yet."), true);
        EditorUtility.Folder = Path.GetFullPath("scripts");
        press("Choose another folder");
        Is("chosen on the page", File.ReadAllLines(chosen).Last(), "scripts");
        Lines();
        EditorUtility.Folder = null;
        File.Delete(chosen);
        Directory.Delete("scripts", true);
        SessionState.Kept.Clear();
#if !WASM_NO_GUEST_SCRIPTS
        AppsTests();
#endif
    }

#if !WASM_NO_GUEST_SCRIPTS
    // Scripts for apps of different ages: each version leaves what it offers, and a number that is new says that the one before is out.
    static void AppsTests()
    {
        const string folder = "Assets/Scripts",
            apps = folder + "/apps.json";
        string[] all = PocketWasm.Generated.GuestFiles.All;
        int at = Array.IndexOf(all, "shop.scripts.txt") + 1;
        string now = all[at];
        Action<string> also = member =>
            all[at] = all[at].Replace("game shop: Shop\n", "game shop: Shop\n    " + member + "\n");
        Func<string, string> compiled = version =>
        {
            Application.version = version;
            WasmGuests.Compiled();
            return Lines();
        };
        EditorUtility.Folder = Path.GetFullPath("Assets/Resources/Scripts");
        WasmGuests.Write();
        Is(
            "a folder that goes into the game",
            Lines() + WasmGuests.Folder,
            "Error: WebAssembly: Assets/Resources/Scripts is no place for these files, for all that lies in a folder Resources goes into the game. Choose another one, such as Assets/Scripts"
        );
        WasmApps.ThisVersionIsOut();
        WasmApps.WriteScripts();
        const string unknown =
            "Warning: WebAssembly: Unity does not know the folder of your scripts yet. Choose it with Tools > WebAssembly > Write Files For Guests";
        Is("no folder yet", Lines(), unknown + " | " + unknown);
        Directory.CreateDirectory(folder);
        EditorUtility.Folder = Path.GetFullPath(folder);
        WasmGuests.Write();
        Lines();
        Is("the app of today", File.ReadAllText(folder + "/apps/2.1/shop.scripts.txt"), now);
        Is("and what plugins see", File.Exists(folder + "/apps/2.1/shop.wit"), true);
        Is("settings for an editor", File.ReadAllText(folder + "/tsconfig.json").Contains("\"strict\": true"), true);
        File.Delete(folder + "/tsconfig.json");
        Is("is not out", File.ReadAllText(apps), "{\n  \"open\": \"2.1\"\n}\n");
        also("call gift(count: s32)");
        Is("it changes until it is out", compiled("2.1"), "");
        Is("and is written down again", File.ReadAllText(folder + "/apps/2.1/shop.scripts.txt"), all[at]);
        WasmApps.ThisVersionIsOut();
        Is(
            "it is out",
            Lines() + " | " + File.ReadAllText(apps),
            "WebAssembly: app 2.1 is out. What it offers is in Assets/Scripts/apps/2.1 and does not change any more: put it into git. Before you change your classes, raise the number in Project Settings > Player > Version"
                + " | {\n  \"open\": null\n}\n"
        );
        WasmApps.ThisVersionIsOut();
        Is("twice", Lines(), "WebAssembly: players have app 2.1 already, says Assets/Scripts/apps.json");
        string left = all[at];
        also("call fly(height: f32)");
        const string raise =
            "Warning: WebAssembly: players have app 2.1, and your classes offer something else now. Give this one a new number in Project Settings > Player > Version. Did nobody get app 2.1? Then delete Assets/Scripts/apps/2.1";
        Is(
            "a change with the same number",
            compiled("2.1") + " | " + compiled("2.1"),
            raise
                + " | WebAssembly: your classes have changed, and so have shop.d.lua, shop.d.ts, shop.pyi in Assets/Scripts | "
        );
        Is("who deletes the settings has none", File.Exists(folder + "/tsconfig.json"), false);
        Is("what is out stays", File.ReadAllText(folder + "/apps/2.1/shop.scripts.txt"), left);
        Is("the types know both", File.ReadAllText(folder + "/shop.d.ts").Contains("@since the next version"), true);
        SessionState.Kept.Clear();
        File.WriteAllText(folder + "/shop.js", "shop.gift(5)");
        EditorUtility.Folder = Path.GetFullPath("upload");
        WasmApps.WriteScripts();
        Is(
            "no scripts for an app without a number",
            Lines() + Directory.Exists("upload"),
            raise.Replace("Warning", "Error") + "False"
        );
        Is(
            "a new number",
            compiled("2.2"),
            "WebAssembly: What app 2.2 offers to scripts stands in Assets/Scripts/apps/2.2 and changes with your classes. Put it into git: later apps compare with it"
                + " | WebAssembly: your classes have changed, and so have shop.d.lua, shop.d.ts, shop.pyi in Assets/Scripts"
        );
        string types = File.ReadAllText(folder + "/shop.d.ts");
        Is("what is new may be missing", types.Contains("@since 2.2\n\t */\n\tfly?(height: number): void;"), true);
        Is("what is old is not", types.Contains("\tgift(count: number): void;"), true);
        // Unity looks at a script that has changed.
        File.WriteAllText(folder + "/shop.js", "shop.gift(5)\nshop.fly(3)\n");
        File.WriteAllText(folder + "/good.lua.txt", "if shop.fly then shop.fly(3) end\n");
        File.WriteAllText("Assets/other.js", "shop.fly(3)");
        AssetPostprocessor.Changed(
            folder + "/shop.js",
            folder + "/good.lua.txt",
            "Assets/other.js",
            folder + "/shop.d.ts"
        );
        const string lacks =
            "Warning: WebAssembly: Assets/Scripts/shop.js:2:6: app 2.1 does not have shop.fly. Ask first: if (shop.fly)";
        Is("a script that an older app cannot run", Lines(), lacks);
        // A number that is new says that the one before is out.
        all[at] = all[at].Replace("    both gold: s32\n", "");
        Is(
            "a number after it",
            compiled("2.3") + " | " + compiled("2.3"),
            "WebAssembly: the number of this project is new, so players have app 2.2, and what it offers stays as it is. Did nobody get it? Then delete Assets/Scripts/apps/2.2. What app 2.3 offers to scripts stands in Assets/Scripts/apps/2.3 and changes with your classes. Put it into git: later apps compare with it"
                + " | Warning: WebAssembly: this app breaks scripts that are out:\nshop.gold is gone. Scripts that are out use it: keep it, also when it does nothing any more (scripts for app 2.1, 2.2)"
                + " | WebAssembly: your classes have changed, and so have shop.d.lua, shop.d.ts, shop.pyi in Assets/Scripts | "
        );
        // What goes to the server.
        File.WriteAllText(folder + "/typed.ts", "const n: number = 5\nenum Kind { sword }\n");
        WasmApps.WriteScripts();
        string said = Lines();
        Is(
            "a script that nobody can run",
            said.StartsWith("Error: WebAssembly: Assets/Scripts/typed.ts:2:1: an enum is more than a type")
                + " "
                + said.Contains(" | Error: WebAssembly: good.lua.txt: fits")
                + " "
                + said.Contains("\ntyped.ts: fits no app, and nobody gets it\n")
                + " "
                + File.Exists("upload/2.3/typed.js"),
            "True True True False"
        );
        Directory.Delete("upload", true);
        File.WriteAllText(folder + "/typed.ts", "const n: number = 5\nshop.gift(n)\n");
        WasmApps.WriteScripts();
        Is(
            "scripts for the server",
            Lines(),
            lacks
                + " | WebAssembly: good.lua.txt: fits apps 2.1, 2.2 and 2.3"
                + "\nshop.js: is for apps 2.2 and 2.3. App 2.1 goes on with what it has\nshop.js: app 2.1 has no shop.js so far, and gets none"
                + "\ntyped.ts: fits apps 2.1, 2.2 and 2.3\nwritten: "
                + Path.GetFullPath("upload")
                + "/2.1, 2.2, 2.3"
        );
        Func<string> uploaded = () =>
            string.Join(
                " ",
                Directory
                    .GetFiles("upload", "*", SearchOption.AllDirectories)
                    .Select(f => f.Substring(7).Replace('\\', '/'))
                    .OrderBy(f => f, StringComparer.Ordinal)
            );
        Is(
            "each app has a folder",
            uploaded(),
            "2.1/good.lua 2.1/typed.js 2.2/good.lua 2.2/shop.js 2.2/typed.js 2.3/good.lua 2.3/shop.js 2.3/typed.js"
        );
        Is("TypeScript is JavaScript", File.ReadAllText("upload/2.1/typed.js"), "const n         = 5\nshop.gift(n)\n");
        File.WriteAllText(folder + "/typed.js", "shop.gift(5)\n");
        WasmApps.WriteScripts();
        Is(
            "two that would be one file",
            Lines(),
            "Error: WebAssembly: typed.js and typed.ts would be one file for the game, typed.js. Give one of them another name"
        );
        File.Delete(folder + "/typed.js");
        // The page of settings.
        Func<string, string, int, string> page = (press, list, choice) =>
        {
            EditorGUILayout.Shown.Clear();
            GUILayout.Press = press;
            EditorGUILayout.ChooseIn = list;
            EditorGUILayout.Choose = choice;
            WasmSettings.Page().guiHandler("");
            GUILayout.Press = null;
            EditorGUILayout.ChooseIn = "";
            EditorGUILayout.Choose = -1;
            EditorApplication.CallbackFunction later = EditorApplication.delayCall;
            EditorApplication.delayCall = null;
            later?.Invoke();
            return string.Join(
                " | ",
                EditorGUILayout.Shown.Where(l =>
                    l.StartsWith("Players") || l.StartsWith("Oldest") || l.StartsWith("A new script")
                )
            );
        };
        Is(
            "the page",
            page(null, "", -1),
            "Players have apps 2.1 and 2.2. App 2.3 is still being made. | Oldest app that counts: All of them | A new script does not fit an app: It keeps the script that it has"
        );
        Directory.Delete("upload", true);
        page(null, "A new script", 1);
        Is("the page: stop", File.ReadAllText(apps).Contains("\"olderApps\": \"stop\""), true);
        WasmApps.WriteScripts();
        Is(
            "stopped",
            Lines().EndsWith("stopped: nothing is written, for apps.json says \"olderApps\": \"stop\"")
                + " "
                + Directory.Exists("upload"),
            "True False"
        );
        page(null, "Oldest", 2);
        Is("the page: the oldest one", File.ReadAllText(apps).Contains("\"oldest\": \"2.2\""), true);
        Is(
            "all apps that count have it",
            File.ReadAllText(folder + "/shop.d.ts").Contains("\n\tfly(height: number): void;"),
            true
        );
        Lines();
        WasmApps.WriteScripts();
        Is("and the script fits", Lines().Contains("shop.js: fits apps 2.2 and 2.3"), true);
        page("App 2.3 is out", "Oldest", 0);
        Is(
            "the page: it is out",
            Lines().Contains("this app breaks scripts that are out:\nshop.gold is gone")
                + " "
                + File.ReadAllText(apps).Contains("\"open\": null")
                + " "
                + File.ReadAllText(apps).Contains("\"oldest\": null"),
            "True True True"
        );
        // What is not there any more cannot be written again.
        Directory.Move(folder + "/apps", folder + "/old");
        File.WriteAllText(folder + "/apps", "");
        Is(
            "a folder that Unity cannot write into",
            compiled("2.4")
                .StartsWith(
                    "Warning: WebAssembly: the files for scripts and plugins are old now, for Unity cannot write them: "
                ),
            true
        );
        File.Delete(folder + "/apps");
        Directory.Move(folder + "/old", folder + "/apps");
        // Somebody's merge.
        File.WriteAllText(folder + "/apps/2.1/shop.scripts.txt", "<<<<<<< mine\n" + left);
        string kept = File.ReadAllText(folder + "/shop.d.ts");
        Is(
            "a file that is broken",
            compiled("2.3").StartsWith("Warning: WebAssembly: Assets/Scripts/apps/2.1/shop.scripts.txt: "),
            true
        );
        AssetPostprocessor.Changed(folder + "/shop.js");
        Is(
            "a script beside it",
            Lines().StartsWith("Warning: WebAssembly: Assets/Scripts/apps/2.1/shop.scripts.txt: "),
            true
        );
        all[at] = now;
        Application.version = "2.1";
        EditorUtility.Folder = null;
        EditorApplication.delayCall = null;
        File.Delete("ProjectSettings/WebAssemblyGuests.txt");
        File.Delete("Assets/other.js");
        Directory.Delete(folder, true);
        Directory.Delete("upload", true);
        SessionState.Kept.Clear();
        Lines();
    }
#endif
#endif

    static void Samples()
    {
        Scene.Clear();
        var orbit = new GameObject().AddComponent<OrbitSample>();
        Frames(40);
        Vector3 at = Scene.Made.Find(o => o.name == "Cube").transform.position;
        Is("Orbit", Lines(), "The plugin starts | Round 1");
        Is(
            "the cube has a shape and a colour",
            orbit.GetComponent<MeshFilter>() == null
                && Scene.All.OfType<MeshFilter>().Single().sharedMesh != null
                && Scene.All.OfType<MeshRenderer>().Single().material.shader != null,
            true
        );
        Is("the cube is on its way", Math.Sqrt(at.x * at.x + at.z * at.z) > 1.9 && at.y == 0, true);
        Is("faster", orbit.Faster(), 1.5f);
        Frames(200);
        string rounds = Lines();
        Is("ten rounds and more", rounds.Contains("Round 9 | Round 10 | Round 11"), true);
        Scene.Clear();
        new GameObject().AddComponent<OfferSample>();
        Frames(2);
        Is(
            "Offer",
            Lines(),
            "A beginner: a handful of gems for 100 gold | Somebody who was away for nine days: the welcome back for 49 gold | Somebody without gold: no offer"
        );
    }

    static void WasiBothWays()
    {
        Func<bool, string, string> play = (usePlugin, address) =>
        {
            Scene.Clear();
            var sample = new GameObject().AddComponent<WasiSample>();
            sample.UsePlugin = usePlugin;
            sample.Address = address;
            Frames(5);
            return Lines();
        };
        string line = ", in the year " + DateTime.UtcNow.Year;
#if !WASM_NO_WASI
        Is("WASI of the core", play(false, ""), "greeting: Hello from greeting" + line);
#endif
#if !WASM_NO_SERVICES
#if WASM_NO_WASI
        Is("WASI without the part of the core", play(false, ""), "Hello from the plugin" + line);
#endif
        Is("WASI of the plugin", play(true, ""), "Hello from the plugin" + line);
        UnityWebRequest.Server["https://example.com/wasi.wasm"] = Resources.Load<WasmFile>("wasi").Bytes;
        Is(
            "WASI of the plugin from a server",
            play(true, "https://example.com/wasi.wasm"),
            "Hello from the plugin" + line
        );
#else
        Is(
            "the plugin without Services",
            play(true, "").StartsWith("Error: The plugin needs the class Services"),
            true
        );
#endif
        Is(
            "no plugin there",
            play(true, "https://example.com/no.wasm"),
            "Error: The plugin did not load: HTTP/1.1 404 Not Found: https://example.com/no.wasm"
        );
    }

    static void JavaScript()
    {
        // A new project has no saved starts, and the editor says so.
        string missing = "";
#if WASM_NO_SAVED_START && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        missing = Field(
            "Warning: WebAssembly: quickjs: saved starts are not in this game, so it begins from the front each time. Project Settings > WebAssembly has the tick \"Saved starts\" | "
        );
#endif
        Func<string, string> play = script =>
        {
            Scene.Clear();
            var sample = new GameObject().AddComponent<JavaScriptSample>();
            if (script != null)
                sample.Script = script;
#if !UNITY_EDITOR
            // What the scene has from the editor.
            sample.Engine = (WasmFile)Import("Packages/com.emindeniz99.pocketwasm/Engines/quickjs.wasm");
#endif
            Frames(3);
            string all = Lines();
            return all.StartsWith(missing) ? all.Substring(missing.Length) : "no word of saved starts: " + all;
        };
#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        const string rest =
            " | Ada, level 1 joins you for 60 gold | Alan, level 2 joins you for 90 gold | Grace, level 3 stays at home: you have 0 gold | A die: 6";
        Is("JavaScript", play(null), "QuickJS starts for the first time" + rest);
#if !WASM_NO_SNAPSHOTS
        Is("JavaScript again", play(null), "QuickJS goes on from the device" + rest);
#endif
        Is(
            "an endless script",
            play("for (;;);").Contains(" | Error: The script: the script was stopped: out of fuel"),
            true
        );
        string phone = play(
            "game.log([phone.language, phone.battery, phone.network].join()); phone.copy('a code'); phone.open('https://example.com');"
                + "for (const other of ['tel:1', 'http://example.com', ' https://example.com', null]) try { phone.open(other); } catch { game.log('no ' + other); }"
        );
        // The script has no other way out of the game than the addresses that Phone lets through.
        Is(
            "the phone",
            phone.Substring(phone.IndexOf(" | ") + 3) + " | " + GUIUtility.systemCopyBuffer,
            "Turkish,0.5,mobile | opens https://example.com | no tel:1 | no http://example.com | no  https://example.com | no null | a code"
        );
        Environment.SetEnvironmentVariable("TZ", "America/New_York");
        TimeZoneInfo.ClearCachedData();
        string zone = play(
            "game.log([Date.UTC(2026, 6, 2), Date.UTC(2026, 11, 2)].map(at => phone.minutesFromUtc(at)).join()); try { phone.minutesFromUtc(1e18) } catch { game.log('no such time') }"
        );
        Is(
            "the player's time in July and December",
            zone.Substring(zone.IndexOf(" | ")),
            " | -240,-300 | no such time"
        );
        UnityEngine.Application.internetReachability = NetworkReachability.NotReachable;
        Is("no network", play("game.log(phone.network)").EndsWith(" | none"), true);
        UnityEngine.Application.internetReachability = NetworkReachability.ReachableViaLocalAreaNetwork;
        Is("another network", play("game.log(phone.network)").EndsWith(" | wifi"), true);
        File.AppendAllText(Path.Combine("Assets", "heroes.txt"), "heroes.length = 1;");
        Is(
            "another library",
            play(null),
            "QuickJS starts for the first time | Ada, level 1 joins you for 60 gold | A die: 6"
        );
#else
        Is(
            "JavaScript says which tick is missing",
            play(null).Contains("Project Settings > WebAssembly, tick \"One class for all guests\""),
            true
        );
#endif
    }

    // That they start. test/ScriptGames plays them.
    static void Games()
    {
        foreach (
            string name in new[]
            {
                "arena.js",
                "board.lua",
                "towers.js",
                "weather.lua",
                "quiz.js",
                "topple.js",
                "sand.lua",
            }
        )
        {
            Scene.Clear();
            var sample = new GameObject().AddComponent<ScriptGames>();
            sample.JavaScript = (WasmFile)Import("Packages/com.emindeniz99.pocketwasm/Engines/quickjs.wasm");
            sample.Lua = (WasmFile)Import("Packages/com.emindeniz99.pocketwasm/Engines/lua.wasm");
            sample.Games = new[] { name };
            Frames(10);
#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
            Is("the game " + name, Lines(), name + " begins from the front.");
            UnityEngine.Object.Destroy(sample.gameObject);
            Is("nothing of it stays", Scene.All.Count(c => !(c is Camera || c is AudioListener)), 0);
#else
            Is(
                "the game says which tick is missing",
                Lines(),
                "Error: This sample needs Project Settings > WebAssembly, tick \"One class for all guests\""
            );
#endif
        }
#if UNITY_EDITOR && WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        // A code in the scene goes to players with the next release.
        foreach (string code in new[] { "", "123456789012" })
        {
            Scene.Clear();
            new GameObject().AddComponent<LiveLink>().Code = code;
            Frames(1);
            Is(
                "Live Link warns of a code in the scene",
                Lines().Contains("The Code of Live Link stands in the scene"),
                code.Length > 0
            );
        }
#endif
    }

    // That it starts. test/Windows plays it.
    static void OpenWindows()
    {
        foreach (string name in new[] { "windows.js", "windows.lua" })
        {
            Scene.Clear();
#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
            // As a project has it that imported them. Without it the editor warns.
            Resources.Given["TMP Settings"] = new TMPro.TMP_Settings();
#endif
            var sample = new GameObject().AddComponent<PocketWasm.Samples.WindowsSample>();
#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
            string engine = name == "windows.js" ? "quickjs" : "lua";
            sample.Engine = (WasmFile)Import("Packages/com.emindeniz99.pocketwasm/Engines/" + engine + ".wasm");
            sample.Script = Resources.Load<TextAsset>(name);
            Frames(10);
            Is(name + " opens its first window", Lines() + Seen().Contains("Weekend chest"), "True");
            UnityEngine.Object.Destroy(sample.gameObject);
            Is("no window stays", Scene.All.OfType<UnityEngine.UI.Text>().Count(), 0);
#else
            Frames(2);
            Is(
                "the windows say what is missing",
                Lines(),
                "Error: The sample Windows needs the package Unity UI (com.unity.ugui) and Project Settings > WebAssembly, tick \"One class for all guests\""
            );
#endif
        }
    }

    // That it starts. test/EventDemo plays it.
    static void OpenEvents()
    {
        Scene.Clear();
        var sample = new GameObject().AddComponent<PocketWasm.Samples.Events.EventDemo>();
#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
        sample.Engine = (WasmFile)Import("Packages/com.emindeniz99.pocketwasm/Engines/quickjs.wasm");
        Frames(2);
        // By itself it comes after two seconds of a real clock.
        sample.Do(new PocketWasm.Samples.Events.EventDemo.Command { @do = "open", name = "offer" });
        Is("the event demo shows its offer", Lines() + Seen().Contains("Spring flowers"), "True");
        UnityEngine.Object.Destroy(sample.gameObject);
        Is("nothing of it stays", Scene.All.OfType<UnityEngine.UI.Text>().Count(), 0);
#else
        Frames(2);
        Is(
            "the event demo says what is missing",
            Lines(),
            "Error: This sample needs the package Unity UI (com.unity.ugui) and Project Settings > WebAssembly, tick \"One class for all guests\""
        );
#endif
    }

    // ---- the sample Event, touched as a player does

    static string Seen()
    {
        return string.Join(" | ", Scene.All.OfType<UnityEngine.UI.Text>().Select(t => t.text));
    }

    static void Touch(string label)
    {
        var text = Scene.All.OfType<UnityEngine.UI.Text>().Last(t => t.text == label);
        Scene.All.OfType<UnityEngine.UI.Button>().Last(b => text.transform.IsIn(b.transform)).onClick.Invoke();
    }

    // Whether a box is as high as a line of its text. Unity shows nothing of a text that is higher.
    static bool Fits(UnityEngine.UI.Text text, float width, float height)
    {
        var scaler = Scene.All.OfType<UnityEngine.UI.CanvasScaler>().Single();
        float x = width / scaler.referenceResolution.x,
            y = height / scaler.referenceResolution.y,
            scale = scaler.screenMatchMode == UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand ? Math.Min(x, y) : x;
        float high = height / scale;
        for (Transform t = text.transform; t is RectTransform r && t.parent != null; t = t.parent)
            high *= r.anchorMax.y - r.anchorMin.y;
        return high >= text.fontSize * 1.2f;
    }

    static EventSample NewEvent(int coins, string address = "")
    {
        Scene.Clear();
        var e = new GameObject().AddComponent<EventSample>();
        e.Address = address;
        e.Player.coins = coins;
        return e;
    }

    static void Event()
    {
        string saved = Path.Combine("persistent", "event-sample.json");
        EventSample gone = NewEvent(1000);
        Frames(3);
        UnityEngine.Object.Destroy(gone.gameObject);
        Frames(3);
        Is("the windows go with the event", Seen() + Lines(), "");
        NewEvent(1000);
        Frames(3);
        foreach (var (width, height) in new[] { (1080, 2400), (2400, 1080), (2048, 1536), (640, 360) })
            Is(
                "texts fit on " + width + " x " + height,
                string.Join(
                    " | ",
                    Scene.All.OfType<UnityEngine.UI.Text>().Where(t => !Fits(t, width, height)).Select(t => t.text)
                ),
                ""
            );
        Is(
            "the offer is there",
            Seen().StartsWith("Ayşe, level 12, 1000 coins | Weekend chest | 50 gem, 1 skin | 0:0")
            && Seen().EndsWith(" | 400 coins")
                ? Lines()
                : Seen() + Lines(),
            ""
        );
        Touch("400 coins");
        Is("it asks", Seen().EndsWith("Ayşe, buy 50 gem, 1 skin for 400 coins? | X | Buy, 400 coins | Later"), true);
        Touch("Later");
        Is("later", Seen().EndsWith("400 coins"), true);
        Touch("400 coins");
        Touch("Buy, 400 coins");
        Is("bought", Seen() + Lines(), "Ayşe, level 12, 600 coins, 50 gem, 1 skin");
        Frames(3);
        Is("and its clock has stopped", Lines(), "");
        Is(
            "and saved",
            File.ReadAllText(saved).Contains("\"coins\":600")
                && File.ReadAllText(saved).Contains("\"bought\":[\"weekend\"]"),
            true
        );
        NewEvent(1000);
        Frames(3);
        Is(
            "who has it gets no offer",
            Seen() + " " + Lines(),
            "Ayşe, level 12, 600 coins, 50 gem, 1 skin event: this player gets no offer"
        );
        EventSample e = NewEvent(310);
        e.Forget = true;
        Frames(3);
        Touch("400 coins");
        Touch("Buy, 400 coins");
        Is(
            "too few coins",
            Seen().EndsWith("You need 90 more coins. | X | OK") + Lines(),
            "Trueevent: not paid: not enough coins"
        );
        Touch("X");
        // Two minutes, four frames each second. The price falls after half of the time.
        Frames(4 * 61);
        Is("cheaper after a minute", Seen().EndsWith("300 coins"), true);
        Scene.Clock += 45;
        Frames(2);
        Is("the time in the background counts", Seen().Contains(" | 0:00:1"), true);
        Frames(4 * 16);
        Is("the end", Seen() + Lines(), "Ayşe, level 12, 310 coins");
        e = NewEvent(1000);
        e.Forget = true;
        e.Settings = "no JSON";
        Frames(3);
        Is("an error of the script", Lines().StartsWith("Error: event: SyntaxError"), true);
        File.WriteAllText(saved, "{");
        NewEvent(1000);
        Frames(3);
        Is(
            "a damaged file",
            Lines().StartsWith("Warning: The saved player cannot be read: ") && Seen().Contains("Weekend"),
            true
        );
        File.Delete(saved);
    }

    static void EventFromServer()
    {
        const string url = "https://example.com/weekend.wasm";
        UnityWebRequest.Server[url] = File.ReadAllBytes("Assets/event.wasm");
        UnityWebRequest.Headers["Date"] = "Fri, 25 Dec 2026 20:00:00 GMT";
        UnityWebRequest.Headers["Age"] = "30";
        EventSample e = NewEvent(1000, url);
        e.Forget = true;
        Frames(3);
        Is(
            "from a server, with its clock",
            Seen().Contains("Weekend chest")
                + " "
                + new DateTime(1970, 1, 1).AddMilliseconds(e.Now).ToString("yyyy-MM-dd HH:mm")
                + Lines(),
            "True 2026-12-25 20:00"
        );
        e = NewEvent(1000, "https://example.com/gone.wasm");
        Frames(3);
        Is(
            "a server without it",
            Lines(),
            "Error: The event did not load: HTTP/1.1 404 Not Found: https://example.com/gone.wasm"
        );
        var windows = new EventWindows(e);
        UnityWebRequest.Server["https://example.com/chest.png"] = new byte[77];
        windows.Show(
            new Offer
            {
                id = "a",
                title = "Chest",
                picture = "https://example.com/chest.png",
            },
            5
        );
        Frames(3);
        Is("its picture", Scene.All.OfType<UnityEngine.UI.RawImage>().Single().texture.name, "77");
        windows.Show(
            new Offer
            {
                id = "b",
                title = "Other",
                picture = "https://example.com/none.png",
            },
            5
        );
        Frames(3);
        Is(
            "no picture",
            Lines().StartsWith("Warning: The picture did not load")
                && Seen().Contains("Other")
                && !Seen().Contains("Chest")
                && !Scene.All.OfType<UnityEngine.UI.RawImage>().Any(),
            true
        );
        var said = new List<object>();
        windows.Ask("one", new[] { "A" }, said.Add);
        windows.Ask("two", new[] { "B" }, said.Add);
        Is("one question at a time", Seen().Contains("one") && !Seen().Contains("two"), true);
        Touch("X");
        Touch("B");
        Is("then the next", (said[0] ?? "none") + " " + said[1] + " " + Seen().Contains("two"), "none 0 False");
    }

    // What stands in the README about steps.
    static void Speed()
    {
        Scene.Clear();
        WasmBehaviour b = Make("test");
        Frames(1);
        b.Call("loop", 1000);
        long before = 0;
        var watch = new Stopwatch();
        for (int i = 0; i < 5; i++)
        {
            watch.Restart();
            b.Call("loop", 1000000);
            if (before == 0 || watch.ElapsedTicks < before)
                before = watch.ElapsedTicks;
        }
        long used = b.Instance.Store.MaxSteps - b.Instance.Store.Fuel;
        Console.WriteLine(
            "a million steps: " + (before * 1000.0 / Stopwatch.Frequency / (used / 1e6)).ToString("0.0") + " ms"
        );
    }
}

#if WASM_GUESTS
[Guest("shop")]
public sealed partial class Shop
{
    public int Gold { get; set; }
}
#endif
