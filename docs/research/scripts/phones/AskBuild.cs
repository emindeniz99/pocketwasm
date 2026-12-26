using UnityEditor; using UnityEditor.Build; using UnityEditor.SceneManagement; using UnityEngine; using System.IO;
public static class AskBuild {
 public static void Android() { Go(BuildTarget.Android, NamedBuildTarget.Android, "org.wasmtest.ask", "ask.apk"); }
 public static void Ios() { PlayerSettings.iOS.targetOSVersionString = "15.0"; PlayerSettings.iOS.appleEnableAutomaticSigning = true; Go(BuildTarget.iOS, NamedBuildTarget.iOS, "com.example.wasmask", "ask-ios"); }
 static void Go(BuildTarget t, NamedBuildTarget n, string id, string to) {
  PlayerSettings.productName = "WasmAsk"; PlayerSettings.SetApplicationIdentifier(n, id); PlayerSettings.SetScriptingBackend(n, ScriptingImplementation.IL2CPP); PlayerSettings.SetManagedStrippingLevel(n, ManagedStrippingLevel.High); PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
  EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single), "Assets/Ask/Empty.unity");
  var r = BuildPipeline.BuildPlayer(new[] { "Assets/Ask/Empty.unity" }, Path.GetDirectoryName(Application.dataPath) + "/" + to, t, BuildOptions.None); Debug.Log("ASK BUILD " + r.summary.result); if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1); }
}
