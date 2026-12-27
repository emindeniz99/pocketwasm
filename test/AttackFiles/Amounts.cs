// What a program that makes names without end costs the game: time, steps, bytes that go to the disk, and the next start. Numbers of .NET, so only their shape counts.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

static partial class Program
{
    static void Amounts()
    {
        foreach (string letter in new[] { "", new string('€', 245) })
        {
            string at = New();
            var s = For(at);
            var app = new App(s);
            Console.WriteLine(
                letter == "" ? "empty files with short names, MostBytes 64 MB:" : "with names of 740 bytes:"
            );
            int n = 0;
            var watch = Stopwatch.StartNew();
            for (int goal = 1000; ; goal *= 2)
            {
                long r = 0;
                for (; n < goal; n++)
                {
                    r = app.Open(n + letter, Create | Writes);
                    if (r < 0)
                        break;
                    app["close", r, -1].ToString();
                }
                double made = watch.Elapsed.TotalSeconds;
                watch.Restart();
                long f = app.Open("0" + letter, Writes);
                app.Write(f, T("x"), 0);
                app["close", f, -1].ToString();
                double one = watch.Elapsed.TotalMilliseconds;
                long steps = app.Limits.Fuel - app.Instance.Store.Fuel;
                s.Close();
                watch.Restart();
                string got = S(s.ReadFile("0" + letter));
                double start = watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                int names = s.FileNames().Length;
                Console.WriteLine(
                    "  "
                        + n
                        + " files after "
                        + made.ToString("0.0")
                        + " s more; one change more "
                        + one.ToString("0")
                        + " ms, "
                        + steps / 1000
                        + " thousand steps for its close; the index has "
                        + new FileInfo(Path.Combine(at, "files.1")).Length / 1024
                        + " KB; the next start "
                        + start.ToString("0")
                        + " ms, FileNames "
                        + watch.ElapsedMilliseconds
                        + " ms"
                        + (r < 0 ? "; then " + r : "")
                );
                watch.Restart();
                if (r < 0 || made > 60)
                    break;
            }
            watch.Restart();
            int k = 0;
            for (; k < n && watch.Elapsed.TotalSeconds < 20; k++)
                if (app.Change(0, k + letter) != 0)
                    throw new Exception("delete " + k);
            Console.WriteLine("  " + k + " of them deleted in " + watch.Elapsed.TotalSeconds.ToString("0") + " s");
            s.Close();
        }
    }
}
