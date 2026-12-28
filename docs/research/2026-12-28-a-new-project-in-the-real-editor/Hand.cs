// The hand of a newcomer, for an editor that nobody sits at. It does what the pages say through the same functions that the menus, the page of settings and the Package Manager call, and writes what the Console has. HAND: what to do, HAND_OUT: the file for what it saw.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class Hand
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static string Out
    {
        get { return Environment.GetEnvironmentVariable("HAND_OUT"); }
    }

    static string Now
    {
        get { return SessionState.GetString("hand", ""); }
        set { SessionState.SetString("hand", value); }
    }

    static double from;

    static Hand()
    {
        if (Now == "")
            return;
        Application.logMessageReceived += Heard;
        EditorApplication.update += Wait;
    }

    // Unity's own search breaks when no window is there, and its render pipeline asks a question that nobody can answer.
    static void Heard(string text, string stack, LogType type)
    {
        if (!stack.Contains("UnityEditor.Search") && !text.Contains("DisplayDialog"))
            Say("  " + (type == LogType.Log ? "" : type.ToString().ToUpper() + " ") + text.Trim().Replace("\n", "\n      "));
    }

    static void Say(string text)
    {
        File.AppendAllText(Out, text + "\n");
    }

    static Type Find(string name)
    {
        return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null) ?? throw new Exception("no class " + name);
    }

    // What the Console window shows, red and yellow.
    public static void Console()
    {
        Type entries = Find("UnityEditor.LogEntries"),
            one = Find("UnityEditor.LogEntry");
        var counts = new object[] { 0, 0, 0 };
        entries.GetMethod("GetCountsByType", All).Invoke(null, counts);
        Say("CONSOLE red " + counts[0] + ", yellow " + counts[1] + ", white " + counts[2]);
        entries.GetMethod("SetConsoleFlag", All)?.Invoke(null, new object[] { 1 << 7, true });
        int n = (int)entries.GetMethod("StartGettingEntries", All).Invoke(null, null);
        for (int i = 0; i < n; i++)
        {
            object e = Activator.CreateInstance(one);
            entries.GetMethod("GetEntryInternal", All).Invoke(null, new[] { i, e });
            int mode = (int)one.GetField("mode", All).GetValue(e);
            string text = ((string)one.GetField("message", All).GetValue(e)).Trim();
            Say("  [" + mode.ToString("X") + "] " + string.Join(" / ", text.Split('\n').Take(3)));
        }
        entries.GetMethod("EndGettingEntries", All).Invoke(null, null);
    }

    public static void Menus()
    {
        MethodInfo exists = typeof(Menu).GetMethod("MenuItemExists", All);
        foreach (string one in new[] { "Edit/Project Settings...", "Window/Package Manager", "Window/Package Management/Package Manager", "Component/Scripts/WebAssembly", "Component/Scripts/WebAssembly Saved Start", "Tools/WebAssembly/Write Files For Guests", "Component/Scripts/WasmCore.Samples/Orbit Sample", "GameObject/Create Empty" })
            Say("MENU " + one + ": " + exists.Invoke(null, new object[] { one }));
        var paths = Unsupported.GetSubmenus("Component").Concat(Unsupported.GetSubmenus("Tools")).Concat(Unsupported.GetSubmenus("Window/Package Management")).Where(m => m.IndexOf("wasm", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("WebAssembly", StringComparison.OrdinalIgnoreCase) >= 0 || m.Contains("Package Man") || m.Contains("Sample"));
        Say("MENUS that are there: " + string.Join(" | ", paths));
        Console();
    }

    // The page Project Settings > WebAssembly: what it shows, and the tick of HAND_TICK with Apply.
    public static void Settings()
    {
        Type page = Find("WasmCore.Editor.WasmSettings");
        var parts = (Array)page.GetField("Parts", All).GetValue(null);
        MethodInfo ticked = page.GetMethod("IsTicked", All),
            tick = page.GetMethod("Tick", All);
        foreach (string want in (Environment.GetEnvironmentVariable("HAND_TICK") ?? "").Split(';').Where(x => x != ""))
        {
            object part = parts.Cast<object>().FirstOrDefault(p => (string)p.GetType().GetField("Name", All).GetValue(p) == want);
            Say(part == null ? "TICK " + want + ": NOT ON THE PAGE" : "TICK " + want);
            if (part != null)
                tick.Invoke(null, new[] { part, true });
        }
        foreach (string want in (Environment.GetEnvironmentVariable("HAND_UNTICK") ?? "").Split(';').Where(x => x != ""))
            tick.Invoke(null, new[] { parts.Cast<object>().First(p => (string)p.GetType().GetField("Name", All).GetValue(p) == want), false });
        page.GetMethod("Apply", All).Invoke(null, null);
        AssetDatabase.SaveAssets();
        Say("TICKED now: " + string.Join(", ", parts.Cast<object>().Where(p => (bool)ticked.Invoke(null, new[] { p })).Select(p => (string)p.GetType().GetField("Name", All).GetValue(p))));
    }

    public static void Guests()
    {
        Say("MENU Tools/WebAssembly/Write Files For Guests: " + EditorApplication.ExecuteMenuItem("Tools/WebAssembly/Write Files For Guests"));
        Console();
    }

    public static void Samples()
    {
        string name = "com.emindeniz99.csharp-wasm-core";
        var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/" + name);
        foreach (var one in UnityEditor.PackageManager.UI.Sample.FindByPackage(name, package.version))
            Say("SAMPLE " + one.displayName + ": " + (one.Import() ? "imported to " + one.importPath.Substring(one.importPath.IndexOf("Assets", StringComparison.Ordinal)) : "NOT IMPORTED"));
        AssetDatabase.Refresh();
    }

    // HAND: COMPONENT[;FIELD=ASSET...][@SECONDS][#PICTURE], played one after the other, "|" between them. A component that another one brings with it is found by its name too: WasmCore.WasmBehaviour.Asset=...
    public static void Play()
    {
        Now = Environment.GetEnvironmentVariable("HAND");
        EditorApplication.update += Wait;
        Application.logMessageReceived += Heard;
        Next();
    }

    static void Next()
    {
        string[] all = Now.Split('|');
        string one = all[0];
        from = 0;
        Say("PLAY " + one);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        string[] parts = one.Split('@', '#', '^')[0].Split(';');
        var o = new GameObject("GameObject");
        Component c = o.AddComponent(Find(parts[0]));
        foreach (string set in parts.Skip(1))
        {
            string field = set.Split('=')[0],
                value = set.Split('=')[1];
            Component to = c;
            int dot = field.LastIndexOf('.');
            if (dot > 0)
            {
                to = o.GetComponent(Find(field.Substring(0, dot)));
                field = field.Substring(dot + 1);
            }
            FieldInfo f = to.GetType().GetField(field, All);
            f.SetValue(to, f.FieldType == typeof(bool) ? (object)bool.Parse(value) : f.FieldType == typeof(string) ? value : AssetDatabase.LoadAssetAtPath(value, f.FieldType) ?? throw new Exception("no asset " + value));
        }
        EditorApplication.EnterPlaymode();
    }

    static void Wait()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling)
        {
            if (Now != "" && SessionState.GetBool("hand next", false) && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool("hand next", false);
                try { Next(); }
                catch (Exception e) { Say("  THE HAND CANNOT: " + e.Message); Skip(); }
            }
            return;
        }
        if (from == 0)
            from = EditorApplication.timeSinceStartup;
        string one = Now.Split('|')[0];
        int at = one.IndexOf('@');
        double seconds = at < 0 ? 4 : double.Parse(one.Substring(at + 1).Split('#', '^')[0]);
        // ^2 or ^2^4: after so many seconds the first button of Unity UI is touched.
        foreach (string when in one.Split('^').Skip(1))
        {
            double then = double.Parse(when.Split('@')[0].Split('#')[0]);
            if (EditorApplication.timeSinceStartup - from >= then && !SessionState.GetBool("hand touched " + one + then, false))
            {
                SessionState.SetBool("hand touched " + one + then, true);
                Type type = Find("UnityEngine.UI.Button");
                UnityEngine.Object[] all = UnityEngine.Object.FindObjectsByType(type, FindObjectsSortMode.None);
                Say("  (buttons: " + string.Join(", ", all.Select(b => ((Component)b).name + " '" + string.Join("", ((Component)b).GetComponentsInChildren(Find("UnityEngine.UI.Text")).Select(t => (string)t.GetType().GetProperty("text").GetValue(t))) + "'")) + ")");
                if (all.Length > 0)
                    ((UnityEngine.Events.UnityEvent)type.GetProperty("onClick").GetValue(all[0])).Invoke();
            }
        }
        if (EditorApplication.timeSinceStartup - from < seconds)
            return;
        if (one.Contains("#"))
            Picture(one.Split('#')[1].Split('^')[0]);
        Skip();
    }

    static void Skip()
    {
        int next = Now.IndexOf('|');
        Now = next < 0 ? "" : Now.Substring(next + 1);
        SessionState.SetBool("hand next", next >= 0);
        if (next < 0)
            EditorApplication.Exit(0);
        else if (EditorApplication.isPlaying)
            EditorApplication.ExitPlaymode();
        else
            SessionState.SetBool("hand next", true);
    }

    static void Picture(string file)
    {
        Camera camera = Camera.main;
        foreach (Canvas c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = camera;
            c.planeDistance = 1;
        }
        var target = new RenderTexture(540, 960, 24);
        camera.targetTexture = target;
        Canvas.ForceUpdateCanvases();
        camera.Render();
        RenderTexture.active = target;
        var t = new Texture2D(540, 960, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, 540, 960), 0, 0);
        File.WriteAllBytes(file, t.EncodeToPNG());
        camera.targetTexture = null;
        Say("  (picture " + Path.GetFileName(file) + ")");
    }

    // A scene with all objects of HAND, and an app of it.
    public static void Android()
    {
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "org.wasmtest.newcomer");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        EditorSceneManager.OpenScene(Environment.GetEnvironmentVariable("HAND_SCENE"));
        Say("BUILD with " + PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Android) + ", " + PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android));
        BuildReport r = BuildPipeline.BuildPlayer(new[] { Environment.GetEnvironmentVariable("HAND_SCENE") }, Environment.GetEnvironmentVariable("HAND_APK"), BuildTarget.Android, BuildOptions.None);
        Say("BUILD " + r.summary.result + ", " + r.summary.totalErrors + " errors, " + r.summary.totalWarnings + " warnings");
        Console();
        if (r.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    public static void Scene()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (string one in Environment.GetEnvironmentVariable("HAND").Split('|'))
        {
            string[] parts = one.Split(';');
            var o = new GameObject(parts[0]);
            Component c = o.AddComponent(Find(parts[0]));
            foreach (string set in parts.Skip(1))
            {
                string field = set.Split('=')[0];
                Component to = c;
                int dot = field.LastIndexOf('.');
                if (dot > 0)
                {
                    to = o.GetComponent(Find(field.Substring(0, dot)));
                    field = field.Substring(dot + 1);
                }
                FieldInfo f = to.GetType().GetField(field, All);
                f.SetValue(to, AssetDatabase.LoadAssetAtPath(set.Split('=')[1], f.FieldType) ?? throw new Exception("no asset " + set));
            }
        }
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Environment.GetEnvironmentVariable("HAND_SCENE"));
    }
}
