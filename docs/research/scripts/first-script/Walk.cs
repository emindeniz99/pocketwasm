// Does the steps of unity/first-script.md in an editor without hands, and says what the editor calls things. Lines WALK in the log.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class Walk
{
    const string Package = "com.emindeniz99.csharp-wasm-core", Scene = "Assets/Scenes/SampleScene.unity";
    static double until;
    static string Want { get { return SessionState.GetString("walk", ""); } set { SessionState.SetString("walk", value); } }

    static Walk()
    {
        Application.logMessageReceived += (text, stack, type) => { if (!text.StartsWith("WALK") && Want != "") Debug.Log("WALK console " + type + ": " + text.TrimEnd().Replace("\n", " // ")); };
        if (Want != "") { until = EditorApplication.timeSinceStartup + 12; EditorApplication.update += Wait; }
    }

    static void Say(string text) { Debug.Log("WALK " + text); }

    static Type Find(string name) { return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null); }

    public static void Look()
    {
        var page = (SettingsProvider)Find("WasmCore.Editor.WasmSettings")?.GetMethod("Page", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        Say("the page in the project's settings: " + (page == null ? "none" : page.settingsPath + ", '" + page.label + "'"));
        Say("samples: " + string.Join(", ", UnityEditor.PackageManager.UI.Sample.FindByPackage(Package, null).Select(s => s.displayName)));
        Say("symbols: '" + PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup)) + "'");
    }

    // The tick and the button Apply, which call the same.
    public static void Tick()
    {
        Look();
        Type page = Find("WasmCore.Editor.WasmSettings");
        const BindingFlags all = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        foreach (object part in (Array)page.GetField("Parts", all).GetValue(null))
            if ((string)part.GetType().GetField("Symbol").GetValue(part) == "WASM_GUESTS")
                Say("the tick is called: " + part.GetType().GetField("Name").GetValue(part));
        ((System.Collections.IDictionary)page.GetField("changes", all).GetValue(null))["WASM_GUESTS"] = true;
        page.GetMethod("Apply", all).Invoke(null, null);
        Look();
    }

    public static void Sample()
    {
        Look();
        foreach (var one in UnityEditor.PackageManager.UI.Sample.FindByPackage(Package, null))
            if (one.displayName == "JavaScript") { Say("import: " + one.Import() + " to " + one.importPath.Substring(one.importPath.IndexOf("Assets"))); }
        AssetDatabase.Refresh();
        foreach (string id in AssetDatabase.FindAssets("quickjs")) { string at = AssetDatabase.GUIDToAssetPath(id); Say(at + " is a " + AssetDatabase.GetMainAssetTypeAtPath(at)); }
    }

    static void Put(string wasm, string text)
    {
        EditorSceneManager.OpenScene(Scene);
        GameObject on = GameObject.Find("Shop");
        Type shop = Find("ShopScripts");
        if (on == null)
        {
            on = new GameObject("Shop");
            Component added = ObjectFactory.AddComponent(on, shop);
            Say("components in the Inspector: " + string.Join(", ", on.GetComponents<Component>().Select(c => ObjectNames.GetInspectorTitle(c))));
        }
        string file = AssetDatabase.FindAssets(wasm).Select(AssetDatabase.GUIDToAssetPath).First(p => p.EndsWith(wasm + ".wasm"));
        Field(on.GetComponents<Component>().First(c => c.GetType().Name == "WasmBehaviour"), "Asset", file);
        Field(on.GetComponent(shop), "Script", text);
        EditorSceneManager.SaveScene(on.scene);
    }

    static void Field(Component c, string name, string file)
    {
        var o = new SerializedObject(c);
        SerializedProperty p = o.FindProperty(name);
        Object asset = AssetDatabase.LoadMainAssetAtPath(file);
        p.objectReferenceValue = asset;
        o.ApplyModifiedProperties();
        Say("the field '" + p.displayName + "' of " + ObjectNames.GetInspectorTitle(c) + (p.objectReferenceValue == asset && asset != null ? " takes " : " DOES NOT TAKE ") + file);
    }

    static void Play() { Want = "play"; EditorApplication.EnterPlaymode(); }
    public static void PlayJs() { Put("quickjs", "Assets/shop.js.txt"); Play(); }
    public static void PlayLua() { Put("lua", "Assets/shop.lua.txt"); Play(); }

    static void Wait()
    {
        if (!EditorApplication.isPlaying || Time.frameCount < 60 && EditorApplication.timeSinceStartup < until + 60) return;
        Say("END of Play after " + Time.frameCount + " frames");
        Want = "";
        EditorApplication.Exit(0);
    }

    public static void Files()
    {
        Say("menu Tools > WebAssembly > Write Files For Guests: " + Menu.GetEnabled("Tools/WebAssembly/Write Files For Guests"));
        Directory.CreateDirectory("Guests");
        foreach (Assembly one in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type files = one.GetType("WasmCore.Generated.GuestFiles");
            if (files != null) files.GetMethod("Write").Invoke(null, new object[] { "Guests" });
        }
        Say("files: " + string.Join(", ", Directory.GetFiles("Guests").Select(Path.GetFileName)));
    }

    // File > Build Profiles > Android > Build, with nothing changed.
    public static void Build()
    {
        string to = Environment.GetEnvironmentVariable("WALK_APK");
        var target = NamedBuildTarget.Android;
        Say("settings: " + PlayerSettings.GetScriptingBackend(target) + ", stripping " + PlayerSettings.GetManagedStrippingLevel(target) + ", " + PlayerSettings.Android.targetArchitectures + ", " + PlayerSettings.GetApplicationIdentifier(target) + ", scenes " + string.Join(", ", EditorBuildSettings.scenes.Select(s => s.path)));
        var report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, to, BuildTarget.Android, BuildOptions.None);
        Say("build " + report.summary.result + ", " + new FileInfo(to).Length + " bytes, " + report.summary.totalTime.TotalSeconds.ToString("F0") + " s");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
