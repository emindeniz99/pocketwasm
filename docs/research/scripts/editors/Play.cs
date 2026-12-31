// The samples in an empty scene. In the editor Kit.cs says which; on a phone: am start -e cmp event.
using System; using System.Collections; using System.IO; using System.Linq; using UnityEngine; using UnityEngine.UI; using PocketWasm; using PocketWasm.Samples;
public class Play : MonoBehaviour {
 static string want = ""; static void Say(string s) { Debug.Log("NEW " + s); }
 [RuntimeInitializeOnLoadMethod] static void Begin() {
#if UNITY_EDITOR
  want = UnityEditor.SessionState.GetString("kit.want", "");
#elif UNITY_ANDROID
  using (var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var a = p.GetStatic<AndroidJavaObject>("currentActivity")) using (var i = a.Call<AndroidJavaObject>("getIntent")) want = i.Call<string>("getStringExtra", "cmp") ?? "";
#endif
  if (want != "") { var o = new GameObject("Play"); DontDestroyOnLoad(o); o.AddComponent<Play>(); } }
 static string Texts() { return string.Join(" | ", FindObjectsOfType<Text>().OrderBy(t => -t.transform.position.y).Select(t => t.text).Where(s => s.Length > 0).ToArray()); }
 static void Click(string label) { foreach (Button b in FindObjectsOfType<Button>()) if (b.GetComponentInChildren<Text>().text.StartsWith(label)) { Say("click " + b.GetComponentInChildren<Text>().text); b.onClick.Invoke(); return; } Say("NO BUTTON " + label); }
 static void Shot(string name) {
#if UNITY_EDITOR
  var c = Camera.main; var rt = new RenderTexture(720, 1600, 24); foreach (var v in FindObjectsOfType<Canvas>()) { v.renderMode = RenderMode.ScreenSpaceCamera; v.worldCamera = c; v.planeDistance = 1; } c.targetTexture = rt; Canvas.ForceUpdateCanvases(); c.Render(); RenderTexture.active = rt; var t = new Texture2D(720, 1600, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 720, 1600), 0, 0); t.Apply(); RenderTexture.active = null; c.targetTexture = null; File.WriteAllBytes(UnityEditor.SessionState.GetString("kit.set", "") + "-" + name + ".png", t.EncodeToPNG());
#endif
 }
 IEnumerator Start() {
  if (want == "orbit") { new GameObject("Orbit").AddComponent<OrbitSample>(); yield return null; yield return null; var cube = GameObject.Find("Cube").transform; Vector3 min = cube.position, max = min; for (float f = 0; f < 7; f += Time.deltaTime) { yield return null; min = Vector3.Min(min, cube.position); max = Vector3.Max(max, cube.position); } while (Mathf.Abs(cube.position.x) > 1) yield return null; Shot("orbit"); Say("orbit: from " + min + " to " + max); Say("orbit: error " + (FindObjectOfType<WasmBehaviour>() == null ? "no component" : FindObjectOfType<WasmBehaviour>().Error ?? "none")); }
  if (want == "offer") { new GameObject("Offer").AddComponent<OfferSample>(); yield return new WaitForSeconds(2); }
  if (want == "wasi") { new GameObject("Wasi").AddComponent<WasiSample>(); yield return new WaitForSeconds(2); }
  if (want == "javascript") { new GameObject("JavaScript").AddComponent<JavaScriptSample>(); yield return new WaitForSeconds(12); }
  if (want.StartsWith("event")) {
   var e = new GameObject("Event sample").AddComponent<EventSample>(); e.Forget = want == "event"; yield return new WaitForSeconds(2); Say("event: " + Texts());
   if (want == "event") { Shot("event"); Click("400 coins"); yield return new WaitForSeconds(1); Say("asks: " + Texts()); Shot("asks"); Click("Buy"); yield return new WaitForSeconds(3); Say("bought: " + Texts()); Shot("bought"); } }
  Say("END " + want);
 }
}
