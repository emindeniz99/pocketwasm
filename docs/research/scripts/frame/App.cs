using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.Text; using System.Threading; using UnityEngine; using UnityEngine.Networking;
// Unpacks the modules, measures on a thread of its own, and writes what it says into pro/log.txt.
public sealed class App : MonoBehaviour
{
    readonly Queue<string> lines = new Queue<string>(); string root, last = ""; volatile bool done;
    [RuntimeInitializeOnLoadMethod] static void Begin() { new GameObject("App").AddComponent<App>(); }
    void Say(string s) { lock (lines) lines.Enqueue(s); }
    void Update() { lock (lines) while (lines.Count > 0) { string s = lines.Dequeue(); Debug.Log("PRO " + s); File.AppendAllText(root + "/log.txt", "PRO " + s + "\n"); last = s; } }
    void OnGUI() { GUI.Label(new Rect(20, 60, Screen.width - 40, Screen.height), last, new GUIStyle { fontSize = Screen.width / 30, wordWrap = true, normal = { textColor = Color.white } }); }
    IEnumerator Start()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep; Application.targetFrameRate = 30; root = Application.persistentDataPath + "/pro"; Directory.CreateDirectory(root); File.Delete(root + "/log.txt"); Say("START " + SystemInfo.deviceModel + ", " + SystemInfo.operatingSystem + ", Unity " + Application.unityVersion);
        string at = Application.streamingAssetsPath + "/mod.pack"; byte[] pack; if (at.Contains("://")) { var ask = UnityWebRequest.Get(at); yield return ask.SendWebRequest(); pack = ask.downloadHandler.data; } else pack = File.ReadAllBytes(at);
        Directory.CreateDirectory(root + "/mod"); for (int i = 0; i < pack.Length; ) { int n = BitConverter.ToInt32(pack, i), size = BitConverter.ToInt32(pack, i + 4); i += 8; string name = Encoding.UTF8.GetString(pack, i, n); i += n; var b = new byte[size]; Array.Copy(pack, i, b, 0, size); i += size; File.WriteAllBytes(root + "/mod/" + name, b); }
        pack = null; GC.Collect(); yield return new WaitForSeconds(2);
        var thread = new Thread(() => { try { Promises.Run(root + "/mod", root + "/work", Say); } catch (Exception e) { Say("WRONG the app: " + e.ToString().Replace("\n", " / ")); } done = true; }, 8 << 20); thread.Start(); while (!done) yield return null;
        Say("== paced"); Application.targetFrameRate = 60; yield return new WaitForSeconds(5);
        var works = Promises.Paced(root + "/mod").GetEnumerator();
        for (;;)
        {
            bool more = false; try { more = works.MoveNext(); } catch (Exception e) { Say("WRONG paced: " + e.ToString().Replace("\n", " / ")); } if (!more) break;
            var all = new double[600]; var frames = new double[600]; yield return new WaitForSeconds(1);
            for (int i = 0; i < 600; i++) { long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); works.Current.Value(i); all[i] = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; yield return null; frames[i] = Time.unscaledDeltaTime * 1000; }
            double first = all[0]; int late = 0; foreach (double f in frames) if (f > 25) late++; Array.Sort(all); Array.Sort(frames); Say("paced: " + works.Current.Key + " | middle " + all[300].ToString("0.000") + " | 95 of 100 " + all[570].ToString("0.000") + " | longest " + all[599].ToString("0.000") + " | first " + first.ToString("0.000") + " | frame middle " + frames[300].ToString("0.0") + ", longer than 25 ms: " + late + " of 600");
        }
        Say("DONE");
    }
}
