// The class Verifier of test/Verifier/Program.cs as it is, but for two words "public", in an app: the times of one receipt and one signed transaction, then all calls. The answers go into answers.jsonl, which V8 compares afterwards.
using System; using System.Collections; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Text; using System.Threading; using UnityEngine; using UnityEngine.Networking; using PocketWasm;

sealed class Verifier
{
    const string Interface = "aprv:verifier/verify@0.2.0#";
    public readonly Instance wasm;
    public readonly Memory memory;

    public Verifier(Module module)
    {
        byte next = 0;
        var imports = new Imports().Add("aprv:verifier/host@0.2.0", "random-get", "ii:", c =>
        {
            // For a test. A program that verifies takes these bytes from the system.
            var bytes = new byte[c.Int(0)];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = next++;
            int place = (int)c.Caller.Call("cabi_realloc", 0, 0, 1, bytes.Length);
            c.Memory.Write(place, bytes);
            c.Memory.WriteInt(c.Int(1), place);
            c.Memory.WriteInt(c.Int(1) + 4, bytes.Length);
            return 0;
        });
        wasm = new Instance(module, imports);
        memory = (Memory)wasm.Export("memory");
    }

    /// <summary>Numbers first, then a list of bytes; a text comes back.</summary>
    public string Ask(string function, byte[] list, params long[] numbers)
    {
        // The module says where it has room. It frees this place itself.
        int place = (int)wasm.Call("cabi_realloc", 0, 0, 1, list.Length);
        memory.Write(place, list);
        var arguments = new long[numbers.Length + 2];
        numbers.CopyTo(arguments, 0);
        arguments[numbers.Length] = place;
        arguments[numbers.Length + 1] = list.Length;
        int answer = (int)wasm.Call(Interface + function, arguments);
        string text = memory.Text(memory.ReadInt(answer), memory.ReadInt(answer + 4));
        wasm.Call("cabi_post_" + Interface + function, answer); // the text is copied, and its place is free
        return text;
    }
}


public class VerifyApp : MonoBehaviour {
 sealed class One { public string Id, Config, Fn; public long Now; public int Env; public byte[] Input; }
 static readonly Queue<string> lines = new Queue<string>(); static volatile bool done; static string root, text = "";
 static void Say(string f, params object[] a) { lock (lines) lines.Enqueue("ASK " + string.Format(CultureInfo.InvariantCulture, f, a)); }
 [RuntimeInitializeOnLoadMethod] static void Begin() { var o = new GameObject("Verify"); DontDestroyOnLoad(o); o.AddComponent<VerifyApp>(); }
 void OnGUI() { GUI.skin.label.fontSize = Screen.width / 45; GUI.Label(new Rect(20, 80, Screen.width - 40, Screen.height - 100), text); }
 static double Ms(long t) { return (Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency; }
 static byte[] got;
 IEnumerator Load(string name) { string p = Application.streamingAssetsPath + "/" + name; if (!p.Contains("://")) { got = File.ReadAllBytes(p); yield break; } using (var r = UnityWebRequest.Get(p)) { yield return r.SendWebRequest(); got = r.downloadHandler.data; } }
 IEnumerator Start() {
  CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; Screen.sleepTimeout = SleepTimeout.NeverSleep; Application.runInBackground = true; Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
  root = Application.persistentDataPath + "/ask"; Directory.CreateDirectory(root); File.Delete(root + "/log.txt"); Say("START {0}, Unity {1}, {2}", SystemInfo.deviceModel, Application.unityVersion, Parts); yield return new WaitForSeconds(1);
  yield return Load("calls.pack"); byte[] pack = got; yield return Load("aprv.bin"); byte[] file = got; got = null;
#if UNITY_WEBGL && !UNITY_EDITOR
  foreach (string s in Drain()) { } yield return null; try { Do(pack, file); } catch (Exception e) { Say("ERROR {0}", e.ToString().Replace("\n", " ")); } done = true;
#else
  var t = new Thread(() => { try { Do(pack, file); } catch (Exception e) { Say("ERROR {0}", e.ToString().Replace("\n", " ")); } done = true; }, 1 << 20); t.IsBackground = true; t.Start();
#endif
  while (true) { bool last = done; Drain(); if (last) { UnityEngine.Debug.Log("ASK DONE"); File.AppendAllText(root + "/log.txt", "ASK DONE\n"); yield break; } yield return null; }
 }
 static string[] Drain() { string[] now; lock (lines) { now = lines.ToArray(); lines.Clear(); } foreach (string s in now) { UnityEngine.Debug.Log(s); text += s + "\n"; } if (now.Length > 0) File.AppendAllLines(root + "/log.txt", now); return now; }
 static string Parts { get { return ""
#if WASM_NO_SIMD
  + "Small"
#else
  + "Full"
#endif
#if WASM_COMPONENTS
  + ", components"
#endif
#if WASM_SIGNATURES
  + ", signatures"
#endif
  ; } }
 static string Memory() { long managed = GC.GetTotalMemory(true); string system = ""; try { foreach (string l in File.ReadAllLines("/proc/self/status")) if (l.StartsWith("VmRSS") || l.StartsWith("VmHWM")) system += ", " + l.Replace("\t", " "); } catch (Exception) { } return string.Format(CultureInfo.InvariantCulture, "C# {0:F1} MB, heap {1:F1} MB{2}", managed / 1048576.0, UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() / 1048576.0, system); }
 static string Quote(string s) { var b = new StringBuilder("\""); foreach (char c in s) if (c == '"' || c == '\\') b.Append('\\').Append(c); else if (c < ' ' || c > '~') b.Append("\\u").Append(((int)c).ToString("x4")); else b.Append(c); return b.Append('"').ToString(); }
 static string Ask(Verifier v, One c) { return c.Env >= 0 ? v.Ask(c.Fn, c.Input, c.Env, c.Now) : v.Ask(c.Fn, c.Input, c.Now); }
 static void Do(byte[] pack, byte[] file) {
  var calls = new List<One>(); using (var r = new BinaryReader(new MemoryStream(pack))) { Func<byte[]> block = () => r.ReadBytes(r.ReadInt32()); for (int n = r.ReadInt32(); n > 0; n--) calls.Add(new One { Id = Encoding.UTF8.GetString(block()), Config = Encoding.UTF8.GetString(block()), Fn = Encoding.UTF8.GetString(block()), Now = r.ReadInt64(), Env = r.ReadInt32(), Input = block() }); }
  Say("{0} calls, before the module: {1}", calls.Count, Memory());
  Module module = null; for (int k = 0; k < 3; k++) { long t = Stopwatch.GetTimestamp(); module = new Module((byte[])file.Clone()); Say("the module read, time {0}: {1:F1} ms", k + 1, Ms(t)); } Say("with the module: {0}", Memory());
  foreach (string id in new[] { "receipt/verify-genuine-sandbox-g5-against-apple-roots", "transaction/verify-apple-official-transaction-info" }) {
   One c = calls.Find(x => x.Id == id); long t = Stopwatch.GetTimestamp(); var v = new Verifier(module); double made = Ms(t); t = Stopwatch.GetTimestamp(); string init = v.Ask("init", Encoding.UTF8.GetBytes(c.Config)); double began = Ms(t); t = Stopwatch.GetTimestamp(); string said = Ask(v, c); double first = Ms(t);
   var ms = new List<double>(); for (int k = 0; k < 30; k++) { t = Stopwatch.GetTimestamp(); if (Ask(v, c) != said) Say("ERROR another answer"); ms.Add(Ms(t)); } ms.Sort();
   Say("{0}: {1} bytes, instance {2:F1} ms, init {3:F1} ms, first call {4:F1} ms, then {5:F2} ms (from {6:F2} to {7:F2}, 30 times); {8}, {9}", id, c.Input.Length, made, began, first, ms[15], ms[0], ms[29], init.Substring(0, Math.Min(10, init.Length)), said.Substring(0, 16)); Say("with its instance, which counts {0:F1} MB: {1}", v.wasm.Store.BytesUsed / 1048576.0, Memory()); GC.KeepAlive(v); }
  var ready = new Dictionary<string, Verifier>(); var times = new List<double>(); int verified = 0, traps = 0; string longest = ""; double most = 0; long all = Stopwatch.GetTimestamp();
  using (var answers = new StreamWriter(root + "/answers.jsonl")) for (int n = 0; n < calls.Count; n++) { One c = calls[n]; string kind = "out", said = null;
   try { if (!ready.TryGetValue(c.Config, out Verifier v)) { v = new Verifier(module); string first = v.Ask("init", Encoding.UTF8.GetBytes(c.Config)); if (first.StartsWith("{\"ok\":true")) ready.Add(c.Config, v); else said = first; }
    if (said == null) { long t = Stopwatch.GetTimestamp(); said = Ask(v, c); double ms = Ms(t); times.Add(ms); if (ms > most) { most = ms; longest = c.Id; } if (said.StartsWith("{\"verified\":true")) verified++; } }
   catch (WasmTrap e) { ready.Remove(c.Config); kind = "trap"; said = e.Message; traps++; Say("trap at {0}: {1}", c.Id, e.Message.Split('\n')[0]); }
   answers.Write("{\"id\":" + Quote(c.Id) + ",\"" + kind + "\":" + Quote(said) + "}\n"); if (n % 200 == 199) Say("{0} calls after {1:F0} s", n + 1, Ms(all) / 1000); }
  times.Sort(); Say("{0} calls, {1} purchases verified, {2} traps, {3:F1} s in all; a call takes {4:F2} ms, 95 of 100 below {5:F1}, the longest {6:F0} ({7})", times.Count, verified, traps, Ms(all) / 1000, times[times.Count / 2], times[times.Count * 95 / 100], most, longest); Say("with {0} instances: {1}", ready.Count, Memory());
 }
}
