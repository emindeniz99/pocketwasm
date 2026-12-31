// What takes the time of the first event after a start, and what an event leaves in Unity's memory. The file "mode" in the app's folder says which: "plain", "gui", "prepared", "both", "steps", "ugui", "leave" or "cache". Results go into log/first.tsv and log/leave.tsv.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using EventSample;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using PocketWasm;
using PocketWasm.Scripts;
using Module = PocketWasm.Module;

// The simplest thing that OnGUI can draw.
public sealed class Drawn : MonoBehaviour
{
    public Func<string> Text = () => "0123456789 coins";
    public bool HasButton = true;

    void OnGUI()
    {
        long from = Stopwatch.GetTimestamp();
        GUILayout.Label(Text());
        First.At("own OnGUI, label, " + Event.current.type, from);
        from = Stopwatch.GetTimestamp();
        if (HasButton)
            GUILayout.Button("Close");
        First.At("own OnGUI, button, " + Event.current.type, from);
    }
}

public sealed class DrawnPicture : MonoBehaviour
{
    public Texture2D Picture;

    void OnGUI()
    {
        GUILayout.Label(Picture, GUILayout.MaxHeight(200));
    }
}

// Says only that it wants to draw.
public sealed class Empty : MonoBehaviour
{
    void OnGUI() { }
}

public sealed class First : MonoBehaviour
{
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
    static readonly StringBuilder steps = new StringBuilder();
    static long last;
    static bool isTimed;

    // What DemoGame looks at in this app: make.sh writes these questions into its copy.
    public static bool NoWindows,
        NoSounds,
        NoPictures;
    string mode,
        log;

    // The time since the step before, or since the given moment.
    public static void At(string name, long from = 0)
    {
        long now = Stopwatch.GetTimestamp();
        if (isTimed && (from == 0 || now - from > Stopwatch.Frequency / 1000))
            steps.Append('\t').Append(name).Append('=').Append(((now - (from == 0 ? last : from)) * 1000.0 / Stopwatch.Frequency).ToString("F1"));
        last = Stopwatch.GetTimestamp();
    }

    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        var o = new GameObject("First");
        DontDestroyOnLoad(o);
        o.AddComponent<First>();
    }

    void Write(string file, string text)
    {
        File.AppendAllText(Path.Combine(log, file), text + "\n");
    }

    IEnumerator Start()
    {
        Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Screen.brightness = 0.01f;
        log = Path.Combine(Application.persistentDataPath, "log");
        Directory.CreateDirectory(log);
        string says = Path.Combine(Application.persistentDataPath, "mode");
        mode = File.Exists(says) ? File.ReadAllText(says).Trim() : "plain";
        if (UnityEngine.Debug.isDebugBuild)
            Watch();
        yield return new WaitForSecondsRealtime(2);
        if (mode == "cache")
            yield return Cache();
        else if (mode.StartsWith("leave"))
            yield return Leave();
        else
            yield return Timed();
        UnityEngine.Debug.Log("FIRST end " + mode);
    }

    // ---- the first event

    static readonly string[] names = { "offer", "daily", "wheel", "questions", "hunt" };

    IEnumerator Timed()
    {
        string name = names[2];
        isTimed = true;
        if (mode == "steps")
        {
            last = Stopwatch.GetTimestamp();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            At("the font that Unity has");
            font.RequestCharactersInTexture("0123456789 coins Close", 13);
            At("its first letters");
            yield return Longest("the font", 5);
            new GameObject("Empty", typeof(Empty));
            yield return Longest("an OnGUI that draws nothing", 10);
            Draws(() => "0123456789 coins", false);
            yield return Longest("a label of OnGUI", 10);
            Draws(() => "0123456789 coins", true);
            yield return Longest("a button of OnGUI", 10);
        }
        if (mode == "ugui")
        {
            last = Stopwatch.GetTimestamp();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            At("the font that Unity has");
            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var button = new GameObject("Button", typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            button.transform.SetParent(canvas.transform, false);
            var label = new GameObject("Label", typeof(UnityEngine.UI.Text));
            label.transform.SetParent(button.transform, false);
            UnityEngine.UI.Text text = label.GetComponent<UnityEngine.UI.Text>();
            text.font = font;
            text.color = Color.black;
            text.text = "0123456789 coins Close";
            At("canvas, picture, button and text of Unity UI");
            yield return Longest("a first window of Unity UI", 10);
            Destroy(canvas);
            yield return Frames(5);
            Draws(() => "0123456789 coins", true);
            yield return Longest("then a label and a button of OnGUI", 10);
        }
        if (mode == "gui" || mode == "both")
        {
            last = Stopwatch.GetTimestamp();
            var o = new GameObject("Drawn", typeof(Drawn));
            yield return Longest("a label and a button of OnGUI", 10);
            Destroy(o);
            yield return Frames(5);
        }
        if (mode == "prepared" || mode == "both")
        {
            last = Stopwatch.GetTimestamp();
            Module module = Resources.Load<WasmFile>(name).Module;
            At("the asset's module");
            var functions = new EventHost(name, new GameObject("game").AddComponent<DemoGame>()).Functions;
            Task work = Task.Run(() => new JzScript(module, functions).Prepare());
            yield return Longest("while another thread prepares", 0, () => work.IsCompleted);
            At("another thread was done after");
            if (work.Exception != null)
                At("ERROR " + work.Exception.InnerException);
            yield return Frames(5);
        }
        last = Stopwatch.GetTimestamp();
        DemoGame game = Make(name);
        At("object with the component");
        yield return Longest("the first event", 60);
        Destroy(game.gameObject);
        yield return Frames(5);
        // The same one again, and another one.
        steps.Append("\tAGAIN=");
        game = Make(name);
        yield return Longest("the same event again", 30);
        Destroy(game.gameObject);
        yield return Frames(5);
        steps.Append("\tOTHER=");
        game = Make(names[4]);
        yield return Longest("another event", 30);
        Write("first.tsv", DateTime.UtcNow.ToString("HH:mm:ss") + "\t" + mode + steps);
    }

    static DemoGame Make(string name)
    {
        var o = new GameObject(name);
        DemoGame game = o.AddComponent<DemoGame>();
        game.module = Resources.Load<WasmFile>(name);
        game.about = Resources.Load<TextAsset>(name + "-about");
        return game;
    }

    IEnumerator Longest(string what, int n, Func<bool> until = null)
    {
        float most = 0;
        int at = 0;
        for (int i = 0; until == null ? i < n : !until(); i++)
        {
            yield return null;
            if (Time.unscaledDeltaTime > most)
            {
                most = Time.unscaledDeltaTime;
                at = i;
            }
        }
        steps.Append("\tFRAME ").Append(what).Append(", number ").Append(at).Append('=').Append((most * 1000).ToString("F1"));
    }

    // In a development build: what Unity's own markers say about each frame above 60 ms, the largest first. One marker can stand inside of another.
    readonly List<KeyValuePair<string, ProfilerRecorder>> markers = new List<KeyValuePair<string, ProfilerRecorder>>();

    void Watch()
    {
        var all = new List<ProfilerRecorderHandle>();
        ProfilerRecorderHandle.GetAvailable(all);
        foreach (ProfilerRecorderHandle one in all)
        {
            ProfilerRecorderDescription about = ProfilerRecorderHandle.GetDescription(one);
            if (about.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds)
                markers.Add(new KeyValuePair<string, ProfilerRecorder>(about.Name, ProfilerRecorder.StartNew(about.Category, about.Name, 1)));
        }
        Write("markers.tsv", "MARKERS " + markers.Count);
    }

    void LateUpdate()
    {
        if (markers.Count == 0 || Time.unscaledDeltaTime < 0.06f)
            return;
        Write("markers.tsv", "FRAME " + Time.frameCount + ", " + (Time.unscaledDeltaTime * 1000).ToString("F1") + " ms");
        foreach (var one in markers.Where(m => m.Value.Valid && m.Value.LastValue > 5000000).OrderByDescending(m => m.Value.LastValue).Take(40))
            Write("markers.tsv", "\t" + (one.Value.LastValue / 1e6).ToString("F1") + "\t" + one.Key);
    }

    static IEnumerator Frames(int n)
    {
        for (int i = 0; i < n; i++)
            yield return null;
    }

    // ---- what stays

    [StructLayout(LayoutKind.Sequential)]
    struct Allocated
    {
        public UIntPtr arena, ordblks, smblks, hblks, hblkhd, usmblks, fsmblks, uordblks, fordblks, keepcost;
    }

    [DllImport("c")]
    static extern Allocated mallinfo();

    long unity,
        native,
        managed;

    IEnumerator Look()
    {
        yield return SceneManager.LoadSceneAsync("Scene0", LoadSceneMode.Single);
        yield return Resources.UnloadUnusedAssets();
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            yield return null;
        }
        unity = Profiler.GetTotalAllocatedMemoryLong();
        native = (long)mallinfo().uordblks;
        managed = GC.GetTotalMemory(false);
    }

    // Four times fifty goes with a look after each: what grows does so four times.
    IEnumerator Part(string name, Func<int, IEnumerator> go)
    {
        for (int i = 0; i < 30; i++)
            yield return go(i);
        yield return Look();
        string u = "",
            n = "",
            c = "";
        for (int round = 0; round < 4; round++)
        {
            long unity0 = unity,
                native0 = native,
                managed0 = managed;
            for (int i = 0; i < 50; i++)
            {
                if (i % 10 == 9)
                    yield return SceneManager.LoadSceneAsync("Scene" + i / 10 % 3, LoadSceneMode.Single);
                yield return go(i);
            }
            yield return Look();
            u += " " + (unity - unity0) / 50;
            n += " " + (native - native0) / 50;
            c += " " + (managed - managed0) / 50;
        }
        Write("leave.tsv", DateTime.UtcNow.ToString("HH:mm:ss") + "\t" + name + "\tunity=" + u + "\tnative=" + n + "\tC#=" + c + "\tunity now=" + unity + "\twrong=" + wrong);
    }

    static IEnumerator Shown(GameObject o)
    {
        yield return Frames(4);
        Destroy(o);
        yield return Frames(2);
    }

    static GameObject Draws(Func<string> text, bool hasButton)
    {
        var o = new GameObject("Drawn");
        Drawn d = o.AddComponent<Drawn>();
        d.Text = text;
        d.HasButton = hasButton;
        return o;
    }

    int count,
        wrong;

    // Another text in each frame, for a long time, drawn by OnGUI and by Unity UI; and a picture that a scene takes away and that is loaded again.
    IEnumerator Cache()
    {
        yield return Look();
        long first = unity,
            first2 = native;
        GameObject o = Draws(() => "coins " + ++count, false);
        DontDestroyOnLoad(o);
        for (int i = 1; i <= 24; i++)
        {
            yield return Frames(1000);
            yield return Look();
            Write("leave.tsv", "OnGUI, texts drawn\t" + count + "\tunity=" + (unity - first) + "\tnative=" + (native - first2));
        }
        Destroy(o);
        yield return Frames(300);
        yield return Look();
        Write("leave.tsv", "nobody draws any more\t" + count + "\tunity=" + (unity - first) + "\tnative=" + (native - first2));
        var canvas = new GameObject("Canvas", typeof(Canvas));
        DontDestroyOnLoad(canvas);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var label = new GameObject("Label", typeof(UnityEngine.UI.Text));
        label.transform.SetParent(canvas.transform, false);
        UnityEngine.UI.Text text = label.GetComponent<UnityEngine.UI.Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = "coins 0";
        yield return Frames(60);
        yield return Look();
        first = unity;
        first2 = native;
        for (int i = 1; i <= 6; i++)
        {
            for (int k = 0; k < 1000; k++)
            {
                text.text = "coins " + ++count;
                yield return null;
            }
            yield return Look();
            Write("leave.tsv", "Unity UI, texts drawn\t" + i * 1000 + "\tunity=" + (unity - first) + "\tnative=" + (native - first2));
        }
        Destroy(canvas);
        yield return Part("OnGUI, a picture of the app", i =>
        {
            GameObject p = new GameObject("Picture");
            p.AddComponent<DrawnPicture>().Picture = Resources.Load<Texture2D>("events/chest");
            return Shown(p);
        });
        yield return Part("events by turns", i => Played(i % 5));
        Write("leave.tsv", "end");
    }

    IEnumerator Leave()
    {
        byte[] png = Resources.Load<TextAsset>("chest-file").bytes;
        for (int round = 1; round <= (mode == "leave-long" ? 3 : 1); round++)
        {
            Write("leave.tsv", "round " + round);
            yield return Part("an empty object", i => Shown(new GameObject("x")));
            yield return Part("OnGUI, the same label", i => Shown(Draws(() => "0123456789 coins", false)));
            yield return Part("OnGUI, the same label and a button", i => Shown(Draws(() => "0123456789 coins", true)));
            yield return Part("OnGUI, another label each time", i =>
            {
                string text = "coins " + ++count;
                return Shown(Draws(() => text, false));
            });
            yield return Part("a picture of the app, loaded and dropped", i => Asks(g => g.LoadPicture("chest", _ => g.DropPicture("chest"))));
            yield return Part("a picture made of a file, and destroyed", i =>
            {
                var t = new Texture2D(2, 2);
                t.LoadImage(png, true);
                Destroy(t);
                return Frames(2);
            });
            yield return Part("a sound that is there", i => Asks(g => g.PlaySound("ping")));
            yield return Part("a sound that is not there", i => Asks(g => g.PlaySound("none")));
            yield return Part("an effect that is there", i => Asks(g => g.PlayEffect("spark")));
            yield return Part("an effect that is not there", i => Asks(g => g.PlayEffect("none")));
            yield return Part("a warning with its stack", i =>
            {
                UnityEngine.Debug.LogWarning("a warning");
                return Frames(1);
            });
            yield return Part("the demo game without an event", i => Asks(g => { }));
            yield return Part("events by turns", i => Played(i % 5));
            NoWindows = true;
            yield return Part("events by turns, OnGUI draws nothing", i => Played(i % 5));
            NoWindows = false;
            NoSounds = true;
            yield return Part("events by turns, no sounds and effects", i => Played(i % 5));
            NoSounds = false;
            NoPictures = true;
            yield return Part("events by turns, no pictures", i => Played(i % 5));
            NoWindows = NoSounds = true;
            yield return Part("events by turns, none of the three", i => Played(i % 5));
            NoWindows = NoSounds = NoPictures = false;
        }
        Write("leave.tsv", "end");
    }

    // A demo game without an event, which gets one order.
    static IEnumerator Asks(Action<DemoGame> what)
    {
        var o = new GameObject("game");
        DemoGame game = o.AddComponent<DemoGame>();
        yield return Frames(2);
        what(game);
        yield return Shown(o);
    }

    // ---- a hand that is not there plays an event to its end, as Night.cs does

    static T Of<T>(DemoGame game, string name)
    {
        return (T)typeof(DemoGame).GetField(name, Hidden).GetValue(game);
    }

    IEnumerator Played(int which)
    {
        string name = names[which];
        int[] touches = new[]
        {
            new[] { -1, 0 },
            new[] { 0, -3, 0, -3, 0 },
            new[] { 0, 0 },
            new[] { 0, 2, 1, 0, 0 },
            new[] { 2, 0, 0, 0, -2, 1, 0, -2, 2, 0 },
        }[which];
        typeof(UnityGame).GetMethod("Forget", Hidden).Invoke(null, null);
        string kept = Path.Combine(Application.persistentDataPath, "events");
        if (Directory.Exists(kept))
            foreach (string file in Directory.GetFiles(kept, "key-" + name + "*"))
                File.Delete(file);
        DemoGame game = Make(name);
        game.Save("demo.player", JsonUtility.ToJson(new Owned { coins = 1000 }));
        yield return Frames(2);
        var script = Of<JzScript>(game, "script");
        var host = Of<EventHost>(game, "host");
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
                    host.Advance(3600000);
                if (touch == -3)
                    script.Call("start", JsonUtility.FromJson<About>(game.about.text).Start());
                continue;
            }
            float stop = Time.realtimeSinceStartup + 5;
            while (Of<WindowContent>(game, "window") == null && Time.realtimeSinceStartup < stop)
                yield return null;
            if (Of<WindowContent>(game, "window") == null)
            {
                wrong++;
                break;
            }
            yield return Frames(3);
            var answer = Of<Action<int>>(game, "answer");
            typeof(DemoGame).GetField("window", Hidden).SetValue(game, null);
            answer(touch);
        }
        yield return Frames(2);
        Destroy(game.gameObject);
        yield return Frames(2);
    }
}
