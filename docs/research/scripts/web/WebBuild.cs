using System.IO; using UnityEditor; using UnityEditor.Build; using UnityEditor.SceneManagement; using UnityEngine;
public static class WebBuild {
 static string E(string n) { return System.Environment.GetEnvironmentVariable(n) ?? ""; }
 public static void Symbols() { PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.WebGL, File.ReadAllText("Assets/Trial/defines.txt").Trim()); AssetDatabase.SaveAssets(); }
 public static void Go() {
  var n = NamedBuildTarget.WebGL; PlayerSettings.productName = "WasmTrial"; PlayerSettings.SetManagedStrippingLevel(n, ManagedStrippingLevel.High); PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled; PlayerSettings.WebGL.exceptionSupport = E("P_EXC") == "full" ? WebGLExceptionSupport.FullWithoutStacktrace : WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly; PlayerSettings.WebGL.dataCaching = false; PlayerSettings.SetIl2CppCodeGeneration(n, E("P_CODEGEN") == "size" ? Il2CppCodeGeneration.OptimizeSize : Il2CppCodeGeneration.OptimizeSpeed); PlayerSettings.runInBackground = true; PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
  EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single), "Assets/WebEmpty.unity");
  var r = BuildPipeline.BuildPlayer(new[] { "Assets/WebEmpty.unity" }, E("P_OUT"), BuildTarget.WebGL, BuildOptions.None); Debug.Log("WEB BUILD " + r.summary.result + ", " + PlayerSettings.WebGL.exceptionSupport + ", " + r.summary.totalTime); if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1); }
}
