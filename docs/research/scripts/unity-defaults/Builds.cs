// One build for each platform with what a new project has. Only the scripting backend and the processor are set, and only where IL2CPP is not the default.
using System; using UnityEditor; using UnityEditor.Build; using UnityEditor.Build.Reporting; using UnityEditor.SceneManagement; using UnityEngine;
public static class DefaultBuilds
{
    public static void Backend() { if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP) { PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP); PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; AssetDatabase.SaveAssets(); Debug.Log("DEFAULT the backend was not IL2CPP, now it is"); } Defaults.Print(); }
    // Unity makes the name from that of the folder, and one with a number behind a dot is none.
    static void Name() { PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "org.wasmtest.defaults"); }
    public static void AndroidSmaller() { PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize); Android(); PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSpeed); AssetDatabase.SaveAssets(); }
    public static void Android() { Name(); Build(BuildTarget.Android, "default.apk"); }
    public static void Ios() { Build(BuildTarget.iOS, "default-ios"); }
    static void Build(BuildTarget target, string to) { EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single), "Assets/Empty.unity"); BuildReport r = BuildPipeline.BuildPlayer(new[] { "Assets/Empty.unity" }, to, target, BuildOptions.None); Debug.Log("BUILD " + target + " " + r.summary.result); if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1); }
}
