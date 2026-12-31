using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using PocketWasm;

static class SqliteOnUs
{
    static int Main(string[] a)
    {
        var w = Stopwatch.StartNew();
        Module program = new Module(File.ReadAllBytes(a[0])),
            wasi = new Module(File.ReadAllBytes(a[1]));
        Console.WriteLine("read and check the 1.4 MB module: " + w.Elapsed.TotalMilliseconds.ToString("F1") + " ms");
        Directory.CreateDirectory(a[2]);
        foreach (string file in new[] { ":memory:", "game.db" })
        {
            Console.WriteLine("--- " + file);
            var s = new Services
            {
                Arguments = new[] { "bench", file },
                Folder = a[2],
                MostBytes = 100 << 20,
                Write = (stream, b) => Console.Write(Encoding.UTF8.GetString(b)),
            };
            int code = Services.Run(
                s.Start(program, wasi, limits: new Limits { Fuel = 100000000000, Bytes = 256 << 20 })
            );
            s.Close();
            Console.WriteLine("ends with " + code);
        }
        return 0;
    }
}
