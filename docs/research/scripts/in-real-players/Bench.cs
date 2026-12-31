// Runs the programs of one engine in a player and prints a line for each: BENCH, the engine, the program, the best time in ms, the result. The engine is what stands behind -engine, or without it the next one at each start.
using System;
using System.IO;
using System.Linq;
using UnityEngine;

public static class Bench
{
    static string engine;
    static readonly string[] Engines =
    {
#if BENCH_OURS
        "ours",
#endif
#if BENCH_WAAS
        "waas",
#endif
#if BENCH_COMPILED
        "interpreted",
        "compiled",
#endif
    };

    public static void Line(string text)
    {
        Debug.Log("BENCH\t" + engine + "\t" + text);
    }

#if BENCH_COMPILED
    public static PocketWasm.Module AsCSharp(PocketWasm.Module module)
    {
        if (!PocketWasm.Plain.Attach(module) && !PocketWasm.Quick.Attach(module))
            throw new Exception("not attached");
        return module;
    }
#endif

    [RuntimeInitializeOnLoadMethod]
    static void Run()
    {
        Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        string[] given = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(given, "-engine");
        // An iOS app that runs on a Mac gets no arguments from "open": each start takes the next engine.
        int turn = PlayerPrefs.GetInt("turn");
        engine = at < 0 ? Engines[turn % Engines.Length] : given[at + 1];
        PlayerPrefs.SetInt("turn", turn + 1);
        PlayerPrefs.Save();
        string[] files = new[] { "plain", "quickjs", "games" }
            .Select(one =>
            {
                string file = Path.Combine(Application.temporaryCachePath, one);
                File.WriteAllBytes(file, Resources.Load<TextAsset>(one).bytes);
                return file;
            })
            .ToArray();
        Line("# " + Application.platform + ", " + SystemInfo.deviceModel + ", " + SystemInfo.processorType + ", Unity " + Application.unityVersion + (Debug.isDebugBuild ? ", DEVELOPMENT" : ""));
        try
        {
#if BENCH_OURS
            if (engine == "ours")
                Engine_ours.Engine.Main(files);
#endif
#if BENCH_WAAS
            if (engine == "waas")
            {
                // WaaS says itself whether the loop of Burst runs.
                Type native = typeof(WaaS.Runtime.Instance).Assembly.GetType("WaaS.Runtime.NativeInterpreter");
                Line("# WaaS, the loop of Burst: " + (native == null ? "not there" : native.GetField("IsAvailable").GetValue(null)));
                Engine_waas.Engine.Main(files);
            }
#endif
#if BENCH_COMPILED
            if (engine == "interpreted")
                Engine_interpreted.Engine.Main(files);
            if (engine == "compiled")
                Engine_compiled.Engine.Main(files);
#endif
        }
        catch (Exception e)
        {
            Line("# FAILED " + e);
        }
        Line("# END");
    }
}
