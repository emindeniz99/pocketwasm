// An app that lives like a game for a whole night. Each minute it goes to another scene and does there what a game does with the engine; plugins run in each frame. One line for each minute goes into log/night.tsv, and what nobody planned into log/unplanned.txt. night.sh starts it, puts it away, ends it and measures it from outside.
// Before NightEditor.Prepare has set this symbol there are no guests, and the project has to compile without them.
#if WASM_GUESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using EventSample;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using PocketWasm;
using PocketWasm.Scripts;
using Debug = UnityEngine.Debug;
using Module = PocketWasm.Module;

[Guest]
public sealed partial class Unit
{
    public int Hp { get; private set; } = 40;

    public int Heal(int points)
    {
        return Hp += points;
    }
}

[Guest("game")]
public sealed partial class Bridge
{
    public Unit Hero { get; } = new Unit();
}

// Both ends of all Update functions of a frame.
[DefaultExecutionOrder(-1000)]
public sealed class First : MonoBehaviour
{
    public static long At;

    void Update()
    {
        At = Stopwatch.GetTimestamp();
    }
}

[DefaultExecutionOrder(1000)]
public sealed class Last : MonoBehaviour
{
    void Update()
    {
        Night.Me.EndOfFrame();
    }
}

public sealed partial class Night : MonoBehaviour
{
    public static Night Me;
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
    const double Day = 86400000;

    // ---- one line for each minute

    const int Most = 12000;
    readonly float[] frames = new float[Most],
        quiet = new float[Most],
        updates = new float[Most];
    int count,
        quiets,
        slow,
        skip,
        pauses;
    string doing = "",
        longestIn = "";
    float longest;
    readonly List<string> names = new List<string>();
    readonly Dictionary<string, string> line = new Dictionary<string, string>();
    readonly List<double> saves = new List<double>();
    string folder,
        log;
    int planned,
        unplanned,
        wrong,
        minute,
        starts;

    // What has to be gone when nobody uses it any more.
    readonly List<WeakReference> made = new List<WeakReference>();

    static double Ms(long from)
    {
        return (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
    }

    void Note(string name, object value)
    {
        if (!names.Contains(name))
            names.Add(name);
        line[name] = value is double d ? d.ToString("F3") : value + "";
    }

    void Write(string file, string text)
    {
        File.AppendAllText(Path.Combine(log, file), text + "\n");
    }

    void Is(string what, bool good, string found)
    {
        if (good)
            return;
        wrong++;
        Write("unplanned.txt", DateTime.UtcNow.ToString("HH:mm:ss") + " WRONG " + what + ": " + found);
        Debug.Log("NIGHT WRONG " + what + ": " + found);
    }

    // Warnings and errors that belong to the plan: three plugins are bad, and the events ask for sounds that this app does not have.
    void Heard(string text, string stack, LogType type)
    {
        if (type == LogType.Log)
            return;
        if (text.StartsWith("WebAssembly: bad-") || text.StartsWith("an event wants a"))
        {
            planned++;
            return;
        }
        lock (made)
            if (++unplanned <= 200)
                Write("unplanned.txt", DateTime.UtcNow.ToString("HH:mm:ss") + " " + type + " " + text + "\n" + stack);
    }

    public void EndOfFrame()
    {
        float update = (float)Ms(First.At),
            frame = Time.unscaledDeltaTime * 1000;
        // The first frames after the app came back have the time that it was away.
        if (skip > 0)
        {
            skip--;
            return;
        }
        if (count >= Most)
            return;
        updates[count] = update;
        frames[count++] = frame;
        if (frame > 25)
            slow++;
        // The work of a frame shows in the time of the next one.
        if (doing == "" && before == "")
            quiet[quiets++] = frame;
        if (frame > longest)
        {
            longest = frame;
            longestIn = (before != "" ? before : doing) + "@" + DateTime.UtcNow.ToString("ss.f");
        }
        before = doing;
    }

    string before = "";

    void OnApplicationPause(bool isPaused)
    {
        skip = 10;
        if (isPaused)
            pauses++;
    }

    static double Of(float[] all, int length, double part)
    {
        if (length == 0)
            return 0;
        Array.Sort(all, 0, length);
        return all[Math.Min(length - 1, (int)(length * part))];
    }

    static long Size(string at)
    {
        return Directory.Exists(at)
            ? new DirectoryInfo(at).GetFiles("*", SearchOption.AllDirectories).Sum(x => x.Length)
            : 0;
    }

    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        // A file beside the logs says when it is not the whole night: "bare", "returns" or "still" (Bare.cs), "parts", "cube" or "short" (Parts.cs).
        string says = Path.Combine(Application.persistentDataPath, "mode");
        string mode = File.Exists(says) ? File.ReadAllText(says).Trim() : "";
        if (mode == "bare" || mode == "returns" || mode == "still")
        {
            Bare.Mode = mode;
            DontDestroyOnLoad(new GameObject("Bare", typeof(Bare)));
            if (mode != "returns")
                return;
        }
        var o = new GameObject("Night");
        DontDestroyOnLoad(o);
        o.AddComponent<First>();
        o.AddComponent<Last>();
        Me = o.AddComponent<Night>();
        Me.isParts = mode == "parts" || mode == "cube" || mode == "short";
        Me.isCube = mode == "cube";
        Me.isShort = mode == "short";
    }

    void Awake()
    {
        Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
        Application.targetFrameRate = 60;
        // Both belong to this app's window alone: no setting of the phone changes.
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Screen.brightness = 0.01f;
        folder = Path.Combine(Application.persistentDataPath, "night");
        log = Path.Combine(Application.persistentDataPath, "log");
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(log);
        Application.logMessageReceivedThreaded += Heard;
        starts = PlayerPrefs.GetInt("starts") + 1;
        PlayerPrefs.SetInt("starts", starts);
        PlayerPrefs.Save();
    }

    IEnumerator Start()
    {
        Debug.Log("NIGHT start " + starts + ", " + Application.unityVersion);
        Forever();
        LookAtSave(true);
        if (isParts)
        {
            StartCoroutine(Parts());
            yield break;
        }
        loop = StartCoroutine(Loop());
        saver = StartCoroutine(Saves());
        yield break;
    }

    Coroutine loop,
        saver;
    float savedAt;

    IEnumerator Loop()
    {
        for (; ; minute++)
            yield return Minute();
    }

    // An error ends a coroutine, and the night should go on.
    void Watch()
    {
        if (loop != null && Time.realtimeSinceStartup > began + 150)
        {
            Is("minute " + minute, false, "it stands in: " + doing);
            StopCoroutine(loop);
            EndEvent();
            minute++;
            loop = StartCoroutine(Loop());
            began = Time.realtimeSinceStartup;
        }
        if (saver != null && Time.realtimeSinceStartup > savedAt + 100)
        {
            Is("save " + (saved + 1), false, "no save for 100 seconds");
            StopCoroutine(saver);
            savedAt = Time.realtimeSinceStartup;
            saver = StartCoroutine(Saves());
        }
    }

    // ---- what lives as long as the app: a plugin and a script in Lua, in each frame

    Instance always;
    uint alwaysHas = 1;
    ScriptHost lua;
    Instance luaEngine;
    int ticks;

    static byte[] Read(string name)
    {
        return Resources.Load<WasmFile>(name).Bytes;
    }

    Instance Made(Module module, Imports imports, long megabytes, long steps = 2000000000)
    {
        var store = new Store(new Limits { Bytes = megabytes << 20, Fuel = steps });
        var one = new Instance(module, imports, store);
        made.Add(new WeakReference(one));
        made.Add(new WeakReference(store));
        made.Add(new WeakReference(module));
        return one;
    }

    void Forever()
    {
        always = Made(new Module(Read("fly")), new Imports(), 16);
        lua = Script("lua", out luaEngine);
        lua.Run(
            "local kept = {} function tick(n) kept[n % 100] = { n = n, name = 'thing ' .. n } game.hero:heal(1) local s = 0 for _, one in pairs(kept) do s = s + one.n end return s end"
        );
    }

    ScriptHost Script(string engine, out Instance instance)
    {
        ScriptHost scripts = new ScriptHost().Give(new Bridge());
        var module = new Module(Read(engine));
        Imports imports = scripts.AddTo(new Imports());
        imports.MissingFunctionsTrap = true;
        instance = Made(module, new Wasi().AddTo(imports, module), 64);
        if (Array.IndexOf(module.ExportNames, "_initialize") >= 0)
            instance.Call("_initialize");
        scripts.First(instance);
        return scripts;
    }

    // What fly.wat does, in C#: so each result can be checked, also after hours.
    static uint Flown(uint x)
    {
        for (int i = 0; i < 1000; i++)
        {
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
        }
        return x;
    }

    void Update()
    {
        Watch();
        if (always == null || lua == null || isStill)
            return;
        always.Call("frame", Bits.Of(Time.unscaledDeltaTime));
        alwaysHas = Flown(alwaysHas);
        ticks++;
        lua.Call("tick", ticks);
        lua.Update();
    }

    // ---- a save every three seconds, whole whenever the app ends

    Services services;
    int saved;

    static byte[] Content(int n)
    {
        var r = new byte[8 + n * 7919 % 60000];
        for (int i = 0; i < r.Length; i++)
            r[i] = (byte)(i < 4 ? n >> i * 8 : n * 31 + i);
        return r;
    }

    Services Files()
    {
        string at = Path.Combine(folder, "files");
        Directory.CreateDirectory(at);
        return new Services { Files = new Module(Read("files")), Folder = at };
    }

    // The number that the app said is saved stands in a plain file. The save may be one further, when the app ended between the two.
    void LookAtSave(bool isStart)
    {
        string said = Path.Combine(folder, "said");
        int last = saved;
        if (isStart)
        {
            byte[] b = File.Exists(said) ? File.ReadAllBytes(said) : new byte[8];
            last = BitConverter.ToInt32(b, 0);
            Is("the number", last == 0 || BitConverter.ToInt32(b, 4) == ~last, last + "");
        }
        services = services ?? Files();
        byte[] file = services.ReadFile("save");
        int found = file == null || file.Length < 4 ? 0 : BitConverter.ToInt32(file, 0);
        bool isWhole = found == 0 || file.SequenceEqual(Content(found));
        Is(
            "the save",
            isWhole && (found == last || isStart && found == last + 1),
            "said " + last + ", found " + found + ", whole " + isWhole
        );
        if (isStart)
            Write(
                "starts.txt",
                DateTime.UtcNow.ToString("HH:mm:ss") + " start " + starts + ": said " + last + ", found " + found + ", whole " + isWhole
            );
        saved = found;
    }

    IEnumerator Saves()
    {
        using (
            var said = new FileStream(Path.Combine(folder, "said"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read)
        )
            for (; ; )
            {
                yield return new WaitForSecondsRealtime(3);
                doing = doing == "" ? "save" : doing;
                int n = saved + 1;
                long from = Stopwatch.GetTimestamp();
                services.WriteFile("save", Content(n));
                saves.Add(Ms(from));
                saved = n;
                savedAt = Time.realtimeSinceStartup;
                var b = new byte[8];
                BitConverter.GetBytes(n).CopyTo(b, 0);
                BitConverter.GetBytes(~n).CopyTo(b, 4);
                said.Position = 0;
                said.Write(b, 0, 8);
                said.Flush();
                if (n % 5 == 0)
                    services.WriteFile("deep/other" + n % 3, Content(n));
                yield return null;
                if (doing == "save")
                    doing = "";
            }
    }

    // ---- a minute

    IEnumerator Until(float second)
    {
        doing = "";
        while (Time.realtimeSinceStartup < began + second)
            yield return null;
    }

    float began;

    IEnumerator Minute()
    {
        began = Time.realtimeSinceStartup;
        int collections = GC.CollectionCount(0);
        long from;

        doing = "scene";
        services.Close();
        services = Files();
        from = Stopwatch.GetTimestamp();
        yield return SceneManager.LoadSceneAsync("Scene" + minute % 3, LoadSceneMode.Single);
        Note("scene ms", Ms(from));
        // The plugins of this scene: the sample that moves a cube, and one that this script calls itself.
        new GameObject("Orbit").AddComponent<PocketWasm.Samples.OrbitSample>();
        WasmBehaviour fly = WasmBehaviour.Create(new GameObject("Fly"), Resources.Load<WasmFile>("fly"));
        fly.FrameFunction = "frame";
        fly.Started += x => made.Add(new WeakReference(x.Instance));

        yield return Until(3);
        doing = "event";
        yield return Event(minute % 5);

        yield return Until(16);
        doing = "quickjs";
        from = Stopwatch.GetTimestamp();
        QuickJs(minute % 2 == 1);
        Note(minute % 2 == 1 ? "js kept ms" : "js ms", Ms(from));
        yield return null;

        yield return Until(20);
        doing = "lua";
        from = Stopwatch.GetTimestamp();
        ScriptHost small = Script("lua", out Instance engine);
        object r = small.Run("local t = {} for i = 1, 2000 do t[i] = { n = i } end local s = 0 for _, x in ipairs(t) do s = s + x.n end return s + game.hero:heal(1)");
        Is("Lua", Convert.ToInt32(r) == 2001041, r + "");
        Note("lua ms", Ms(from));
        small = null;
        engine = null;
        yield return null;

        yield return Until(25);
        doing = "plugin";
        from = Stopwatch.GetTimestamp();
        Plugin();
        Note("plugin ms", Ms(from));
        yield return null;

        yield return Until(30);
        doing = "bad";
        yield return Bad(minute % 6);

        yield return Until(42);
        doing = "yard";
        from = Stopwatch.GetTimestamp();
        uint x1 = 1;
        for (int i = 0; i < 500; i++)
            x1 = Flown(x1);
        Note("C# yard ms", Ms(from));
        Is("C#", x1 != 0, "0");
        yield return null;
        Instance yard = Made(new Module(Read("fly")), new Imports(), 16);
        from = Stopwatch.GetTimestamp();
        for (int i = 0; i < 50; i++)
            yard.Call("frame", 0);
        Note("engine yard ms", Ms(from));
        uint x2 = 1;
        for (int i = 0; i < 50; i++)
            x2 = Flown(x2);
        Is("the yard", (uint)yard.Call("state") == x2, "another state");
        yard = null;
        yield return null;

        yield return Until(48);
        doing = "look";
        LookAtSave(false);
        // Up to here for hours, in each frame.
        Is("the plugin of all frames", (uint)always.Call("state") == alwaysHas, "after " + ticks + " frames");
        Is("the engine of all frames", Convert.ToInt32(lua.Run("return game.hero.hp")) == 40 + ticks, ticks + " frames");
        uint has = 1;
        int flown = (int)fly.Call("frames");
        for (int i = 0; i < flown; i++)
            has = Flown(has);
        Is("the plugin of the scene", (uint)fly.Call("state") == has && flown > 100, "after " + flown + " frames");
        Is("the plugin of the scene has no error", fly.Error == null, fly.Error);
        yield return null;
        Note("event store", eventStore?.BytesUsed ?? 0);
        EndEvent();
        fly = null;
        yield return null;

        yield return Until(52);
        // Every ten minutes what C# holds after a whole collection, and how many modules, stores and instances are still there.
        if (minute % 10 == 9 || minute == 1)
        {
            doing = "collect";
            yield return null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Note("live KB", GC.GetTotalMemory(false) >> 10);
            made.RemoveAll(x => !x.IsAlive);
            Note("alive", made.Count);
            yield return null;
        }
        yield return Until(58);
        doing = "line";
        Note("heap used KB", Profiler.GetMonoUsedSizeLong() >> 10);
        Note("heap KB", Profiler.GetMonoHeapSizeLong() >> 10);
        Note("Unity KB", Profiler.GetTotalAllocatedMemoryLong() >> 10);
        Note("Unity reserved KB", Profiler.GetTotalReservedMemoryLong() >> 10);
        Note("collections", GC.CollectionCount(0) - collections);
        Note("lua store", luaEngine.Store.BytesUsed);
        Note("always store", always.Store.BytesUsed);
        Note("files bytes", Size(folder) + Size(Path.Combine(Application.persistentDataPath, "events")));
        Note("cache bytes", Size(Application.temporaryCachePath));
        Note("save", saved);
        double[] times = saves.OrderBy(s => s).ToArray();
        saves.Clear();
        Note("save ms", times.Length == 0 ? 0 : times[times.Length / 2]);
        Note("save longest ms", times.Length == 0 ? 0 : times[times.Length - 1]);
        Note("frames", count);
        Note("over 25 ms", slow);
        Note("longest", (double)longest);
        Note("longest in", longestIn);
        Note("frame median", Of(frames, count, 0.5));
        Note("frame 99%", Of(frames, count, 0.99));
        Note("quiet 99%", Of(quiet, quiets, 0.99));
        Note("quiet longest", Of(quiet, quiets, 1));
        Note("update median", Of(updates, count, 0.5));
        Note("update 99%", Of(updates, count, 0.99));
        Note("pauses", pauses);
        Note("planned", planned);
        Note("unplanned", unplanned);
        Note("wrong", wrong);
        count = quiets = slow = pauses = 0;
        longest = 0;
        var all = new StringBuilder(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss") + "\tstart=" + starts + "\tminute=" + minute);
        foreach (string name in names)
            if (line.TryGetValue(name, out string value))
                all.Append('\t').Append(name).Append('=').Append(value);
        line.Clear();
        Write("night.tsv", all.ToString());
        Debug.Log("NIGHT minute " + minute + ", unplanned " + unplanned + ", wrong " + wrong);
        yield return Until(59.5f);
    }

    // ---- the parts

    void QuickJs(bool isKept)
    {
        ScriptHost js;
        Instance instance;
        if (isKept)
        {
            // From the file of the start before, as a game does it.
            js = new ScriptHost().Give(new Bridge());
            var module = new Module(Read("quickjs"));
            Imports imports = js.AddTo(new Imports());
            imports.MissingFunctionsTrap = true;
            new Wasi().AddTo(imports, module);
            var kept = new SavedStart(Path.Combine(folder, "quickjs.state"), 1);
            instance = kept.Start(
                module,
                imports,
                () => new Store(new Limits { Bytes = 64 << 20 }),
                first =>
                {
                    first.Call("_initialize");
                    js.First(first);
                },
                js.Use
            );
            Is("the state is kept", kept.NotSaved == null, kept.NotSaved?.Message);
            made.Add(new WeakReference(instance));
        }
        else
            js = Script("quickjs", out instance);
        object r = js.Run(
            "let t = []; for (let i = 1; i <= 2000; i++) t.push({ n: i }); t.reduce((s, x) => s + x.n, 0) + game.hero.heal(1)"
        );
        Is("QuickJS", Convert.ToInt32(r) == 2001041, r + "");
    }

    // A server that has a new version each minute. The section "about" is what tools/sign.mjs writes: a name and a number.
    static byte[] Version(byte[] module, int version)
    {
        var r = new List<byte>(module);
        var says = new List<byte> { 5, (byte)'a', (byte)'b', (byte)'o', (byte)'u', (byte)'t', 4, (byte)'s', (byte)'h', (byte)'o', (byte)'p' };
        uint v = (uint)version;
        for (; v > 127; v >>= 7)
            says.Add((byte)(v | 128));
        says.Add((byte)v);
        r.Add(0);
        r.Add((byte)says.Count);
        r.AddRange(says);
        return r.ToArray();
    }

    void Plugin()
    {
        string at = Path.Combine(folder, "plugins");
        Directory.CreateDirectory(at);
        var loader = new Loader(at, (name, version, file) => Loader.VersionOf(file, out string who) == version && who == name);
        int has = PlayerPrefs.GetInt("plugin");
        Module module = loader.Find("shop", has);
        Is("the plugin is kept", has == 0 || module != null, "version " + has + " is not there");
        for (int i = 0; i < 2; i++)
        {
            if (module != null)
            {
                Instance one = Made(module, new Imports(), 16);
                // Two modules by turns, so the answer says which one runs.
                long says = one.Call("price", 100);
                Is("the version that runs", says == 100 + has % 2, "version " + has + " says " + says);
            }
            if (i == 1)
                break;
            has++;
            module = loader.Keep("shop", has, Version(Read("shop" + has % 2), has));
            PlayerPrefs.SetInt("plugin", has);
            PlayerPrefs.Save();
        }
        Note("version", has);
    }

    string Traps(string file, string function, string words)
    {
        try
        {
            long r = Made(new Module(Read(file)), new Imports(), 64, 5000000).Call(function);
            return "no error, " + r;
        }
        catch (WasmTrap e)
        {
            return e.Message.Contains(words) ? null : e.Message;
        }
    }

    IEnumerator Bad(int kind)
    {
        string file = kind == 0 ? "bad-trap" : kind == 2 ? "bad-endless" : kind == 4 ? "bad-greedy" : null;
        if (file == null)
            yield break;
        // Once from C#, which catches it, and once by the component, which writes it into the log.
        if (kind == 0)
            foreach (string one in new[] { "unreachable:unreachable", "outside:out of bounds", "divide:divide by zero", "deep:" })
            {
                string found = Traps(file, one.Split(':')[0], one.Split(':')[1]);
                Is(one, found == null, found);
            }
        else if (kind == 2)
        {
            string found = Traps(file, "alone", "fuel");
            Is("endless", found == null, found);
        }
        else
        {
            long pages = Made(new Module(Read(file)), new Imports(), 64, 100000000).Call("all");
            Is("greedy", pages > 500 && pages <= 1024, pages + " pages");
            Note("greedy pages", pages);
        }
        yield return null;
        int had = planned;
        WasmBehaviour b = WasmBehaviour.Create(new GameObject(file), Resources.Load<WasmFile>(file));
        b.FrameFunction = "frame";
        b.MillionSteps = 3;
        b.MillionStepsPerFrame = 1;
        b.Megabytes = 64;
        for (int i = 0; i < 20; i++)
            yield return null;
        Is(file + " in the component", b.Error != null && planned == had + 1, b.Error ?? "no error");
        Destroy(b.gameObject);
    }

    // ---- the five events, as unity/Trial/Events.cs plays them: a hand that is not there touches the buttons

    static T Of<T>(DemoGame game, string name)
    {
        return (T)typeof(DemoGame).GetField(name, Hidden).GetValue(game);
    }

    DemoGame game;
    Store eventStore;

    IEnumerator Event(int which)
    {
        string name = new[] { "offer", "daily", "wheel", "questions", "hunt" }[which];
        string want = new[]
        {
            "600 coins, 50 gem, 1 skin",
            "1600 coins, 5 gem, 10 gem, 50 gem",
            "1000 coins, 1 skin",
            "1000 coins, 10 gem",
            "1200 coins, 50 gem, 1 skin",
        }[which];
        int[] touches = new[]
        {
            new[] { -1, 0 },
            new[] { 0, -3, 0, -3, 0, -3, 0, -3, 0, -3, 0, -3, 0 },
            new[] { 0, 0 },
            new[] { 0, 2, 1, 0, 0 },
            new[] { 2, 0, 0, 0, -2, 1, 0, -2, 2, 0 },
        }[which];
        // A new player: what the event kept goes, as when somebody else logs in.
        typeof(UnityGame).GetMethod("Forget", Hidden).Invoke(null, null);
        string kept = Path.Combine(Application.persistentDataPath, "events");
        if (Directory.Exists(kept))
            foreach (string file in Directory.GetFiles(kept, "key-" + name + "*"))
                File.Delete(file);
        long from = Stopwatch.GetTimestamp();
        var o = new GameObject(name);
        game = o.AddComponent<DemoGame>();
        game.module = Resources.Load<WasmFile>(name);
        game.about = Resources.Load<TextAsset>(name + "-about");
        game.Save("demo.player", JsonUtility.ToJson(new Owned { coins = 1000 }));
        yield return null;
        yield return null;
        Note("event begins ms", Ms(from));
        var script = Of<JzScript>(game, "script");
        var host = Of<EventHost>(game, "host");
        if (script == null || host == null)
        {
            Is(name, false, "does not begin: " + Of<string>(game, "wrong"));
            yield break;
        }
        made.Add(new WeakReference(script));
        eventStore = (script.GetType().GetFields(Hidden).Select(f => f.GetValue(script)).FirstOrDefault(v => v is Instance) as Instance)?.Store;
        double at = (DateTime.UtcNow.Ticks - 621355968000000000) / 10000.0 - script.Time;
        script.Clock = () => at + script.Time;
        host.Draw = below => below - 1;
        foreach (int touch in touches)
        {
            if (touch == -1)
            {
                script.Call("touched");
                continue;
            }
            if (touch < -1)
            {
                yield return null;
                for (int i = 0; i < 24; i++)
                    host.Advance(Day / 24);
                if (touch == -3)
                    script.Call("start", JsonUtility.FromJson<About>(game.about.text).Start());
                continue;
            }
            float stop = Time.realtimeSinceStartup + 10;
            while (Of<WindowContent>(game, "window") == null && Time.realtimeSinceStartup < stop)
                yield return null;
            if (Of<WindowContent>(game, "window") == null)
            {
                Is(name, false, "there is no window: " + (Of<string>(game, "wrong") ?? "no error"));
                yield break;
            }
            // Long enough to be drawn.
            for (int i = 0; i < 10; i++)
                yield return null;
            var answer = Of<Action<int>>(game, "answer");
            typeof(DemoGame).GetField("window", Hidden).SetValue(game, null);
            answer(touch);
        }
        for (int i = 0; i < 5; i++)
            yield return null;
        var owned = Of<Owned>(game, "owned");
        string found = owned.coins + " coins" + (owned.bag.Length > 0 ? ", " : "") + string.Join(", ", owned.bag);
        Is(name, found == want, found);
    }

    void EndEvent()
    {
        if (game != null)
            Destroy(game.gameObject);
        game = null;
        eventStore = null;
    }
}
#endif
