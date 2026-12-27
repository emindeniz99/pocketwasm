#if FILES
// The files of a program: the class Services with plugins/files. Programs that lie, a disk that is full or slow, and a game that ends between any two steps. Linux only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using WasmCore;

static class FilesPart
{
    static Module system;

    // plugins/files/files.wasm, or the file that FILES_WASM names.
    public static Module FileSystem([System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        return system = system
            ?? new Module(
                File.ReadAllBytes(
                    System.Environment.GetEnvironmentVariable("FILES_WASM")
                        ?? Path.Combine(Path.GetDirectoryName(here), "../../plugins/files/files.wasm")
                )
            );
    }

    const int Create = 1,
        Folder = 2,
        New = 4,
        Empty = 8,
        Reads = 16,
        Writes = 32;
    static Module app;
    static string modules;

    internal sealed class App
    {
        public readonly Services Services;
        public readonly Instance Instance;

        public App(string folder, long most = 1 << 20, Limits limits = null)
        {
            Services = new Services
            {
                Files = FileSystem(),
                Folder = folder,
                MostBytes = most,
            };
            Instance = new Instance(app, Services.AddTo(new Imports()), new Store(limits));
        }

        public int Text(int at, string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s);
            Instance.Memory.Write(at, b);
            return b.Length;
        }

        public long this[string name, params long[] a]
        {
            get { return Instance.Call(name, a); }
        }

        public long Open(string path, int how)
        {
            return this["open", 3, 0, Text(0, path), how];
        }

        public long Change(int what, string path, string to = "")
        {
            return this["change", what, 3, 0, Text(0, path), 3, 5000, Text(5000, to)];
        }

        public long Write(long file, string s)
        {
            return this["move", file, 10000, Text(10000, s), 1, -1];
        }

        public string Read(long file)
        {
            long n = this["move", file, 20000, 5000, 0, 0];
            return n < 0 ? n + "" : Encoding.UTF8.GetString(Instance.Memory.Read(20000, (int)n).ToArray());
        }

        public void Put(string path, string s)
        {
            long f = Open(path, Create | Empty | Writes);
            if (f < 0)
                throw new Exception("open " + f);
            Write(f, s);
            this["close", f, -1].ToString();
        }

        public string Get(string path)
        {
            long f = Open(path, Reads);
            if (f < 0)
                return f + "";
            string r = Read(f);
            this["close", f, -1].ToString();
            return r;
        }

        public string Names()
        {
            return string.Join(" ", Services.FileNames());
        }
    }

    static int folders;

    static string NewFolder()
    {
        string r = Path.Combine(
            Path.GetTempPath(),
            "around-files-" + Guid.NewGuid().ToString("N").Substring(0, 8) + "-" + folders++
        );
        Directory.CreateDirectory(r);
        return r;
    }

    static string Copy(string folder)
    {
        string r = NewFolder();
        foreach (string f in Directory.GetFiles(folder))
            File.WriteAllBytes(Path.Combine(r, Path.GetFileName(f)), Raw.Read(f));
        return r;
    }

    // The index that counts: the version stands behind the sign.
    static string Newest(string folder)
    {
        return new[] { "files.1", "files.2" }
            .Select(x => Path.Combine(folder, x))
            .OrderByDescending(x => Version(x))
            .First();
    }

    static uint Version(string path)
    {
        byte[] b = File.ReadAllBytes(path);
        return b.Length < 8 ? 0 : BitConverter.ToUInt32(b, 4);
    }

    internal static void Load(string where)
    {
        app = new Module(File.ReadAllBytes(Path.Combine(where, "app.wasm")));
    }

    // For strace: a program that does what is right, it writes beside, says fsync and takes the name.
    public static int KeepOnce(string where, string folder)
    {
        app = new Module(File.ReadAllBytes(Path.Combine(where, "app.wasm")));
        var a = new App(folder);
        a.Put("save", "old");
        long half = a.Open("save.new", Create | Writes);
        a.Write(half, "new");
        a.Change(1, "between");
        a["close", half, -1].ToString();
        a.Change(3, "save.new", "save");
        a.Services.WriteFile("game", new byte[3]);
        long sync = a.Open("log", Create | Writes);
        a.Write(sync, "x");
        a["size", sync, -2].ToString();
        a.Change(1, "end");
        a.Services.Close();
        return 0;
    }

    public static void All(Tests t, string where, string trace)
    {
        modules = where;
        app = new Module(File.ReadAllBytes(Path.Combine(where, "app.wasm")));
        if (trace != null)
            Synced(t, File.ReadAllLines(trace));
        Game(t);
        Damaged(t);
        Room(t);
        Work(t);
        Programs(t);
    }

    // What an index names is on the disk before the index, and the index before is there while the next one is written over the third file.
    static void Synced(Tests t, string[] lines)
    {
        var files = new Dictionary<string, int>();
        var waits = new bool[3];
        string bad = "";
        int indexes = 0,
            flushed = 0;
        foreach (string l in lines)
        {
            var open = System.Text.RegularExpressions.Regex.Match(l, "openat\\(.*/files\\.([012])\".*= (\\d+)$");
            if (open.Success)
                files[open.Groups[2].Value] = int.Parse(open.Groups[1].Value);
            var call = System.Text.RegularExpressions.Regex.Match(l, "(pwrite64|fsync|fdatasync)\\((\\d+)");
            if (!call.Success || !files.TryGetValue(call.Groups[2].Value, out int file))
                continue;
            if (call.Groups[1].Value != "pwrite64")
            {
                waits[file] = false;
                flushed++;
                continue;
            }
            // Zeros make room behind the index that counts. The next one begins with its sign.
            if (file == 0 || !l.Contains("WFS1"))
            {
                waits[file] |= file == 0;
                continue;
            }
            if (waits[0] || waits[3 - file])
                bad += l + "; ";
            waits[file] = true;
            indexes++;
        }
        t.Check("strace saw the indexes", indexes > 6 && flushed > indexes, indexes + " and " + flushed);
        t.Same("what an index counts on is on the disk before it", bad, "");
        t.Check("and the last one too", !waits[0] && !waits[1] && !waits[2]);
    }

    // The game's own functions, without a folder, or when another program has the files.
    static void Game(Tests t)
    {
        string f,
            end;
        App a;
        var none = new Services { Files = FileSystem() };
        foreach (string name in new[] { "FileNames", "ReadFile", "WriteFile" })
        {
            end = Tests.End(() =>
            {
                if (name == "FileNames")
                    none.FileNames();
                else if (name == "ReadFile")
                    none.ReadFile("a");
                else
                    none.WriteFile("a", new byte[1]);
            });
            t.Check("a game without a folder: " + name, !end.StartsWith("NullReference"), end);
        }
        var missing = new Services { Files = FileSystem(), Folder = "/nowhere/at/all" };
        Tests.End(() => missing.FileNames());
        end = Tests.End(() => missing.WriteFile("a", new byte[1]));
        t.Check(
            "a folder that is not there, asked twice",
            end.StartsWith("DirectoryNotFound") || end.StartsWith("IOException"),
            end
        );
        // Another program has the index open at the start.
        f = NewFolder();
        a = new App(f);
        a.Put("save", "old");
        a.Services.Close();
        a = new App(f);
        using (new FileStream(Newest(f), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            long file = a.Open("save", Reads);
            t.Check("an index that is locked is an error", file < 0, file + "");
        }
        t.Same("and is read when it is free again", a.Get("save"), "old");
    }

    // An index that somebody changed, with the right sum; and one with the wrong sum.
    static void Damaged(Tests t)
    {
        string f = NewFolder();
        var a = new App(f);
        a.Change(1, "sub");
        a.Put("sub/x", "in");
        a.Put("save", "old");
        a.Services.Close();
        string path = Newest(f);
        byte[] good = File.ReadAllBytes(path);
        var random = new Random(5);
        string bad = "",
            slow = "";
        int[] edges = { -1, 0, 1, 2, 3, 100, int.MaxValue, int.MinValue, 1 << 30 };
        for (int k = 0; k < 4000; k++)
        {
            byte[] b = (byte[])good.Clone();
            for (int n = random.Next(1, 4); n > 0; n--)
                if (random.Next(2) == 0)
                    b[random.Next(300)] = (byte)random.Next(256);
                else
                    BitConverter.GetBytes(edges[random.Next(edges.Length)]).CopyTo(b, random.Next(300));
            bool right = (k & 1) == 0;
            if (right)
            {
                uint sum = 2166136261;
                int length = Math.Max(16, Math.Min(BitConverter.ToInt32(b, 8) & ~3, b.Length));
                for (int k_ = 16; k_ < length; k_ += 4)
                    sum = (sum ^ BitConverter.ToUInt32(b, k_)) * 16777619;
                BitConverter.GetBytes(sum ^ BitConverter.ToUInt32(b, 4)).CopyTo(b, 12);
            }
            string here = NewFolder();
            File.WriteAllBytes(Path.Combine(here, Path.GetFileName(path)), b);
            foreach (string one in Directory.GetFiles(f))
                if (Path.GetFileName(one) == "files.0")
                    File.Copy(one, Path.Combine(here, Path.GetFileName(one)));
            var clock = Stopwatch.StartNew();
            string end = null;
            var work = System.Threading.Tasks.Task.Run(() =>
            {
                end = Tests.End(() =>
                {
                    var x = new App(here, 1 << 20, new Limits { Fuel = 5000000, Bytes = 1 << 20 });
                    try
                    {
                        x.Get("save");
                        x.Get("sub/x");
                        x.Open("new", Create | Writes);
                        x.Change(3, "sub", "bus");
                    }
                    finally
                    {
                        x.Services.Close();
                    }
                });
            });
            if (!work.Wait(3000))
            {
                slow = "file " + k;
                break;
            }
            if (!Tests.IsTrap(end))
                bad = end;
            Directory.Delete(here, true);
        }
        t.Same("an index that was changed ends in no other exception", bad, "");
        t.Same("an index that was changed ends", slow, "");
    }

    static void Room(Tests t)
    {
        string f = NewFolder();
        var a = new App(f, 20000);
        long file = a.Open("a", Create | Reads | Writes);
        string bad = "";
        foreach (
            long[] size in new[]
            {
                new long[] { 20000 },
                new long[] { 1 << 30 },
                new long[] { 1L << 59 },
                new long[] { long.MaxValue },
            }
        )
            if (a["size", file, size[0]] >= 0)
                bad += "size " + size[0] + " ";
        a["seek", file, 1L << 59, 0].ToString();
        if (a.Write(file, "x") >= 0)
            bad += "a write far away ";
        if (a["move", file, 0, 1000, 1, 19500] >= 0)
            bad += "over the end ";
        int made = 0;
        while (made < 100 && a.Open("f" + made, Create | Writes) >= 0)
            made++;
        if (made > 20)
            bad += made + " files ";
        long all = new FileInfo(Path.Combine(f, "files.0")).Length;
        if (all > 20000)
            bad += all + " bytes";
        t.Same("the limit for bytes holds", bad, "");
        foreach (long to in new long[] { 0, 1, 2, 3, -1, 99 })
            Tests.End(() => a["close", file, to].ToString());
        t.Check(
            "after closing in all ways it still answers",
            Tests.IsTrap(Tests.End(() => a.Get("a"))) && a["kind", 3] is long
        );
    }

    // Many files with long names: what a step of the program makes the device do.
    static void Work(Tests t)
    {
        string f = NewFolder();
        var limits = new Limits { Fuel = long.MaxValue / 4, Bytes = 1 << 20 };
        var a = new App(f, 64 << 20, limits);
        string wide = new string('€', 250);
        // Not by the program, which would take minutes for it.
        for (int i = 0; i < 1200; i++)
            if (a.Change(1, i + wide) != 0)
                throw new Exception("no folder " + i);
        long size = new FileInfo(Newest(f)).Length;
        limits.Fuel = 20000000;
        byte[] name = Encoding.UTF8.GetBytes("0" + wide);
        a.Instance.Memory.Write(0, name);
        var clock = Stopwatch.StartNew();
        Tests.End(() => a.Instance.Call("forever"));
        double plain = clock.Elapsed.TotalMilliseconds;
        long version = Version(Newest(f));
        clock.Restart();
        Tests.End(() => a.Instance.Call("touch forever", 0, name.Length));
        double index = clock.Elapsed.TotalMilliseconds;
        long writes = Version(Newest(f)) - version;
        t.Check(
            "what a program makes the disk write costs steps",
            writes * size < limits.Fuel * 4,
            writes
                + " times "
                + size
                + " bytes for 20 million steps, "
                + index.ToString("F0")
                + " ms; a loop with so many steps takes "
                + plain.ToString("F0")
        );
        // A path that goes in and out of a folder looks through all names for each part.
        string path = "";
        string inside = 1199 + wide;
        a.Change(3, inside, "z");
        while (path.Length < 4080)
            path += "z/../";
        path += "z";
        name = Encoding.UTF8.GetBytes(path);
        a.Instance.Memory.Write(0, name);
        clock.Restart();
        Tests.End(() => a.Instance.Call("look forever", 0, name.Length));
        double look = clock.Elapsed.TotalMilliseconds;
        t.Check(
            "a path with many parts costs steps",
            look < plain * 10 + 50,
            look.ToString("F0") + " ms for 20 million steps with 1,200 folders, and a loop " + plain.ToString("F0")
        );
    }

    static void Programs(Tests t)
    {
        string f = NewFolder();
        Module plugin = new Module(File.ReadAllBytes(Path.Combine(modules, "files.wasm")));
        foreach (
            string name in new[] { "program-without-memory", "program-with-arguments", "wasi-without-memory", "empty" }
        )
        {
            string end = Tests.End(() =>
                Services.Run(
                    new Services { Files = FileSystem(), Folder = f }.Start(
                        new Module(File.ReadAllBytes(Path.Combine(modules, name + ".wasm"))),
                        plugin
                    )
                )
            );
            t.Check("a strange program: " + name, end.StartsWith("WasmTrap"), end);
        }
    }
}
#endif
