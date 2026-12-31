// The editor's half of 2026-12-27-the-first-week.md. Lines WEEK in the log.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class WeekEditor
{
    static string Want { get { return SessionState.GetString("week", ""); } set { SessionState.SetString("week", value); } }
    static double from;

    static WeekEditor()
    {
        Application.logMessageReceived += (text, stack, type) => { if (type != LogType.Log && Want != "") Debug.Log("WEEK console " + type + ": " + text.Split('\n')[0]); };
        if (Want != "") EditorApplication.update += Wait;
    }

    static Type Find(string name) { return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null); }

    // The tick "One class for all guests", as the page of the settings writes it.
    public static void Tick()
    {
        foreach (var t in new[] { NamedBuildTarget.Standalone, NamedBuildTarget.Android, NamedBuildTarget.iOS }) PlayerSettings.SetScriptingDefineSymbols(t, "WASM_GUESTS");
        AssetDatabase.SaveAssets();
        Debug.Log("WEEK tick, culture of the editor: '" + System.Globalization.CultureInfo.CurrentCulture.Name + "', -5 is " + (-5));
    }

    public static void Look()
    {
        Type b = Find("PocketWasm.WasmBehaviour");
        Debug.Log("WEEK culture of the editor: '" + System.Globalization.CultureInfo.CurrentCulture.Name + "', -5 is " + (-5) + "; the component: " + (b == null ? "GONE" : "there, " + b.Assembly.GetName().Name) + "; assemblies with Instance: " + string.Join(", ", AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetType("PocketWasm.Instance") != null).Select(a => a.GetName().Name)));
        foreach (string id in AssetDatabase.FindAssets("week")) { string p = AssetDatabase.GUIDToAssetPath(id); if (p.EndsWith(".wasm")) Debug.Log("WEEK " + p + " is a " + AssetDatabase.GetMainAssetTypeAtPath(p) + " by " + (AssetImporter.GetAtPath(p) == null ? "no importer" : AssetImporter.GetAtPath(p).GetType().FullName)); }
    }

    public static void Play() { Want = "play"; from = 0; EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single); PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed; EditorApplication.EnterPlaymode(); EditorApplication.update += Wait; }

    static void Wait()
    {
        if (!EditorApplication.isPlaying) return;
        if (from == 0) from = EditorApplication.timeSinceStartup;
        string file = Path.Combine(Application.persistentDataPath, "week.txt");
        if (!(File.Exists(file) && File.ReadAllText(file).Contains("END")) && EditorApplication.timeSinceStartup - from < 60) return;
        Want = ""; EditorApplication.Exit(0);
    }

    static void Set(NamedBuildTarget t)
    {
        PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetApplicationIdentifier(t, Environment.GetEnvironmentVariable("WEEK_ID"));
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
        EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single), "Assets/Week.unity");
    }
    public static void Android() { Set(NamedBuildTarget.Android); Build("week.apk", BuildTarget.Android); }
    public static void Ios() { Set(NamedBuildTarget.iOS); Build("week-ios", BuildTarget.iOS); }
    static void Build(string to, BuildTarget target) { var r = BuildPipeline.BuildPlayer(new[] { "Assets/Week.unity" }, to, target, BuildOptions.None); Debug.Log("WEEK build " + r.summary.result); if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1); }
}
