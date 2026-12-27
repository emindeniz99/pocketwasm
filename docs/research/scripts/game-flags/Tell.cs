// am start -e cmp start|caught|loose|crash|abort: how long the start took, and what an exception and a crash say.
using System; using System.Diagnostics; using System.Runtime.CompilerServices; using UnityEngine; using UnityEngine.Diagnostics; using Debug = UnityEngine.Debug;
public sealed class Tell : MonoBehaviour {
 string what = ""; int n;
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Begin() { new GameObject("Tell").AddComponent<Tell>(); }
 [MethodImpl(MethodImplOptions.NoInlining)] static int Deepest(int[] a, int i) { return a[i]; }
 static bool quiet; [MethodImpl(MethodImplOptions.NoInlining)] static int Middle(int i) { try { return Deepest(new int[3], i) + 1; } finally { if (!quiet) Debug.Log("TELL finally ran"); } }
 [MethodImpl(MethodImplOptions.NoInlining)] static void Outer(int i) { try { Middle(i); } catch (IndexOutOfRangeException e) { throw new InvalidOperationException("from outside", e); } }
 void Start() {
#if UNITY_ANDROID && !UNITY_EDITOR
  using (var p = new AndroidJavaClass("android.os.Process")) using (var c = new AndroidJavaClass("android.os.SystemClock")) Debug.Log("TELL ms from the process to the first scene " + (c.CallStatic<long>("elapsedRealtime") - p.CallStatic<long>("getStartElapsedRealtime")));
  using (var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var a = p.GetStatic<AndroidJavaObject>("currentActivity")) using (var i = a.Call<AndroidJavaObject>("getIntent")) what = i.Call<string>("getStringExtra", "cmp") ?? "";
#endif
  if (what == "caught") { try { Outer(7); } catch (Exception e) { Debug.Log("TELL caught " + e.ToString().Replace("\n", " / ")); } try { string s = null; Debug.Log(s.Length); } catch (NullReferenceException e) { Debug.Log("TELL null " + e.StackTrace.Replace("\n", " / ")); } Debug.Log("TELL trace " + new StackTrace().ToString().Replace("\n", " / ")); int good = 0; quiet = true; for (int k = 0; k < 20000; k++) try { Outer(9); } catch (InvalidOperationException) { good++; } var w = Stopwatch.StartNew(); for (int k = 0; k < 1000; k++) try { Outer(9); } catch (InvalidOperationException) { good++; } Debug.Log("TELL 1,000 exceptions " + w.Elapsed.TotalMilliseconds.ToString("0.0") + " ms, " + good); }
 }
 void Update() { if (++n != 30) return; if (what == "loose") Outer(8); if (what == "crash") { Debug.Log("TELL crashes"); Utils.ForceCrash(ForcedCrashCategory.AccessViolation); } if (what == "abort") { Debug.Log("TELL aborts"); Utils.ForceCrash(ForcedCrashCategory.Abort); } if (what == "managed") { Debug.Log("TELL reads a wrong place"); Wild(); } }
 [MethodImpl(MethodImplOptions.NoInlining)] static void Wild() { System.Runtime.InteropServices.Marshal.WriteInt32(new IntPtr(16), 1); }
}
