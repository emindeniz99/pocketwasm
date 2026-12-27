#if WASM_TRIAL
// An app that tries the engine on a device by itself, one part after the other, and writes a report. ../MAC.md says how to build, start and read it.
// It makes itself in an empty scene. A part may end the app, or the app may end in one: the next start goes on behind it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace WasmTrial
{
    public sealed partial class Trial : MonoBehaviour
    {
        sealed class Part
        {
            public string Name;
            public Func<IEnumerator> Do;

            // In how many starts of the app it may be. More than one: it ends the app on purpose.
            public int Starts = 1;
        }

        // What the programs of the tests print, line by line. They run on a thread of their own.
        sealed class Lines : TextWriter
        {
            readonly List<string> all = new List<string>();
            readonly StringBuilder line = new StringBuilder();

            public override Encoding Encoding
            {
                get { return Encoding.UTF8; }
            }

            public override void Write(char c)
            {
                lock (all)
                    if (c != '\n')
                        line.Append(c);
                    else
                    {
                        all.Add(line.ToString());
                        line.Clear();
                    }
            }

            public string[] Take()
            {
                lock (all)
                {
                    string[] r = all.ToArray();
                    all.Clear();
                    return r;
                }
            }
        }

        static readonly Lines said = new Lines();
        static readonly Queue<string> logged = new Queue<string>();
        static string root;
        readonly List<string> shown = new List<string>();
        string now = "";
        int round,
            wrong,
            bad,
            right,
            logs;

        // The parts that draw a screen of their own hide this one.
        bool isHidden;

        [RuntimeInitializeOnLoadMethod]
        static void Begin()
        {
            var o = new GameObject("Trial");
            DontDestroyOnLoad(o);
            o.AddComponent<Trial>();
        }

        static string At(string path)
        {
            return Path.Combine(root, path);
        }

        IEnumerator Start()
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            root = Path.Combine(Application.persistentDataPath, "trial");
            Directory.CreateDirectory(root);
            Console.SetOut(said);
            Application.logMessageReceivedThreaded += Logged;
            StartCoroutine(Alive());

            // What happened so far: "begin NAME" and "end NAME right|wrong". Another build, or one that has ended, begins again.
            string build = "build " + Application.buildGUID;
            string[] state = File.Exists(At("state.txt")) ? File.ReadAllLines(At("state.txt")) : new string[0];
            if (state.Length == 0 || state[0] != build || state[state.Length - 1] == "end")
            {
                if (File.Exists(At("report.txt")))
                {
                    File.Delete(At("report-before.txt"));
                    File.Move(At("report.txt"), At("report-before.txt"));
                }
                foreach (
                    string old in new[]
                    {
                        At("kill"),
                        At("starts"),
                        Path.Combine(Application.persistentDataPath, "events"),
                    }
                )
                    if (Directory.Exists(old))
                        Directory.Delete(old, true);
                state = new[] { build };
                File.WriteAllText(At("state.txt"), build + "\n");
                Say(
                    SystemInfo.deviceModel
                        + ", "
                        + SystemInfo.operatingSystem
                        + ", Unity "
                        + Application.unityVersion
                        + ", "
                        + Screen.width
                        + "x"
                        + Screen.height
                        + ", "
                        + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm")
                        + " UTC"
                );
            }
            else
                Say("the app starts again");

            yield return StartCoroutine(Whole(Unpack(build)));
            if (wrong > 0)
            {
                Say("END: the files of the tests are missing");
                yield break;
            }
            if (state.Length == 1)
                Say(File.ReadAllText(At("files/about.txt")).Trim());
            string[] only = File.ReadAllText(At("files/only.txt")).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (Part one in Parts())
            {
                if (only.Length > 0 && Array.IndexOf(only, one.Name) < 0)
                    continue;
                int begins = 0;
                bool ended = false;
                foreach (string line in state)
                {
                    if (line == "begin " + one.Name)
                        begins++;
                    if (!line.StartsWith("end " + one.Name + " ", StringComparison.Ordinal))
                        continue;
                    ended = true;
                    bool good = line.EndsWith("right", StringComparison.Ordinal);
                    shown.Add(one.Name + (good ? ": right" : ": WRONG"));
                    if (good)
                        right++;
                    else
                        bad++;
                }
                if (ended)
                    continue;
                wrong = 0;
                if (begins >= one.Starts)
                    Wrong("the app ended in the middle of this part");
                else
                {
                    round = begins + 1;
                    now = one.Name;
                    Keep("begin " + one.Name);
                    if (round == 1)
                        Say("== " + one.Name);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    yield return StartCoroutine(Whole(one.Do()));
                    isHidden = false;
                    SayLogged();
                    Say(
                        "-- "
                            + one.Name
                            + ": "
                            + (wrong == 0 ? "right" : "WRONG")
                            + ", "
                            + watch.Elapsed.TotalSeconds.ToString("F1")
                            + " s"
                    );
                }
                Keep("end " + one.Name + (wrong == 0 ? " right" : " wrong"));
                shown.Add(one.Name + (wrong == 0 ? ": right" : ": WRONG"));
                if (wrong == 0)
                    right++;
                else
                    bad++;
            }
            now = "";
            Say("END: " + right + " parts right, " + bad + " wrong");
            Keep("end");
        }

        // Runs a part to its end. An exception in it is a wrong line of the report and not the end of the app.
        IEnumerator Whole(IEnumerator part)
        {
            var inside = new Stack<IEnumerator>();
            inside.Push(part);
            while (inside.Count > 0)
            {
                object step = null;
                try
                {
                    if (!inside.Peek().MoveNext())
                    {
                        inside.Pop();
                        continue;
                    }
                    step = inside.Peek().Current;
                }
                catch (Exception e)
                {
                    Wrong(e.ToString());
                    yield break;
                }
                if (step is IEnumerator more)
                    inside.Push(more);
                else
                    yield return step;
            }
        }

        // For run.sh: an app that has ended does not write this.
        IEnumerator Alive()
        {
            for (int i = 0; ; i++)
            {
                File.WriteAllText(At("alive.txt"), i.ToString());
                yield return new WaitForSecondsRealtime(3);
            }
        }

        // One file has all that the tests read. In an Android app it is a part of the APK, which only a request can read.
        IEnumerator Unpack(string build)
        {
            if (File.Exists(At("unpacked.txt")) && File.ReadAllText(At("unpacked.txt")) == build)
                yield break;
            now = "unpacks its files";
            string from = Path.Combine(Application.streamingAssetsPath, "trial.pack");
            if (from.Contains("://"))
            {
                using (var ask = new UnityWebRequest(from, "GET"))
                {
                    ask.downloadHandler = new DownloadHandlerFile(At("trial.pack"));
                    yield return ask.SendWebRequest();
                    if (ask.result != UnityWebRequest.Result.Success)
                        throw new IOException(ask.error);
                }
                from = At("trial.pack");
            }
            if (Directory.Exists(At("files")))
                Directory.Delete(At("files"), true);
            yield return OnThread(() => Unpack(from, At("files")));
            if (File.Exists(At("trial.pack")))
                File.Delete(At("trial.pack"));
            File.WriteAllText(At("unpacked.txt"), build);
        }

        // A line "LENGTH NAME" and the bytes, for each file.
        static void Unpack(string pack, string to)
        {
            using (var s = new BufferedStream(new FileStream(pack, FileMode.Open, FileAccess.Read), 1 << 16))
                for (; ; )
                {
                    var line = new List<byte>();
                    int b;
                    while ((b = s.ReadByte()) >= 0 && b != '\n')
                        line.Add((byte)b);
                    if (b < 0)
                        return;
                    string text = Encoding.UTF8.GetString(line.ToArray());
                    int space = text.IndexOf(' ');
                    var bytes = new byte[int.Parse(text.Substring(0, space))];
                    for (int at = 0; at < bytes.Length; )
                    {
                        int n = s.Read(bytes, at, bytes.Length - at);
                        if (n <= 0)
                            throw new EndOfStreamException(text);
                        at += n;
                    }
                    string path = Path.Combine(to, text.Substring(space + 1));
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path, bytes);
                }
        }

        // ---- for the parts

        static string In(string path)
        {
            return At("files/" + path);
        }

        void Keep(string line)
        {
            File.AppendAllText(At("state.txt"), line + "\n");
        }

        // Into the report, and into the log of the device, which cuts lines that are longer than some 1,000 letters.
        void Say(string text)
        {
            File.AppendAllText(At("report.txt"), text + "\n");
            foreach (string line in text.Split('\n'))
                for (int i = 0; i == 0 || i < line.Length; i += 800)
                    Debug.Log("TRIAL " + (i > 0 ? ".. " : "") + line.Substring(i, Math.Min(800, line.Length - i)));
            string last = text.Substring(text.LastIndexOf('\n') + 1);
            shown.Add("  " + last.Substring(0, Math.Min(90, last.Length)));
        }

        // Unity's own warnings and errors belong to the part that runs, such as a header that it does not take. Not from here: a file can be written in one place only.
        static void Logged(string text, string stack, LogType type)
        {
            if (type != LogType.Log)
                lock (logged)
                    logged.Enqueue(type + ": " + text + (type == LogType.Warning ? "" : "\n" + stack));
        }

        void SayLogged()
        {
            var times = new Dictionary<string, int>();
            lock (logged)
                while (logged.Count > 0)
                {
                    string one = logged.Dequeue();
                    times.TryGetValue(one, out int n);
                    times[one] = n + 1;
                }
            foreach (KeyValuePair<string, int> one in times)
                if (++logs <= 60)
                    Say("Unity's log, " + (one.Value > 1 ? one.Value + " times " : "") + one.Key);
        }

        void Wrong(string what)
        {
            wrong++;
            Say("WRONG " + what);
        }

        void Same(string what, string got, string want)
        {
            if (got == want)
                Say(what + ": " + got.Replace("\n", " | "));
            else
                Wrong(what + ": " + (got ?? "null").Replace("\n", " | ") + "\n  and not: " + want.Replace("\n", " | "));
        }

        // 1 MB is the stack of the main thread on iOS, the smallest one that a game usually has.
        static IEnumerator OnThread(Action act, int stack = 1 << 20)
        {
            Exception error = null;
            bool isDone = false;
            var thread = new System.Threading.Thread(
                () =>
                {
                    try
                    {
                        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
                        act();
                    }
                    catch (Exception e)
                    {
                        error = e;
                    }
                    System.Threading.Volatile.Write(ref isDone, true);
                },
                stack
            )
            {
                IsBackground = true,
            };
            thread.Start();
            while (!System.Threading.Volatile.Read(ref isDone))
                yield return null;
            if (error != null)
                throw new Exception("on a thread: " + error);
        }

        // One of the programs in test/, as it is. When it says no, the report gets its last lines.
        IEnumerator Test(string what, Func<string[], int> main, params string[] arguments)
        {
            return Test(what, false, main, arguments);
        }

        IEnumerator Test(string what, bool isWhole, Func<string[], int> main, params string[] arguments)
        {
            said.Take();
            int code = 0;
            // The tests look for the file system beside their sources, which a phone has not.
            Environment.SetEnvironmentVariable("FILES_WASM", In("plugins/files.wasm"));
            yield return OnThread(() => code = main(arguments));
            string[] lines = said.Take();
            string last = lines.Length > 0 ? lines[lines.Length - 1] : "";
            if (code == 0)
                Say(what + ": " + (isWhole ? "\n" + string.Join("\n", lines) : last));
            else
                Wrong(
                    what
                        + " ends with "
                        + code
                        + "\n"
                        + string.Join("\n", lines, Math.Max(0, lines.Length - 25), Math.Min(25, lines.Length))
                );
        }

        void OnGUI()
        {
            if (isHidden)
                return;
            float scale = Mathf.Max(1, Screen.height / 640f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUILayout.BeginArea(new Rect(10, 30, Screen.width / scale - 20, Screen.height / scale - 40));
            GUILayout.Label(
                (now == "" ? "Done. The report is in trial/report.txt" : "Now: " + now + ". Leave the app open")
                    + "   "
                    + Time.realtimeSinceStartup.ToString("F0")
                    + " s"
            );
            for (int i = Math.Max(0, shown.Count - 26); i < shown.Count; i++)
                GUILayout.Label(shown[i]);
            GUILayout.EndArea();
        }
    }
}
#endif
