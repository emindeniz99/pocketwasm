// A module of somebody else, over https from a real CDN, with the Url of the component: the one that the npm package source-map 0.7.4 reads source maps with. It gets the mappings "AAAA;AACA,IAAI" and gives them back one by one through the function mapping_callback.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using PocketWasm;

public sealed class Cdn : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        new GameObject("Cdn").AddComponent<Cdn>();
    }

    static void Say(string text)
    {
        File.AppendAllText(Path.Combine(Application.persistentDataPath, "cdn.txt"), DateTime.Now.ToString("HH:mm:ss") + " " + text + "\n");
        Debug.Log("CDN " + text);
    }

    void Start()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Application.logMessageReceived += (text, stack, type) =>
        {
            if (type != LogType.Log)
                Say(type + ": " + text);
        };
        var got = new List<string>();
        float from = Time.realtimeSinceStartup;
        var plugin = gameObject.AddComponent<WasmBehaviour>();
        plugin.Source = WasmSource.Url;
        plugin.Place = "https://cdn.jsdelivr.net/npm/source-map@0.7.4/lib/mappings.wasm";
        // The line, from 0 on, and column of the made file, whether there is an original, its source, line and column.
        plugin.Imports.Add("env", "mapping_callback", "iiiiiiiiii:", c =>
        {
            got.Add(c.Int(0) + ":" + c.Int(1) + "=" + c.Int(5) + ":" + c.Int(6) + ":" + c.Int(7));
            return 0;
        });
        plugin.Started += p =>
        {
            byte[] text = Encoding.ASCII.GetBytes("AAAA;AACA,IAAI");
            int at = (int)p.Call("allocate_mappings", text.Length);
            p.Instance.Memory.Write(at, text);
            long mappings = p.Call("parse_mappings", at);
            p.Call("by_generated_location", mappings);
            string all = string.Join(" ", got);
            Say((all == "0:0=0:0:0 1:0=0:1:0 1:4=0:1:4" ? "RIGHT " : "WRONG ") + all + ", " + ((Time.realtimeSinceStartup - from) * 1000).ToString("F0") + " ms from the start of the component, " + Application.platform);
        };
    }
}
