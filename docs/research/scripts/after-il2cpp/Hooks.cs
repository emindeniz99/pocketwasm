using System; using System.IO; using System.Linq; using UnityEditor; using UnityEditor.Build; using UnityEditor.Build.Reporting; using UnityEditor.Callbacks; using UnityEditor.SceneManagement; using UnityEngine;
// Says at each step of a build where il2cpp's C++ and the compiled library are, and changes the numbers where it was told to (P_HOOKS).
public class Hooks : IPreprocessBuildWithReport, IPostBuildPlayerScriptDLLs, IPostprocessBuildWithReport, IUnityLinkerProcessor
#if UNITY_ANDROID
    , UnityEditor.Android.IPostGenerateGradleAndroidProject
#endif
{
    static string E(string n) { return Environment.GetEnvironmentVariable(n) ?? ""; }
    static bool On(string n) { return E("P_HOOKS").Split(',').Contains(n); }
    // As a package would: when the editor loads, long before anybody presses Build.
    [InitializeOnLoadMethod] static void Loaded() { if (E("P_IL2CPP") != "") Environment.SetEnvironmentVariable("UNITY_IL2CPP_PATH", E("P_IL2CPP")); }
    public int callbackOrder { get { return 0; } }
    static void Say(string s) { Debug.Log("HOOK " + DateTime.Now.ToString("HH:mm:ss.f") + " " + s); }
    static string[] Find(string root, string pattern) { return Directory.Exists(root) ? Directory.GetFiles(root, pattern, SearchOption.AllDirectories) : new string[0]; }
    static void Where(string step, string root)
    {
        foreach (string r in new[] { "Library/Bee", root }.Where(x => x != null))
        {
            var cpp = Find(r, "Assembly-CSharp.cpp"); var so = Find(r, "libil2cpp*.so").Concat(Find(r, "libil2cpp*.a")).Concat(Find(r, "GameAssembly*")).ToArray();
            Say(step + " | " + r.Replace(Directory.GetCurrentDirectory() + "/", "") + " | C++: " + string.Join(", ", cpp.Select(f => f.Substring(r.Length) + " of " + File.GetLastWriteTime(f).ToString("HH:mm:ss"))) + " | compiled: " + string.Join(", ", so.Select(f => f.Substring(r.Length) + " of " + File.GetLastWriteTime(f).ToString("HH:mm:ss"))));
        }
    }
    public static int Change(string root, string from, string to) { int n = 0; foreach (string f in Find(root, "Assembly-CSharp*.cpp")) { string t = File.ReadAllText(f); if (!t.Contains(from)) continue; File.WriteAllText(f, t.Replace(from, to)); n++; Say("changed " + from + " in " + f.Replace(Directory.GetCurrentDirectory() + "/", "")); } if (n == 0) Say("nothing to change under " + root.Replace(Directory.GetCurrentDirectory() + "/", "")); return n; }
    public void OnPreprocessBuild(BuildReport r) { Where("IPreprocessBuildWithReport", null); }
    public void OnPostBuildPlayerScriptDLLs(BuildReport r) { Where("IPostBuildPlayerScriptDLLs", null); }
    public string GenerateAdditionalLinkXmlFile(BuildReport r, UnityEditor.UnityLinker.UnityLinkerBuildPipelineData d) { Where("IUnityLinkerProcessor", null); return null; }
#if !UNITY_2022_1_OR_NEWER
    public void OnBeforeRun(BuildReport r, UnityEditor.UnityLinker.UnityLinkerBuildPipelineData d) { } public void OnAfterRun(BuildReport r, UnityEditor.UnityLinker.UnityLinkerBuildPipelineData d) { }
#endif
    public void OnPostprocessBuild(BuildReport r) { Where("IPostprocessBuildWithReport", null); }
#if UNITY_ANDROID
    public void OnPostGenerateGradleAndroidProject(string path) { Say("the Gradle project: " + path); Where("IPostGenerateGradleAndroidProject", Path.GetFullPath(path + "/..")); if (On("project")) Change(Path.GetFullPath(path), "1234501", "1234591"); }
#endif
    [PostProcessBuild] static void After(BuildTarget t, string path) { if (t != BuildTarget.iOS) return; Where("PostProcessBuild", Path.GetFullPath(path)); if (On("project")) Change(Path.GetFullPath(path), "1234501", "1234591"); }

    public static void Build()
    {
        bool ios = E("P_TARGET") == "iOS"; var n = ios ? NamedBuildTarget.iOS : NamedBuildTarget.Android; PlayerSettings.SetApplicationIdentifier(n, "org.wasmtest.hook"); PlayerSettings.SetScriptingBackend(n, ScriptingImplementation.IL2CPP); PlayerSettings.SetManagedStrippingLevel(n, ManagedStrippingLevel.High);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; EditorUserBuildSettings.exportAsGoogleAndroidProject = E("P_EXPORT") == "1";
        PlayerSettings.SetAdditionalIl2CppArgs(E("P_ARGS"));
        if (On("cache")) Change("Library/Bee", "1234502", "1234592");
        if (!File.Exists("Assets/Empty.unity")) EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single), "Assets/Empty.unity");
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Empty.unity" }, locationPathName = E("P_OUT"), target = ios ? BuildTarget.iOS : BuildTarget.Android, options = E("P_CLEAN") == "1" ? BuildOptions.CleanBuildCache : BuildOptions.None });
        Say("BUILD " + r.summary.result + ", " + r.summary.totalTime.TotalSeconds.ToString("F0") + " s"); if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
