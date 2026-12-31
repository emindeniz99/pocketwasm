// The list for the editor of MAC.md without a hand, in batch mode with graphics: AssetDatabase.Refresh() is the click back into Unity, and the Console is read as its window reads it.
using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using System.Text.RegularExpressions;
using PocketWasm; using PocketWasm.Samples; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
[InitializeOnLoad] public static class St {
 const BindingFlags F = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
 static IEnumerator run; static double wake, last, gap;
 static St() { if (Phase != "") { last = EditorApplication.timeSinceStartup; EditorApplication.update += Step; } }
 static string Phase { get { return SessionState.GetString("st.phase", ""); } set { SessionState.SetString("st.phase", value); } }
 static void Step() {
  double now = EditorApplication.timeSinceStartup; gap = Math.Max(gap, now - last); last = now;
  if (now < wake || EditorApplication.isCompiling && run == null || EditorApplication.isUpdating) return;
  if (run == null) { if (Phase == "") return; string p = Phase; Phase = ""; Say("=== " + p); run = (IEnumerator)typeof(St).GetMethod(p, F).Invoke(null, null); }
  bool more; try { more = run.MoveNext(); } catch (Exception e) { Say("driver failed " + e); more = false; }
  if (more) { wake = EditorApplication.timeSinceStartup + Convert.ToDouble(run.Current); return; }
  run = null; if (Phase == "") { Say("ALL END"); EditorApplication.Exit(0); }
 }
 static void Say(string t) { Debug.Log("NEW " + t); }
 // what the Console window has
 static List<string> Entries() {
  var a = typeof(EditorWindow).Assembly; Type t = a.GetType("UnityEditor.LogEntries"), e = a.GetType("UnityEditor.LogEntry"); object one = Activator.CreateInstance(e); var all = new List<string>();
  int n = (int)t.GetMethod("StartGettingEntries", F).Invoke(null, null); for (int i = 0; i < n; i++) { t.GetMethod("GetEntryInternal", F).Invoke(null, new object[] { i, one }); string m = (string)e.GetField("message", F).GetValue(one); if (!m.StartsWith("NEW") || m.StartsWith("NEW END ")) all.Add(m); }
  t.GetMethod("EndGettingEntries", F).Invoke(null, null); return all;
 }
 static void ClearConsole() { typeof(EditorWindow).Assembly.GetType("UnityEditor.LogEntries").GetMethod("Clear", F).Invoke(null, null); }
 static int seen;
 static void New() { var e = Entries(); foreach (string m in e.Skip(seen)) if (!m.StartsWith("NEW") && !m.StartsWith("GfxDevice")) Say("   Console: " + string.Join(" / ", m.Split('\n').Take(2).ToArray())); seen = e.Count; }
 static Type W(string n) { return AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "PocketWasm.Editor").GetType("PocketWasm.Editor." + n); }
 static string Symbols() { string[] s; PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup), out s); return s.Length == 0 ? "none" : string.Join(" ", s); }
 static void Tick(string name, bool on) { var parts = (Array)W("WasmSettings").GetField("Parts", F).GetValue(null); foreach (object p in parts) if ((string)p.GetType().GetField("Name").GetValue(p) == name) { W("WasmSettings").GetMethod("Tick", F).Invoke(null, new[] { p, (object)on }); return; } throw new Exception("no part " + name); }
 static void Apply() { W("WasmSettings").GetMethod("Apply", F).Invoke(null, null); Say("symbols: " + Symbols()); }
 static int KB(string n, bool high) { return (int)W("WasmSizes").GetMethod("Of", F).Invoke(null, new object[] { n, high }); }
 static WasmFile Orbit { get { return Resources.Load<WasmFile>("orbit"); } }
 public static void All() { last = EditorApplication.timeSinceStartup; Phase = "S01"; EditorApplication.update += Step; }
 static readonly List<string> compiles = new List<string>();
 static int Compiles { get { return SessionState.GetInt("st.compiles", 0); } set { SessionState.SetInt("st.compiles", value); } }
 [InitializeOnLoadMethod] static void Counts() { UnityEditor.Compilation.CompilationPipeline.compilationStarted += o => Compiles++; }
 static IEnumerator Compiled(string next) { int before = Compiles; Phase = next; Apply(); yield return 1; while (EditorApplication.isCompiling) yield return 0.2; yield return 3; if (Compiles == before) Say("nothing was compiled"); }
 static string Page() { return "compiled with: " + W("WasmSettings").GetProperty("Compiled", F).GetValue(null); }
 static IEnumerator S01() {
  Say("1: entries of the console after the import of all samples: " + Entries().Count); New();
  foreach (string n in new[] { "orbit", "offer", "event" }) Say("2: " + n + ": " + ((string)W("WasmFileInspector").GetMethod("Describe", F).Invoke(null, new object[] { Resources.Load<WasmFile>(n) })).Replace("\n", " / "));
  var o = new GameObject("Alone"); var b = o.AddComponent<WasmBehaviour>(); var it = new SerializedObject(b).GetIterator(); var fields = new List<string>(); bool enter = true; while (it.NextVisible(enter)) { enter = false; if (it.name != "m_Script") fields.Add(it.displayName + (it.tooltip.Length > 0 ? "" : " (NO TOOLTIP)")); } Say("2: the component: " + string.Join(", ", fields.ToArray())); Say("2: in the menu: " + ((AddComponentMenu)Attribute.GetCustomAttribute(typeof(WasmBehaviour), typeof(AddComponentMenu))).componentMenu); UnityEngine.Object.DestroyImmediate(o);
  Say("5: the page: Full " + KB("FULL", false) + " bytes, High " + KB("FULL", true) + "; Small " + KB("SMALL", false) + ", High " + KB("SMALL", true) + "; " + Page()); foreach (object p in (Array)W("WasmSettings").GetField("Parts", F).GetValue(null)) { Type t = p.GetType(); Say("5:   " + t.GetField("Name").GetValue(p) + ((bool)t.GetField("InSmall").GetValue(p) ? " [Small]" : "") + ((bool)t.GetField("IsExtra").GetValue(p) ? " [extra]" : "") + " " + KB((string)t.GetField("Symbol").GetValue(p), true) + " bytes"); }
  try { Picture(); } catch (Exception e) { Say("5: no picture of the page in batch mode: " + (e.InnerException ?? e).Message); }
  Compiles = 0; foreach (object p in (Array)W("WasmSettings").GetField("Parts", F).GetValue(null)) { Type t = p.GetType(); if (!(bool)t.GetField("IsExtra").GetValue(p)) Tick((string)t.GetField("Name").GetValue(p), (bool)t.GetField("InSmall").GetValue(p)); } Say("5: Small, Apply"); ClearConsole(); seen = 0; var c = Compiled("S02"); while (c.MoveNext()) yield return c.Current;
 }
 static void Picture() { SettingsService.OpenProjectSettings("Project/WebAssembly"); var w = Resources.FindObjectsOfTypeAll<EditorWindow>().First(x => x.GetType().Name.Contains("ProjectSettings")); w.position = new Rect(0, 0, 900, 1400); w.Repaint(); var t = new Texture2D(900, 1400, TextureFormat.RGB24, false); bool ok = (bool)typeof(UnityEditorInternal.InternalEditorUtility).GetMethod("CaptureEditorWindow", F).Invoke(null, new object[] { w, t }); Say("5: a picture of the page: " + ok); if (ok) File.WriteAllBytes("page.png", t.EncodeToPNG()); w.Close(); }
 static IEnumerator S02() { Say("5: compiled " + Compiles + " times, " + Page()); New(); File.Copy("Assets/../../eye/modules/simd.wasm", "Assets/simd.wasm", true); AssetDatabase.Refresh(); yield return 0.5; Say("5: simd.wasm with Small"); New(); ClearConsole(); seen = 0; Compiles = 0; Tick("SIMD", true); Say("5: the tick SIMD, Apply"); var c = Compiled("S03"); while (c.MoveNext()) yield return c.Current; }
 static IEnumerator S03() { yield return 1; Say("5: compiled " + Compiles + " times, " + Page()); New(); var f = AssetDatabase.LoadAssetAtPath<WasmFile>("Assets/simd.wasm"); Say("5: simd.wasm: f(3) = " + new Instance(new PocketWasm.Module(f.Bytes)).Call("f", 3)); AssetDatabase.DeleteAsset("Assets/simd.wasm"); foreach (object p in (Array)W("WasmSettings").GetField("Parts", F).GetValue(null)) { Type t = p.GetType(); if (!(bool)t.GetField("IsExtra").GetValue(p)) Tick((string)t.GetField("Name").GetValue(p), true); } Say("5: Full, Apply"); ClearConsole(); seen = 0; var c = Compiled("S04"); while (c.MoveNext()) yield return c.Current; }
 static IEnumerator S04() { Say("5: " + Page()); New(); var s = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single); var b = new GameObject("Alone").AddComponent<WasmBehaviour>(); b.Asset = Resources.Load<WasmFile>("orbit"); EditorSceneManager.SaveScene(s, "Assets/Alone.unity"); SessionState.SetString("eye.want", ""); Phase = "S05"; var c = Play(); while (c.MoveNext()) yield return c.Current; }
 static IEnumerator Play() { ClearConsole(); EditorApplication.EnterPlaymode(); double t = EditorApplication.timeSinceStartup; while (!EditorApplication.isPlaying && EditorApplication.timeSinceStartup - t < 60) yield return 0.05; if (!EditorApplication.isPlaying) Say("NO PLAY"); }
 static IEnumerator S05() { yield return 1; seen = 0; Say("6: orbit without its functions, Play. Entries: " + Entries().Count); New(); Say("6: a click on it selects: " + Selected()); Phase = "S06"; EditorApplication.ExitPlaymode(); while (EditorApplication.isPlaying) yield return 0.05; }
 static string Selected() { var a = typeof(EditorWindow).Assembly; Type t = a.GetType("UnityEditor.LogEntries"), e = a.GetType("UnityEditor.LogEntry"); object one = Activator.CreateInstance(e); int n = (int)t.GetMethod("StartGettingEntries", F).Invoke(null, null); string r = "nothing"; for (int i = 0; i < n; i++) { t.GetMethod("GetEntryInternal", F).Invoke(null, new object[] { i, one }); if (!((string)e.GetField("message", F).GetValue(one)).StartsWith("WebAssembly")) continue; var o = EditorUtility.InstanceIDToObject((int)e.GetField("instanceID", F).GetValue(one)); if (o != null) r = o.GetType().Name + " of " + o.name; } t.GetMethod("EndGettingEntries", F).Invoke(null, null); return r; }
 static IEnumerator S06() { SessionState.SetString("eye.want", "orbit"); EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single); EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/Eye.unity"); Say("3: Orbit, Play"); Phase = "S07"; var c = Play(); while (c.MoveNext()) yield return c.Current; }
 static IEnumerator Ends(string next) { double t = EditorApplication.timeSinceStartup; while (EditorApplication.timeSinceStartup - t < 60 && !Entries().Any(e => e.StartsWith("NEW END"))) yield return 0.5; yield return 1; seen = 0; Say("the console"); New(); Phase = next; EditorApplication.ExitPlaymode(); while (EditorApplication.isPlaying) yield return 0.05; }
 static IEnumerator S07() { var c = Ends("S08"); while (c.MoveNext()) yield return c.Current; }
 static IEnumerator S08() { SessionState.SetString("eye.want", "event"); Say("4: Event with Forget, Play"); Phase = "S09"; var c = Play(); while (c.MoveNext()) yield return c.Current; }
 static IEnumerator S09() { var c = Ends(""); while (c.MoveNext()) yield return c.Current; SessionState.SetString("eye.want", ""); }
}
