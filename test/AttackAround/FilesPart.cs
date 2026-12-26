#if FILES
// The files of a program: the class Services with its index. Programs that lie, a disk that is full or slow, and a game that ends between any two steps. Linux only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using WasmCore;

static class FilesPart
{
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
            Services = new Services { Folder = folder, MostBytes = most };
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
            File.Copy(f, Path.Combine(r, Path.GetFileName(f)));
        return r;
    }

    static string Indexes(string folder)
    {
        return string.Join(" ", Directory.GetFiles(folder, "index.?").Select(Path.GetFileName));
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
        Left(t);
        Over(t);
        Ends(t);
        Fails(t);
        Game(t);
        Damaged(t);
        Room(t);
        Work(t);
        Programs(t);
    }

    static void Synced(Tests t, string[] lines)
    {
        int gone = Array.FindLastIndex(lines, l => l.Contains("unlink(") && l.Contains("/index."));
        t.Check("strace saw the index", gone >= 0);
        t.Check(
            "a new index is on the disk before the old one goes",
            Array.FindLastIndex(lines, Math.Max(gone, 0), l => l.Contains("fsync(") || l.Contains("fdatasync(")) >= 0,
            "no fsync at all"
        );
        // The files get the numbers 1, 2, 4 and 5 in the order of KeepOnce. What is in one is on the disk before the index that counts on it: 2 before 1 goes, 4 before its own index, 5 before the folder after it.
        int Line(int from, Predicate<string> of)
        {
            return from < 0 ? -1 : Array.FindIndex(lines, from, of);
        }
        foreach (var (file, next) in new[] { (2, "/1\""), (4, "/index."), (5, "/index.") })
        {
            int made = Line(0, l => l.Contains("openat(") && l.Contains("/" + file + "\"") && l.Contains("O_CREAT")),
                end = Line(made, l => l.Contains(next) && (file != 2 || l.Contains("unlink(")));
            // The index that gives the last one its name does not count on what is in it.
            if (file == 5)
                end = Line(end + 1, l => l.Contains("openat(") && l.Contains(next));
            string number = made < 0 ? "?" : lines[made].Substring(lines[made].LastIndexOf('=') + 1).Trim();
            int synced = Line(made + 1, l =>
                l.Contains("sync(" + number + ")") || l.Contains("openat(") && l.EndsWith("= " + number)
            );
            // The number was closed and belongs to another file.
            if (synced >= 0 && lines[synced].Contains("openat("))
                synced = -1;
            t.Check(
                "what is in file " + file + " is on the disk first",
                made >= 0 && synced > made && synced < end,
                "made " + made + ", on the disk " + synced + ", needed " + end
            );
        }
    }

    // WriteFile writes the content under a new number and then the index. The game ends between.
    static void Left(Tests t)
    {
        string f = NewFolder();
        var a = new App(f);
        a.Put("first", "1");
        a.Services.Close();
        string whole = Copy(f);
        var g = new App(whole);
        g.Services.WriteFile("save", Encoding.UTF8.GetBytes("the coins of the player"));
        g.Services.Close();
        // The file that the new index names is there, the index is not.
        foreach (string one in Directory.GetFiles(whole))
        {
            string name = Path.GetFileName(one);
            if (!name.StartsWith("index.") && !File.Exists(Path.Combine(f, name)))
                File.Copy(one, Path.Combine(f, name));
        }
        a = new App(f);
        t.Same("what is there after the end", a.Names(), "first");
        long file = a.Open("log", Create | New | Reads | Writes);
        t.Same("a new file is empty after the game ended in WriteFile", a.Read(file), "");
        a.Services.Close();
        // The index is gone, as after the cut of Synced: all names are lost, and the numbers begin again.
        f = NewFolder();
        a = new App(f);
        a.Put("a", "the secret of a");
        a.Services.Close();
        foreach (string one in Directory.GetFiles(f, "index.?"))
            File.WriteAllBytes(one, new byte[0]);
        a = new App(f);
        file = a.Open("b", Create | New | Reads | Writes);
        t.Same("a new file is empty after the index was lost", a.Read(file), "");
    }

    // Files 2 and 3 went, and the index was written after that: it knows of file 1 only. The next one, 4, is on the disk and the game ends before its index.
    static void Over(Tests t)
    {
        string f = NewFolder();
        var a = new App(f);
        a.Put("save", "1");
        a.Put("b", "2");
        a.Put("c", "3");
        a.Change(0, "b");
        a.Change(0, "c");
        a.Put("save", "1 again");
        string before = Copy(f);
        a.Services.WriteFile("next", new byte[1000]);
        a.Services.Close();
        foreach (string one in Directory.GetFiles(f))
            if (!one.Contains("index.") && !File.Exists(Path.Combine(before, Path.GetFileName(one))))
                File.Copy(one, Path.Combine(before, Path.GetFileName(one)));
        a = new App(before);
        string names = a.Names();
        a.Services.Close();
        t.Same("the names after a new file that is cut", names, "save");
        t.Same(
            "nothing is left over when a new file is cut",
            Directory.GetFiles(before).Count(x => !x.Contains("index.")),
            1
        );
    }

    // Each change writes one index and deletes the other. All that can stand in between.
    static void Ends(Tests t)
    {
        string bad = "";
        int states = 0;
        foreach (string what in new[] { "make", "rename", "replace", "remove", "folder" })
        {
            string f = NewFolder();
            var a = new App(f);
            a.Put("save", "old");
            a.Put("other", "new");
            a.Services.Close();
            string after = Copy(f);
            a = new App(after);
            if (what == "make")
                a.Put("third", "3");
            else if (what == "rename")
                a.Change(3, "other", "moved");
            else if (what == "replace")
                a.Change(3, "other", "save");
            else if (what == "remove")
                a.Change(0, "other");
            else
                a.Change(1, "sub");
            a.Services.Close();
            // The numbers stay, so the index of after can stand beside the files of before.
            byte[] index = File.ReadAllBytes(Directory.GetFiles(after, "index.?")[0]);
            string free = Indexes(f) == "index.0" ? "index.1" : "index.0";
            foreach (int cut in new[] { 0, 1, 40, index.Length - 1, index.Length })
            {
                string here = Copy(f);
                File.WriteAllBytes(Path.Combine(here, free), index.Take(cut).ToArray());
                states++;
                string end = null,
                    save = null;
                end = Tests.End(() =>
                {
                    a = new App(here);
                    save = a.Get("save");
                    a.Names();
                    a.Put("next", "n");
                    if (a.Get("next") != "n")
                        throw new Exception("the next file");
                    a.Services.Close();
                });
                if (end != "" || save != (what == "replace" && cut == index.Length ? "new" : "old"))
                    bad += what + " cut " + cut + ": " + end + save + "; ";
            }
        }
        t.Same("the game ends while a change is written", bad, "");
        t.Note(states + " states of an index");
    }

    // The device has no room for the index: its free place is a folder, so the write fails. What the program is told has to be so.
    static void Fails(Tests t)
    {
        foreach (string what in new[] { "rename", "remove", "make" })
        {
            string f = NewFolder();
            var a = new App(f);
            a.Put("save", "old");
            a.Names();
            string free = Path.Combine(f, Indexes(f) == "index.0" ? "index.1" : "index.0");
            Directory.CreateDirectory(free);
            long said =
                what == "rename" ? a.Change(3, "save", "moved")
                : what == "remove" ? a.Change(0, "save")
                : a.Open("more", Create | Writes);
            t.Check("no room for the index is an error: " + what, said < 0, said + "");
            string now = a.Names();
            Directory.Delete(free);
            a.Put("later", "x");
            a.Services.Close();
            string then = new App(f).Names();
            t.Same("a change that failed did not happen: " + what, now + ", " + then, "save, later save");
        }
    }

    // The game's own functions, when the device has no room for a file: the place of its number is a folder.
    static void Game(Tests t)
    {
        string f = NewFolder();
        var a = new App(f);
        a.Services.WriteFile("save", new byte[] { 65 });
        string next = Path.Combine(f, "2");
        Directory.CreateDirectory(next);
        string end = Tests.End(() => a.Services.WriteFile("save", new byte[] { 66, 66 }));
        t.Check(
            "WriteFile without room tells the game",
            end.StartsWith("UnauthorizedAccessException") || end.StartsWith("IOException"),
            end
        );
        Directory.Delete(next);
        File.WriteAllText(next, "B"); // half of it
        t.Same("and the old one is there", Encoding.UTF8.GetString(a.Services.ReadFile("save")), "A");
        a.Put("log", "x");
        a.Services.Close();
        a = new App(f);
        t.Same("a file that was not written has no name", a.Names(), "log save");
        a.Services.WriteFile("save", new byte[] { 67 });
        a.Services.Close();
        a = new App(f);
        byte[] got = a.Services.ReadFile("save");
        t.Same("the next WriteFile counts", got == null ? "none" : Encoding.UTF8.GetString(got), "C");

        var none = new Services();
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
        var missing = new Services { Folder = "/nowhere/at/all" };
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
        using (new FileStream(Directory.GetFiles(f, "index.?")[0], FileMode.Open, FileAccess.ReadWrite, FileShare.None))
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
        string path = Directory.GetFiles(f, "index.?")[0];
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
                    b[random.Next(b.Length)] = (byte)random.Next(256);
                else
                    BitConverter.GetBytes(edges[random.Next(edges.Length)]).CopyTo(b, random.Next(b.Length - 4));
            bool right = (k & 1) == 0;
            if (right)
            {
                BitConverter.GetBytes(1).CopyTo(b, b.Length - 8);
                BitConverter.GetBytes(Reader.Sum(b, b.Length - 4)).CopyTo(b, b.Length - 4);
            }
            string here = NewFolder();
            File.WriteAllBytes(Path.Combine(here, Path.GetFileName(path)), b);
            foreach (string one in Directory.GetFiles(f))
                if (one != path)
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
        long all = Directory.GetFiles(f).Where(x => !x.Contains("index")).Sum(x => new FileInfo(x).Length);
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
        long size = new FileInfo(Directory.GetFiles(f, "index.?").First()).Length;
        limits.Fuel = 20000000;
        byte[] name = Encoding.UTF8.GetBytes("0" + wide);
        a.Instance.Memory.Write(0, name);
        var clock = Stopwatch.StartNew();
        Tests.End(() => a.Instance.Call("forever"));
        double plain = clock.Elapsed.TotalMilliseconds;
        long version = BitConverter.ToInt32(File.ReadAllBytes(Directory.GetFiles(f, "index.?")[0]), (int)size - 12);
        clock.Restart();
        Tests.End(() => a.Instance.Call("touch forever", 0, name.Length));
        double index = clock.Elapsed.TotalMilliseconds;
        string last = Directory.GetFiles(f, "index.?").OrderByDescending(File.GetLastWriteTimeUtc).First();
        long writes = BitConverter.ToInt32(File.ReadAllBytes(last), (int)size - 12) - version;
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
                    new Services { Folder = f }.Start(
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
