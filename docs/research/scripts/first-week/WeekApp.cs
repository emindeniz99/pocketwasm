// What only a player or the editor can show of 2026-12-27-the-first-week.md: a mark in front of a text, addresses and names of files with ä, and the clocks after a sleep. Lines WEEK in the log and in week.txt.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using PocketWasm;
using Debug = UnityEngine.Debug;

public class WeekApp : MonoBehaviour
{
    [Serializable]
    class Some
    {
        public int coins;
    }

    static readonly StringBuilder all = new StringBuilder();
    readonly List<string> asked = new List<string>();
    byte[] module;
    Stopwatch watch;
    DateTime began;
    bool asleep;
    float realBefore;
    double watchBefore;
    DateTime clockBefore;

    static void Say(string text)
    {
        Debug.Log("WEEK " + text);
        all.Append(text).Append('\n');
        File.WriteAllText(Path.Combine(Application.persistentDataPath, "week.txt"), all.ToString());
    }

    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        if (Resources.Load("week") != null)
            new GameObject("Week").AddComponent<WeekApp>();
    }

    IEnumerator Start()
    {
        Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        watch = Stopwatch.StartNew();
        began = DateTime.UtcNow;
        Say(Application.platform + ", " + SystemInfo.operatingSystem + ", Unity " + Application.unityVersion);

        // 3. A mark (BOM) in front of a text.
        string script = Resources.Load<TextAsset>("mark-script").text, json = Resources.Load<TextAsset>("mark-json").text;
        Say("3 the first letter of the script: U+" + ((int)script[0]).ToString("X4") + ", of the JSON: U+" + ((int)json[0]).ToString("X4"));
        Say("3 JsonUtility, the asset: " + Read(json) + "; with the mark in the text: " + Read("\uFEFF" + json.TrimStart('\uFEFF')));

        // 4. Addresses that nobody escaped.
        module = Resources.Load<WasmFile>("week").Bytes;
        var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        new Thread(() => Serve(server)) { IsBackground = true }.Start();
        string at = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/";
        foreach (string one in new[] { "plain.wasm", "two words.wasm", "K\u00e4se.wasm", "a%20b.wasm", "\u0130\u015f.wasm?x=1 2", "one+two#three.wasm" })
        {
            WasmBehaviour b = null;
            yield return Component(WasmSource.Url, at + one, x => b = x);
            string line;
            lock (asked)
            {
                line = asked.Count == 0 ? "nothing was asked" : string.Join(" ; ", asked);
                asked.Clear();
            }
            Say("4 '" + one + "': " + End(b) + ". The server saw: " + line);
            Destroy(b.gameObject);
        }

        // 5. ä as one letter and as two.
        const string one1 = "K\u00e4se.wasm", two = "Ka\u0308se.wasm";
        foreach (string name in new[] { one1, two })
        {
            string file = Path.Combine(Application.persistentDataPath, "names");
            if (Directory.Exists(file))
                Directory.Delete(file, true);
            Directory.CreateDirectory(file);
            File.WriteAllBytes(Path.Combine(file, name), module);
            foreach (string place in new[] { one1, two })
            {
                WasmBehaviour b = null;
                yield return Component(WasmSource.File, "names/" + place, x => b = x);
                Say("5 written with " + (name == one1 ? "one letter" : "two") + ", asked with " + (place == one1 ? "one" : "two") + ": " + End(b));
                Destroy(b.gameObject);
            }
        }
        string brought = Path.Combine(Application.persistentDataPath, "brought");
        if (Directory.Exists(brought))
        {
            WasmBehaviour b = null;
            yield return Component(WasmSource.File, "brought/" + one1, x => b = x);
            Say("5 brought by a Mac, asked with one letter: " + End(b));
        }
        Say("END, now 8: asleep");
        Mark();
    }

    static string Read(string text)
    {
        try
        {
            return "coins " + JsonUtility.FromJson<Some>(text).coins;
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message.Split('\n')[0];
        }
    }

    static string End(WasmBehaviour b)
    {
        return b.Instance != null ? "runs, add gives " + b.Call("add", 2, 3) : "Error " + b.Error;
    }

    IEnumerator Component(WasmSource from, string place, Action<WasmBehaviour> made)
    {
        var on = new GameObject("One");
        on.SetActive(false);
        var b = on.AddComponent<WasmBehaviour>();
        b.Source = from;
        b.Place = place;
        b.TimeoutSeconds = 5;
        on.SetActive(true);
        made(b);
        float until = Time.realtimeSinceStartup + 8;
        yield return null;
        while (b.Instance == null && string.IsNullOrEmpty(b.Error) && Time.realtimeSinceStartup < until)
            yield return null;
    }

    void Serve(TcpListener server)
    {
        while (true)
            try
            {
                using (TcpClient c = server.AcceptTcpClient())
                using (NetworkStream s = c.GetStream())
                {
                    var had = new List<byte>();
                    while (had.Count < 4 || had[had.Count - 1] != 10 || had[had.Count - 3] != 10)
                    {
                        int b = s.ReadByte();
                        if (b < 0)
                            break;
                        had.Add((byte)b);
                    }
                    lock (asked)
                        asked.Add(Encoding.ASCII.GetString(had.ToArray()).Split('\r')[0]);
                    byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/wasm\r\nContent-Length: " + module.Length + "\r\nConnection: close\r\n\r\n");
                    s.Write(head, 0, head.Length);
                    s.Write(module, 0, module.Length);
                }
            }
            catch (Exception e)
            {
                lock (asked)
                    asked.Add(e.GetType().Name);
            }
    }

    // 8. What the clocks say after a sleep.
    void Mark()
    {
        realBefore = Time.realtimeSinceStartup;
        watchBefore = watch.Elapsed.TotalSeconds;
        clockBefore = DateTime.UtcNow;
    }

    void OnApplicationPause(bool now)
    {
        if (watch == null)
            return;
        if (now)
            Say("8 OnApplicationPause(true)");
        asleep = !now;
    }

    void Update()
    {
        if (watch == null)
            return;
        double clock = (DateTime.UtcNow - clockBefore).TotalSeconds;
        if (asleep || realBefore > 0 && clock > 5)
        {
            asleep = false;
            Say("8 the first frame after " + clock.ToString("F1") + " s of the phone's clock: realtimeSinceStartup +" + (Time.realtimeSinceStartup - realBefore).ToString("F1") + ", Stopwatch +" + (watch.Elapsed.TotalSeconds - watchBefore).ToString("F1") + ", unscaledDeltaTime " + Time.unscaledDeltaTime.ToString("F3") + ", deltaTime " + Time.deltaTime.ToString("F3"));
        }
        if (realBefore > 0)
            Mark();
    }
}
