// Speed.cs FOLDER [files.wasm]: what a program does with files, in ms, the best of three. The same functions of "app" from both shapes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using WasmCore;

static class Speed
{
    static Instance app;
    static int Name(string s)
    {
        app.Memory.Write(0, Encoding.UTF8.GetBytes(s));
        return s.Length;
    }

    static long Open(string s, int how)
    {
        long r = app.Call("open", 3, 0, Name(s), how);
        if (r < 0)
            throw new Exception(s + ": " + r);
        return r;
    }

    static void Main(string[] a)
    {
        string[] names = { "open iiii i", "close ii i", "move iiiil i", "size il l", "change iiiiiii i", "info iiii i" };
        var best = new SortedDictionary<string, double>();
        for (int round = 0; round < 3; round++)
        {
            string folder = a[0] + "/" + round;
            Directory.CreateDirectory(folder);
            var services = new Services { Folder = folder };
            var b = new Build();
            for (int i = 0; i < names.Length; i++)
            {
                string[] p = names[i].Split(' ');
                var code = new List<object>();
                for (int k = 0; k < p[1].Length; k++)
                {
                    code.Add(0x20);
                    code.Add(k);
                }
                code.Add(0x10);
                code.Add(i);
                b.Type(p[1], p[2]).Add(2, "app", p[0], 0, i).Function(i, null, code.ToArray()).Export(p[0], 0, names.Length + i);
            }
            b.Add(5, 0, 2).Export("memory", 2, 0);
#if THIN_TEST
            Services.Shipped = new Module(File.ReadAllBytes(a[1]));
            app = new Instance(new Module(b.Bytes()), services.AddAll(new Imports()), new Store(new Limits()));
#else
            app = new Instance(new Module(b.Bytes()), services.AddTo(new Imports()), new Store(new Limits()));
#endif
            void Time(string what, Action run)
            {
                var w = Stopwatch.StartNew();
                run();
                double t = w.Elapsed.TotalMilliseconds;
                best[what] = best.TryGetValue(what, out double was) ? Math.Min(was, t) : t;
            }
            Time("1 the first call", () => app.Call("info", 3, 0, -1, 500));
            Time("2 200 new files of 1,000 bytes, closed", () =>
            {
                for (int i = 0; i < 200; i++)
                {
                    long f = Open("file" + i, 1 | 32);
                    app.Call("move", f, 1000, 1000, 1, -1);
                    app.Call("close", f, -1);
                }
            });
            Time("3 200 other names", () =>
            {
                for (int i = 0; i < 200; i++)
                {
                    int n = Name("file" + i);
                    app.Memory.Write(100, Encoding.UTF8.GetBytes("name" + i));
                    app.Call("change", 3, 3, 0, n, 3, 100, n);
                }
            });
            Time("4 2,000 times info among 200 names", () =>
            {
                for (int i = 0; i < 2000; i++)
                    if (app.Call("info", 3, 0, Name("name" + i % 200), 500) != 0)
                        throw new Exception("info");
            });
            long big = Open("big", 1 | 16 | 32);
            Time("5 write 16 MB in pieces of 4 KB", () =>
            {
                for (int i = 0; i < 4096; i++)
                    app.Call("move", big, 1000, 4096, 1, -1);
            });
            Time("6 read 16 MB in pieces of 4 KB", () =>
            {
                for (int i = 0; i < 4096; i++)
                    if (app.Call("move", big, 1000, 4096, 0, i * 4096L) != 4096)
                        throw new Exception("read");
            });
            Time("7 write 16 MB again in pieces of 64 KB", () =>
            {
                for (int i = 0; i < 256; i++)
                    app.Call("move", big, 1000, 65536, 1, i * 65536L);
            });
            Time("8 close it", () => app.Call("close", big, -1));
            byte[] file = new byte[1000000];
            Time("9 WriteFile and ReadFile of 1 MB", () =>
            {
                services.WriteFile("game", file);
                if (services.ReadFile("game").Length != file.Length)
                    throw new Exception("game");
            });
            services.Close();
        }
        foreach (var one in best)
            Console.WriteLine(one.Key + "\t" + one.Value.ToString("F2"));
    }
}
