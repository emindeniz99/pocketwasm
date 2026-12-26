// Cut.cs: random changes of files over the thin door, each cut at each write to the disk: the device is full, or the write is half there and the game ends, or the steps are used up. The next start has to find what was there before the change or after it, whole.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using WasmCore;

static class Cut
{
    static string State(Services s)
    {
        return string.Join("; ", s.FileNames().Select(x => x + "=" + s.ReadFile(x).Length + ":" + Sum(s.ReadFile(x))));
    }

    static uint Sum(byte[] b)
    {
        uint h = 17;
        foreach (byte x in b)
            h = (h ^ x) * 16777619;
        return h;
    }

    static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from))
            File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
    }

    public static int Run(string folder, int seed, int rounds)
    {
        var random = new Random(seed);
        int cuts = 0,
            wrong = 0,
            before = 0;
        string now = Path.Combine(folder, "now");
        Directory.CreateDirectory(now);
        for (int round = 0; round < rounds; round++)
        {
            string[] names = { "a", "b", "c", "d/a", "d/b" };
            string one = names[random.Next(5)],
                two = names[random.Next(5)];
            int what = random.Next(6),
                size = random.Next(3) == 0 ? random.Next(40000) : random.Next(5000),
                fill = random.Next(256);
            var bytes = new byte[size];
            for (int i = 0; i < size; i++)
                bytes[i] = (byte)(i * 7 + fill);
            Action<Program.App> act = app =>
            {
                long f;
                switch (what)
                {
                    case 0:
                        app.Services.WriteFile(one, bytes);
                        break;
                    case 1:
                        app.Change(0, one);
                        break;
                    case 2:
                        app.Change(3, one, two);
                        break;
                    // As a program saves: a new file, then the name of the old one.
                    case 3:
                        f = app.Open("new", 1 | 8 | 32);
                        for (int at = 0; at < size && f >= 0; at += 10000)
                        {
                            app.Instance.Memory.Write(1000, bytes.AsSpan(at, Math.Min(10000, size - at)));
                            if (app["move", f, 1000, Math.Min(10000, size - at), 1, -1] < 0)
                                return;
                        }
                        if (f >= 0 && app["close", f, -1] == 0)
                            app.Change(3, "new", one);
                        break;
                    // Emptied and written anew: what was there has to stay until it is closed.
                    case 4:
                        f = app.Open(one, 1 | 8 | 32);
                        app.Instance.Memory.Write(1000, bytes.AsSpan(0, Math.Min(size, 60000)));
                        if (f >= 0 && app["move", f, 1000, Math.Min(size, 60000), 1, -1] >= 0)
                            app["close", f, -1].ToString();
                        break;
                    default:
                        app.Change(1, "d");
                        break;
                }
            };
            string at_ = Path.Combine(folder, "cut");
            var limits = new Limits();
            // The states that may be found: before, after, and for case 3 with the file beside.
            var good = new HashSet<string>();
            string was;
            using (var none = new MemoryStream())
            {
                var s = new Services { Folder = now };
                was = State(s);
                s.Close();
            }
            good.Add(was);
            string next = Path.Combine(folder, "next");
            Copy(now, next);
            var whole = new Program.App(new Services { Folder = next });
            act(whole);
            whole.Services.Close();
            string after;
            {
                var s = new Services { Folder = next };
                after = State(s);
                s.Close();
            }
            good.Add(after);
            for (int kind = 1; kind <= 3; kind++)
            for (int k = 0; k < 60; k++)
            {
                Copy(now, at_);
                Services.Break = 0;
                limits.Fuel = 1L << 40;
                var app = new Program.App(new Services { Folder = at_ }, limits);
                app["kind", 3].ToString();
                if (kind < 3)
                {
                    Services.Break = kind;
                    Services.Left = k;
                }
                else
                    limits.Fuel = 3000 + k * 14000;
                bool ended = false;
                try
                {
                    act(app);
                }
                catch (Exception e) when (e is WasmTrap || e is IOException)
                {
                    ended = true;
                }
                bool all = kind < 3 && Services.Left >= 0;
                // Full: the same game goes on when there is room again. Otherwise it is dead.
                limits.Fuel = 1L << 40;
                string found = null;
                if (kind != 2)
                {
                    Services.Break = 0;
                    try
                    {
                        found = State(app.Services);
                        app.Services.Close();
                    }
                    catch (Exception e)
                    {
                        found = e.GetType().Name + " " + e.Message;
                    }
                }
                else
                    try
                    {
                        app.Services.Close();
                    }
                    catch (IOException) { }
                Services.Break = 0;
                var again = new Services { Folder = at_ };
                string later;
                try
                {
                    later = State(again);
                    // And it works on.
                    again.WriteFile("z", bytes);
                    if (Sum(again.ReadFile("z")) != Sum(bytes))
                        later = "the next file is wrong";
                    again.Close();
                }
                catch (Exception e)
                {
                    later = e.GetType().Name + " " + e.Message;
                }
                cuts++;
                // A file beside, and what the program wrote in the game that goes on, are what it left itself.
                Func<string, string> plain = x => string.Join("; ", x.Split("; ").Where(y => !y.StartsWith("new=")));
                bool fine = good.Select(plain).Contains(plain(later)) || kind != 2 && what == 4 && found == later
                    // Opened and never closed: a new file is there, and empty.
                    || what == 4 && !was.Split("; ").Any(y => y.StartsWith(one + "=")) && string.Join("; ", later.Split("; ").Where(y => y != one + "=0:17")) == was;
                if (later == was && was != after)
                    before++;
                if (!fine && wrong++ < 10)
                    Console.WriteLine("WRONG change " + what + " " + one + " " + two + " " + size + ", kind " + kind + " at " + k + ": " + later + "\n  before " + was + "\n  after  " + after);
                if (all)
                    break;
            }
            foreach (string f in Directory.GetFiles(now))
                File.Delete(f);
            Copy(next, now);
        }
        Console.WriteLine(rounds + " changes, " + cuts + " cuts, " + before + " found what was before, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
