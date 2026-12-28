// The longest frame while QuickJS or Lua starts and runs its first script: all at once, and over many frames. An app for Unity, and a program that make.sh pc builds with the stand-in for Unity of this repository.
// Each start is as the first one of an app: a new module that has no code yet. The results go into the log, into frames.tsv in the folder of the app, and onto the screen.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using WasmCore;
using Debug = UnityEngine.Debug;

[Guest("game")]
public sealed partial class FramesGame
{
    public double Gold { get; set; } = 100;

    public void Log(string text) { }

    public double Add(double a, double b) => a + b;
}

public sealed class Frames : MonoBehaviour
{
    // How many starts of each kind, and the milliseconds of a frame for those over many frames.
    const int Rounds = 20;
    const float Milliseconds = 2;

    static readonly string[] Froms = { "asset", "file", "kept" };

    public static bool IsDone;

    // Pc.cs stops it while it sleeps.
    public static readonly Stopwatch Clock = Stopwatch.StartNew();
#if FRAMES_PC
    public static Func<string, WasmFile> Load;
    public static Func<string, string> Text;
#else
    // A copy has no code yet, and its module is read anew.
    static readonly Func<string, WasmFile> Load = name => Instantiate(Resources.Load<WasmFile>(name));
    static readonly Func<string, string> Text = name => Resources.Load<TextAsset>(name).text;
#endif

    // Of each kind: the longest frame of each start, all its frames, and all its time.
    readonly SortedDictionary<string, List<double[]>> all = new SortedDictionary<string, List<double[]>>(StringComparer.Ordinal);
    string shown = "";
    ScriptHost scripts;
    double before;
    double[] now;

#if !FRAMES_PC
    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        new GameObject("Frames").AddComponent<Frames>();
    }

    void OnGUI()
    {
        GUI.skin.label.fontSize = 24;
        GUILayout.Label(shown);
    }
#endif

    void Start()
    {
        StartCoroutine(Play());
    }

    // From one frame to the next, as the player has it. On a phone none is shorter than the screen allows.
    void Update()
    {
        scripts?.Update();
        double t = Clock.Elapsed.TotalMilliseconds;
        if (now != null)
        {
            now[0] = Math.Max(now[0], t - before);
            now[1]++;
            now[2] += t - before;
        }
        before = t;
    }

    IEnumerator Play()
    {
        for (int round = -1; round < Rounds; round++)
            foreach (string engine in new[] { "quickjs", "lua" })
                foreach (string from in Froms)
                    foreach (bool many in new[] { false, true })
                    {
                        string name = engine + "\t" + from + "\t" + (many ? "many frames" : "one frame");
                        IEnumerator one = One(engine, from, many);
                        while (one.MoveNext())
                            yield return null;
                        // The first round also makes the kept start and warms the caches of the processor.
                        if (round < 0)
                            all[name] = new List<double[]>();
                        else
                            all[name].Add(now);
                        now = null;
                        yield return null;
                    }
        var lines = new List<string> { "engine\tfrom\thow\tlongest frame, median\tits worst\tframes\tall of it" };
        foreach (var one in all)
            lines.Add(one.Key + "\t" + Median(one.Value, 0) + "\t" + Show(one.Value.Max(x => x[0])) + "\t" + Median(one.Value, 1) + "\t" + Median(one.Value, 2));
        shown = string.Join("\n", lines);
        File.WriteAllText(Path.Combine(Application.persistentDataPath, "frames.tsv"), shown + "\n");
        Debug.Log("FRAMES\n" + shown);
        IsDone = true;
    }

    static string Show(double x)
    {
        return x.ToString("F1", CultureInfo.InvariantCulture);
    }

    static string Median(List<double[]> of, int what)
    {
        return Show(of.Select(x => x[what]).OrderBy(x => x).ElementAt(of.Count / 2));
    }

    IEnumerator One(string engine, string from, bool many)
    {
        string script = Text(engine == "lua" ? "first.lua" : "first.js"),
            place = Path.Combine(Application.persistentDataPath, engine + ".wasm"),
            wrong = null;
        WasmFile asset = Load(engine);
        if (!File.Exists(place))
            File.WriteAllBytes(place, asset.Bytes);
        GC.Collect();
        // What stands around has its time before.
        for (int i = 0; i < 10; i++)
            yield return null;

        bool isDone = false;
        var o = new GameObject("engine");
        var b = o.AddComponent<WasmBehaviour>();
        (b.Asset, b.Place) = (asset, place);
        b.Source = from == "file" ? WasmSource.File : WasmSource.Asset;
        b.StartMilliseconds = many ? Milliseconds : 0;
        var host = new ScriptHost().Give(new FramesGame());
        host.MillisecondsPerFrame = Milliseconds;
        host.Failed += e => wrong = e.Message;
        host.AddTo(b.Imports);
        WasmSavedStart saved = null;
        if (from == "kept")
        {
            saved = o.AddComponent<WasmSavedStart>();
            saved.FileName = engine + (many ? "-many" : "-one");
            saved.Again = host.Use;
            saved.KeepLater = many;
            if (!many)
                saved.First = host.First;
        }
        b.Started += x =>
        {
            scripts = host;
            if (!many)
            {
                if (saved == null)
                    host.First(x.Instance);
                host.Remember();
                host.Run(script, "first");
                isDone = true;
                return;
            }
            if (saved == null || !saved.WasSaved)
                host.Begin(x.Instance).Ended += r =>
                {
                    host.Remember();
                    if (saved != null)
                        saved.Keep();
                };
            else
                host.Remember();
            host.Begin(script, "first").Ended += r => isDone = true;
        };
        now = new double[3];
        while (!isDone && wrong == null && b.Error == null)
            yield return null;
        // The frame in which it ended is over.
        yield return null;
        if (wrong != null || b.Error != null)
            Debug.LogError("FRAMES " + engine + " " + from + ": " + (wrong ?? b.Error));
        scripts = null;
        Destroy(o);
    }
}
