// The plugin for WASI and the functions below it: wasi TESTS PLUGIN.wasm FOLDER [-known FILE]. TESTS is what prepare.py prints: the official tests. FOLDER is an empty one that this may fill.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using WasmCore;

static class Program
{
    static int tests,
        wrong;
    static string folder;
    static int folders;

    static void Check(bool good, string what)
    {
        tests++;
        if (!good)
        {
            wrong++;
            Console.WriteLine("WRONG " + what);
        }
    }

    static void Same(long got, long want, string what)
    {
        Check(got == want, what + ": " + got + ", want " + want);
    }

    static string New()
    {
        string r = Path.Combine(folder, "f" + folders++);
        Directory.CreateDirectory(r);
        return r;
    }

    static string[] Texts(string s)
    {
        if (s.Length == 0)
            return new string[0];
        string[] r = s.Split(',');
        for (int i = 0; i < r.Length; i++)
            r[i] = Encoding.UTF8.GetString(Convert.FromBase64String(r[i]));
        return r;
    }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        folder = a[2];
        var plugin = new Module(File.ReadAllBytes(a[1]));
        Official(a[0], plugin, a.Length > 4 ? a[4] : null);
        Console.WriteLine("official: " + tests + " tests, " + wrong + " wrong");
        Paths();
        Files();
        Ends();
        Fails(plugin);
        Damaged();
        Torn();
        Full();
        Limited();
        Room();
        Costs();
        Preview1(plugin);
        Streams(plugin);
        Linking();
        Console.WriteLine(tests + " tests, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }

    static void Official(string from, Module plugin, string list)
    {
        var known = new Dictionary<string, string>();
        if (list != null)
            foreach (string line in File.ReadAllLines(list))
                if (line.Length > 0 && line[0] != '#')
                    known.Add(line.Split(' ')[0], line);
        foreach (string line in File.ReadAllLines(Path.Combine(from, "list.txt")))
        {
            string[] p = line.Split('\t');
            var said = new StringBuilder();
            var services = new Services
            {
                Arguments = Texts(p[4]),
                Environment = Texts(p[5]),
                Folder = p[1].Length > 0 ? New() : null,
                Write = (stream, bytes) => said.Append(stream == 1 ? "" : "2:").Append(Encoding.UTF8.GetString(bytes)),
            };
            if (p[1].Length > 0)
            {
                string start = Path.Combine(from, p[1]);
                foreach (string one in Directory.GetFiles(start, "*", SearchOption.AllDirectories))
                    services.WriteFile(one.Substring(start.Length + 1).Replace('\\', '/'), File.ReadAllBytes(one));
            }
            string got;
            try
            {
                int code = Services.Run(
                    services.Start(new Module(File.ReadAllBytes(Path.Combine(from, p[0]))), plugin)
                );
                string want = p[3].Length == 0 ? "" : Texts(p[3])[0];
                got =
                    code != int.Parse(p[2]) ? "ends with " + code + ": " + said
                    : want.Length > 0 && said.ToString() != want ? "says " + said
                    : null;
            }
            catch (WasmTrap e)
            {
                got = e.Kind + " " + e.Message + ": " + said;
            }
            services.Close();
            string name = p[0].Substring(6).Replace("/testsuite/wasm32-wasip1", "").Replace(".wasm", "");
            if (known.Remove(name))
                Check(got != null, name + " passes, but the list says it fails");
            else
                Check(got == null, name + " " + got);
        }
        foreach (var one in known)
            Check(false, "no such test: " + one.Key);
    }

    // ---- the functions without the plugin: a module that gives out what it imports

    sealed class App
    {
        public readonly Services Services;
        public readonly Instance Instance;
        readonly string[] names =
        {
            "text iiii i",
            "time i l",
            "random ii ",
            "sleep l ",
            "exit i ",
            "kind i i",
            "open iiii i",
            "close ii i",
            "note il l",
            "move iiiil i",
            "seek ili l",
            "size il l",
            "change iiiiiii i",
            "entry iiii i",
            "info iiii i",
            "times iiill i",
        };

        public App(Services services, Limits limits = null)
        {
            Services = services;
            var b = new Build();
            // Called from the module, because the memory is that of the caller.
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
                b.Type(p[1], p[2])
                    .Add(2, "app", p[0], 0, i)
                    .Function(i, null, code.ToArray())
                    .Export(p[0], 0, names.Length + i);
            }
            b.Add(5, 0, 2).Export("memory", 2, 0);
            Instance = new Instance(new Module(b.Bytes()), services.AddTo(new Imports()), new Store(limits));
        }

        public long this[string name, params long[] values]
        {
            get { return Instance.Call(name, values); }
        }

        public int Text(int at, string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s);
            Instance.Memory.Write(at, b);
            return b.Length;
        }

        public long Open(string path, int how, int from = 3)
        {
            return this["open", from, 0, Text(0, path), how];
        }

        public long Change(int what, string path, string to = "")
        {
            return this["change", what, 3, 0, Text(0, path), 3, 5000, Text(5000, to)];
        }

        public long Write(long file, string s, long offset = -1)
        {
            return this["move", file, 10000, Text(10000, s), 1, offset];
        }

        public string Read(long file, int length, long offset = -1)
        {
            long n = this["move", file, 20000, length, 0, offset];
            return n < 0 ? n.ToString() : Encoding.UTF8.GetString(Instance.Memory.Read(20000, (int)n).ToArray());
        }

        public long Info(string path)
        {
            return this["info", 3, 0, Text(0, path), 30000];
        }
    }

    const int Create = 1,
        IsFolder = 2,
        Only = 4,
        Empty = 8,
        Reads = 16,
        Writes = 32;

    // What is on the disk are numbers and the index, whatever a program calls its files. So nothing outside the folder can be named.
    static string Disk(string folder)
    {
        var r = new List<string>();
        foreach (string one in Directory.GetFileSystemEntries(folder))
        {
            string name = Path.GetFileName(one);
            // The room for the next index is always there.
            if (name == "index.room")
                continue;
            r.Add(name.StartsWith("index.", StringComparison.Ordinal) ? "index" : name);
        }
        r.Sort(StringComparer.Ordinal);
        return string.Join(" ", r);
    }

    static void Paths()
    {
        string outer = New(),
            inner = Path.Combine(outer, "in");
        Directory.CreateDirectory(inner);
        File.WriteAllText(Path.Combine(outer, "secret"), "secret");
        var services = new Services { Folder = inner };
        services.WriteFile("a/f", Encoding.UTF8.GetBytes("inside"));
        services.WriteFile("a/b/x", new byte[3]);
        var app = new App(services);
        foreach (
            string path in new[]
            {
                "../secret",
                "a/../../secret",
                "a/b/../../../secret",
                "..",
                "../in/a/f",
                "/a/f",
                "/",
                "//a",
                outer + "/secret",
                "a/../..",
                "a/./../../secret",
            }
        )
        {
            foreach (int how in new[] { 0, Reads, Create | Writes, IsFolder })
                Same(app.Open(path, how), -76, "open " + path + " with " + how);
            for (int what = 0; what < 4; what++)
                Same(app.Change(what, path, "new"), -76, "change " + what + " " + path);
            Same(app.Change(3, "a/f", path), -76, "move to " + path);
            Same(app.Info(path), -76, "info of " + path);
            Same(app["times", 3, 0, app.Text(0, path), 0, 0], -76, "times of " + path);
            Check(services.ReadFile(path) == null, "the game reads " + path);
            Check(EndOf(() => services.WriteFile(path, new byte[1])) == "ArgumentException", "the game writes " + path);
        }
        Same(app.Open("x/../../secret", 0), -44, "through nothing and up");
        // Names that some system reads as more than a name, or as the name of another file.
        string[] odd =
        {
            "a\\f",
            "..\\secret",
            "C:",
            "NUL",
            "con.txt",
            "a:stream",
            "index.0",
            "1",
            "...",
            "a.",
            "a ",
            " ",
            "\n",
            "A",
            "é",
            "e\u0301",
            "~",
            "*",
            new string('x', 255),
        };
        foreach (string path in odd)
        {
            long f = app.Open(path, Create | Only | Writes);
            Check(
                f > 3 && app.Write(f, path.Substring(0, 1)) > 0 && app["close", f, -1] == 0,
                "make '" + path + "': " + f
            );
        }
        foreach (string path in odd)
            Check(
                Encoding.UTF8.GetString(services.ReadFile(path)) == path.Substring(0, 1),
                "'" + path + "' has its own content"
            );
        Check(
            Disk(outer) == "in secret"
                && Disk(inner).Replace("index ", "").Replace(" index", "").Split(' ').Length == 2 + odd.Length
                && Array.TrueForAll(Directory.GetFiles(inner), x =>
                    Path.GetFileName(x) == "index.0"
                    || Path.GetFileName(x) == "index.1"
                    || Path.GetFileName(x) == "index.room"
                    || int.TryParse(Path.GetFileName(x), out _)
                ),
            "the disk has numbers: " + Disk(inner)
        );
        Same(app.Open(new string('x', 256), Create), -37, "a long name");
        Same(app.Open("a\0b", Create), -28, "a name with a 0");
        Same(app.Open("", Create), -44, "no name");
        // A name that is no UTF-8, one that is too long, one that lies outside the memory.
        app.Instance.Memory.Write(0, new byte[] { 0x61, 0xC0, 0x80 });
        Same(app["open", 3, 0, 3, Create], -25, "bad UTF-8");
        Same(app["open", 3, 0, 5000, Create], -37, "a long path");
        Check(
            End(() => app["open", 3, 131071, 2, 0].ToString()).StartsWith("Trap", StringComparison.Ordinal),
            "a name outside the memory"
        );
        foreach (long from in new long[] { -1, 4, 99, int.MaxValue, int.MinValue })
            Same(app["open", from, 0, app.Text(0, "a/f"), 0], -8, "open from " + from);
        Same(app["open", 1, 0, app.Text(0, "a/f"), 0], -54, "open from a stream");

        // From a folder that is open the same rules hold.
        long b = app.Open("a/b", IsFolder);
        foreach (string path in new[] { "..", "../f", "../b", "../../../secret", "../..", "x/../.." })
            Check(app.Open(path, 0, (int)b) < 0, "out of a folder that is open: " + path);
        Check(
            app.Read(app.Open("b/../f", Reads, (int)app.Open("a", IsFolder)), 99) == "inside",
            "up and down within it"
        );
        Same(app.Open("x", 0, (int)app.Open("a/f", Reads)), -54, "from a file");
        Same(app.Open("a/f/x", Create), -54, "through a file");
        Same(app.Open("none/x", Create), -44, "through nothing");
        services.Close();
    }

    static string EndOf(Action run)
    {
        try
        {
            run();
            return "";
        }
        catch (Exception e) when (!(e is OutOfMemoryException))
        {
            return e.GetType().Name;
        }
    }

    static void Files()
    {
        string root = New();
        var app = new App(new Services { Folder = root });
        long f = app.Open("a", Create | Reads | Writes);
        Same(f, 4, "the first number");
        Same(app.Write(f, "hello"), 5, "write");
        Same(app["seek", f, 0, 1], 5, "where it is");
        Same(app["seek", f, -2, 2], 3, "from the end");
        Check(
            app.Read(f, 9) == "lo" && app.Read(f, 9) == "" && app.Read(f, 3, 1) == "ell" && app["seek", f, 0, 1] == 5,
            "read, at the end, at an offset"
        );
        Same(app.Write(f, "J", 0), 1, "write at an offset");
        Same(app.Write(f, "!", -2), 1, "write at the end");
        Check(Encoding.UTF8.GetString(app.Services.ReadFile("a")) == "Jello!", "what the file has");
        foreach (long at in new[] { -3, long.MinValue, long.MaxValue, (1L << 60) + 1 })
        {
            Same(app.Write(f, "x", at), -28, "write at " + at);
            Check(app.Read(f, 1, at) == "-28", "read at " + at);
        }
        Same(app["seek", f, -1, 0], -28, "before the start");
        Same(app["seek", f, 0, 3], -28, "from nowhere");
        Same(app["seek", f, long.MaxValue, 1], -28, "too far");
        Same(app["seek", f, 1L << 60, 0], 1L << 60, "far");
        Same(app["seek", f, 1L << 60, 1], -28, "farther");
        Same(app.Write(f, "x"), -51, "write far away");
        Same(app["seek", f, 0, 0], 0, "and back");
        Same(app["size", f, 3], 3, "shorter");
        Same(app["size", f, -1], 3, "the size");
        Same(app["size", f, long.MaxValue], -51, "far too long");
        Same(app["size", f, 65 << 20], -51, "too long");
        Same(app["note", f, 7], 0, "the first note");
        Same(app["note", f, -1], 7, "the note");
        Same(app["note", f, -1], 7, "the note is still there");
        long r = app.Open("a", Reads);
        Same(app.Write(r, "x"), -8, "write into a file for reading");
        Same(app["size", r, 0], -28, "its size");
        Same(app["kind", r], 4 + Reads, "its kind");
        Same(app["kind", f], 4 + Reads + Writes, "the other kind");
        long w = app.Open("w", Create | Writes);
        Check(app.Read(w, 1) == "-8", "read from a file for writing");
        Same(app.Open("a", Create | Only), -20, "make one that is there");
        Same(app.Open("none", Reads), -44, "one that is not there");
        Same(app.Open("a", IsFolder), -54, "a file as a folder");
        Same(app.Open("a/", 0), -54, "a/");
        Same(app.Change(1, "d"), 0, "a folder");
        Same(app.Change(1, "d"), -20, "again");
        Same(app.Open("d", Writes), -31, "write into a folder");
        Same(app.Change(0, "d"), -31, "remove it as a file");
        Same(app.Change(2, "a"), -54, "remove a file as a folder");
        long d = app.Open("d", IsFolder);
        Same(app["kind", d], 3, "the kind of a folder");
        Same(app.Write(d, "x"), -31, "write into an open folder");
        Same(app["seek", d, 0, 0], -8, "move in a folder");
        Same(app["size", d, -1], -8, "the size of a folder");
        app["close", app.Open("d/x", Create | Writes), -1].ToString();
        Same(app.Change(2, "d"), -55, "remove a folder that is not empty");
        Same(app.Change(3, "d", "d/e"), -28, "a folder into itself");
        Same(app.Change(3, "a", "d"), -31, "a file over a folder");
        Same(app.Change(3, "d", "a"), -54, "a folder over a file");
        Same(app.Change(1, "empty"), 0, "one more folder");
        Same(app.Change(3, "empty", "d"), -55, "over a folder that is not empty");
        Same(app.Change(3, "d", "empty"), 0, "over an empty folder");
        Check(app.Services.ReadFile("empty/x") != null, "it came with what is in it");
        Check(app["open", d, 0, app.Text(0, "x"), Reads] > 0, "a folder that is open moves along");
        Same(app.Change(1, "z"), 0, "a folder");
        long z = app.Open("z", IsFolder);
        Same(app.Change(2, "z"), 0, "removed while it is open");
        Same(app.Open("n", Create, (int)z), -44, "a file in a folder that is gone");
        Same(app["info", z, 0, -1, 30000], 0, "it still says what it is");
        foreach (string path in new[] { ".", "empty/.." })
            for (int what = 0; what < 4; what++)
                Check(app.Change(what, path, "z") < 0, "change " + what + " the root");
        Same(app.Change(3, "a", "a"), 0, "onto itself");
        Same(app.Change(3, "a", "w"), 0, "over another file");
        Check(
            Encoding.UTF8.GetString(app.Services.ReadFile("w")) == "Jel" && app.Services.ReadFile("a") == null,
            "the new content"
        );
        Same(app.Change(4, "w"), -28, "no such change");

        // Names in a folder: . and .., then each once, also when the program removes some meanwhile.
        Same(app["entry", 3, 0, 40000, 100], 25, "the first name");
        Same(app.Instance.Memory[40020], 3, "its kind");
        Same(app.Instance.Memory[40024], '.', "its letter");
        string Names(Action between)
        {
            var seen = new List<string>();
            for (int i = 0; app["entry", 3, i, 40000, 200] is long n && n > 0; i++)
            {
                seen.Add(Encoding.UTF8.GetString(app.Instance.Memory.Read(40024, (int)n - 24).ToArray()));
                between();
            }
            seen.Sort(StringComparer.Ordinal);
            return string.Join(" ", seen);
        }
        Check(Names(() => { }) == ". .. empty w", "the names: " + Names(() => { }));
        app["close", app.Open("t1", Create), -1].ToString();
        app["close", app.Open("t2", Create), -1].ToString();
        Check(
            Names(() =>
            {
                app.Change(0, "t1");
                app.Change(0, "t2");
            }) == ". .. empty t1 t2 w",
            "while they are removed"
        );
        Same(app["entry", 3, 2, 40000, 20], app["entry", 3, 2, 40000, 100], "a part of a name");
        Same(app["entry", 3, 9, 40000, 100], -1, "behind the last");
        Same(app["entry", 3, -1, 40000, 100], -1, "before the first");
        Same(app["entry", f, 0, 0, 9], -54, "in a file");

        // Times.
        Same(app["times", 3, 0, app.Text(0, "w"), 1000000000, 2000000100], 0, "times");
        Same(app["times", 3, 0, app.Text(0, "w"), -1, -1], 0, "none");
        Same(app.Info("w"), 0, "info");
        Check(
            BitConverter.ToInt64(app.Instance.Memory.Read(30040, 8)) == 1000000000
                && BitConverter.ToInt64(app.Instance.Memory.Read(30048, 8)) == 2000000100,
            "the times"
        );

        // Numbers of files: closed ones are free again, one takes the place of another.
        Same(app["close", f, -1], 0, "close");
        Same(app["close", f, -1], -8, "close again");
        Same(app.Write(f, "x"), -8, "write into a closed one");
        Same(app["close", w, r], 0, "the number of another");
        Same(app.Write(r, "new"), 3, "which is now for writing");
        Same(app["close", w, -1], -8, "the old number");
        Same(app["close", r, r], 0, "the same number");
        Same(app["kind", r], 4 + Writes, "it stays open");
        foreach (long i in new long[] { -1, 1000, int.MinValue })
        {
            Same(app["close", i, -1], -8, "close " + i);
            Same(app["kind", i], -8, "kind " + i);
            Same(app["close", r, i == -1 ? 1000 : i], -8, "as " + i);
        }
        Same(app["close", 3, -1], 0, "close the root");
        Same(app.Open("w", Reads), -8, "without a root");
        app.Services.Close();
        Check(app["kind", 3] == 3, "after Close all is as at the start");
        app.Services.Close();

        var reader = new App(new Services { Folder = root, IsReadOnly = true });
        Check(reader.Read(reader.Open("empty/x", Reads), 9) == "", "read only: reading");
        foreach (int how in new[] { Writes, Create, Empty })
            Same(reader.Open(how == Create ? "new" : "w", how), -69, "read only: open with " + how);
        for (int what = 0; what < 4; what++)
            Same(reader.Change(what, "w", "v"), -69, "read only: change " + what);
        Same(reader["times", 3, 0, reader.Text(0, "w"), 0, 0], -69, "read only: times");
        Check(reader.Services.ReadFile("new") == null, "read only: nothing new");
        reader.Services.Close();
        var none = new App(new Services());
        Same(none["kind", 3], -8, "without a folder");
        Same(none.Open("x", Create), -8, "open without a folder");
#if !UNITY_5_3_OR_NEWER
        var heard = new StringWriter();
        TextWriter errors = Console.Error;
        Console.SetError(heard);
        none.Write(1, "a");
        none.Write(2, "b");
        Console.SetError(errors);
        Check(
            heard.ToString().Split("nobody listens").Length == 2,
            "a program that nobody listens to says so once: " + heard
        );
#endif
        var gone = new App(new Services { Folder = Path.Combine(root, "gone") });
        Check(gone.Open("x", Create | Writes) < 0, "a folder that is not there");
    }

    // The game can end between any two steps on the disk. After each start there is the old or the new state, and nothing is left over.
    static void Ends()
    {
        string root = New(),
            copy = null;
        byte[] Text(string x)
        {
            return Encoding.UTF8.GetBytes(x);
        }
        void Keep()
        {
            copy = New();
            foreach (string one in Directory.GetFiles(root))
                File.Copy(one, Path.Combine(copy, Path.GetFileName(one)));
        }
        string Has(string at)
        {
            var x = new Services { Folder = at };
            string r = "";
            foreach (string n in x.FileNames())
                r += n + "=" + Encoding.UTF8.GetString(x.ReadFile(n)) + " ";
            x.Close();
            return r;
        }
        var app = new App(new Services { Folder = root });
        app.Services.WriteFile("save", Text("old"));
        app.Services.WriteFile("d/e/f", Text("deep"));
        // A file that the program removed while it is open, and the end of the game.
        long f = app.Open("save", Reads),
            g = app.Open("new", Create | Writes);
        app.Write(g, "content");
        Same(app.Change(3, "new", "save"), 0, "over a file that is open");
        Check(app.Read(f, 9) == "old", "the old one can still be read");
        Keep();
        int before = Directory.GetFiles(copy).Length;
        Check(
            Has(copy) == "d/e/f=deep save=content " && Directory.GetFiles(copy).Length == before - 1,
            "the end of the game: " + Has(copy) + Disk(copy)
        );
        Same(app["times", 3, 0, app.Text(0, "d/e/f"), 5, 6], 0, "times");
        app.Services.Close();
        Same(app.Info("d/e/f"), 0, "info after a new start");
        Check(
            app.Instance.Memory.ReadInt(30040) == 5 && app.Instance.Memory.ReadInt(30048) == 6,
            "times after a new start"
        );
        app.Services.Close();
        Check(
            Has(root) == "d/e/f=deep save=content " && Disk(root) == "4 5 index",
            "closed: " + Has(root) + Disk(root)
        );
        // Both places of the index: the newer one that is whole counts.
        string[] places = { Path.Combine(root, "index.0"), Path.Combine(root, "index.1") };
        int at = File.Exists(places[0]) ? 0 : 1;
        byte[] old = File.ReadAllBytes(places[at]);
        var next = new Services { Folder = root };
        next.WriteFile("d/more", Text("m"));
        next.Close();
        byte[] newer = File.ReadAllBytes(places[1 - at]);
        Check(!File.Exists(places[at]), "the older index is gone");
        string both = "d/e/f=deep d/more=m save=content ",
            one_ = "d/e/f=deep save=content ";
        byte[] half = new byte[newer.Length / 2],
            bit = (byte[])newer.Clone();
        Array.Copy(newer, half, half.Length);
        bit[8] ^= 1;
        foreach (
            var (x, y, want) in new[]
            {
                (old, newer, both),
                (old, half, one_),
                (old, bit, one_),
                (old, null, one_),
                (null, newer, both),
                (half, half, ""),
                (new byte[0], newer, both),
            }
        )
            for (int swap = 0; swap < 2; swap++)
            {
                string here = New();
                foreach (string file in Directory.GetFiles(root))
                    if (!file.Contains("index"))
                        File.Copy(file, Path.Combine(here, Path.GetFileName(file)));
                if (x != null)
                    File.WriteAllBytes(Path.Combine(here, "index." + swap), x);
                if (y != null)
                    File.WriteAllBytes(Path.Combine(here, "index." + (1 - swap)), y);
                Check(
                    Has(here) == want,
                    "an index of "
                        + (x == null ? -1 : x.Length)
                        + " and "
                        + (y == null ? -1 : y.Length)
                        + ": "
                        + Has(here)
                );
                var again = new Services { Folder = here };
                again.WriteFile("z", Text("z"));
                again.Close();
                Check(Has(here) == want + "z=z ", "and it goes on: " + Has(here));
            }
        // A file whose content is not there any more is empty.
        File.Delete(Path.Combine(root, "4"));
        Check(Has(root) == "d/e/f= d/more=m save=content ", "a file is missing: " + Has(root));
        Check(
            EndOf(() => next.WriteFile("save/x", old)) == "ArgumentException"
                && EndOf(() => next.WriteFile("d", old)) == "ArgumentException"
                && next.ReadFile("d") == null
                && next.ReadFile("none") == null,
            "a file as a folder, and the other way round"
        );
        next.Close();
    }

    // What does not work did not happen: what a program or the game hears is so, now and after the next start.
    static void Fails(Module plugin)
    {
        byte[] Text(string x)
        {
            return Encoding.UTF8.GetBytes(x);
        }
        string Has(Services x)
        {
            string r = "";
            foreach (string n in x.FileNames())
                r += n + "=" + Encoding.UTF8.GetString(x.ReadFile(n)) + " ";
            return r;
        }
        var tries = new (string Name, Func<App, long> Do, string Then)[]
        {
            ("make a file", a => a.Open("new", Create | Writes), "d/x=in new= other=2 save=1 "),
            ("make a folder", a => a.Change(1, "sub"), "d/x=in other=2 save=1 "),
            ("remove", a => a.Change(0, "save"), "d/x=in other=2 "),
            ("another name", a => a.Change(3, "save", "d/y"), "d/x=in d/y=1 other=2 "),
            ("over another", a => a.Change(3, "other", "save"), "d/x=in save=2 "),
            ("a folder's name", a => a.Change(3, "d", "e"), "e/x=in other=2 save=1 "),
            ("times", a => a["times", 3, 0, a.Text(0, "save"), 77, 78], "d/x=in other=2 save=1 "),
            (
                "a new file of the game",
                a => EndOf(() => a.Services.WriteFile("new", Text("3"))) == "" ? 0 : -1,
                "d/x=in new=3 other=2 save=1 "
            ),
            (
                "a file of the game over another",
                a => EndOf(() => a.Services.WriteFile("save", Text("3"))) == "" ? 0 : -1,
                "d/x=in other=2 save=3 "
            ),
            (
                "a file of the game in new folders",
                a => EndOf(() => a.Services.WriteFile("f/g/h", Text("3"))) == "" ? 0 : -1,
                "d/x=in f/g/h=3 other=2 save=1 "
            ),
        };
        const string was = "d/x=in other=2 save=1 ";
        foreach (var x in tries)
        // Fuel: the steps for a write to the disk are not there, so it does not begin.
        foreach (string why in new[] { "no room for the index", "no room for a file", "no fuel" })
        {
            bool ofGame = x.Name.Contains("game"),
                file = x.Name == "make a file" || ofGame;
            if (why == "no fuel" && ofGame || why == "no room for a file" && !file)
                continue;
            string root = New(),
                what = x.Name + ", " + why;
            var limits = new Limits();
            var app = new App(new Services { Folder = root }, limits);
            app.Services.WriteFile("save", Text("1"));
            app.Services.WriteFile("other", Text("2"));
            app.Services.WriteFile("d/x", Text("in"));
            app.Info("save");
            long read = app.Instance.Memory.ReadInt(30040);
            // A folder in the place of the file that would be written. The numbers of the files so far are 1 to 4.
            string free = Path.Combine(
                root,
                why == "no room for a file"
                    ? x.Name.Contains("folders")
                        ? "7"
                        : "5"
                    : File.Exists(Path.Combine(root, "index.0"))
                        ? "index.1"
                        : "index.0"
            );
            // The files of the program have numbers for names.
            int Numbers() => Array.FindAll(Directory.GetFiles(root), f => char.IsDigit(Path.GetFileName(f)[0])).Length;
            int before = Numbers();
            if (why == "no fuel")
                limits.Fuel = 100000;
            else
                Directory.CreateDirectory(free);
            string end = End(() =>
            {
                if (x.Do(app) >= 0)
                    throw new WasmTrap(TrapKind.Exit, "worked");
            });
            Check(
                end.StartsWith(why == "no fuel" ? "Limit" : "", StringComparison.Ordinal)
                    && !end.StartsWith("Exit", StringComparison.Ordinal),
                what + " is no success: " + end
            );
            limits.Fuel = 100000000;
            if (why != "no fuel")
                Directory.Delete(free);
            Same(Numbers(), before, what + ", no file is left of it");
            Check(Has(app.Services) == was, what + ", now: " + Has(app.Services));
            app.Info("save");
            Same(app.Instance.Memory.ReadInt(30040), read, what + ", the time");
            // The next index has only what happened.
            app.Services.WriteFile("later", Text("4"));
            app.Services.Close();
            Check(
                Has(app.Services).Replace("later=4 ", "") == was,
                what + ", after the next start: " + Has(app.Services)
            );
            Same(app.Change(0, "later"), 0, "remove one");
            Check(
                x.Do(app) >= 0 && Has(app.Services) == x.Then,
                what + ", when there is room again: " + Has(app.Services)
            );
            app.Services.Close();
            int files = app.Services.FileNames().Length;
            Same(Directory.GetFiles(root).Length, files + 2, what + ", files on the disk");
            app.Services.Close();
        }

        // The number of a new file may belong to one that no index names.
        string left = New();
        File.WriteAllText(Path.Combine(left, "1"), "of another");
        File.WriteAllText(Path.Combine(left, "2"), "of another");
        var first = new App(new Services { Folder = left });
        Check(
            first.Read(first.Open("a", Create | Reads), 99) == ""
                && first.Read(first.Open("b", Create | Reads), 99) == "",
            "a new file is empty"
        );
        first.Services.Close();
        File.WriteAllText(Path.Combine(left, "3"), "of another");
        first.Services.FileNames();
        Check(Disk(left) == "1 2 index", "one that the index does not name goes: " + Disk(left));
        first.Services.Close();
        // Also when files with higher numbers went before, in one run of the game: the next one gets the first number after those that are there.
        foreach (string file in new[] { "c", "d", "e" })
            first.Services.WriteFile(file, new byte[1]);
        foreach (string file in new[] { "c", "d", "e" })
            Same(first.Change(0, file), 0, "remove " + file);
        first.Services.WriteFile("f", new byte[1]);
        Check(Disk(left) == "1 2 3 index", "the next number: " + Disk(left));
        first.Services.Close();

        // Bytes that found no place do not come later. small.sh sets a limit of 1 GB for a file; without one the system takes everything here.
        const long over = 1L << 31;
        bool limited = false;
        string probe = Path.Combine(New(), "probe");
        try
        {
            using (var s = new FileStream(probe, FileMode.Create, FileAccess.Write, FileShare.None, 1))
            {
                s.Position = over;
                s.WriteByte(1);
            }
        }
        catch (Exception e) when (e is IOException || e is ArgumentException)
        {
            limited = true;
        }
        File.Delete(probe);
        var far = new App(new Services { Folder = New(), MostBytes = long.MaxValue });
        long f = far.Open("a", Create | Reads | Writes);
        if (limited)
        {
            Same(far.Write(f, "lost", over), -29, "a write that finds no room");
            Same(far["size", f, over], -29, "a size that finds no room");
            Same(far.Write(f, "kept", 0), 4, "the next one");
            Check(far.Read(f, 99, 0) == "kept" && far["size", f, -1] == 4, "and only that is there");
            Same(far.Write(f, "half", (1L << 30) - 2), 2 - 31, "a write that half fits");
            Same(far["size", f, -1], 1L << 30, "the size is what is there");
        }
        else
            Console.WriteLine("NOT TRIED: a write that finds no room, for this process may write files of any size");
        far.Services.Close();

        // What a program from outside may lack ends in a trap.
        foreach (
            var (program, what) in new[]
            {
                (new Build().Type().Function(0, null).Export("_start", 0, 0), "a program without a memory"),
                (
                    new Build().Type("i").Function(0, null).Export("_start", 0, 0).Add(5, 0, 1).Export("memory", 2, 0),
                    "_start with arguments"
                ),
                (new Build().Add(5, 0, 1).Export("memory", 2, 0), "no _start"),
                (
                    new Build().Type().Function(0, null).Export("_start", 0, 0).Export("memory", 0, 0),
                    "a function as the memory"
                ),
            }
        )
            Check(
                End(() => Services.Run(new Services().Start(new Module(program.Bytes()), plugin)))
                    .StartsWith("Unlinkable", StringComparison.Ordinal),
                what
            );

        // Another program has the index at the start.
        string held = New();
        var game = new Services { Folder = held };
        game.WriteFile("save", Text("1"));
        game.Close();
        var late = new App(game);
        using (
            new FileStream(
                Path.Combine(held, File.Exists(Path.Combine(held, "index.0")) ? "index.0" : "index.1"),
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.None
            )
        )
        {
            Check(late.Open("save", Reads) < 0 && late["kind", 3] < 0, "an index that nobody can read");
            Check(EndOf(() => game.FileNames()) != "", "the game hears of it");
        }
        Check(Has(game) == "save=1 " && late.Open("save", Reads) > 0, "and it is read when it is free");
        game.Close();

        // Without a folder.
        var none = new Services();
        Check(
            none.FileNames().Length == 0
                && none.ReadFile("a") == null
                && EndOf(() => none.WriteFile("a", new byte[1])) == "InvalidOperationException",
            "the game without a folder"
        );
        none.Close();

        // Close closes all, also when the disk takes no index any more.
        string end_ = New();
        var last = new App(new Services { Folder = end_ });
        last.Write(last.Open("a", Create | Writes), "x");
        last.Write(last.Open("b", Create | Writes), "y");
        string place = Path.Combine(end_, File.Exists(Path.Combine(end_, "index.0")) ? "index.1" : "index.0");
        Directory.CreateDirectory(place);
        Check(EndOf(() => last.Services.Close()) == "IOException", "Close says it");
        Check(
            EndOf(() =>
            {
                new FileStream(Path.Combine(end_, "1"), FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();
                new FileStream(Path.Combine(end_, "2"), FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();
            }) == "",
            "and all are closed"
        );
        Directory.Delete(place);
        Check(Has(last.Services) == "a=x b=y ", "nothing is lost: " + Has(last.Services));
        last.Services.Close();
    }

    // An index that somebody changed and whose sum is right counts as damaged: no names, and no exception.
    static void Damaged()
    {
        string root = New();
        var services = new Services { Folder = root };
        services.WriteFile("d/e/f", new byte[1]);
        services.WriteFile("s", new byte[2]);
        services.Close();
        string path = Path.Combine(root, File.Exists(Path.Combine(root, "index.0")) ? "index.0" : "index.1");
        byte[] good = File.ReadAllBytes(path);
        // Behind the sign and the length come the count and then d, e, f and s with names of one letter, so each takes 33 bytes: number at 0, parent at 4, what at 24, length at 28.
        int At(int i, int field)
        {
            return 8 + 4 + i * 33 + field;
        }
        foreach (
            var (at, value, what) in new[]
            {
                (8, -1, "a count below 0"),
                (8, 5, "one name too many"),
                (8, 3, "one name too few"),
                (8, int.MaxValue, "a huge count"),
                (At(1, 28), -1, "a length below 0"),
                (At(3, 28), 2, "a name over the end"),
                (At(0, 28), int.MaxValue, "a huge length"),
                (At(2, 4), 4, "a parent that is not there"),
                (At(2, 4), int.MaxValue, "a huge parent"),
                (At(2, 4), 3, "a file as a parent"),
                (At(0, 4), 1, "folders in each other"),
                (At(1, 4), 1, "a folder in itself"),
                (At(0, 24), 3, "a parent that is gone"),
                (At(3, 0), int.MaxValue, "the last number"),
                (At(3, 0), -5, "a number below 1"),
            }
        )
        {
            byte[] b = (byte[])good.Clone();
            BitConverter.GetBytes(value).CopyTo(b, at);
            BitConverter.GetBytes(int.MaxValue).CopyTo(b, b.Length - 12);
            string here = New();
            BitConverter.GetBytes(Sum(b, b.Length - 4)).CopyTo(b, b.Length - 4);
            File.WriteAllBytes(Path.Combine(here, Path.GetFileName(path)), b);
            var x = new Services { Folder = here };
            string end = EndOf(() =>
            {
                if (x.FileNames().Length != 0)
                    throw new InvalidDataException();
                x.WriteFile("new", new byte[3]);
                x.Close();
                if (x.FileNames().Length != 1 || x.ReadFile("new").Length != 3)
                    throw new InvalidDataException();
                x.Close();
            });
            Check(end == "", "an index with " + what + ": " + end);
            // The other index is good and older. Then it counts, whatever the version of the wrong one says, and the next one goes over the wrong one.
            here = New();
            File.WriteAllBytes(Path.Combine(here, "index.0"), b);
            File.WriteAllBytes(Path.Combine(here, "index.1"), good);
            x = new Services { Folder = here };
            string names = string.Join(" ", x.FileNames());
            x.WriteFile("new", new byte[3]);
            x.Close();
            Check(
                names == "d/e/f s" && string.Join(" ", x.FileNames()) == "d/e/f new s",
                "a good index beside one with " + what + ": " + names + ", " + string.Join(" ", x.FileNames())
            );
            x.Close();
        }
    }

    // As in KeptFile.
    static int Sum(byte[] b, int length)
    {
        int sum = length;
        unchecked
        {
            for (int i = 0; i < length; i++)
                sum = (sum ^ b[i]) * 0x01000193;
        }
        return sum;
    }

    // The battery dies in the middle of an index, and the disk has its first blocks. The module chose the bytes of the index so that they end like a whole one there: a version that wins, the mark of an index and the right sum, in the times of a file.
    static void Torn()
    {
        string root = New();
        var app = new App(new Services { Folder = root });
        // An entry has 32 bytes and its name. With a first name of 32 letters and others of 4, the times of number 112 are the 16 bytes before the end of the first block.
        const int count = 300,
            which = 112,
            block = 4096;
        Func<int, string> name = i => (i == 0 ? new string('n', 28) : "") + "f" + (100 + i);
        for (int i = 0; i < count; i++)
            app.Services.WriteFile(name(i), new byte[1]);
        string path = File.Exists(Path.Combine(root, "index.0")) ? "index.0" : "index.1";
        byte[] good = File.ReadAllBytes(Path.Combine(root, path));
        // The first 4 bytes are free, until the sum is a time that the module may give.
        byte[] torn = new byte[block];
        long read = 0,
            written = -1;
        Array.Copy(good, torn, block);
        for (uint free = 1; written < 0; free++)
        {
            read = (long)0x40000000 << 32 | free;
            BitConverter.GetBytes(read).CopyTo(torn, block - 16);
            BitConverter.GetBytes(1).CopyTo(torn, block - 8);
            written = (long)Sum(torn, block - 4) << 32 | 1;
        }
        Same(app["times", 3, 0, app.Text(0, name(which)), read, written], 0, "the times that a module chose");
        app.Services.Close();
        path = File.Exists(Path.Combine(root, "index.0")) ? "index.0" : "index.1";
        byte[] shaped = File.ReadAllBytes(Path.Combine(root, path));
        Array.Copy(shaped, torn, block);
        Check(
            BitConverter.ToInt32(torn, block - 12) == 0x40000000
                && BitConverter.ToInt32(torn, block - 4) == Sum(torn, block - 4),
            "the first block ends like a whole file"
        );
        foreach (int length in new[] { block, block * 2, block - 1, block + 1, shaped.Length - 1, shaped.Length })
            for (int place = 0; place < 2; place++)
            {
                string here = New();
                File.WriteAllBytes(Path.Combine(here, "index." + place), good);
                byte[] part = new byte[length];
                Array.Copy(shaped, part, length);
                File.WriteAllBytes(Path.Combine(here, "index." + (1 - place)), part);
                var again = new Services { Folder = here };
                int names = again.FileNames().Length;
                again.WriteFile("new", new byte[1]);
                again.Close();
                Check(
                    names == count && again.FileNames().Length == count + 1,
                    "an index that ends after " + length + " bytes: " + names + " names of " + count
                );
                again.Close();
            }
        // The same bytes in a file of the form before, which had no length at its start.
        string old = New();
        byte[] before = new byte[good.Length - 8];
        Array.Copy(good, 8, before, 0, before.Length);
        BitConverter.GetBytes(Sum(before, before.Length - 4)).CopyTo(before, before.Length - 4);
        File.WriteAllBytes(Path.Combine(old, "index.0"), before);
        var x = new Services { Folder = old };
        Same(x.FileNames().Length, count, "an index of the form before");
        x.Close();
        // The disk has all of the file but nothing in it: that has the right sum of the form before only by chance, and is no index.
        before = new byte[good.Length];
        BitConverter.GetBytes(int.MaxValue).CopyTo(before, before.Length - 12);
        BitConverter.GetBytes(1).CopyTo(before, before.Length - 8);
        BitConverter.GetBytes(Sum(before, before.Length - 4)).CopyTo(before, before.Length - 4);
        File.WriteAllBytes(Path.Combine(old, "index.0"), good);
        File.WriteAllBytes(Path.Combine(old, "index.1"), before);
        Same(x.FileNames().Length, count, "an index of zeros beside a good one");
        x.Close();
    }

    // What takes time costs steps. A write to the disk takes some milliseconds, and a step some nanoseconds.
    static void Costs()
    {
        var limits = new Limits();
        var app = new App(new Services { Folder = New() }, limits);
        // The fewest steps with which it gets through, to a few hundred.
        long Cost(Func<long> run)
        {
            long lo = 0,
                hi = 1 << 30;
            while (hi - lo > 300)
            {
                limits.Fuel = (lo + hi) / 2;
                if (
                    End(() =>
                        {
                            if (run() < 0)
                                throw new WasmTrap(TrapKind.Exit, "failed");
                        })
                        .StartsWith("Limit", StringComparison.Ordinal)
                )
                    lo = (lo + hi) / 2;
                else
                    hi = (lo + hi) / 2;
            }
            limits.Fuel = 1 << 30;
            return hi;
        }
        void Costs_(string what, long least, long most, Func<long> run)
        {
            long got = Cost(run);
            Check(got >= least && got <= most, what + " costs " + got + " steps");
        }
        int n = 0;
        Costs_("a folder", 200000, 230000, () => app.Change(1, "folder" + n++));
        Costs_("times", 200000, 230000, () => app["times", 3, 0, app.Text(0, "folder1"), 1, 1]);
        Costs_("a file", 200000, 230000, () => app.Open("file" + n++, Create | Writes));
        app.Services.Close();
        long f = app.Open("a", Create | Writes);
        Costs_("all on the disk", 200000, 230000, () => app["size", f, -2]);
        app.Write(f, "x");
        Same(app["size", f, -2], 1, "and it gives the size");
        var many = new App(new Services { Folder = New() }, limits);
        for (int i = 0; i < 100; i++)
            many.Change(1, "many" + (100 + i));
        // A phone takes twice as long for a change among 1,000 names.
        Costs_("a folder among 100", 245000, 265000, () => many.Change(1, "folder" + n++));
        Costs_("a write", 5000, 6000, () => app.Write(f, "x", 0));
        // A disk without holes in files writes all that a longer size adds, and what lies before a place behind the end.
        Costs_("a longer size", 1005000, 1007000, () => app["size", f, 0] | app["size", f, 1000000]);
        Costs_("a write behind the end", 1005000, 1007000, () => app["size", f, 0] | app.Write(f, "x", 1000000));
        app["size", f, 1].ToString();
        Costs_("a file that did not change", 5000, 12000, () =>
        {
            long g = app.Open("a", Reads);
            return g < 0 ? g : app["close", g, -1];
        });
        // Closed by itself, and by the number that another one takes.
        app.Services.Close();
        foreach (bool other in new[] { false, true })
        {
            limits.Fuel = 1 << 30;
            long g = app.Open("a", Writes),
                r = app.Open("folder1", 0);
            app.Write(g, "y");
            limits.Fuel = 300000;
            Check(
                End(() => app["close", other ? r : g, other ? g : -1].ToString())
                    .StartsWith("Limit", StringComparison.Ordinal),
                "a changed file that is closed " + (other ? "by another" : "") + " costs two writes to the disk"
            );
            limits.Fuel = 1 << 30;
            app.Services.Close();
        }
        Costs_("random bytes", 40000, 41000, () =>
        {
            app["random", 0, 10000].ToString();
            return 0;
        });
        // 300 names of 200 letters: a byte for a step, and all names for each part of a path.
        string wide = new string('w', 200);
        for (int i = 0; i < 300; i++)
            app.Change(1, i + wide);
        Costs_("a change with many names", 700000, 900000, () => app["times", 3, 0, app.Text(0, "folder1"), 1, 1]);
        string turns = "";
        for (int i = 0; i < 350; i++)
            turns += "folder1/../";
        turns += "folder1";
        Costs_("a path with 700 parts", 700 * 300, 700 * 300 * 6, () => app.Info(turns));
        app.Services.Close();
    }

    // A disk that is full: small.sh gives one of 2 MB. What is there stays, a program can always delete, and it hears that there is no room and not that something is broken.
    static void Full()
    {
        string disk = Environment.GetEnvironmentVariable("SMALL");
        if (disk == null)
        {
            Console.WriteLine("NOT TRIED: a full disk, for small.sh could not make one");
            return;
        }
        // Something else on the device takes all that is left, to the last block.
        string filler = Path.Combine(disk, "filler");
        void Fill()
        {
            using (var s = new FileStream(filler, FileMode.Append, FileAccess.Write, FileShare.None, 1))
                try
                {
                    while (true)
                        s.Write(new byte[4096], 0, 4096);
                }
                catch (IOException) { }
        }
        string folder = Path.Combine(disk, "files");
        Directory.CreateDirectory(folder);
        var app = new App(new Services { Folder = folder });
        const int count = 60;
        for (int i = 0; i < count; i++)
        {
            app.Services.WriteFile("f" + (10 + i), new byte[i == 0 ? 0 : 1]);
            Same(app.Change(1, "d" + (10 + i)), 0, "a folder");
        }
        app.Services.WriteFile("save", Encoding.UTF8.GetBytes("old"));
        long open = app.Open("save", Writes);
        Fill();
        int files = Directory.GetFiles(folder).Length;
        Same(app.Open("new", Create | Writes), -51, "a new file on a full disk");
        Same(Directory.GetFiles(folder).Length, files, "and nothing of it stays");
        Same(app.Change(1, "new"), -51, "a new folder");
        Same(app["move", open, 0, 9000, 1, 0], -51, "a write");
        Check(EndOf(() => app.Services.WriteFile("save", new byte[9000])) == "IOException", "WriteFile");
        app["close", open, -1].ToString();
        Check(app.Services.FileNames().Length == count + 1, "all names are there");
        // Files and folders go, one after the other, and each time something else takes what became free. Then the room for an index is there again and again, also after the game ended in between.
        for (int i = 0; i < count; i++)
        {
            Fill();
            Same(app.Change(0, "f" + (10 + i)), 0, "remove file " + i + " on a full disk");
            Fill();
            Same(app.Change(2, "d" + (10 + i)), 0, "remove folder " + i + " on a full disk");
            if (i % 20 == 5)
                app.Services.Close();
            if (i % 20 == 10)
            {
                Fill();
                Same(app.Change(3, "f" + (10 + count - 1), "f99"), 0, "another name of the same length");
                Fill();
                Same(app.Change(3, "f99", "f" + (10 + count - 1)), 0, "and back");
                Fill();
                Same(app["times", 3, 0, app.Text(0, "save"), 5, 5], 0, "times");
            }
        }
        app.Services.Close();
        Check(
            string.Join(" ", app.Services.FileNames()) == "save",
            "what is left: " + string.Join(" ", app.Services.FileNames())
        );
        app.Services.Close();
        // Names until the disk is full: the one that would take the room for the next index is refused, so all of them can go again.
        Fill();
        using (var s = new FileStream(filler, FileMode.Open, FileAccess.Write, FileShare.None, 1))
            s.SetLength(s.Length - 100000);
        string wide = new string('w', 200);
        int made = 0;
        long said;
        while ((said = app.Change(1, made + wide)) == 0)
            made++;
        Check(made > 20 && said == -51, made + " folders until the disk is full: " + said);
        for (int i = 0; i < made; i++)
        {
            Fill();
            Same(app.Change(2, i + wide), 0, "remove folder " + i + " of " + made);
        }
        app.Services.Close();
        Directory.Delete(folder, true);
        // A state or a plugin that is larger than what is left: it takes nothing, and what the game saves after it finds its room.
        File.Delete(filler);
        const int large = 3 << 20;
        // A memory of 3 MB full of ones, and a section of 3 MB that nobody reads.
        byte[] Module_(int more)
        {
            var b = new Build()
                .Type()
                .Add(5, 0, 48)
                .Function(0, null, 0x41, 0, 0x41, 1, 0x41, 0x80, 0x80, 0xC0, 1, 0xFC, 11, 0);
            byte[] file = b.Export("fill", 0, 0).Bytes(),
                r = new byte[file.Length + more];
            file.CopyTo(r, 0);
            if (more > 0)
                for (int k = 0, length = more - 5; k < 4; k++, length >>= 7)
                    r[file.Length + 1 + k] = (byte)(length & 127 | (k < 3 ? 128 : 0));
            return r;
        }
        bool Room_()
        {
            string score = Path.Combine(disk, "score");
            bool good = EndOf(() => File.WriteAllBytes(score, new byte[1900000])) == "";
            File.Delete(score);
            return good && Directory.GetFiles(disk).Length == 0;
        }
        var module = new Module(Module_(0));
        var start = new SavedStart(Path.Combine(disk, "state"), 1);
        for (int i = 0; i < 2; i++)
        {
            Check(
                start.Start(module, null, () => new Store(), one => one.Call("fill")).Memory[large - 1] == 1
                    && start.NotSaved is IOException
                    && Room_(),
                "a state that finds no room"
            );
        }
        var loader = new Loader(disk, null);
        loader.Keep("plugin", 1, Module_(1000));
        Check(EndOf(() => loader.Keep("plugin", 2, Module_(large))) == "IOException", "a plugin that finds no room");
        Check(
            loader.Find("plugin", 1) != null && Directory.GetFiles(disk).Length == 1,
            "and the one before is still there"
        );
        File.Delete(Directory.GetFiles(disk)[0]);
        Check(Room_(), "nothing is left of it");
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct Limit
    {
        public ulong Now,
            Most;
    }

    [System.Runtime.InteropServices.DllImport("libc.so.6")]
    static extern int getrlimit(int what, ref Limit limit);

    [System.Runtime.InteropServices.DllImport("libc.so.6")]
    static extern int setrlimit(int what, ref Limit limit);

    // The system lets this process write files of so many bytes and no longer ones. .NET says so with another exception than for a full disk.
    static void Limited()
    {
        const int size = 1,
            most = 9000;
        var was = new Limit();
        string root = New();
        try
        {
            if (getrlimit(size, ref was) != 0)
                throw new EntryPointNotFoundException();
        }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
        {
            Console.WriteLine("NOT TRIED: files that may not be long, for this is no Linux");
            return;
        }
        var app = new App(new Services { Folder = root });
        long a = app.Open("a", Create | Writes),
            b = app.Open("b", Create | Writes);
        var module = new Module(
            new Build()
                .Type()
                .Add(5, 0, 1)
                .Function(0, null, 0x41, 0, 0x41, 1, 0x41, 0x80, 0x80, 1, 0xFC, 11, 0)
                .Export("fill", 0, 0)
                .Bytes()
        );
        var loader = new Loader(New(), null);
        var less = new Limit { Now = most, Most = was.Most };
        Same(setrlimit(size, ref less), 0, "a limit for files");
        try
        {
            int made = 0;
            long said;
            while ((said = app.Change(1, "folder" + made)) == 0 && made < 1000)
                made++;
            Check(made > 50 && said < 0, "folders until the index is too long: " + made + ", " + said);
            Check(
                app.Open("new", Create | Writes) < 0
                    && app["move", a, 0, most + 1, 1, 0] < 0
                    && app["size", a, most + 1] < 0,
                "a new file and a longer one"
            );
            Check(EndOf(() => app.Services.WriteFile("long", new byte[most + 1])) == "IOException", "WriteFile");
            var start = new SavedStart(Path.Combine(New(), "state"), 1);
            Check(
                EndOf(() => start.Start(module, null, () => new Store(), one => one.Call("fill"))) == ""
                    && start.NotSaved is IOException,
                "a state that is too long"
            );
            Check(
                EndOf(() => loader.Keep("plugin", 1, new Build().Add(11, 1, 0xA8, 0x46, new byte[most]).Bytes()))
                    == "IOException",
                "a plugin that is too long"
            );
            // Not even the index is written any more, and both files are closed all the same.
            app["size", a, 5].ToString();
            app["size", b, 5].ToString();
            less.Now = 100;
            setrlimit(size, ref less);
            Check(EndOf(() => app.Services.Close()) == "IOException", "Close says so");
        }
        finally
        {
            setrlimit(size, ref was);
        }
        foreach (string one in new[] { "1", "2" })
            Check(
                EndOf(() =>
                    new FileStream(
                        Path.Combine(root, one),
                        FileMode.Open,
                        FileAccess.ReadWrite,
                        FileShare.None
                    ).Dispose()
                ) == "",
                "file " + one + " is closed"
            );
        app.Services.Close();
    }

    // What the official tests do not ask: the functions of the plugin, called as a program would, with 28 for what is not valid, 8 for a file that is not open and 54 for one that is no folder.
    static void Preview1(Module plugin)
    {
        var store = new Store();
        var memory = new Memory(store, 1);
        var services = new Services { Folder = New() };
        services.WriteFile("f", new byte[5]);
        var wasi = new Instance(plugin, services.AddTo(new Imports().Add("env", "memory", memory)), store);
        memory.Write(100, Encoding.UTF8.GetBytes("fnew"));
        const int name = 100,
            to = 200,
            reads = 1 << 1,
            writes = 1 << 6;
        long Open(int length, int at, int how, long rights, int number = to)
        {
            return wasi.Call("path_open", 3, 0, at, length, how, rights, 0, 0, number);
        }
        // fd_readdir looks at the number also when there is no room for a name.
        foreach (int room in new[] { 0, 100 })
        {
            Same(wasi.Call("fd_readdir", 99, 1000, room, 0, to), 8, "read a folder that is not open, room for " + room);
            Same(wasi.Call("fd_readdir", 1, 1000, room, 0, to), 54, "read a stream as a folder, room for " + room);
            Same(wasi.Call("fd_readdir", 3, 1000, room, 0, to), 0, "read the root, room for " + room);
        }
        Same(Open(1, name, 0, reads), 0, "open to read");
        int f = memory.ReadInt(to);
        Same(wasi.Call("fd_readdir", f, 1000, 0, 0, to), 54, "read a file as a folder");
        // Times are 64 bits without a sign. Those from 2^63 on have no place in C#.
        foreach (long time in new[] { -1, long.MinValue, long.MinValue + 5 })
        {
            Same(wasi.Call("fd_filestat_set_times", f, time, 0, 1), 28, "a time to read of " + time);
            Same(wasi.Call("path_filestat_set_times", 3, 0, name, 1, 0, time, 4), 28, "a time to write of " + time);
            Same(wasi.Call("fd_filestat_set_times", f, time, time, 2), 0, "a time that is not asked for");
        }
        Same(wasi.Call("fd_filestat_set_times", f, long.MaxValue, 7, 5), 0, "the last time");
        // To empty a file takes the right to write.
        Same(Open(1, name, 8, reads), 28, "empty a file without the right to write");
        Same(services.ReadFile("f").Length, 5, "and it has what it had");
        Same(Open(1, name, 8, reads | writes), 0, "empty it with the right");
        Same(services.ReadFile("f").Length, 0, "and it is empty");
        // The place for the number is outside of the memory: nothing is made then.
        Check(
            End(() => Open(3, name + 1, 1, writes, 65534).ToString()).StartsWith("Trap", StringComparison.Ordinal),
            "a place outside of the memory"
        );
        Check(services.ReadFile("new") == null, "and no file is made");
        services.Close();
    }

    // What a program can fill, whatever it tries.
    static long Size(string root)
    {
        long n = 0;
        foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            n += new FileInfo(f).Length;
        return n;
    }

    static void Room()
    {
        string root = New();
        var services = new Services
        {
            Folder = root,
            MostBytes = 60000,
            MostOpen = 10,
        };
        services.WriteFile("old", new byte[10000]);
        services.Close();
        var app = new App(services);
        long f = app.Open("a", Create | Reads | Writes);
        Same(app["move", f, 0, 30000, 1, -1], 30000, "within the limit");
        Same(app["move", f, 0, 30000, 1, -1], -51, "over it, with what was there");
        Same(app["seek", f, 0, 1], 30000, "nothing was written");
        Same(app["move", f, 0, 30000, 1, 0], 30000, "over what is there");
        Same(app["size", f, 45000], -51, "as a size");
        Same(app["move", f, 0, 1, 1, 1L << 59], -51, "far away");
        Same(app["size", f, 0], 0, "empty");
        Same(app["move", f, 0, 30000, 1, 0], 30000, "its room is back");
        // Removed while it is open: the room is back when it is closed.
        Same(app.Change(0, "a"), 0, "remove an open file");
        long g = app.Open("b", Create | Writes);
        Same(app["move", g, 0, 30000, 1, -1], -51, "it still takes its room");
        Same(app["move", f, 0, 100, 0, 0], 100, "and can be read");
        Same(app["close", f, -1], 0, "close it");
        Same(app["move", g, 0, 30000, 1, -1], 30000, "now there is room");
        // The same with another file over it.
        Same(app["close", app.Open("c", Create | Writes), -1], 0, "an empty file");
        Same(app.Change(3, "c", "b"), 0, "over an open one");
        long h = app.Open("e", Create | Writes);
        Same(app["move", h, 0, 30000, 1, -1], -51, "the old one takes its room");
        Same(app["close", g, -1], 0, "close");
        Same(app["move", h, 0, 30000, 1, -1], 30000, "room again");
        for (int i = 0; i < 100; i++)
        {
            app.Change(3, "e", "E");
            app.Change(3, "E", "e");
        }
        Same(app["move", h, 0, 30000, 1, 30000], -51, "other names give no room");
        int made = 0;
        while (made < 1000 && app.Change(1, "folder" + made) == 0)
            made++;
        Check(made > 0 && made < 50, "folders take room too: " + made);
        Same(app.Open("x", Create | Writes), -51, "and new files");
        Check(Size(root) <= 62000, "what is on the disk: " + Size(root));
        // Open files.
        int open = 0;
        while (open < 1000 && app.Open("old", Reads) > 0)
            open++;
        Check(open > 0 && open < 10, "files open: " + open);
        Same(app.Open("old", Reads), -33, "too many");
        app.Services.Close();
        // Many small files: each takes a block of the disk, and counts one. The index may take two blocks more than what its names count.
        string small = New();
        const int most = 400000;
        app = new App(new Services { Folder = small, MostBytes = most });
        for (made = 0; made < 1000; made++)
        {
            long one = app.Open("s" + made, Create | Writes);
            if (one < 0 || app.Write(one, "1") != 1)
                break;
            app["close", one, -1].ToString();
        }
        app.Services.Close();
        long blocks = 0;
        foreach (string file in Directory.GetFiles(small))
            blocks += (new FileInfo(file).Length + 4095) / 4096 * 4096;
        Check(made == most / 6144 && blocks <= most, made + " files of one byte take " + blocks + " bytes of the disk");
        // At the edge of a block: the last byte of one costs nothing, and the first of the next one all of it.
        app = new App(new Services { Folder = New(), MostBytes = 6144 });
        f = app.Open("a", Create | Writes);
        Check(
            app["size", f, 4096] == 4096
                && app["size", f, 4097] == -51
                && app["size", f, 1] == 1
                && app.Open("b", Create) == -51,
            "a block and one byte"
        );
        app.Services.Close();
        // Anything at random stays within the folder, the limit, and errors.
        var random = new Random(1);
        string outer = New(),
            inner = Path.Combine(outer, "in");
        Directory.CreateDirectory(inner);
        app = new App(
            new Services
            {
                Folder = inner,
                MostBytes = 200000,
                MostOpen = 8,
            }
        );
        string[] names =
        {
            "a",
            "b",
            "A",
            "d",
            "d/a",
            "d/b",
            "d/e",
            "d/e/f",
            "..",
            "../x",
            "d/..",
            "d/../a",
            ".",
            "d/",
            "a/",
            "",
            "/a",
            "d/e/../../b",
            "é",
            "a.",
            "a~1",
        };
        var results = new HashSet<long>();
        for (int i = 0; i < 20000; i++)
        {
            string name = names[random.Next(names.Length)];
            long file = random.Next(-1, 14),
                number = random.Next(4) == 0
                    ? random.Next() * (long)random.Next() * (random.Next(2) * 2 - 1)
                    : random.Next(-3, 70000);
            long got;
            switch (random.Next(10))
            {
                case 0:
                case 1:
                    got = app.Open(name, random.Next(64), random.Next(5) == 0 ? (int)file : 3);
                    break;
                case 2:
                    got = app["close", file, random.Next(8) == 0 ? random.Next(14) : -1];
                    break;
                case 3:
                case 4:
                    got = app["move", file, 0, random.Next(60000), random.Next(2), number];
                    break;
                case 5:
                    got = app["seek", file, number, random.Next(-1, 4)];
                    break;
                case 6:
                    got = app["size", file, number];
                    break;
                case 7:
                case 8:
                    got = app.Change(random.Next(5), name, names[random.Next(names.Length)]);
                    break;
                default:
                    got =
                        random.Next(3) == 0 ? app.Info(name)
                        : random.Next(2) == 0 ? app["times", file, 0, random.Next(-1, 3), number, number]
                        : app["entry", file, random.Next(5), 0, random.Next(60)];
                    break;
            }
            if (got < 0)
                results.Add(got);
            // The root is closed at some point.
            if (i % 100 == 0)
            {
                app.Services.Close();
                int on = Directory.GetFiles(inner).Length,
                    known = app.Services.FileNames().Length;
                if (on > known + 2)
                {
                    Check(false, "step " + i + ": " + on + " files on the disk, " + known + " known");
                    break;
                }
            }
            if (i % 500 == 0 && Size(inner) > 202000)
            {
                Check(false, "step " + i + " made " + Size(inner) + " bytes");
                break;
            }
        }
        Same(Directory.GetFileSystemEntries(outer).Length, 1, "at random: nothing outside");
        Check(results.Count > 12, "kinds of errors: " + string.Join(" ", results));
        Check(Size(inner) <= 202000, "at random: " + Size(inner) + " bytes");
        app.Services.Close();
    }

    static void Streams(Module plugin)
    {
        var said = new List<string>();
        var app = new App(
            new Services
            {
                Arguments = new[] { "p", "ü" },
                Environment = new[] { "a=b" },
                Write = (s, b) => said.Add(s + Encoding.UTF8.GetString(b)),
                Read = n => Encoding.UTF8.GetBytes("input longer than wanted"),
                Now = () => 77,
                Random = b =>
                {
                    for (int i = 0; i < b.Length; i++)
                        b[i] = 9;
                },
            }
        );
        Same(app["text", 0, 1, 0, 1], 2, "a text and its length");
        Same(app.Instance.Memory[1], 0, "no more than there is room");
        Same(app["text", 0, 2, 0, 9], -1, "behind the last");
        Same(app["text", 1, 0, 0, 9], 3, "a variable");
        Same(app["text", 0, -1, 0, 9], -1, "before the first");
        Same(app["time", 0], 77, "the time of the game");
        long since = app["time", 1];
        Check(since > 0 && app["time", 1] >= since, "the time that never goes back");
        app["random", 100, 3].ToString();
        Check(app.Instance.Memory.ReadInt(100) == 0x090909, "random bytes of the game");
        Same(app.Write(1, "out"), 3, "output");
        Same(app.Write(2, "err"), 3, "errors");
        Same(app.Write(1, ""), 0, "nothing");
        Check(string.Join(",", said) == "1out,2err", "what the game gets: " + string.Join(",", said));
        Same(app.Write(0, "x"), -8, "write into the input");
        Check(app.Read(1, 5) == "-8", "read from the output");
        Check(app.Read(0, 5) == "input", "input, no longer than wanted");
        Same(app.Write(1, "x", 0), -70, "at an offset");
        Same(app["seek", 1, 0, 0], -70, "move in a stream");
        Same(app["kind", 0], 2 + Reads, "kind of the input");
        Same(app["kind", 1], 2 + Writes, "of the output");
        Same(app["close", 1, -1], 0, "close the output");
        Same(app.Write(1, "x"), -8, "closed");
        try
        {
            app["exit", 5].ToString();
            Check(false, "exit");
        }
        catch (WasmTrap e)
        {
            Check(e.Kind == TrapKind.Exit && e.Code == 5, "exit: " + e.Kind + " " + e.Code);
        }
        var plain = new App(new Services());
        plain["random", 0, 1000].ToString();
        var seen = new HashSet<byte>(plain.Instance.Memory.Read(0, 1000).ToArray());
        Check(seen.Count > 200, "random bytes: " + seen.Count + " kinds");
        Same(plain.Read(0, 5).Length, 0, "no input");
        Same(plain.Write(1, "x"), 1, "output to nobody");
        Check(
            Math.Abs(plain["time", 0] / 1000000000 - DateTimeOffset.UtcNow.ToUnixTimeSeconds()) < 5,
            "the time of the system"
        );
        // Work outside costs fuel, so that a loop of calls ends.
        int calls = 0;
        var loop = new Instance(
            new Module(
                new Build()
                    .Type("iiiil", "i")
                    .Type("", "")
                    .Add(2, "app", "move", 0, 0)
                    .Add(5, 0, 1)
                    .Export("go", 0, 1)
                    .Function(
                        1,
                        null,
                        0x03,
                        0x40,
                        0x41,
                        1,
                        0x41,
                        0,
                        0x41,
                        1,
                        0x41,
                        1,
                        0x42,
                        0x7F,
                        0x10,
                        0,
                        0x1A,
                        0x0C,
                        0,
                        0x0B
                    )
                    .Bytes()
            ),
            new Services { Write = (s, b) => calls++ }.AddTo(new Imports()),
            new Store(new Limits { Fuel = 100000 })
        );
        Check(
            End(() => loop.Call("go")).Contains("fuel") && calls > 5 && calls <= 20,
            "a loop of calls: " + calls + " " + End(() => loop.Call("go"))
        );
#if !WASM_NO_PAUSE
        // A program that sleeps gives the frame back.
        var b = new Build()
            .Type("iiii", "i")
            .Type("", "i")
            .Add(2, "wasi_snapshot_preview1", "poll_oneoff", 0, 0)
            .Add(5, 0, 1)
            .Export("memory", 2, 0)
            .Export("go", 0, 1)
            .Function(
                1,
                null,
                0x41,
                0,
                0x42,
                Build.S(5000000),
                0x37,
                3,
                24,
                0x41,
                0,
                0x41,
                Build.S(100),
                0x41,
                1,
                0x41,
                Build.S(200),
                0x10,
                0
            );
        long nanoseconds = 0;
        Pending later = null;
        var sleeper = new Services
        {
            Sleep = (call, n) =>
            {
                nanoseconds = n;
                later = call.Wait();
            },
        }.Start(new Module(b.Bytes()), plugin);
        Execution run = sleeper.Begin("go");
        Check(!run.Run(1000000) && run.IsWaiting && nanoseconds == 5000000, "a program that sleeps: " + nanoseconds);
        Check(!run.Run(1000000), "still asleep");
        later.Done();
        Check(run.Run(1000000) && run.Result == 0 && sleeper.Memory.ReadInt(200) == 1, "it wakes up");
#endif
    }

    static string End(Action run)
    {
        try
        {
            run();
            return "";
        }
        catch (WasmTrap e)
        {
            return e.Kind + ": " + e.Message;
        }
    }

    // Two modules that need each other.
    static void Linking()
    {
        Module user = new Module(
            new Build()
                .Type("", "i")
                .Type("i", "i")
                .Add(2, "m", "one", 0, 0)
                .Add(2, "m", "two", 0, 1)
                .Add(2, "n", "other", 0, 0)
                .Add(4, 0x70, 0, 1)
                .Add(9, 0, 0x41, 0, 0x0B, 1, 0)
                .Export("again", 0, 0)
                .Function(0, null, 0x10, 0, 0x10, 1)
                .Function(0, null, 0x41, 0, 0x11, 0, 0)
                .Export("go", 0, 3)
                .Export("table", 0, 4)
                .Bytes()
        );
        Module good = new Module(
            new Build()
                .Type("", "i")
                .Type("i", "i")
                .Function(0, null, 0x41, 20)
                .Function(1, null, 0x20, 0, 0x41, 1, 0x6A)
                .Export("one", 0, 0)
                .Export("two", 0, 1)
                .Bytes()
        );
        Module lacks = new Module(new Build().Type("", "i").Function(0, null, 0x41, 20).Export("one", 0, 0).Bytes());
        Module other = new Module(
            new Build().Type("", "i").Function(0, null, 0x41, 20).Export("one", 0, 0).Export("two", 0, 0).Bytes()
        );
        var one = new Instance(user, new Imports { MissingFunctionsTrap = true });
        Check(End(() => one.Call("go")).StartsWith("Trap", StringComparison.Ordinal), "before the link");
        Check(
            End(() => one.Link("m", new Instance(lacks, null, one.Store)))
                .StartsWith("Unlinkable: unknown import", StringComparison.Ordinal),
            "a function is missing"
        );
        Check(
            End(() => one.Link("m", new Instance(other, null, one.Store)))
                .StartsWith("Unlinkable: incompatible import type", StringComparison.Ordinal),
            "another type"
        );
        Check(
            End(() => one.Link("m", new Instance(good))).StartsWith("Unlinkable", StringComparison.Ordinal),
            "another store"
        );
        Check(
            End(() => one.Call("go")).StartsWith("Trap", StringComparison.Ordinal)
                && End(() => one.Call("again")).StartsWith("Trap", StringComparison.Ordinal),
            "a link that failed changes nothing, also not the functions that fit"
        );
        // The function that would have fitted is still missing too. "go" cannot show that, because it calls both.
        foreach (string name in new[] { "again", "table" })
            Check(
                End(() => one.Call(name)).StartsWith("Trap", StringComparison.Ordinal),
                "a link that failed gives no function: " + name
            );
        one.Link("m", new Instance(good, null, one.Store));
        Same(one.Call("go"), 21, "after the link");
        Same(one.Call("table"), 20, "through a table that had the function before");
        Same(one.Call("again"), 20, "an import that is exported");
        // A state knows the function in the table, which has the number of the missing one.
        byte[] state = one.Save();
        one.Restore(state);
        Same(one.Call("table"), 20, "a state after the link");
        // Another link over the first one: code that was made before, the table and the export have the new one, and what counts stays the same.
        Module late = new Module(
            new Build()
                .Type("", "i")
                .Type("i", "i")
                .Function(0, null, 0x41, 30)
                .Function(1, null, 0x20, 0, 0x41, 2, 0x6A)
                .Export("one", 0, 0)
                .Export("two", 0, 1)
                .Bytes()
        );
        Instance second = new Instance(late, null, one.Store),
            first = new Instance(good, null, one.Store);
        one.Link("m", second);
        Same(one.Call("go"), 32, "a second link");
        Same(one.Call("table"), 30, "and through the table");
        Same(one.Call("again"), 30, "and the export");
        one.Link("m", first);
        Same(one.Call("go"), 21, "a third");
        long used = one.Store.BytesUsed;
        for (int i = 0; i < 100; i++)
        {
            one.Link("m", second);
            one.Call("go");
            one.Link("m", first);
            one.Call("go");
        }
        Same(one.Store.BytesUsed, used, "what counts after 200 links");
        Check(one.Prepare(), "Prepare after a link");
        // One that imports the missing function from this one gets what this one gets. When it links itself, it changes nobody else.
        Module far = new Module(
            new Build()
                .Type("", "i")
                .Add(2, "a", "again", 0, 0)
                .Function(0, null, 0x10, 0)
                .Export("ask", 0, 1)
                .Export("again", 0, 0)
                .Bytes()
        );
        var near = new Instance(user, new Imports { MissingFunctionsTrap = true });
        var asks = new Instance(far, new Imports().Add("a", near), near.Store);
        Check(End(() => asks.Call("ask")).StartsWith("Trap", StringComparison.Ordinal), "missing for both");
        near.Link("m", new Instance(good, null, near.Store));
        Same(asks.Call("ask"), 20, "there for both");
        asks.Link(
            "a",
            new Instance(
                new Module(new Build().Type("", "i").Function(0, null, 0x41, 9).Export("again", 0, 0).Bytes()),
                null,
                near.Store
            )
        );
        Same(asks.Call("ask"), 9, "its own link");
        Same(asks.Call("again"), 9, "and its export");
        Same(near.Call("go"), 21, "the other one calls what it did");
        Same(near.Call("again"), 20, "and exports it");
    }
}
