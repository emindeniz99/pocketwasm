// kit PHONE SERVER: one start of a game that has the component WebAssembly and the kit for a live game, on the stand-in for Unity. PHONE: the folder of the phone. SERVER: what publish.mjs wrote. It prints what the Console has.
// This is all the C# that the game wrote before its release. It gives no folder, no sleep and no number: what a plugin of a later day gets here it gets from the component and from the plan. So nothing of that may come into this file.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using LiveGame;
using PocketWasm;
using UnityEngine;
using UnityEngine.Networking;

sealed class Shell : MonoBehaviour
{
    public LivePlugins Live;
    public bool IsOver;

    void Start()
    {
        Live.Use(
            "later",
            plugin =>
            {
                plugin.StartFunction = "_start";
                plugin.Started += x => IsOver = true;
            },
            () => IsOver = true
        );
    }
}

static class Kit
{
    static int Main(string[] a)
    {
        string prefs = Path.GetFullPath(Path.Combine(a[0], "prefs.txt"));
        foreach (string file in Directory.GetFiles(a[1]))
            UnityWebRequest.Server["https://example.com/1/" + Path.GetFileName(file)] = File.ReadAllBytes(file);
        Directory.CreateDirectory(Path.Combine(a[0], "persistent"));
        Directory.SetCurrentDirectory(a[0]);
        if (File.Exists(prefs))
            foreach (string line in File.ReadAllLines(prefs))
                PlayerPrefs.All[line.Split(' ')[0]] = Uri.UnescapeDataString(line.Split(' ')[1]);
        var game = new GameObject();
        var live = game.AddComponent<LivePlugins>();
        live.Address = "https://example.com/1/";
        var shell = game.AddComponent<Shell>();
        shell.Live = live;
        var watch = Stopwatch.StartNew();
        int frames = 0;
        for (int left = 3; left > 0 && watch.Elapsed.TotalSeconds < 20; frames++)
        {
            Scene.Frame();
            Thread.Sleep(1);
            left -= shell.IsOver ? 1 : 0;
        }
        // The player goes, and the phone ends the app without another word.
        Scene.Return(true);
        foreach (string line in UnityEngine.Debug.Lines)
            Console.WriteLine(line);
        Console.WriteLine("the game drew " + (frames > 50 ? "on" : "few frames"));
        var all = new List<string>();
        foreach (KeyValuePair<string, string> one in PlayerPrefs.OnDisk)
            all.Add(one.Key + " " + Uri.EscapeDataString(one.Value));
        File.WriteAllLines(prefs, all);
        return shell.IsOver ? 0 : 1;
    }
}
