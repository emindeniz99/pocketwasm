// The samples Orbit and Event in an empty scene. On a device: am start -e cmp orbit|event. In the editor St.cs says which.
using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using UnityEngine; using UnityEngine.UI; using PocketWasm; using PocketWasm.Samples;
public class Eye : MonoBehaviour {
 public static string Want = ""; static void Say(string s) { Debug.Log("NEW " + s); }
 [RuntimeInitializeOnLoadMethod] static void Begin() {
#if UNITY_EDITOR
  Want = UnityEditor.SessionState.GetString("eye.want", "");
#elif UNITY_ANDROID
  using (var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var a = p.GetStatic<AndroidJavaObject>("currentActivity")) using (var i = a.Call<AndroidJavaObject>("getIntent")) Want = i.Call<string>("getStringExtra", "cmp") ?? "";
#endif
  if (Want != "") { var o = new GameObject("Eye"); DontDestroyOnLoad(o); o.AddComponent<Eye>(); } }
 static string Texts() { return string.Join(" | ", FindObjectsOfType<Text>().Select(t => t.text).Where(s => s.Length > 0).ToArray()); }
 // Where the buttons are, for a finger
 static string Buttons() { return string.Join("; ", FindObjectsOfType<Button>().Select(b => { var p = RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)b.transform).TransformPoint(((RectTransform)b.transform).rect.center)); return b.GetComponentInChildren<Text>().text + " at " + (int)p.x + "," + (int)(Screen.height - p.y); }).ToArray()); }
#if UNITY_EDITOR
 // The windows lie over all cameras, so for a picture without a screen they stand before one.
 static void Shot(string name, int w, int h) { var c = Camera.main; var rt = new RenderTexture(w, h, 24); foreach (var v in FindObjectsOfType<Canvas>()) { v.renderMode = RenderMode.ScreenSpaceCamera; v.worldCamera = c; v.planeDistance = 1; } c.targetTexture = rt; Canvas.ForceUpdateCanvases(); c.Render(); Canvas.ForceUpdateCanvases(); c.Render(); RenderTexture.active = rt; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); File.WriteAllBytes(name + "-" + w + "x" + h + ".png", t.EncodeToPNG()); c.targetTexture = null; RenderTexture.active = null; foreach (var v in FindObjectsOfType<Canvas>()) v.renderMode = RenderMode.ScreenSpaceOverlay; }
 static void Click(string label) { foreach (Button b in FindObjectsOfType<Button>()) if (b.GetComponentInChildren<Text>().text == label) { Say("click " + label); b.onClick.Invoke(); return; } Say("no button " + label); }
#endif
 IEnumerator Start() {
  Screen.sleepTimeout = SleepTimeout.NeverSleep; Say(Application.unityVersion + " " + SystemInfo.graphicsDeviceType + ", " + (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null ? "Built-in" : UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.GetType().Name) + ", " + Want);
  if (Want == "orbit") {
   new GameObject("Orbit").AddComponent<OrbitSample>(); yield return null; yield return null; var cube = GameObject.Find("Cube"); Vector3 min = cube.transform.position, max = min; var r = cube.GetComponent<MeshRenderer>(); Say("shader " + r.sharedMaterial.shader.name + ", works here: " + r.sharedMaterial.shader.isSupported);
   for (float t = 0; t < 8; t += Time.deltaTime) { yield return null; min = Vector3.Min(min, cube.transform.position); max = Vector3.Max(max, cube.transform.position); }
   Say("the cube flew from " + min + " to " + max + ", error " + (FindObjectOfType<WasmBehaviour>().Error ?? "none"));
#if UNITY_EDITOR
   Shot("orbit", 720, 1600);
#endif
  } else {
   var e = new GameObject("Event sample").AddComponent<EventSample>(); e.Forget = true; yield return new WaitForSeconds(1.5f); Say("event: " + Texts()); Say("buttons " + Buttons());
#if UNITY_EDITOR
   Shot("event", 720, 1600); Shot("event", 1600, 720); yield return null; Click("400 coins"); yield return new WaitForSeconds(0.5f); Say("asks: " + Texts()); Shot("asks", 720, 1600); Shot("asks", 1600, 720); yield return null; Click("Buy"); yield return new WaitForSeconds(3); Say("bought: " + Texts()); Shot("bought", 720, 1600);
#else
   string was = ""; for (float t = 0; t < 40; t += 0.25f) { string now = Buttons() + " || " + Texts(); string key = now.Substring(0, Math.Min(40, now.Length)) + Screen.width; if (key != was) Say("buttons " + now + " || " + Screen.width + "x" + Screen.height); was = key; yield return new WaitForSeconds(0.25f); }
#endif
  }
  Say("END " + Want);
 }
}
