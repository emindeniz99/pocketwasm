// What docs/research/2026-12-26-repairs-after-the-attack.md asks a phone about files. Each start does one thing: am start -e cmp MODE, or the next one of a list in ask/modes.txt.
//   disk | change | open | long | small | full | kill (makes folders until somebody ends it) | after (what stayed)
using System; using System.Collections; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Threading; using UnityEngine; using PocketWasm;
public class Ask : MonoBehaviour {
#if UNITY_IOS && !UNITY_EDITOR
 const string C = "__Internal"; const bool Apple = true;
#else
 const string C = "libc"; const bool Apple = false;
#endif
 [DllImport(C, SetLastError = true)] static extern int statfs(string path, byte[] to);
 [DllImport(C, SetLastError = true)] static extern int stat(string path, byte[] to);
 [DllImport(C, SetLastError = true)] static extern int open(string path, int how, int mode); [DllImport(C, SetLastError = true)] static extern IntPtr write(int f, byte[] b, IntPtr n); [DllImport(C, SetLastError = true)] static extern int fsync(int f); [DllImport(C, SetLastError = true)] static extern int close(int f);
 static readonly Queue<string> lines = new Queue<string>(); static string root; static volatile bool done;
 static void Say(string f, params object[] a) { lock (lines) lines.Enqueue("ASK " + string.Format(CultureInfo.InvariantCulture, f, a)); }
 [RuntimeInitializeOnLoadMethod] static void Begin() { var o = new GameObject("Ask"); DontDestroyOnLoad(o); o.AddComponent<Ask>(); }
 static string Mode() {
#if UNITY_ANDROID && !UNITY_EDITOR
  using (var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var a = p.GetStatic<AndroidJavaObject>("currentActivity")) using (var i = a.Call<AndroidJavaObject>("getIntent")) return i.Call<string>("getStringExtra", "cmp") ?? "";
#else
  string f = root + "/modes.txt"; if (!File.Exists(f)) File.WriteAllLines(f, new[] { "disk", "change", "open", "long", "small", "kill", "after", "kill", "after", "kill", "after", "kill", "after", "kill", "after", "kill", "after", "kill", "after", "kill", "after" });
  var l = File.ReadAllLines(f); if (l.Length == 0) return "nothing"; File.WriteAllLines(f, l.Skip(1).ToArray()); return l[0];
#endif
 }
 string text = "";
 void OnGUI() { GUI.skin.label.fontSize = Screen.width / 45; GUI.Label(new Rect(20, 80, Screen.width - 40, Screen.height - 100), text); }
 IEnumerator Start() {
  CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; Screen.sleepTimeout = SleepTimeout.NeverSleep; Application.runInBackground = true; Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
  root = Application.persistentDataPath + "/ask"; Directory.CreateDirectory(root); string mode = Mode(); byte[] guest = Resources.Load<TextAsset>("guest").bytes, wasi = Resources.Load<TextAsset>("wasi").bytes; Say("START {0} {1}", mode, DateTime.UtcNow.ToString("HH:mm:ss"));
  yield return new WaitForSeconds(1);
  var t = new Thread(() => { try { Do(mode, guest, wasi); } catch (Exception e) { Say("ERROR {0}", e.ToString().Replace("\n", " ")); } done = true; }, 1 << 20); t.IsBackground = true; t.Start();
  while (true) {
   bool last = done; string[] now; lock (lines) { now = lines.ToArray(); lines.Clear(); }
   if (now.Length > 0) { foreach (string s in now) { UnityEngine.Debug.Log(s); text += s + "\n"; } File.AppendAllLines(root + "/log.txt", now); }
   if (last) { UnityEngine.Debug.Log("ASK DONE " + mode); File.AppendAllText(root + "/log.txt", "ASK DONE " + mode + "\n"); yield break; }
   yield return null;
  }
 }
 // ---- the program
 sealed class App { public Services S; public Instance I; public Limits L = new Limits { Fuel = 100000000000L };
  public App(string folder, byte[] guest, byte[] wasi, long most = 64 << 20) { Directory.CreateDirectory(folder); S = new Services { Folder = folder, MostBytes = most }; I = S.Start(new Module(guest), new Module(wasi), "wasi_snapshot_preview1", L); }
  public long this[string name, params long[] a] { get { return I.Call(name, a); } }
  public long Steps(string name, params long[] a) { I.Call(name, a); return L.Fuel - I.Store.Fuel; } }
 static double Ms(long t) { return (Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency; }
 static double Time(Action a) { long t = Stopwatch.GetTimestamp(); a(); return Ms(t); }
 static string Of(List<double> l) { l.Sort(); return string.Format(CultureInfo.InvariantCulture, "{0:F2} ms ({1:F2} to {2:F2}, {3} times)", l[l.Count / 2], l[0], l[l.Count - 1], l.Count); }
 static string New(string name) { string r = root + "/" + name; if (Directory.Exists(r)) Directory.Delete(r, true); Directory.CreateDirectory(r); return r; }
 static long Free(string p) { var b = new byte[4096]; if (statfs(p, b) != 0) return -1; return Apple ? BitConverter.ToInt64(b, 24) * BitConverter.ToUInt32(b, 0) : BitConverter.ToInt64(b, 32) * BitConverter.ToInt64(b, 8); }
 static long Taken(string f) { var b = new byte[512]; return stat(f, b) != 0 ? -1 : BitConverter.ToInt64(b, Apple ? 104 : 64) * 512; }
 static long Taken_(string folder) { long r = 0; foreach (string f in Directory.GetFiles(folder)) r += Taken(f); return r; }
 static string E(Exception e) { return e.GetType().Name + ", HResult " + e.HResult + " (0x" + e.HResult.ToString("X8") + "): " + e.Message.Replace(root, ""); }

 static void Do(string mode, byte[] guest, byte[] wasi) {
  if (mode == "disk") {
   var b = new byte[4096]; int e = statfs(root, b); if (e != 0) Say("statfs fails with {0}", Marshal.GetLastWin32Error());
   if (Apple) Say("file system {0}, blocks of {1} bytes, best size {2}, free {3} MB", Encoding.ASCII.GetString(b, 72, 16).TrimEnd('\0'), BitConverter.ToUInt32(b, 0), BitConverter.ToInt32(b, 4), Free(root) / 1000000);
   else Say("file system 0x{0:X}, blocks of {1} bytes, free {2} MB", BitConverter.ToInt64(b, 0), BitConverter.ToInt64(b, 8), Free(root) / 1000000);
   string f = New("disk"); foreach (int n in new[] { 1, 100, 3000, 4096, 4097, 5000, 100000 }) { File.WriteAllBytes(f + "/x" + n, new byte[n]); using (var s = new FileStream(f + "/x" + n, FileMode.Open)) s.Flush(true); Say("a file of {0} bytes takes {1}", n, Taken(f + "/x" + n)); }
   return; }
  if (mode == "change") {
   var spin = new App(New("spin"), guest, wasi); const int loop = 20000000; long steps = spin.Steps("spin", loop); var times = new List<double>(); for (int i = 0; i < 7; i++) times.Add(Time(() => spin["spin", loop].ToString())); string all = Of(times); double perMs = steps / times[times.Count / 2]; Say("a loop of {0} rounds: {1} steps, {2}: {3:F0} steps in a ms", loop, steps, all, perMs);
   foreach (int names in new[] { 1, 100, 1000 }) {
    var app = new App(New("change" + names), guest, wasi); int n = 0; for (; n < names - 1; n++) { long e = app["folder", n]; if (e != 0) { Say("ERROR folder {0}: {1}", n, e); return; } }
    var make = new List<double>(); var gone = new List<double>(); var file = new List<double>(); long cost = 0, costFile = 0;
    for (int i = 0; i < 60; i++) { make.Add(Time(() => cost = app.Steps("folder", names - 1))); gone.Add(Time(() => app["nofolder", names - 1].ToString())); }
    for (int i = 0; i < 40; i++) { file.Add(Time(() => costFile = app.Steps("file", 1, 1000))); long e = app["remove", 1]; if (e != 0) Say("ERROR remove: {0}", e); }
    string m = Of(make); double half = make[make.Count / 2]; Say("{0} names: a new folder takes {1}, counts {2} steps, and the loop runs {3:F0} steps in that time; the folder away {4}", names, m, cost, half * perMs, Of(gone)); string w = Of(file); Say("{0} names: a new file of 1,000 bytes, closed, takes {1}, counts {2} steps, and the loop runs {3:F0}", names, w, costFile, file[file.Count / 2] * perMs); app.S.Close(); }
   string raw = New("raw"); var flush = new List<double>(); var move = new List<double>(); var plain = new List<double>(); for (int i = 0; i < 60; i++) { string f = raw + "/a" + i; flush.Add(Time(() => { using (var s = new FileStream(f, FileMode.Create)) { s.Write(new byte[1000], 0, 1000); s.Flush(true); } })); move.Add(Time(() => File.Move(f, f + "b"))); plain.Add(Time(() => File.WriteAllBytes(f, new byte[1000]))); }
   Say("the system alone: 1,000 bytes with Flush(true) {0}, without {1}, a new name {2}", Of(flush), Of(plain), Of(move)); return; }
  if (mode == "open") {
   string f = New("open") + "/path.lock"; using (var one = new FileStream(f, FileMode.Create, FileAccess.ReadWrite, FileShare.None)) { one.Write(new byte[100], 0, 100); one.Flush(true);
    foreach (var how in new[] { FileShare.None, FileShare.ReadWrite }) try { using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, how)) Say("a second stream with FileShare.{0}: OPENED", how); } catch (Exception e) { Say("a second stream with FileShare.{0} is refused: {1}", how, E(e)); }
    try { File.Delete(f); Say("an open file can be deleted, there afterwards: {0}", File.Exists(f)); one.Position = 0; Say("and its stream still reads {0} bytes", one.Read(new byte[200], 0, 200)); one.Write(new byte[5000], 0, 5000); one.Flush(true); Say("and writes"); } catch (Exception e) { Say("delete an open file: {0}", E(e)); }
    try { using (var again = new FileStream(f, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) Say("a new file of the same name opens beside it"); } catch (Exception e) { Say("a new file of the same name: {0}", E(e)); } }
   using (var held = new FileStream(f, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) { string got = "nothing"; var t = new Thread(() => { try { using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) got = "OPENED"; } catch (Exception e) { got = "refused: " + E(e); } }); t.Start(); t.Join(); Say("from another thread: {0}", got); }
   var app = new App(New("opened"), guest, wasi); long h = app["begin", 1] - 1000; long p = app["put", h, 5000], r = app["remove", 1], q = app["put", h, 5000], c = app["end", h]; Say("the program: open {0}, write {1}, remove the open file {2}, write on {3}, close {4}, files on the disk {5}", h, p, r, q, c, Directory.GetFiles(root + "/opened").Length); return; }
  if (mode == "long") {
   for (int i = 0; i < 3; i++) { var app = new App(New("long"), guest, wasi, 200 << 20); long f = app["begin", 1] - 1000; long free = Free(root), e = 0, s = 0, c = 0, cost = 0; double a = Time(() => e = app["long", f, 64 << 20]); cost = app.L.Fuel - app.I.Store.Fuel; double b = Time(() => s = app["sync", f]); double d = Time(() => c = app["end", f]);
    Say("a file made 64 MB long: {0:F1} ms (error {1}, {2} steps), on the disk {3:F1} ms (error {4}), closed {5:F1} ms (error {6}); it takes {7} bytes of the disk", a, e, cost, b, s, d, c, Taken_(root + "/long")); app.S.Close(); }
   string raw = New("rawlong") + "/x"; Say("the system alone: 64 MB with SetLength and Flush(true) {0:F1} ms, takes {1}; 64 MB written {2:F1} ms", Time(() => { using (var s = new FileStream(raw, FileMode.Create)) { s.SetLength(64 << 20); s.Flush(true); } }), Taken(raw), Time(() => { using (var s = new FileStream(raw + "2", FileMode.Create)) { var b = new byte[1 << 20]; for (int i = 0; i < 64; i++) s.Write(b, 0, b.Length); s.Flush(true); } })); New("rawlong"); New("long"); return; }
  if (mode == "small") {
   var app = new App(New("small"), guest, wasi); long free = Free(root), t = Stopwatch.GetTimestamp(); for (int n = 0; n < 1000; n++) { long e = app["file", n, 1]; if (e != 0) { Say("ERROR file {0}: {1}", n, e); return; } if (n == 99 || n == 999) Say("{0} files of one byte made in {1:F0} ms", n + 1, Ms(t)); }
   app.S.Close(); long after = Free(root); Say("they take {0} bytes in {1} files of the disk, and the free room fell by {2}", Taken_(root + "/small"), Directory.GetFiles(root + "/small").Length, free - after); t = Stopwatch.GetTimestamp(); var again = new Services { Folder = root + "/small" }; Say("the next start finds {0} names in {1:F1} ms", again.FileNames().Length, Ms(t)); again.Close(); New("small"); return; }
  if (mode == "kill") { // 1,000 changes in a folder, then the next folder, until somebody ends the app. (Folder, change) goes into a plain file after each
   foreach (string d in Directory.GetDirectories(root, "kill*")) Directory.Delete(d, true); File.Delete(root + "/numbers"); Say("KILL ME"); long t = Stopwatch.GetTimestamp();
   using (var s = new FileStream(root + "/numbers", FileMode.Create, FileAccess.Write, FileShare.Read)) for (int g = 0; Ms(t) < 60000; g++) { var one = new App(New("kill" + g), guest, wasi); for (int n = 0; n < 1000; n++) { long e = n % 3 == 2 ? one["nofolder", n - 2] : one["folder", n]; if (e != 0) { Say("ERROR change {0}: {1}", n, e); return; } var b = new byte[8]; BitConverter.GetBytes(g).CopyTo(b, 0); BitConverter.GetBytes(n + 1).CopyTo(b, 4); s.Write(b, 0, 8); s.Flush(); } one.S.Close(); }
   Say("nobody ended it"); return; }
  if (mode == "after") {
   byte[] b = File.ReadAllBytes(root + "/numbers"); int at = b.Length / 8 * 8 - 8, g = BitConverter.ToInt32(b, at), last = BitConverter.ToInt32(b, at + 4); if (last == 1000 && Directory.Exists(root + "/kill" + (g + 1))) { g++; last = 0; } long t = Stopwatch.GetTimestamp(); var app = new App(root + "/kill" + g, guest, wasi); app["nofolder", 999999].ToString(); double ms = Ms(t);
   // which changes are there: a folder that is there cannot be made again (20), and one that is not cannot be taken away (44)
   int good = -1; for (int did = last; did <= last + 1 && good < 0; did++) { bool same = true; for (int n = 0; n < did + 3 && same; n++) { if (n % 3 == 2) continue; bool want = n < did && !(n % 3 == 0 && n + 2 < did); long e = app["folder", n]; bool there = e == 20; if (e != 20 && e != 0) { Say("ERROR {0} at {1}", e, n); return; } if (e == 0) app["nofolder", n].ToString(); same = there == want; } if (same) good = did; }
   Say(good < 0 ? "LOST: after change {0} the names are others" : "ended after change {0}: the names are those after change {1}; the first look took {2:F1} ms, {3} files on the disk", last, good, ms, Directory.GetFiles(root + "/kill" + g).Length); app.S.Close(); return; }
  if (mode == "full") Full(guest, wasi);
 }
 // The device without room. One file of our own fills it, and goes away in every case.
 static void Full(byte[] guest, byte[] wasi) {
  string filler = root + "/filler"; var app = new App(New("full"), guest, wasi); for (int n = 0; n < 5; n++) Say("file {0} of 50,000 bytes before: {1}", n, app["file", n, 50000]); long before = Free(root);
  try {
   int s = open(filler, 1 | 0x40 | 0x200, 420); long made = 0; if (s < 0) { Say("no filler: {0}", Marshal.GetLastWin32Error()); return; } int end = 0; long t = Stopwatch.GetTimestamp();
   Action fill = () => { for (int size = 8 << 20; size >= 1; size /= 8) { var b = new byte[size]; for (int i = 0; i < b.Length; i += 512) b[i] = (byte)(i * 31 + i / 512); while (Ms(t) < 600000) { long n = (long)write(s, b, (IntPtr)b.Length); if (n < 0) { end = Marshal.GetLastWin32Error(); break; } made += n; if (n < b.Length) break; } } fsync(s); };
   try { fill(); Say("filled with {0} MB in {1:F0} s, free now {2} bytes (before {3} MB), errno {4}", made / 1000000, Ms(t) / 1000, Free(root), before / 1000000, end);
    try { using (var x = new FileStream(root + "/one", FileMode.Create)) { x.Write(new byte[100000], 0, 100000); x.Flush(true); } Say("the system still writes a file of 100,000 bytes"); } catch (Exception e) { Say("a file of 100,000 bytes by the system: {0}", E(e)); }
    fill(); for (int n = 10; n < 14; n++) { Say("the program makes a file of 50,000 bytes: {0}", app["file", n, 50000]); } fill(); Say("a new file of 1 byte: {0}", app["file", 20, 1]); fill(); Say("a new folder: {0}", app["folder", 1]);
    fill(); try { app.S.WriteFile("f000003", new byte[70000]); Say("WriteFile over an old file: written"); } catch (Exception e) { Say("WriteFile over an old file: {0}", E(e)); } byte[] old = app.S.ReadFile("f000003"); Say("the old file still has {0} bytes", old == null ? -1 : old.Length);
    fill(); long had = Free(root); Say("remove a file: {0}, and another one: {1}; free {2}, before {3}", app["remove", 0], app["remove", 1], Free(root), had); Say("a new file of 50,000 bytes in the room of the two: {0}", app["file", 30, 50000]);
   } finally { close(s); } }
  finally { File.Delete(filler); File.Delete(root + "/one"); }
  Say("the filler is gone, free {0} MB; a new file: {1}", Free(root) / 1000000, app["file", 40, 50000]); app.S.Close(); var s2 = new Services { Folder = root + "/full" }; Say("the files at the end: {0}", string.Join(" ", s2.FileNames())); s2.Close();
 }
}
