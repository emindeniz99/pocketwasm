using System; using UnityEditor; using UnityEditor.Build; using UnityEditor.SceneManagement; using UnityEngine;
public static class ProBuild
{
    public static void Symbols() { foreach (var n in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS }) PlayerSettings.SetScriptingDefineSymbols(n, "WASM_LOWERED"); AssetDatabase.SaveAssets(); }
    public static void Android() { PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; Build(BuildTarget.Android, NamedBuildTarget.Android, "org.wasmtest.pro", "pro.apk"); }
    public static void Ios() { PlayerSettings.iOS.targetOSVersionString = "15.0"; PlayerSettings.iOS.appleEnableAutomaticSigning = true; Build(BuildTarget.iOS, NamedBuildTarget.iOS, "org.wasmtest.pro", "pro-ios"); }
    static void Build(BuildTarget t, NamedBuildTarget n, string id, string to)
    {
        PlayerSettings.productName = "WasmPro"; PlayerSettings.SetApplicationIdentifier(n, id); PlayerSettings.SetScriptingBackend(n, ScriptingImplementation.IL2CPP); PlayerSettings.SetManagedStrippingLevel(n, ManagedStrippingLevel.High); PlayerSettings.SetIl2CppCompilerConfiguration(n, Il2CppCompilerConfiguration.Release);
        EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single), "Assets/Empty.unity"); var r = BuildPipeline.BuildPlayer(new[] { "Assets/Empty.unity" }, to, t, BuildOptions.None); Debug.Log("PRO BUILD " + r.summary.result + ", " + r.summary.totalTime); if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
