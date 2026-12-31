using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PocketWasm;

static partial class Program
{
    static Module system,
        other;

    static int Main(string[] a)
    {
        system = new Module(File.ReadAllBytes(a[0]));
        if (a[1] == "tests")
        {
            folder = a[2];
            programs = a[4];
            only = a.Length > 5 ? a[5] : null;
            foreach (string line in File.ReadAllLines(a[3]))
                if (line.Length > 0 && line[0] != '#')
                    list.Add(line.Split(" | ")[0], line);
            All();
            foreach (var one in list)
                if (only == null)
                {
                    wrong++;
                    Console.WriteLine("WRONG known.txt names a test that is not there: " + one.Key);
                }
            Console.WriteLine(tests + " tests, " + wrong + " wrong, " + known + " known faults");
            return wrong == 0 ? 0 : 1;
        }
        if (a[1] == "bank")
        {
            // bank BANK.wasm WASI.wasm SEED ROUNDS [restarts]
            var bank = new Module(File.ReadAllBytes(a[2]));
            var wasi = new Module(File.ReadAllBytes(a[3]));
            foreach (string journal in new[] { "delete", "truncate", "persist", "wal" })
            {
                string first = Bank(
                    bank,
                    wasi,
                    journal,
                    int.Parse(a[4]),
                    int.Parse(a[5]),
                    a.Length > 6,
                    out int ends,
                    out int bad
                );
                Console.WriteLine(journal + ": " + ends + " ends, " + bad + " wrong " + first);
            }
            return 0;
        }
        if (a[1] == "much")
        {
            folder = a[2];
            Amounts();
            return 0;
        }
        if (a[1] == "run")
        {
            // run PROGRAM.wasm WASI.wasm ARGUMENT...: a program on the device in memory.
            var box = new Box(system, new Flash());
            var to = Console.OpenStandardOutput();
            box.Said = (stream, b) => to.Write(b);
            return box.Run(new Module(File.ReadAllBytes(a[2])), new Module(File.ReadAllBytes(a[3])), a[4..]);
        }
        if (a[1] == "services")
        {
            // services FOLDER PROGRAM.wasm WASI.wasm FROM ARGUMENT...: a program as a game runs it, with the files of the folder FROM.
            var s = new Services
            {
                Files = system,
                Folder = a[2],
                Arguments = a[6..],
                MaxBytes = 1L << 30,
            };
            var to = Console.OpenStandardOutput();
            s.Write = (stream, b) => to.Write(b);
            foreach (string one in Directory.GetFiles(a[5], "*", SearchOption.AllDirectories))
                s.WriteFile(Path.GetRelativePath(a[5], one), File.ReadAllBytes(one));
            int code = Services.Run(
                s.Start(
                    new Module(File.ReadAllBytes(a[3])),
                    new Module(File.ReadAllBytes(a[4])),
                    limits: new Limits { Fuel = 1L << 50, Bytes = 1L << 30 }
                )
            );
            Console.WriteLine(
                "ends with " + code + "; files: " + string.Join(" ", s.FileNames()).Length + " letters of names"
            );
            s.Close();
            return code;
        }
        if (a[1] == "saver")
        {
            // saver FOLDER: a game that saves until somebody kills it, and says each save that is done. saver FOLDER check: the number in the save.
            var s = For(a[2]);
            if (a.Length > 3)
            {
                byte[] b = s.ReadFile("save") ?? s.ReadFile("tmp");
                byte[] log = s.ReadFile("log");
                Console.WriteLine(
                    b == null ? "0 0"
                    : b.Skip(4).Distinct().Count() < 2 && log != null
                        ? BitConverter.ToInt32(b, 0) + " " + log.Length / 100
                    : "TORN"
                );
                return 0;
            }
            var app = new App(s);
            byte[] was = s.ReadFile("save") ?? s.ReadFile("tmp");
            for (int i = was == null ? 1 : BitConverter.ToInt32(was, 0) + 1; ; i++)
            {
                byte[] b = Many(4 + 4096 * (i % 7) + i % 100, (char)(i % 200 + 1));
                BitConverter.GetBytes(i).CopyTo(b, 0);
                s.WriteFile("save", b);
                long f = app.Open("log", Create | Writes);
                app.Write(f, Many(100, 'l'), -2);
                app["close", f, -1].ToString();
                app.Change(3, "save", "tmp").ToString();
                app.Change(3, "tmp", "save").ToString();
                Console.WriteLine(i);
            }
        }
        if (a[1] == "price")
        {
            // price FOLDER HOW SAVES: so many saves of 2,000 bytes in the way HOW, for by-hand.sh price, which looks at the disk below.
            int saves = int.Parse(a[4]);
            byte[] save = Many(2000, 's');
            if (a[3] == "plain")
            {
                // As a game does it without us: a new file, flushed, over the old one.
                for (int i = 0; i < saves; i++)
                {
                    save[i % 2000]++;
                    using (var f = new FileStream(a[2] + "/new", FileMode.Create, FileAccess.Write, FileShare.None, 1))
                    {
                        f.Write(save, 0, save.Length);
                        f.Flush(true);
                    }
                    File.Move(a[2] + "/new", a[2] + "/save", true);
                }
                return 0;
            }
            var s = For(a[2]);
            if (a[3] == "log")
            {
                var app = new App(s);
                long f = app.Open("log", Create | Writes);
                for (int i = 0; i < saves; i++)
                    if (app.Write(f, Many(100, 'l'), -2) != 100 || app["size", f, -2] < 0)
                        return 1;
            }
            else
                for (int i = 0; i < saves; i++)
                {
                    save[i % 2000]++;
                    s.WriteFile("save", save);
                }
            s.Close();
            return 0;
        }
        if (a[1] == "names")
        {
            // names FOLDER COUNT: a folder with so many names.
            int n = int.Parse(a[3]);
            File.WriteAllBytes(a[2] + "/files.0", new byte[0]);
            File.WriteAllBytes(a[2] + "/files.1", ListOf(Names_(n, i => "name" + i), 7, 0));
            return 0;
        }
        if (a[1] == "full")
        {
            // full FOLDER START: ends with 3 when it wants to start again.
            bool done = FullDisk.Run(system, a[2], int.Parse(a[3]), x => Console.WriteLine("  " + x));
            return FullDisk.Wrong > 0 ? 1
                : done ? 0
                : 3;
        }
        if (a[1] == "fuzz")
        {
            if (a.Length > 5)
                other = new Module(File.ReadAllBytes(a[5]));
            var watch = Stopwatch.StartNew();
            string first = Fuzz(a[2], int.Parse(a[3]), int.Parse(a[4]), out int bad);
            Console.WriteLine(first ?? "");
            Console.WriteLine(
                a[2]
                    + ": "
                    + a[4]
                    + " rounds, "
                    + bad
                    + " wrong, "
                    + Model.Looks
                    + " starts looked at, "
                    + Model.Ends
                    + " ends, "
                    + Model.Faults
                    + " refusals, "
                    + watch.Elapsed.TotalSeconds.ToString("0")
                    + " s"
            );
        }
        return 0;
    }

    // The shortest of what went wrong, or null.
    static string Fuzz(string kinds, int from, int rounds, out int bad)
    {
        int wrongs = 0;
        string first = null;
        var gate = new object();
        Parallel.For(from, from + rounds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var m = new Model(other == null ? new[] { system } : new[] { system, other }, i, kinds);
            try
            {
                m.Run(8);
            }
            catch (Exception e)
            {
                m.Wrong = "exception " + e;
            }
            if (m.Wrong == null)
                return;
            lock (gate)
            {
                wrongs++;
                string s = "seed " + i + ": " + m.Wrong.Replace(new string('n', 200), "N*");
                if (first == null || s.Length < first.Length)
                    first = s;
            }
        });
        bad = wrongs;
        return first;
    }
}
