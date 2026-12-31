// Pictures of the settings page and of the component in the Inspector, from an editor in batch mode with graphics (Unity 6000.0)
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using UnityEditor; using UnityEngine; using PocketWasm;
public static class PagePic {
 const BindingFlags F = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public; static int n; static double wake; static readonly List<EditorWindow> open = new List<EditorWindow>();
 // The capture takes the lower left quarter of a window on a screen with double density: so the window is twice as large, and what it shows stands in that quarter, moved up by From.
 const int Wide = 760, High = 430; public class Host : EditorWindow { public Action Draw; public float From; void OnGUI() { GUILayout.BeginArea(new Rect(0, High, Wide, High)); GUILayout.BeginArea(new Rect(12, 8 - From, Wide - 24, 4000)); Draw(); GUILayout.EndArea(); GUILayout.EndArea(); } }
 static void Shot(EditorWindow w, string name) { int x = 2 * Wide, y = 2 * High; var rt = new RenderTexture(x, y, 24); object r = typeof(UnityEditorInternal.InternalEditorUtility).GetMethod("CaptureEditorWindow", F).Invoke(null, new object[] { w, rt }); RenderTexture.active = rt; var t = new Texture2D(x, y, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, x, y), 0, 0); File.WriteAllBytes(name + ".png", t.EncodeToPNG()); RenderTexture.active = null; Debug.Log("NEW " + name + ": " + r); }
 static Host New(float from, Action draw) { var w = ScriptableObject.CreateInstance<Host>(); w.Draw = draw; w.From = from; w.Show(); w.position = new Rect(0, 0, 2 * Wide, 2 * High); open.Add(w); return w; }
 public static void Run() {
  Type s = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "PocketWasm.Editor").GetType("PocketWasm.Editor.WasmSettings"); MethodInfo show = s.GetMethod("Show", F, null, Type.EmptyTypes, null); FieldInfo custom = s.GetField("isCustom", F);
  New(0, () => { custom.SetValue(null, false); show.Invoke(null, null); }); for (int k = 0; k < 4; k++) New(k * 410, () => { custom.SetValue(null, true); show.Invoke(null, null); });
  var o = new GameObject("Plugin"); var b = o.AddComponent<WasmBehaviour>(); b.Asset = Resources.Load<WasmFile>("orbit"); var e = Editor.CreateEditor(b); New(0, () => e.OnInspectorGUI()); var f = Editor.CreateEditor(b.Asset); New(0, () => { GUI.enabled = true; f.OnInspectorGUI(); });
  wake = EditorApplication.timeSinceStartup + 2; EditorApplication.update += Step;
 }
 static void Step() { foreach (var w in open) w.Repaint(); if (EditorApplication.timeSinceStartup < wake) return; try { Shot(open[n], new[] { "page", "page-custom-1", "page-custom-2", "page-custom-3", "page-custom-4", "component", "module" }[n]); } catch (Exception x) { Debug.Log("NEW no picture: " + (x.InnerException ?? x).Message); } wake = EditorApplication.timeSinceStartup + 0.5; if (++n == open.Count) EditorApplication.Exit(0); }
}
