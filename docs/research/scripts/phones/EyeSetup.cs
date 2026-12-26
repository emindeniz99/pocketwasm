// One start each: the samples, the pipeline, the build. Without the class St, which needs the samples to compile.
using System; using System.IO; using System.Linq; using UnityEditor; using UnityEditor.Build; using UnityEditor.SceneManagement; using UnityEngine;
public static class EyeSetup {
 static void Say(string s) { Debug.Log("NEW " + s); } static string E(string n) { return Environment.GetEnvironmentVariable(n) ?? ""; } const string Id = "com.emindeniz99.csharp-wasm-core";
 public static void Samples() { var i = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/" + Id + "/package.json"); foreach (var s in UnityEditor.PackageManager.UI.Sample.FindByPackage(i.name, i.version)) Say("sample " + s.displayName + " imported: " + s.Import()); AssetDatabase.Refresh(); }
 public static void Build() {
  var t = NamedBuildTarget.Android; PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP); PlayerSettings.SetManagedStrippingLevel(t, ManagedStrippingLevel.High); PlayerSettings.SetApplicationIdentifier(t, E("P_ID")); PlayerSettings.productName = E("P_ID"); PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
#if URP
  var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Urp.asset"); if (asset == null) { var data = ScriptableObject.CreateInstance<UnityEngine.Rendering.Universal.UniversalRendererData>(); AssetDatabase.CreateAsset(data, "Assets/UrpRenderer.asset"); UnityEngine.Rendering.ResourceReloader.ReloadAllNullIn(data, "Packages/com.unity.render-pipelines.universal"); asset = UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset.Create(data); AssetDatabase.CreateAsset(asset, "Assets/Urp.asset"); }
  UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = asset; int q = QualitySettings.GetQualityLevel(); for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = asset; } QualitySettings.SetQualityLevel(q, false); AssetDatabase.SaveAssets();
#endif
  EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), "Assets/Empty0.unity"); var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var c = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" }; c.transform.position = new Vector3(0, 1, -10); EditorSceneManager.SaveScene(s, "Assets/Empty.unity");
  var r = BuildPipeline.BuildPlayer(new[] { "Assets/Empty.unity" }, E("P_OUT"), BuildTarget.Android, BuildOptions.None); Say("build " + r.summary.result + ", errors " + r.summary.totalErrors + ", warnings " + r.summary.totalWarnings); if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
 }
}
