// The first week of a team with WasmBehaviour, WasmFile and ScriptHost: ordinary things, done wrong or in another order. week ENGINES KNOWN CULTURE. Works in the current folder.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using PocketWasm;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

[Guest("shop")]
public sealed partial class ShopGame
{
    [GuestHidden]
    public string Said = "";

    public int Gold { get; private set; } = 100;
    public double Rate
    {
        get { return 1.5; }
    }

    public void Log(string text)
    {
        Said += text + ";";
    }

    public void Pay(int price)
    {
        if (price < 0 || price > Gold)
            throw new InvalidOperationException("not enough gold");
        Gold -= price;
    }
}

// As unity/first-script.md has it.
public class ShopScripts : MonoBehaviour
{
    public string Text = "";
    public ScriptHost Scripts;
    public ShopGame Shop;

    void Awake()
    {
        Shop = new ShopGame();
        Scripts = new ScriptHost().Add(Shop);
        var engine = GetComponent<WasmBehaviour>();
        Scripts.AddTo(engine.Imports);
        engine.Started += Begin;
    }

    void Begin(WasmBehaviour engine)
    {
        Scripts.Start(engine.Instance);
        Scripts.Checkpoint();
        Scripts.Run(Text, "shop.js");
    }

    void Update()
    {
        Scripts.Update();
    }
}

// Somebody who writes all of it into Start, which Unity shows first.
public class InStart : MonoBehaviour
{
    public bool Heard;
    public string Error = "";

    void Start()
    {
        var b = GetComponent<WasmBehaviour>();
        b.Started += x => Heard = true;
    }
}

public class ImportsInStart : MonoBehaviour
{
    void Start()
    {
        Program.Functions(GetComponent<WasmBehaviour>());
    }
}

static class Program
{
    static Tests t;
    static string engines;
    static readonly byte[] life = Convert.FromBase64String(LifeModule.Base64);

    static void Frames(int n)
    {
        for (int i = 0; i < n; i++)
            Engine.Frame();
    }

    public static void Functions(WasmBehaviour b)
    {
        b.Imports.Add("game", "tell", "i:", c => 0).Add("game", "ask", ":i", c => 1);
    }

    static WasmFile Asset(string name)
    {
        WasmFile file = ScriptableObject.CreateInstance<WasmFile>();
        file.name = name;
        file.bytes = name == "life" ? life : File.ReadAllBytes(Path.Combine(engines, name + ".wasm"));
        file.isChecked = true;
        return file;
    }

    static WasmBehaviour Life(string name = "life", string frame = "frame")
    {
        WasmBehaviour b = WasmBehaviour.Create(new GameObject(name), Asset("life"));
        b.FrameFunction = frame;
        Functions(b);
        return b;
    }

    static string End(Action act)
    {
        try
        {
            act();
            return "";
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message.Split('\n')[0];
        }
    }

    static string Lines()
    {
        string r = string.Join(" | ", Debug.Lines);
        Debug.Lines.Clear();
        return r;
    }

    static ShopScripts Shop(WasmFile engine, string text)
    {
        var o = new GameObject("shop");
        // What RequireComponent does.
        WasmBehaviour.Create(o, engine);
        o.SetActive(false);
        var s = o.AddComponent<ShopScripts>();
        s.Text = text;
        o.SetActive(true);
        return s;
    }

    static void Order()
    {
        // Who listens in Start hears of a module of the project or not, by the order of the two components.
        foreach (bool before in new[] { true, false })
        {
            var o = new GameObject("start");
            InStart one = before ? o.AddComponent<InStart>() : null;
            if (before)
                o.SetActive(false);
            WasmBehaviour b = WasmBehaviour.Create(o, Asset("life"));
            Functions(b);
            one = one ?? o.AddComponent<InStart>();
            o.SetActive(true);
            Frames(3);
            t.Check(
                "Started += in Start, " + (before ? "above" : "below") + " the component",
                one.Heard,
                "it never comes, and no line says so. Lines: " + Lines()
            );
            Engine.Quit();
            o = new GameObject("start");
            if (before)
                o.AddComponent<ImportsInStart>();
            b = WasmBehaviour.Create(o, Asset("life"));
            if (!before)
                o.AddComponent<ImportsInStart>();
            Frames(3);
            string lines = Lines();
            t.Check(
                "Imports.Add in Start, " + (before ? "above" : "below") + " the component, works or says what to do",
                b.Instance != null || lines.Contains("in Awake"),
                lines
            );
            Engine.Quit();
        }
        WasmBehaviour late = Life();
        t.Check(
            "Call before the first frame says what to do",
            End(() => late.Call("count")).Contains("use Started"),
            End(() => late.Call("count"))
        );
        Frames(2);
        int heard = 0;
        late.Started += x => heard++;
        late.Load();
        t.Same("who listens after the start hears at once, and again after Load", heard, late.Error == null ? 2 : -1);
        Functions(late);
        Functions(late);
        late.enabled = false;
        late.enabled = true;
        Frames(2);
        t.Check(
            "the same functions given again, such as in each OnEnable",
            late.Error == null && late.Call("count") > 0,
            late.Error
        );
        Engine.Quit();
        Lines();
    }

    static void Listeners()
    {
        // The scene goes while two calls of many frames are open and a listener touches what is gone.
        WasmBehaviour b = Life();
        Frames(2);
        string heard = "";
        b.Begin(
            "solve",
            (call, error) =>
            {
                heard += "a";
                throw new MissingReferenceException("the window has been destroyed");
            },
            200000000
        );
        b.Begin("solve", (call, error) => heard += "b", 200000000);
        Frames(3);
        Object.Destroy(b.gameObject);
        Frames(1);
        t.Same("two listeners hear of the end, also when the first one throws", heard, "ab");
        t.Check("its exception is in the Console", Lines().Contains("the window has been destroyed"));

        // The same with a download behind it, and with Load.
        b = Life();
        Frames(2);
        b.Begin(
            "solve",
            (call, error) => throw new MissingReferenceException("the window has been destroyed"),
            200000000
        );
        Frames(2);
        string end = End(() => b.Load());
        Frames(2);
        t.Check(
            "Load, when a listener of a call that ends throws",
            b.Instance != null && end == "" && b.Call("count") > 0,
            end
        );
        Engine.Quit();

        UnityWebRequest.File = life;
        UnityWebRequest.Each = 10;
        b = new GameObject("url").AddComponent<WasmBehaviour>();
        Functions(b);
        b.Asset = Asset("life");
        Frames(2);
        b.Begin(
            "solve",
            (call, error) => throw new MissingReferenceException("the window has been destroyed"),
            200000000
        );
        Frames(1);
        b.Source = WasmSource.Url;
        b.Place = "https://example.com/life.wasm";
        End(() => b.Load());
        End(() => b.Load());
        Frames(1);
        Object.Destroy(b.gameObject);
        Frames(3);
        t.Same("its download ends with it", UnityWebRequest.Running, 0);
        Engine.Quit();
        Lines();
    }

    static void Inspector()
    {
        // Numbers that somebody writes into the Inspector.
        foreach (
            (string what, Action<WasmBehaviour> set) in new (string, Action<WasmBehaviour>)[]
            {
                ("Million Steps 0", b => b.MillionSteps = 0),
                ("Million Steps Per Frame 0", b => b.MillionStepsPerFrame = 0),
                ("Million Steps Per Frame -1", b => b.MillionStepsPerFrame = -1),
                ("Milliseconds Per Frame 0", b => b.MillisecondsPerFrame = 0),
                ("Megabytes 0", b => b.MemoryMegabytes = 0),
                ("Lines Per Frame 0", b => b.LinesPerFrame = 0),
            }
        )
        {
            WasmBehaviour b = Life();
            set(b);
            Lines();
            Frames(3);
            bool done = false;
            string call = End(() => b.Begin("solve", (x, error) => done = error == null, 1000));
            Frames(300);
            bool runs = b.Error == null && done && b.Instance != null && b.Call("count") > 0;
            string lines = Lines();
            t.Check(
                what + " works or says why not",
                runs || lines != "",
                "a call of Begin " + (done ? "ends" : "never ends") + ", and the Console is empty"
            );
            t.Note(
                what
                    + ": "
                    + (
                        runs ? "works"
                        : lines == "" ? "silent " + call
                        : lines
                    )
            );
            Engine.Quit();
        }
        // A field changed while it runs.
        WasmBehaviour one = Life("life", "");
        Frames(3);
        one.FrameFunction = "frame";
        Lines();
        Frames(10);
        t.Check(
            "Frame Function written in while it runs",
            one.Call("count") > 0 || Lines() != "",
            "it is never called, and no line says so"
        );
        one.Load();
        Frames(3);
        t.Check("and Load takes it", one.Call("count") > 0);
        one.Asset = null;
        Frames(3);
        t.Check("Asset taken out while it runs", one.Error == null && one.Call("count") > 3, one.Error);
        Engine.Quit();
    }

    static void Many()
    {
        // A prefab with an engine, 200 times.
        WasmFile engine = Asset("quickjs");
        long before = GC.GetTotalMemory(true);
        var watch = Stopwatch.StartNew();
        ShopScripts template = Shop(engine, "function buy(n) { shop.pay(n); return shop.gold }");
        Frames(2);
        long one = GC.GetTotalMemory(true) - before;
        double first = watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        var all = new List<GameObject> { template.gameObject };
        for (int i = 1; i < 200; i++)
            all.Add(Object.Instantiate(template.gameObject));
        Frames(2);
        double rest = watch.Elapsed.TotalMilliseconds / 199;
        long each = (GC.GetTotalMemory(true) - before - one) / 199;
        int good = all.Count(o =>
            o.GetComponent<WasmBehaviour>().Error == null
            && Convert.ToInt32(o.GetComponent<ShopScripts>().Scripts.Call("buy", 30)) == 70
        );
        t.Same("200 of one prefab, each with its own gold", good, 200);
        t.Check("what each of 200 takes", each < 2500000, each / 1000 + " KB for each");
        t.Note(
            "the first one "
                + one / 1000
                + " KB and "
                + first.ToString("0", CultureInfo.InvariantCulture)
                + " ms, each other one "
                + each / 1000
                + " KB and "
                + rest.ToString("0.0", CultureInfo.InvariantCulture)
                + " ms on .NET"
        );
        Engine.Quit();
        Lines();
    }

    static void Scripts()
    {
        // The page's script engine, and the component loads again: by hand, or because a version did not start.
        WasmFile js = Asset("quickjs");
        ShopScripts s = Shop(js, "shop.log('open ' + shop.gold)");
        Frames(3);
        t.Same("the page", s.Shop.Said + Lines(), "open 100;");
        string end = End(() => s.GetComponent<WasmBehaviour>().Load());
        Frames(2);
        string lines = Lines() + end;
        t.Check(
            "Load with the scripts of the page says what to do",
            lines.Contains("make a new object") || s.Shop.Said == "open 100;open 100;",
            s.Shop.Said + " " + lines
        );
        t.Note("Load: " + lines);
        Engine.Quit();

        // Editors of Windows.
        foreach (string engine in new[] { "quickjs", "lua", "python" })
        {
            if (!File.Exists(Path.Combine(engines, engine + ".wasm")))
            {
                t.Note("LEFT OUT " + engine);
                continue;
            }
            var game = new ShopGame();
            ScriptHost New()
            {
                var scripts = new ScriptHost().Add(game);
                var module = new Module(File.ReadAllBytes(Path.Combine(engines, engine + ".wasm")), false);
                var i = new Instance(
                    module,
                    new Wasi().AddTo(scripts.AddTo(new Imports()), module),
                    new Store(new Limits { Fuel = 500000000, Bytes = 64 << 20 })
                );
                if (i.Export("_initialize") is Function)
                    i.Call("_initialize");
                scripts.Start(i);
                return scripts;
            }
            ScriptHost host = New();
            string text =
                engine == "lua" ? "local x = 1\nif x == 1 then\n  shop.log('yes')\nend\n"
                : engine == "python" ? "x = 1\nif x == 1:\n    shop.log('yes')\n"
                : "const x = 1\nif (x === 1) {\n  shop.log('yes')\n}\n";
            string bad = "\n\nnothing.at.all()";
            foreach (string how in new[] { "Unix", "Windows", "BOM", "BOM and Windows" })
            {
                game.Said = "";
                string file =
                    (how.StartsWith("BOM") ? "\uFEFF" : "")
                    + (how.EndsWith("Windows") ? text.Replace("\n", "\r\n") : text);
                string wrong = End(() => New().Run(file, "shop"));
                t.Same(engine + ": a script saved with " + how, game.Said + wrong, "yes;");
                var e = new ScriptError("");
                try
                {
                    New()
                        .Run(
                            file[0] == '\uFEFF'
                                ? file.Substring(1) + bad.Replace("\n", how.EndsWith("Windows") ? "\r\n" : "\n")
                                : file + bad.Replace("\n", how.EndsWith("Windows") ? "\r\n" : "\n"),
                            "shop"
                        );
                }
                catch (ScriptError x)
                {
                    e = x;
                }
                int line = text.Count(c => c == '\n') + 3;
                t.Check(
                    engine + ": the line of a mistake, saved with " + how,
                    (e.Message + e.Calls).Contains(line + ""),
                    "line " + line + " and not " + e.Message + " " + e.Calls
                );
            }
            // Numbers do not know the language of the player.
            t.Same(
                engine + ": a half",
                Convert.ToString(
                    host.Run(
                        engine == "lua" ? "return tostring(shop.rate)"
                        : engine == "python" ? "str(shop.rate)"
                        : "String(shop.rate)"
                    )
                ),
                "1.5"
            );
        }

        // Names of files.
        foreach (string name in new[] { "my shop.wasm", "Käse.wasm", "Işık İğne.wasm", "a+b#1.wasm" })
        {
            Directory.CreateDirectory(Application.persistentDataPath);
            File.WriteAllBytes(Path.Combine(Application.persistentDataPath, name), life);
            var b = new GameObject("file").AddComponent<WasmBehaviour>();
            b.Source = WasmSource.File;
            b.Place = name;
            Functions(b);
            var saved = b.gameObject.AddComponent<WasmSavedStart>();
            saved.Functions = new[] { "library" };
            Directory.CreateDirectory(Application.temporaryCachePath);
            Frames(2);
            t.Check(
                "a file called " + name,
                b.Error == null && b.Call("loaded") == 77 && b.ModuleName == name,
                b.Error + Lines()
            );
            b.Load();
            Frames(1);
            t.Check("and its saved start", saved.WasRestored, "it began anew");
            Engine.Quit();
        }
    }

    static void Clock()
    {
        // A window that asks in a coroutine, which is in the middle when the app sleeps for an hour.
        WasmBehaviour b = Life();
        Frames(2);
        Execution call = b.Instance.Begin("solve", 100000000);
        call.Run(1000);
        Frames(3);
        Lines();
        Engine.Frame(3600);
        string lines = Lines();
        t.Check("no warning about 5 seconds after an hour asleep and 4 frames", !lines.Contains("5 seconds"), lines);
        Engine.Quit();
        // The clock of the phone goes back an hour in the middle of a call of many frames: only Stopwatch counts here.
        b = Life();
        Frames(2);
        bool done = false;
        b.Begin("solve", (x, error) => done = error == null, 3000000);
        for (int i = 0; i < 500 && !done; i++)
            Engine.Frame(i == 2 ? -3600 : 0.02);
        t.Check("the clock goes back an hour in a call of many frames", done, b.Error);
        Engine.Quit();
        // Off and on while a call of many frames is open.
        b = Life();
        Frames(2);
        done = false;
        b.Begin("solve", (x, error) => done = error == null, 30000000);
        Frames(2);
        b.enabled = false;
        Frames(20);
        t.Check("nothing goes on while the component is off", !done);
        b.enabled = true;
        for (int i = 0; i < 2000 && !done; i++)
            Engine.Frame();
        t.Check("and it goes on after that", done, b.Error);
        Engine.Quit();
        Lines();
    }

    static int Main(string[] a)
    {
        engines = a[0];
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(a[2]);
        t = new Tests(a[1], "week-component");
        t.Note(a[2] + ": a half is " + 0.5);
        Order();
        Listeners();
        Inspector();
        Many();
        Scripts();
        Clock();
        return t.Done();
    }
}
