// Kit.All: the console after the import, each sample played with Full, then Tiny by the page's own Apply, and played again. Kit.Set, Kit.Build: one start each.
using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using UnityEditor; using UnityEditor.Build; using UnityEditor.SceneManagement; using UnityEngine; using PocketWasm;
[InitializeOnLoad] public static class Kit {
 const BindingFlags F = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance; static IEnumerator run; static double wake; static int seen;
 static Kit() { if (Phase != "") EditorApplication.update += Step; }
 static string Phase { get { return SessionState.GetString("kit.phase", ""); } set { SessionState.SetString("kit.phase", value); } }
 static void Say(string t) { Debug.Log("NEW " + t); } static string E(string n) { return Environment.GetEnvironmentVariable(n) ?? ""; }
 static void Step() {
  if (EditorApplication.timeSinceStartup < wake || EditorApplication.isCompiling && run == null || EditorApplication.isUpdating) return;
  if (run == null) { if (Phase == "") return; string p = Phase; Phase = ""; run = (IEnumerator)typeof(Kit).GetMethod(p, F).Invoke(null, null); }
  bool more; try { more = run.MoveNext(); } catch (Exception e) { Say("DRIVER " + e); more = false; }
  if (more) { wake = EditorApplication.timeSinceStartup + Convert.ToDouble(run.Current); return; } run = null; if (Phase == "") { Say("ALL END"); EditorApplication.Exit(0); }
 }
 static List<string> Entries() {
  var a = typeof(EditorWindow).Assembly; Type t = a.GetType("UnityEditor.LogEntries"), e = a.GetType("UnityEditor.LogEntry"); object one = Activator.CreateInstance(e); var all = new List<string>();
  int n = (int)t.GetMethod("StartGettingEntries", F).Invoke(null, null); for (int i = 0; i < n; i++) { t.GetMethod("GetEntryInternal", F).Invoke(null, new object[] { i, one }); all.Add((string)e.GetField("message", F).GetValue(one)); } t.GetMethod("EndGettingEntries", F).Invoke(null, null); return all; }
 static void Clear() { typeof(EditorWindow).Assembly.GetType("UnityEditor.LogEntries").GetMethod("Clear", F).Invoke(null, null); }
 static void Console_() { int n = 0; foreach (string m in Entries()) if (!m.StartsWith("NEW")) { n++; Say("   Console: " + string.Join(" / ", m.Split('\n').Take(2).ToArray())); } Say("   entries in the Console: " + n); }
 static Type W(string n) { return AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "PocketWasm.Editor").GetType("PocketWasm.Editor." + n); }
 static void Choose(bool tiny) { foreach (object p in (Array)W("WasmSettings").GetField("Parts", F).GetValue(null)) { Type t = p.GetType(); if (!(bool)t.GetField("IsExtra", F).GetValue(p)) W("WasmSettings").GetMethod("Tick", F).Invoke(null, new[] { p, (object)(!tiny || (bool)t.GetField("InTiny", F).GetValue(p)) }); } W("WasmSettings").GetMethod("Apply", F).Invoke(null, null);
  foreach (var n in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS }) { PlayerSettings.GetScriptingDefineSymbols(n, out string[] s); Say("symbols " + n.TargetName + ": " + (s.Length == 0 ? "none" : string.Join(";", s))); } }
 static readonly string[] Names = { "event", "event-again", "orbit", "offer", "wasi", "javascript" };
 public static void All() { SessionState.SetInt("kit.n", 0); SessionState.SetString("kit.set", "full"); Phase = "First"; EditorApplication.update += Step; }
 static IEnumerator First() { Say("== " + SessionState.GetString("kit.set", "") + ", after the import. Compiled with: " + W("WasmSettings").GetProperty("Compiled", F).GetValue(null)); Console_(); EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single); EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/Kit.unity"); Phase = "Enter"; yield return 0.5; }
 static IEnumerator Enter() { string name = Names[SessionState.GetInt("kit.n", 0)]; SessionState.SetString("kit.want", name); Say("== " + SessionState.GetString("kit.set", "") + ", Play: " + name); Clear(); Phase = "Playing"; EditorApplication.EnterPlaymode(); double t = EditorApplication.timeSinceStartup; while (!EditorApplication.isPlaying && EditorApplication.timeSinceStartup - t < 60) yield return 0.05; if (!EditorApplication.isPlaying) { Say("NO PLAY"); Console_(); EditorApplication.Exit(2); } }
 static IEnumerator Playing() { double t = EditorApplication.timeSinceStartup; while (EditorApplication.timeSinceStartup - t < 60 && !Entries().Any(e => e.StartsWith("NEW END"))) yield return 0.5; yield return 0.5; Console_(); int n = SessionState.GetInt("kit.n", 0) + 1; bool all = n == Names.Length; SessionState.SetInt("kit.n", all ? 0 : n); Phase = all ? "Last" : "Enter"; EditorApplication.ExitPlaymode(); while (EditorApplication.isPlaying) yield return 0.05; }
 static IEnumerator Last() { SessionState.SetString("kit.want", ""); if (SessionState.GetString("kit.set", "") == "tiny") yield break; SessionState.SetString("kit.set", "tiny"); Clear(); Phase = "First"; Choose(true); yield return 1; while (EditorApplication.isCompiling) yield return 0.2; yield return 3; }
 public static void Set() { Choose(E("P_SET") == "tiny"); AssetDatabase.SaveAssets(); }
 public static void Build() {
  bool ios = E("P_TARGET") == "ios"; var t = ios ? NamedBuildTarget.iOS : NamedBuildTarget.Android; PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP); PlayerSettings.SetApplicationIdentifier(t, E("P_ID")); PlayerSettings.productName = "Kit"; if (!ios) PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
  EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single), "Assets/Empty.unity"); var r = BuildPipeline.BuildPlayer(new[] { "Assets/Empty.unity" }, E("P_OUT"), ios ? BuildTarget.iOS : BuildTarget.Android, BuildOptions.CleanBuildCache);
  Say("build " + r.summary.result + ", errors " + r.summary.totalErrors + ", warnings " + r.summary.totalWarnings + ", stripping " + PlayerSettings.GetManagedStrippingLevel(t)); foreach (var s in r.steps) foreach (var m in s.messages) if (m.type != LogType.Log) Say("  " + m.type + ": " + m.content.Split('\n')[0]); if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
 }
}
