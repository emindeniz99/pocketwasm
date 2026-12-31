// LifeEditor.All, in batch mode without -quit: the tests in Play Mode, Play and Stop 20 times without a new domain, a compile while it plays, and a scene that is left in a download. LifeEditor.Android builds the player.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using PocketWasm;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class LifeEditor
{
    static IEnumerator run;
    static double wake;
    static readonly List<string> lines = new List<string>();
    static readonly List<WeakReference> instances = new List<WeakReference>();

    static string Phase
    {
        get { return SessionState.GetString("life.phase", ""); }
        set { SessionState.SetString("life.phase", value); }
    }

    static LifeEditor()
    {
        Application.logMessageReceived += (text, stack, type) =>
        {
            if (type != LogType.Log)
                lines.Add((EditorApplication.isPlaying ? "in Play Mode, " : "after Stop, ") + type + ": " + text.Split('\n')[0]);
            else if (text.StartsWith("DRIVE") && text.Contains(" END "))
                lines.Add("END");
        };
        if (Phase != "")
            EditorApplication.update += Step;
    }

    static void Say(string text)
    {
        Debug.Log("EDITOR " + text);
    }

    public static void All()
    {
        Phase = "Tests";
        EditorApplication.update += Step;
    }

    static void Step()
    {
        Watch();
        if (EditorApplication.timeSinceStartup < wake || (EditorApplication.isCompiling || EditorApplication.isUpdating) && run == null)
            return;
        if (run == null)
        {
            string p = Phase;
            Say("== " + p);
            run = p == "Tests" ? Tests() : p == "PlayStop" ? PlayStop() : p == "Compile" ? Compile() : p == "Compiled" ? Compiled() : Leave();
        }
        bool more;
        try
        {
            more = run.MoveNext();
        }
        catch (Exception e)
        {
            Say("DRIVER " + e);
            EditorApplication.Exit(3);
            return;
        }
        if (more)
        {
            wake = EditorApplication.timeSinceStartup + Convert.ToDouble(run.Current);
            return;
        }
        run = null;
        if (Phase == "Done")
        {
            Say("ALL END");
            EditorApplication.Exit(0);
        }
    }

    static void Watch()
    {
        if (EditorApplication.isPlaying)
            foreach (WasmBehaviour b in Object.FindObjectsOfType<WasmBehaviour>())
                if (b.Instance != null && !instances.Exists(w => ReferenceEquals(w.Target, b.Instance)))
                    instances.Add(new WeakReference(b.Instance));
    }

    static void Options(bool newDomain)
    {
        EditorSettings.enterPlayModeOptionsEnabled = !newDomain;
        EditorSettings.enterPlayModeOptions = newDomain ? EnterPlayModeOptions.None : EnterPlayModeOptions.DisableDomainReload;
    }

    // Goes on in the next phase when Play Mode makes a new domain, and by itself when it does not.
    static IEnumerator Tests()
    {
        if (!EditorApplication.isPlaying)
        {
            Say("Enter Play Mode: options " + EditorSettings.enterPlayModeOptionsEnabled + " " + EditorSettings.enterPlayModeOptions + "; Script Changes While Playing: " + EditorPrefs.GetInt("ScriptCompilationDuringPlay", 0));
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            SessionState.SetString("life.want", "tests");
            Options(true);
            EditorApplication.EnterPlaymode();
            for (int i = 0; i < 600 && !EditorApplication.isPlaying; i++)
                yield return 0.1;
        }
        double from = EditorApplication.timeSinceStartup;
        while (!lines.Contains("END") && EditorApplication.timeSinceStartup - from < 300)
            yield return 0.2;
        Say(lines.Contains("END") ? "the tests came to their end" : "NO END");
        Phase = "PlayStop";
        EditorApplication.ExitPlaymode();
        while (EditorApplication.isPlaying)
            yield return 0.1;
        yield return 1;
    }

    static IEnumerator PlayStop()
    {
        Options(false);
        SessionState.SetString("life.want", "tests");
        lines.Clear();
        instances.Clear();
        var wait = new System.Random(1);
        for (int i = 0; i < 20; i++)
        {
            EditorApplication.EnterPlaymode();
            while (!EditorApplication.isPlaying)
                yield return 0.02;
            yield return 0.2 + 5 * wait.NextDouble();
            EditorApplication.ExitPlaymode();
            while (EditorApplication.isPlaying)
                yield return 0.02;
            yield return 0.5;
        }
        int after = 0;
        foreach (string line in lines)
            if (line.StartsWith("after Stop"))
            {
                after++;
                Say(line);
            }
        for (int i = 0; i < 5; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            yield return 0.2;
        }
        int alive = 0;
        foreach (WeakReference one in instances)
            alive += one.IsAlive ? 1 : 0;
        Say("Play and Stop 20 times: " + after + " red or yellow lines after Stop, " + lines.Count + " with those in Play Mode, " + alive + " of " + instances.Count + " instances seen are alive");
        Phase = "Compile";
    }

    static IEnumerator Compile()
    {
        if (EditorApplication.isPlaying)
        {
            yield return 2;
            Tell("before");
            lines.Clear();
            Phase = "Compiled";
            File.WriteAllText("Assets/Touched.cs", "public static class Touched { public const string At = \"" + DateTime.UtcNow.Ticks + "\"; }\n");
            Say("a script is saved");
            AssetDatabase.Refresh();
            yield return 60;
            Say("NO NEW DOMAIN within a minute");
            yield break;
        }
        Options(true);
        SessionState.SetString("life.want", "frame");
        EditorApplication.EnterPlaymode();
        yield return 60;
    }

    static void Tell(string when)
    {
        foreach (WasmBehaviour b in Object.FindObjectsOfType<WasmBehaviour>())
        {
            string call;
            try
            {
                call = "count " + b.Call("count");
            }
            catch (Exception e)
            {
                call = e.GetType().Name + ": " + e.Message;
            }
            Say(when + ": instance " + (b.Instance == null ? "none" : "there") + ", Error " + (b.Error ?? "null") + ", Call: " + call);
        }
    }

    static IEnumerator Compiled()
    {
        yield return 3;
        Say("still in Play Mode: " + EditorApplication.isPlaying);
        Tell("after");
        Say("red and yellow lines since then: " + lines.Count);
        foreach (string line in lines)
            Say(line);
        Phase = "Leave";
        EditorApplication.ExitPlaymode();
        while (EditorApplication.isPlaying)
            yield return 0.1;
        yield return 1;
    }

    static IEnumerator Leave()
    {
        if (!EditorApplication.isPlaying)
        {
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            SessionState.SetString("life.want", "leave");
            Options(true);
            EditorApplication.EnterPlaymode();
            yield return 60;
        }
        double from = EditorApplication.timeSinceStartup;
        while (!lines.Contains("END") && EditorApplication.timeSinceStartup - from < 120)
            yield return 0.5;
        Phase = "Done";
        EditorApplication.ExitPlaymode();
        while (EditorApplication.isPlaying)
            yield return 0.1;
    }

    public static void Android()
    {
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "org.wasmtest.life");
        EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single), "Assets/Empty.unity");
        var report = BuildPipeline.BuildPlayer(new[] { "Assets/Empty.unity" }, "life.apk", BuildTarget.Android, BuildOptions.None);
        Say("build " + report.summary.result);
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
