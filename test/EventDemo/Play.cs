// The game for a page without Unity: a command for each line that comes in, and a line for each thing that the game says, as JSON. stand-in.mjs starts it.
// Commands are those of the page, and three more: { "do": "touch", "x": 0.5, "y": 0.5 } from the upper left corner, { "do": "look" } for the screen as an SVG, and { "do": "screen", "x": 390, "y": 700 }.
// FILE: what the device keeps, for the next start.
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using PocketWasm.Samples.Events;
using UnityEngine;

static class Play
{
    [Serializable]
    sealed class Asked
    {
        public string @do = "";
        public float x,
            y;
    }

    [Serializable]
    sealed class Line
    {
        public string kind,
            text;
    }

    static void Say(string kind, string text)
    {
        Console.Out.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { kind, text }));
        Console.Out.Flush();
    }

    public static int Run(string file)
    {
        if (File.Exists(file))
            foreach (string[] one in File.ReadAllLines(file).Select(l => l.Split('\t')))
                PlayerPrefs.All[one[0]] = System.Text.Json.JsonSerializer.Deserialize<string>(one[1]);
        var lines = new ConcurrentQueue<string>();
        bool isOver = false;
        var reads = new Thread(() =>
        {
            while (Console.In.ReadLine() is string line)
                lines.Enqueue(line);
            isOver = true;
        });
        reads.IsBackground = true;
        reads.Start();
        EventDemo game = Program.Open(false);
        game.Said += Say;
        var watch = Stopwatch.StartNew();
        double before = 0;
        while (!isOver || !lines.IsEmpty)
        {
            while (lines.TryDequeue(out string line))
            {
                Asked a = JsonUtility.FromJson<Asked>(line);
                Vector2 size = Drawing.Fit();
                if (a.@do == "touch")
                    Program.Touch((a.x - 0.5f) * size.x, (0.5f - a.y) * size.y);
                else if (a.@do == "look")
                    Say("picture", Drawing.Svg());
                else if (a.@do == "screen")
                {
                    Screen.width = Math.Max(100, (int)a.x);
                    Screen.height = Math.Max(100, (int)a.y);
                }
                else
                    Say(
                        "answer",
                        System.Text.Json.JsonSerializer.Serialize(
                            game.Do(System.Text.Json.JsonSerializer.Deserialize<EventDemo.Command>(line, fields)),
                            fields
                        )
                    );
            }
            double now = watch.Elapsed.TotalSeconds;
            Time.Step = (float)(now - before);
            before = now;
            Drawing.Fit();
            Scene.Frame();
            Thread.Sleep(8);
        }
        // Who started this can have thrown its folder away.
        if (!Directory.Exists(Path.GetDirectoryName(file)))
            return 0;
        File.WriteAllLines(
            file,
            PlayerPrefs.All.Select(one => one.Key + "\t" + System.Text.Json.JsonSerializer.Serialize(one.Value))
        );
        return 0;
    }

    static readonly System.Text.Json.JsonSerializerOptions fields = new System.Text.Json.JsonSerializerOptions
    {
        IncludeFields = true,
    };
}
