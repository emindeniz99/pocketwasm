// An app that fills the disk of its device, lets a program delete and save, ends, and goes on at its next start: FullDisk.cs. It gives all of the room back at the end. make.sh builds the project.
// Its files stand where unity/Trial/run.sh looks for them. After the last line it does nothing any more, so that a touch on the icon does not fill the disk again.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using PocketWasm;
using UnityEngine;

public sealed class Phone : MonoBehaviour
{
    readonly List<string> lines = new List<string>();
    string root;
    float next;
    int alive;
    bool ends;

    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        var o = new GameObject("Phone");
        DontDestroyOnLoad(o);
        o.AddComponent<Phone>();
    }

    string At(string name)
    {
        return Path.Combine(root, name);
    }

    void Say(string line)
    {
        lock (lines)
            lines.Add(line);
        Debug.Log("TRIAL " + line);
    }

    // A disk that is full takes no line.
    static bool Try(Action what)
    {
        try
        {
            what();
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return false;
        }
    }

    void Start()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Application.runInBackground = true;
        Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
        root = Path.Combine(Application.persistentDataPath, "trial");
        Directory.CreateDirectory(root);
        string[] state = File.Exists(At("state.txt")) ? File.ReadAllLines(At("state.txt")) : new string[0];
        if (File.Exists(At("report.txt")))
            lines.AddRange(File.ReadAllLines(At("report.txt")));
        if (state.Length > 0 && state[state.Length - 1] == "end")
            return;
        int start = state.Length + 1;
        Try(() => File.AppendAllText(At("state.txt"), "start " + start + "\n"));
        Say(
            SystemInfo.deviceModel
                + ", "
                + SystemInfo.operatingSystem
                + ", Unity "
                + Application.unityVersion
                + ", start "
                + start
        );
        var files = new Module(Resources.Load<WasmFile>("files").Bytes);
        // The screen goes on, and the system does not take the app for one that hangs.
        new Thread(() => Work(files, start)) { IsBackground = true }.Start();
    }

    void Work(Module files, int start)
    {
        bool done = true;
        try
        {
            if (start == 1)
                File.WriteAllBytes(At("reserve"), new byte[1 << 20]);
            done = FullDisk.Run(files, root, start, Say);
        }
        catch (Exception e)
        {
            FullDisk.Wrong++;
            Say("WRONG " + e.GetType().Name + " " + e.Message);
            Try(() => Directory.Delete(At("filler"), true));
        }
        if (done)
        {
            string all;
            lock (lines)
                all = string.Join("\n", lines);
            int wrong = all.Split(new[] { "WRONG " }, StringSplitOptions.None).Length - 1;
            Say("end, " + wrong + " wrong");
        }
        // The report has room before the disk is full once more.
        Try(() => File.Delete(At("reserve")));
        lock (lines)
            Try(() => File.WriteAllText(At("report.txt"), string.Join("\n", lines) + "\n"));
        if (done)
            Try(() => File.AppendAllText(At("state.txt"), "end\n"));
        else
            FullDisk.Fill(root);
        ends = !done;
    }

    void Update()
    {
        if (ends)
            Application.Quit();
        if (Time.unscaledTime < next)
            return;
        next = Time.unscaledTime + 3;
        Try(() => File.WriteAllText(At("alive.txt"), alive++.ToString()));
    }

    void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = Screen.width / 32, wordWrap = true };
        string all;
        lock (lines)
            all = string.Join("\n", lines);
        GUI.Label(new Rect(20, Screen.height / 16, Screen.width - 40, Screen.height), all, style);
    }
}
