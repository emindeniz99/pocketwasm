// sample FOLDER: the class Enemies of docs/browser.md, once interpreted and once in the browser's engine. FOLDER: enemies.wasm. Both have to say the same, and the browser has to be faster.
using System;
using System.Diagnostics;
using System.IO;
using PocketWasm;

static class Program
{
    static string said;

    static string Play(byte[] file, bool isHeavy, out double best)
    {
        string all = "";
        best = double.MaxValue;
        using (var enemies = new Enemies(file, isHeavy, at => at / 1000, text => said = text))
        {
            Console.WriteLine("runs in " + enemies.Engine);
            for (int seed = 1; seed <= 5; seed++)
            {
                var watch = Stopwatch.StartNew();
                int r = enemies.Think(seed);
                best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
                all += r + " " + said + "; ";
            }
            // The rest of a frame, and more parts of the same call in the next ones.
            int parts = 1;
            Execution slow = enemies.Begin(6);
            while (!slow.Run(100000))
                parts++;
            Console.WriteLine("a call in parts of 100,000 steps took " + parts);
            all += slow.Result + "; ";
            try
            {
                enemies.Think(0);
            }
            catch (WasmTrap e)
            {
                all += e.Kind + " " + e.Message;
            }
        }
        return all;
    }

    static int Main(string[] a)
    {
        byte[] file = File.ReadAllBytes(Path.Combine(a[0], "enemies.wasm"));
        string slow = Play(file, false, out double interpreted),
            fast = Play(file, true, out double browser);
        Console.WriteLine(slow);
        bool good =
            slow == fast && slow.Contains("I attack") && slow.Contains("out of fuel") && browser * 3 < interpreted;
        if (slow != fast)
            Console.WriteLine("WRONG " + fast);
        Console.WriteLine(
            (good ? "ok     " : "WRONG  ")
                + interpreted.ToString("F2")
                + " ms interpreted, "
                + browser.ToString("F2")
                + " in the browser's engine"
        );
        return good ? 0 : 1;
    }
}
