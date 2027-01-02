// The plugin for WASI and the functions below it: wasi TESTS PLUGIN.wasm FOLDER FILES.wasm [-known FILE [-few]]. TESTS is what prepare.py prints: the official tests. FOLDER is an empty one that this may fill. -few: a twentieth of the random rounds, for a phone, where each of 63,000 flushes takes 6 ms.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PocketWasm;

static partial class Program
{
    static int tests,
        wrong;
    static string folder;
    static int folders;
    static Module system;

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
        made.Add(r);
        return r;
    }

    // The folders of a test go when it found nothing wrong: a phone would keep 25,000 files. but: this one is still wanted.
    static readonly List<string> made = new List<string>();
    static int before;

    static void Clear(string but = null)
    {
        foreach (string one in made)
            if (wrong == before && one != but && Directory.Exists(one))
                Directory.Delete(one, true);
        made.Clear();
        if (but != null)
            made.Add(but);
        before = wrong;
    }

    static void Do(Action test)
    {
        test();
        Clear();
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
        system = new Module(File.ReadAllBytes(a[3]));
        cut = new Module(File.ReadAllBytes(Path.ChangeExtension(a[3], ".cut")));
        if (a.Length > 5 && a[4] == "cuts")
        {
            Twice(int.Parse(a[5]), int.Parse(a[6]));
            Cuts(int.Parse(a[5]), int.Parse(a[6]));
            return wrong == 0 ? 0 : 1;
        }
        int part = a.Length > 6 && a[6] == "-few" ? 20 : 1;
        Official(a[0], plugin, a.Length > 5 ? a[5] : null, false);
        Official(a[0], plugin, a.Length > 5 ? a[5] : null, true);
        Console.WriteLine("official: " + tests + " tests, " + wrong + " wrong");
        Do(Paths);
        Do(Files);
        Do(Ends);
        Do(() => Fails(plugin));
        Do(() => Damaged(3000 / part));
        Do(Lies);
        // 25 rounds have each accident after each other one.
        Do(() => Twice(1, Math.Max(25, 100 / part)));
        Do(() => Cuts(1, 60 / part));
        Do(Full);
        Do(Limited);
        Do(Room);
        Do(Costs);
        Do(() => Preview1(plugin));
        Do(() => Streams(plugin, system));
        Do(() => Streams(plugin, null));
        Do(Alone);
        Do(Real);
        Do(Linking);
        Console.WriteLine(tests + " tests, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }

    // isReal: with plugins/files/RealFolder.cs, only those that have files.
    static void Official(string from, Module plugin, string list, bool isReal)
    {
        var known = new Dictionary<string, string>();
        if (list != null)
            foreach (string line in File.ReadAllLines(list))
                if (line.Length > 0 && line[0] != '#')
                    known.Add(line.Split(' ')[0], line);
        foreach (string line in File.ReadAllLines(Path.Combine(from, "list.txt")))
        {
            string[] p = line.Split('\t');
            string name = p[0].Substring(6).Replace("/testsuite/wasm32-wasip1", "").Replace(".wasm", "");
            // These two set a time that is 100 nanoseconds earlier. Mono and Unity set microseconds.
            if (
                isReal
                && (p[1].Length == 0 || (name == "rust/fd_filestat_set" || name == "rust/path_filestat") && Rounds())
            )
            {
                known.Remove(name);
                continue;
            }
            var said = new StringBuilder();
            var services = new Services
            {
                Files = p[1].Length > 0 && !isReal ? system : null,
                Arguments = Texts(p[4]),
                Environment = Texts(p[5]),
                Folder = p[1].Length > 0 && !isReal ? New() : null,
                Write = (stream, bytes) => said.Append(stream == 1 ? "" : "2:").Append(Encoding.UTF8.GetString(bytes)),
            };
            string at = isReal ? New() : null;
            RealFolder real = isReal ? new RealFolder(at) : null;
            if (isReal)
                services.More = real.AddTo;
            if (p[1].Length > 0)
            {
                string start = Path.Combine(from, p[1]);
                foreach (string one in Directory.GetFiles(start, "*", SearchOption.AllDirectories))
                {
                    string name_ = one.Substring(start.Length + 1);
                    if (isReal)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(at, name_)));
                        File.Copy(one, Path.Combine(at, name_));
                    }
                    else
                        services.WriteFile(name_.Replace('\\', '/'), File.ReadAllBytes(one));
                }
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
            real?.Close();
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
        readonly Limits limits;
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
            this.limits = limits = limits ?? new Limits();
            Instance = new Instance(new Module(b.Bytes()), services.AddTo(new Imports()), new Store(limits));
        }

        // The steps of its calls.
        public long Used;

        public long this[string name, params long[] values]
        {
            get
            {
                long r = Instance.Call(name, values);
                Used += limits.Fuel - Instance.Store.Fuel;
                return r;
            }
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

    // What is on the disk are three files, whatever a program calls its own. So nothing outside the folder can be named.
    const string Three = "files.0 files.1 files.2";

    static string Disk(string folder)
    {
        var r = new List<string>();
        foreach (string one in Directory.GetFileSystemEntries(folder))
            r.Add(Path.GetFileName(one));
        r.Sort(StringComparer.Ordinal);
        return string.Join(" ", r);
    }

    static void Paths()
    {
        string outer = New(),
            inner = Path.Combine(outer, "in");
        Directory.CreateDirectory(inner);
        File.WriteAllText(Path.Combine(outer, "secret"), "secret");
        var services = new Services { Files = system, Folder = inner };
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
            "files.0",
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
        Check(Disk(outer) == "in secret" && Disk(inner) == Three, "the disk has three files: " + Disk(inner));
        Same(app.Open(new string('x', 256), Create), -37, "a long name");
        Same(app["close", app.Open(new string('é', 255), Create | Writes), -1], 0, "255 letters of two bytes");
        // The game says names in letters of C#, and a program in UTF-8.
        foreach (
            string name in new[] { "\u007F\u0080\u07FF\u0800\uFFFF", "\uD83D\uDE00 \uD800\uDC00 \uDBFF\uDFFF", "ü€/ß" }
        )
        {
            services.WriteFile("letters/" + name, new byte[7]);
            Check(services.ReadFile("letters/" + name)?.Length == 7, "the game finds " + name);
            Same(app["close", app.Open("letters/" + name, Reads), -1], 0, "and so does a program");
            Check(Array.IndexOf(services.FileNames(), "letters/" + name) >= 0, "it is in the list");
        }
        // Half of a letter is none: two names that only it tells apart would be one. IL2CPP keeps no text in quotes with half a letter as it is.
        string half = new string(new[] { 'h', '\uD83D', '-', '\uDE00' });
        Check(
            EndOf(() => services.WriteFile(half, new byte[8])) == "ArgumentException"
                && services.ReadFile(half) == null,
            "half a letter"
        );
        Same(app.Open("a\0b", Create), -28, "a name with a 0");
        Same(app.Open("", Create), -44, "no name");
        // A name that is no UTF-8, one that is too long, one that lies outside the memory.
        app.Instance.Memory.Write(0, new byte[] { 0x61, 0xC0, 0x80 });
        Same(app["open", 3, 0, 3, Create], -25, "bad UTF-8");
        foreach (
            string bad in new[]
            {
                "80",
                "C1BF",
                "C3",
                "C3C3",
                "E0",
                "E080",
                "E09FBF",
                "E08080",
                "EDA080",
                "EDBFBF",
                "E2828",
                "F0808080",
                "F08FBFBF",
                "F4908080",
                "F5808080",
                "F09F98",
                "FF",
            }
        )
        {
            byte[] letters = new byte[bad.Length / 2];
            for (int k = 0; k < letters.Length; k++)
                letters[k] = Convert.ToByte(bad.Substring(2 * k, 2), 16);
            app.Instance.Memory.Write(0, letters);
            // What the game's own reader says too.
            Same(app["open", 3, 0, letters.Length, Create], -25, "bad UTF-8: " + bad);
        }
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
        var app = new App(new Services { Files = system, Folder = root });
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
        // Many files are open, each with its own content and place.
        var numbers = new List<long>();
        for (int i = 0; i < 40; i++)
        {
            numbers.Add(app.Open("m" + i, Create | Reads | Writes));
            Same(app.Write(numbers[i], "file " + i), ("file " + i).Length, "write into file " + i);
        }
        for (int i = 0; i < 40; i++)
        {
            Check(numbers[i] == 5 + i && app.Read(numbers[i], 99, 0) == "file " + i, "file " + i + " is " + numbers[i]);
            Same(app["seek", numbers[i], 0, 1], ("file " + i).Length, "and its place");
        }
        for (int i = 0; i < 40; i++)
            Same(app["close", numbers[i], -1] | app.Change(0, "m" + i), 0, "and goes");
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
            }) == ". .. empty w",
            "those that are gone are left out"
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

        // All that info says, of a new folder at the time of the game.
        long clock = 1000;
        var timed = new App(
            new Services
            {
                Files = system,
                Folder = New(),
                Now = () => clock,
            }
        );
        timed.Info(".").ToString();
        clock = 2000;
        timed.Change(1, "new").ToString();
        long made = timed.Open("file", Create | Writes);
        clock = 3000;
        timed.Write(made, "abc");
        string Says(string of)
        {
            timed.Info(of).ToString();
            var r = new List<string>();
            for (int i = 0; i < 8; i++)
                r.Add(BitConverter.ToInt64(timed.Instance.Memory.Read(30000 + 8 * i, 8)) + "");
            return string.Join(" ", r);
        }
        Check(Says("new") == "1 2 3 1 0 2000 2000 2000", "a new folder: " + Says("new"));
        Check(Says("file") == "1 3 4 1 3 2000 3000 3000", "a file: " + Says("file"));
        Check(Says(".") == "1 1 3 1 0 1000 1000 1000", "the root: " + Says("."));
        timed.Services.Close();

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

        var reader = new App(
            new Services
            {
                Files = system,
                Folder = root,
                IsReadOnly = true,
            }
        );
        Check(reader.Read(reader.Open("empty/x", Reads), 9) == "", "read only: reading");
        foreach (int how in new[] { Writes, Create, Empty })
            Same(reader.Open(how == Create ? "new" : "w", how), -69, "read only: open with " + how);
        for (int what = 0; what < 4; what++)
            Same(reader.Change(what, "w", "v"), -69, "read only: change " + what);
        Same(reader["times", 3, 0, reader.Text(0, "w"), 0, 0], -69, "read only: times");
        Check(reader.Services.ReadFile("new") == null, "read only: nothing new");
        reader.Services.Close();
        var none = new App(new Services { Files = system });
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
        var gone = new App(new Services { Files = system, Folder = Path.Combine(root, "gone") });
        Check(gone.Open("x", Create | Writes) < 0, "a folder that is not there");
    }

    static byte[] Text_(string x)
    {
        return Encoding.UTF8.GetBytes(x);
    }

    // FileNames has no order.
    static string[] Sorted(Services x)
    {
        string[] r = x.FileNames();
        Array.Sort(r, StringComparer.Ordinal);
        return r;
    }

    static string Has(Services x)
    {
        string r = "";
        foreach (string n in Sorted(x))
            r += n + "=" + Encoding.UTF8.GetString(x.ReadFile(n)) + " ";
        return r;
    }

    static string Has(string folder)
    {
        var x = new Services { Files = system, Folder = folder };
        string r = Has(x);
        x.Close();
        return r;
    }

    static string CopyOf(string root)
    {
        string r = New();
        foreach (string one in Directory.GetFiles(root))
            File.WriteAllBytes(Path.Combine(r, Path.GetFileName(one)), Raw.Read(one));
        return r;
    }

    // Which of the two indexes was flushed last, or 2 when both have all: 1 or 2. The version stands behind the sign of each part, and the next one begins with a block of its own.
    const int Sign = 0x31534657;

    static int Index(string root)
    {
        uint Version(int i)
        {
            byte[] b = Raw.Read(Path.Combine(root, "files." + i));
            uint r = 0;
            for (int at = 0; at + 16 <= b.Length && BitConverter.ToInt32(b, at) == Sign; )
            {
                uint version = BitConverter.ToUInt32(b, at + 4);
                if (at > 0 && version != r + 1)
                    break;
                r = version;
                at += (BitConverter.ToInt32(b, at + 8) + 4095) & ~4095;
            }
            return r;
        }
        return Version(1) > Version(2) ? 1 : 2;
    }

    // The game can end at any time, and an index can be damaged. Device.cs tries each moment.
    static void Ends()
    {
        string root = New();
        var app = new App(new Services { Files = system, Folder = root });
        app.Services.WriteFile("save", Text_("old"));
        app.Services.WriteFile("d/e/f", Text_("deep"));
        // A file that the program removed while it is open, and the end of the game.
        long f = app.Open("save", Reads),
            g = app.Open("new", Create | Writes);
        app.Write(g, "content");
        Same(app.Change(3, "new", "save"), 0, "over a file that is open");
        Check(app.Read(f, 9) == "old", "the old one can still be read");
        Check(Has(CopyOf(root)) == "d/e/f=deep save=content ", "the end of the game: " + Has(CopyOf(root)));
        // What is neither closed nor flushed is only in the memory. Flush, fd_sync and the end of a program put it on the disk.
        app.Write(g, " and more");
        Check(Has(CopyOf(root)) == "d/e/f=deep save=content ", "not on the disk yet: " + Has(CopyOf(root)));
        app.Services.Flush();
        Check(Has(CopyOf(root)) == "d/e/f=deep save=content and more ", "after Flush: " + Has(CopyOf(root)));
        app.Write(g, "!");
        Same(app["size", g, -2], 17, "fd_sync");
        Check(Has(CopyOf(root)) == "d/e/f=deep save=content and more! ", "after fd_sync: " + Has(CopyOf(root)));
        Same(app["size", g, 7], 7, "shorter again");
        Same(app["times", 3, 0, app.Text(0, "d/e/f"), 5, 6], 0, "times");
        app.Services.Close();
        Same(app.Info("d/e/f"), 0, "info after a new start");
        Check(
            app.Instance.Memory.ReadInt(30040) == 5 && app.Instance.Memory.ReadInt(30048) == 6,
            "times after a new start"
        );
        app.Services.Close();
        Check(Has(root) == "d/e/f=deep save=content " && Disk(root) == Three, "closed: " + Has(root) + Disk(root));

        // Both places of the index: the newer one that is whole counts.
        byte[] Bytes(int i) => File.ReadAllBytes(Path.Combine(root, "files." + i));
        byte[] old = Bytes(Index(root));
        var next = new Services { Files = system, Folder = root };
        next.WriteFile("d/more", Text_("m"));
        next.Close();
        byte[] newer = Bytes(Index(root));
        string both = "d/e/f=deep d/more=m save=content ",
            one_ = "d/e/f=deep save=content ";
        byte[] Half(int length)
        {
            var r = new byte[length];
            Array.Copy(newer, r, length);
            return r;
        }
        byte[] bit = (byte[])newer.Clone(),
            half = Half(100);
        bit[30] ^= 1;
        foreach (
            var (x, y, want) in new[]
            {
                (old, newer, both),
                (old, half, one_),
                (old, bit, one_),
                (old, null, one_),
                (null, newer, both),
                (half, half, ""),
                (half, bit, ""),
                (new byte[0], newer, both),
                (new byte[4096], new byte[4096], ""),
                (null, null, ""),
            }
        )
            for (int swap = 0; swap < 2; swap++)
            {
                string here = New(),
                    what = "indexes of " + (x == null ? -1 : x.Length) + " and " + (y == null ? -1 : y.Length);
                File.Copy(Path.Combine(root, "files.0"), Path.Combine(here, "files.0"));
                if (x != null)
                    File.WriteAllBytes(Path.Combine(here, "files." + (1 + swap)), x);
                if (y != null)
                    File.WriteAllBytes(Path.Combine(here, "files." + (2 - swap)), y);
                string has = Has(here);
                Check(has == want, what + ": " + has);
                // What nobody can read stays beside, for the team to look at. Room for an index is nothing to keep.
                bool damaged = x == half;
                Check(
                    File.Exists(Path.Combine(here, "files.0.damaged")) == damaged
                        && (
                            !damaged
                            || File.ReadAllBytes(Path.Combine(here, "files." + (1 + swap) + ".damaged")).Length == 100
                        ),
                    what + ": what is kept beside is " + Disk(here)
                );
                string more = "";
                var again = new Services { Files = system, Folder = here };
                for (int i = 0; i < 3; i++)
                {
                    again.WriteFile("z" + i, Text_("z"));
                    again.Close();
                    more += "z" + i + "=z ";
                    Check(Has(here) == want + more, what + ", and it goes on: " + Has(here));
                }
            }
        // Damaged once more: the new one takes the place of the one before, and only one stays. A game that only reads leaves all as it is.
        string twice = CopyOf(root);
        for (int time = 0; time < 2; time++)
        {
            for (int i = 1; i < 3; i++)
                File.WriteAllText(Path.Combine(twice, "files." + i), "a damaged index " + time);
            var reader = new Services
            {
                Files = system,
                Folder = twice,
                IsReadOnly = true,
            };
            Check(reader.FileNames().Length == 0 && File.Exists(Path.Combine(twice, "files.1")), "read only");
            reader.Close();
            Check(Has(twice) == "", "damaged");
            Check(
                File.ReadAllText(Path.Combine(twice, "files.2.damaged")) == "a damaged index " + time,
                "the last one stays"
            );
        }
        // The game ended in the middle of the first index: nothing was there, so nothing is damaged.
        string early = New();
        var one = new Services { Files = system, Folder = early };
        one.WriteFile("a", new byte[1]);
        one.Close();
        string firstOne = Path.Combine(early, "files." + Index(early));
        foreach (int length in new[] { 0, 8, 16, 40 })
        {
            string here = CopyOf(early);
            File.WriteAllBytes(
                Path.Combine(here, Path.GetFileName(firstOne)),
                File.ReadAllBytes(firstOne).AsSpan(0, length).ToArray()
            );
            Check(
                Has(here) == "" && Disk(here) == Three,
                "the first index with " + length + " bytes: " + Has(here) + Disk(here)
            );
        }
        // The blocks are gone, or those of a time before: no file has the bytes of another one, and the names stay beside.
        string empty = CopyOf(root);
        File.Delete(Path.Combine(empty, "files.0"));
        Check(
            Has(empty) == "" && File.Exists(Path.Combine(empty, "files.1.damaged")),
            "the content is missing: " + Has(empty)
        );
        Check(
            EndOf(() => next.WriteFile("save/x", old)) == "ArgumentException"
                && EndOf(() => next.WriteFile("d", old)) == "ArgumentException"
                && next.ReadFile("d") == null
                && next.ReadFile("none") == null,
            "a file as a folder, and the other way round"
        );
        next.Close();

        // The battery dies in the middle of an index that is longer than a block, over an older one of the same length.
        root = New();
        app = new App(new Services { Files = system, Folder = root });
        for (int i = 0; i < 300; i++)
            app.Services.WriteFile("f" + (100 + i), new byte[1]);
        app["times", 3, 0, app.Text(0, "f100"), 1, 1].ToString();
        app.Services.Close();
        int at = Index(root);
        byte[] good = Bytes(at),
            before = Bytes(3 - at);
        app["times", 3, 0, app.Text(0, "f399"), 2, 2].ToString();
        app.Services.Close();
        byte[] after = Bytes(3 - at);
        for (int cut_ = 0; cut_ <= 12288; cut_ += 512)
        {
            string here = New();
            byte[] torn = (byte[])before.Clone();
            Array.Copy(after, torn, cut_);
            File.Copy(Path.Combine(root, "files.0"), Path.Combine(here, "files.0"));
            File.WriteAllBytes(Path.Combine(here, "files." + at), good);
            File.WriteAllBytes(Path.Combine(here, "files." + (3 - at)), torn);
            var x = new Services { Files = system, Folder = here };
            Same(x.FileNames().Length, 300, "an index whose first " + cut_ + " bytes are new");
            x.Close();
        }
    }

    // What does not work did not happen: what a program or the game hears is so, now and after the next start.
    static void Fails(Module plugin)
    {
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
                a => EndOf(() => a.Services.WriteFile("new", Text_("3"))) == "" ? 0 : -1,
                "d/x=in new=3 other=2 save=1 "
            ),
            (
                "a file of the game over another",
                a => EndOf(() => a.Services.WriteFile("save", Text_("3"))) == "" ? 0 : -1,
                "d/x=in other=2 save=3 "
            ),
            (
                "a file of the game in new folders",
                a => EndOf(() => a.Services.WriteFile("f/g/h", Text_("3"))) == "" ? 0 : -1,
                "d/x=in f/g/h=3 other=2 save=1 "
            ),
        };
        const string was = "d/x=in other=2 save=1 ";
        foreach (var x in tries)
            // -1: the steps for a write to the disk are not there. Others: the device is full after so many changes.
            for (int k = -1; k < 9; k++)
            {
                bool ofGame = x.Name.Contains("game");
                if (k < 0 && ofGame)
                    continue;
                var limits = new Limits();
                var device = new Device(New(), 1 << 20, limits);
                App app = device.App;
                string what = x.Name + ", " + k;
                app.Services.WriteFile("save", Text_("1"));
                app.Services.WriteFile("other", Text_("2"));
                app.Services.WriteFile("d/x", Text_("in"));
                app.Info("save");
                long read = app.Instance.Memory.ReadInt(30040);
                if (k < 0)
                    limits.Fuel = 100000;
                else
                    device.Left = k;
                string end = End(() =>
                {
                    if (x.Do(app) >= 0)
                        throw new WasmTrap(TrapKind.Exit, "worked");
                });
                // What only flushes works on a full device too.
                bool worked = end.StartsWith("Exit", StringComparison.Ordinal),
                    last_ = device.Left >= 0;
                limits.Fuel = 100000000;
                device.Left = int.MaxValue;
                Check(k >= 0 || end.StartsWith("Limit", StringComparison.Ordinal), what + ": " + end);
                if (worked)
                {
                    Check(Has(app.Services) == x.Then, what + ", there was room: " + Has(app.Services));
                    app.Services.Close();
                    Check(k > 0, what + " needs no room");
                    if (last_)
                        break;
                    continue;
                }
                Check(Has(app.Services) == was, what + ", now: " + Has(app.Services));
                app.Info("save");
                Same(app.Instance.Memory.ReadInt(30040), read, what + ", the time");
                // The next index has only what happened, and what is there keeps its blocks.
                for (int i = 0; i < 3; i++)
                    app.Services.WriteFile("later", Text_("4"));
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
            }

        // A block that a file left has its bytes until the next one takes it, and a file that became shorter has the old end.
        var first = new App(new Services { Files = system, Folder = New() });
        first.Services.WriteFile("secret", Text_(new string('s', 9000)));
        Same(first.Change(0, "secret"), 0, "remove it");
        long a_ = first.Open("a", Create | Reads | Writes);
        first.Write(a_, "x", 5000);
        first.Write(a_, "y", 100);
        // Not new string('\0', n): that holds old memory with the IL2CPP of Unity 7000.0.0b2.
        string zeros = new string(new char[290]);
        Check(
            first.Read(a_, 100, 0) == zeros.Substring(0, 100)
                && first.Read(a_, 200, 4900) == zeros.Substring(0, 100) + "x"
                && first.Read(a_, 201, 100) == "y" + zeros.Substring(0, 200),
            "nothing of a file that went is in the next one"
        );
        first.Write(a_, new string('z', 4000), 0);
        Same(first["size", a_, 10], 10, "shorter");
        Same(first["size", a_, 4000], 4000, "and longer");
        Check(first.Read(a_, 4000, 0).TrimEnd('\0') == "zzzzzzzzzz", "what was cut off is zeros");
        first["size", a_, 10].ToString();
        first.Write(a_, "end", 300);
        Check(first.Read(a_, 999, 0) == "zzzzzzzzzz" + zeros + "end", "also when a write is behind the end");
        first.Services.Close();

        // Holes take no room on the device. A file ends at 4 GB, with the limit for all of them.
        string wide_ = New();
        var far = new App(
            new Services
            {
                Files = system,
                Folder = wide_,
                MaxBytes = long.MaxValue,
            }
        );
        long f = far.Open("a", Create | Reads | Writes);
        Same(far.Write(f, "far", (1L << 32) - 10000), 3, "a write far behind the end");
        Check(far.Read(f, 5, (1L << 32) - 10002) == "\0\0far", "and it is there");
        Same(far.Write(f, "lost", 1L << 32), -51, "a write that finds no room");
        Same(far["size", f, 1L << 40], -51, "a size that finds no room");
        far.Services.Close();
        Check(Size(wide_) < 100000 + Lists, "what it takes: " + Size(wide_));
        f = far.Open("a", Reads);
        Check(far.Read(f, 9, (1L << 32) - 10000) == "far", "after the next start");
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
                End(() => Services.Run(new Services { Files = system }.Start(new Module(program.Bytes()), plugin)))
                    .StartsWith("Unlinkable", StringComparison.Ordinal),
                what
            );

        // Three that share a folder of the device, two of them with a label of their own.
        string place = New();
        var labelled = new Services[3];
        for (int i = 0; i < 3; i++)
        {
            labelled[i] = new Services
            {
                Files = system,
                Folder = place,
                Label =
                    i == 0 ? "-shop"
                    : i == 1 ? "-race"
                    : "",
            };
            labelled[i].WriteFile("save", Text_(i + ""));
        }
        string all = Has(labelled[0]) + Has(labelled[1]) + Has(labelled[2]);
        Check(all == "save=0 save=1 save=2 ", "three in one folder: " + all);
        Check(labelled[0].Delete() && labelled[0].Delete(), "one of them is deleted");
        Check(Has(labelled[0]) == "" && Has(labelled[1]) == "save=1 ", "that one alone");
        labelled[0].WriteFile("new", Text_("3"));
        foreach (Services its in labelled)
            its.Close();
        Check(
            Disk(place)
                == "files-race.0 files-race.1 files-race.2 files-shop.0 files-shop.1 files-shop.2 files.0 files.1 files.2",
            "their names: " + Disk(place)
        );
        labelled[2] = new Services
        {
            Files = system,
            Folder = place,
            Label = "-shop",
        };
        Check(Has(labelled[2]) == "new=3 ", "it went on with an empty folder, and the next start has that");
        labelled[2].Close();

        // Another program has the index at the start.
        string held = New();
        var game = new Services { Files = system, Folder = held };
        game.WriteFile("save", Text_("1"));
        game.Close();
        var late = new App(game);
        string told = "";
        game.Refused = why => told = why;
        foreach (string held_ in Three.Split(' '))
            using (new FileStream(Path.Combine(held, held_), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Check(late.Open("save", Reads) < 0 && late["kind", 3] < 0, held_ + " that nobody can read");
                Check(
                    told.StartsWith("the files in " + held) && told.Contains(held_),
                    "and the game hears why: " + told
                );
                told = "";
                Check(EndOf(() => game.FileNames()) == "IOException", "the game hears of it");
                Check(EndOf(() => game.WriteFile("save", Text_("2"))) == "IOException", "and writes nothing");
                game.Close();
            }
        Check(Has(game) == "save=1 " && late.Open("save", Reads) > 0 && told == "", "and it is read when it is free");
        Check(Disk(held) == Three, "nothing of it counts as damaged: " + Disk(held));
        game.Close();
        var nowhere = new Services { Files = system, Folder = Path.Combine(held, "none") };
        Check(EndOf(() => nowhere.WriteFile("a", new byte[1])) == "IOException", "a folder that is not there");

        // Without files.wasm one line says what is missing.
        var lacks = new Services { Folder = held };
        foreach (
            Action one in new Action[]
            {
                () => lacks.ReadFile("save"),
                () => lacks.WriteFile("save", new byte[1]),
                () => lacks.FileNames(),
                () => lacks.AddTo(new Imports()),
            }
        )
        {
            string says = "";
            try
            {
                one();
            }
            catch (InvalidOperationException e)
            {
                says = e.Message;
            }
            Check(says.Contains("files.wasm") && says.Contains("Services.Files"), "without files.wasm: " + says);
        }
        lacks.Flush();
        lacks.Close();

        // Without a folder.
        var none = new Services { Files = system };
        Check(
            none.FileNames().Length == 0
                && none.ReadFile("a") == null
                && EndOf(() => none.WriteFile("a", new byte[1])) == "InvalidOperationException",
            "the game without a folder"
        );
        none.Close();

        // Flush says that the device is full, and works when there is room. Close closes all the same.
        var last = new Device(New());
        last.App.Write(last.App.Open("a", Create | Writes), "x");
        last.App.Write(last.App.Open("b", Create | Writes), "y");
        last.Left = 0;
        Check(EndOf(() => last.App.Services.Flush()) == "IOException", "Flush says it");
        last.Left = int.MaxValue;
        last.App.Services.Flush();
        Check(Has(CopyOf(last.Folder)) == "a=x b=y ", "nothing is lost: " + Has(CopyOf(last.Folder)));
        last.App.Write(last.App.Open("c", Create | Writes), "z");
        last.Left = 0;
        Check(EndOf(() => last.App.Services.Close()) == "IOException", "Close says it");
        last.Left = int.MaxValue;
        for (int i = 0; i < 3; i++)
            Check(
                EndOf(() =>
                    new FileStream(
                        Path.Combine(last.Folder, "files." + i),
                        FileMode.Open,
                        FileAccess.ReadWrite,
                        FileShare.None
                    ).Dispose()
                ) == "",
                "and all are closed"
            );
        Check(Has(last.App.Services) == "a=x b=y c= ", "with what was there: " + Has(last.App.Services));
        last.App.Services.Close();

        // The device takes an index and cannot say that it is on the disk: the program hears an error, so the next start finds what was there.
        var unsure = new Device(New());
        unsure.App.Services.WriteFile("a", Text_("x"));
        unsure.App.Services.WriteFile("b", Text_("y"));
        unsure.Left = 0;
        unsure.Answer = 4;
        Same(unsure.App.Change(3, "a", "c"), -29, "another name, and no answer from the disk");
        Check(Has(CopyOf(unsure.Folder)) == "a=x b=y ", "it did not happen: " + Has(CopyOf(unsure.Folder)));
        unsure.Left = int.MaxValue;
        Same(unsure.App.Change(3, "a", "c"), 0, "again");
        Check(Has(CopyOf(unsure.Folder)) == "b=y c=x ", "and now: " + Has(CopyOf(unsure.Folder)));
        // Writes that find no room, again and again, take none.
        unsure.App.Services.WriteFile("secret", Text_(new string('s', 40000)));
        unsure.App.Change(0, "secret").ToString();
        long file = unsure.App.Open("d", Create | Reads | Writes);
        unsure.App["size", file, 40000].ToString();
        unsure.Answer = 1;
        for (int i = 0; i < 50; i++)
        {
            unsure.Left = 0;
            Same(unsure.App["move", file, 0, 40000, 1, 0], -51, "a write that finds no room");
        }
        unsure.Left = int.MaxValue;
        Check(unsure.App.Read(file, 40000, 0).Trim('\0') == "", "and leave nothing of a file that went");
        Same(unsure.App["move", file, 0, 40000, 1, 0], 40000, "and one that does");
        unsure.App.Services.Close();
        Check(Size(unsure.Folder) < 100000 + Lists, "what is on the disk: " + Size(unsure.Folder));

        // A program that ends gives back the room of files that it removed and left open. One that the game runs with Begin ends with Services.End.
        var shared = new Services
        {
            Files = system,
            Folder = New(),
            MaxBytes = 200000,
        };
        for (int i = 0; i < 10; i++)
        {
            var one_ = new App(shared);
            long open = one_.Open("big", Create | Writes);
            Same(one_["move", open, 0, 60000, 1, 0], 60000, "program " + i + " has its room");
            one_.Change(0, "big").ToString();
            Same(one_.Open("left" + i, Create | Writes), 5, "and its own numbers");
            Services.End(one_.Instance.Store);
        }
        Same(shared.FileNames().Length, 10, "what they left is there");
        shared.Close();

        // The end of a program counts as closed, also with a code.
        foreach (int way in new[] { 0, 1, 2 })
        {
            string kept = New();
            var ends = new Services { Files = system, Folder = kept };
            // open(3, "log", Create | Writes), move(of open, "line", write), and exit(7), a trap or nothing.
            var b = new Build()
                .Type("iiii", "i")
                .Type("iiiil", "i")
                .Type("i", "")
                .Type("", "")
                .Add(2, "app", "open", 0, 0)
                .Add(2, "app", "move", 0, 1)
                .Add(2, "app", "exit", 0, 2)
                .Add(5, 0, 1)
                .Export("_start", 0, 3)
                .Add(11, 0, 0x41, 0, 0x0B, "logline");
            var code = new List<object>
            {
                0x41,
                3,
                0x41,
                0,
                0x41,
                3,
                0x41,
                Create | Writes,
                0x10,
                0,
                0x41,
                3,
                0x41,
                4,
                0x41,
                1,
                0x42,
                0x7F,
                0x10,
                1,
                0x1A,
            };
            if (way > 0)
                code.AddRange(way == 1 ? new object[] { 0x41, 7, 0x10, 2 } : new object[] { 0x00 });
            b.Function(3, null, code.ToArray());
            var program = new Instance(new Module(b.Bytes()), ends.AddTo(new Imports()));
            int ended = -1;
            string trap = EndOf(() => ended = Services.Run(program));
            Check(
                way == 2 ? trap == "WasmTrap" : ended == 7 * way,
                "a program that leaves its file open: " + ended + trap
            );
            Same(new App(ends).Open("log", Reads), 4, "nobody else has files open");
            Check(Has(CopyOf(kept)) == "log=line ", "it is on the disk when it ends: " + Has(CopyOf(kept)));
            ends.Close();
        }
    }

    // An index that somebody changed and whose sum is right counts as damaged: no names, no exception, and the game goes on.
    static void Damaged(int rounds)
    {
        string root = New();
        var services = new Services { Files = system, Folder = root };
        services.WriteFile("d/e/f", new byte[] { 1 });
        services.WriteFile("s", new byte[] { 2, 2 });
        services.Close();
        // The first change went into files.2, and the second one wrote files.1 with all.
        byte[] good = File.ReadAllBytes(Path.Combine(root, "files.1"));
        // Behind the head of 16 bytes stand d, e, f and s with names of one letter: 48 bytes, the name in 4, and 8 for the one block of a file. Then the number of the cover of files.0.
        // Of each: number at 0, that of the parent at 4, times, size at 24, whether it is a folder at 32, the length of the name at 36, how many rows at 40, the name at 48, the first block at 52 and how many at 56. See files.c.
        int At(int i, int field)
        {
            return new[] { 16, 68, 120, 180, 240 }[i] + field;
        }
        // With the right sum, for a length.
        byte[] Signed(byte[] from, int length)
        {
            byte[] b = (byte[])from.Clone();
            uint sum = 2166136261;
            for (int i = 16; i + 4 <= length && i + 4 <= b.Length; i += 4)
                sum = (sum ^ BitConverter.ToUInt32(b, i)) * 16777619;
            BitConverter.GetBytes(length).CopyTo(b, 8);
            BitConverter.GetBytes(sum ^ BitConverter.ToUInt32(b, 4)).CopyTo(b, 12);
            return b;
        }
        Check(
            BitConverter.ToInt32(good, 8) == 244 && string.Join(" ", Signed(good, 244)) == string.Join(" ", good),
            "the form of an index"
        );
        string Names(byte[] one, byte[] two, out string left)
        {
            string here = New();
            File.Copy(Path.Combine(root, "files.0"), Path.Combine(here, "files.0"));
            File.WriteAllBytes(Path.Combine(here, "files.1"), one);
            if (two != null)
                File.WriteAllBytes(Path.Combine(here, "files.2"), two);
            var x = new Services { Files = system, Folder = here };
            string r = null;
            string end = EndOf(() =>
            {
                r = string.Join(" ", Sorted(x));
                x.WriteFile("new", new byte[3]);
                x.Close();
                if (
                    string.Join(" ", Sorted(x)).Replace(" ", "") != (two == null && r == "" ? "new" : "d/e/fnews")
                    || x.ReadFile("new").Length != 3
                )
                    r = "then " + string.Join(" ", Sorted(x));
                x.Close();
            });
            left = Disk(here);
            return end + r;
        }
        foreach (
            var (at, value, what) in new[]
            {
                (At(1, 36), -1, "a length below 0"),
                (At(3, 36), 9, "a name over the end"),
                (At(0, 36), int.MaxValue, "a huge length"),
                (At(0, 36), 0, "no name"),
                (At(0, 48), 0x2F, "a name of /"),
                (At(0, 48), 0x2E, "a name of ."),
                (At(0, 48), 0xFF, "a name that is no text"),
                (At(0, 48), 0, "a name of a 0"),
                (At(2, 4), 9, "a parent that is not there"),
                (At(2, 4), int.MaxValue, "a huge parent"),
                (At(2, 4), -2, "a parent below the root"),
                (At(3, 4), 3, "a file as a parent"),
                (At(0, 4), 2, "folders in each other"),
                (At(1, 4), 2, "a folder in itself"),
                (At(3, 0), 3, "a number that is there already"),
                (240, 77, "the blocks of another time"),
                (240, 0, "the blocks of a later time"),
                (At(3, 0), 0, "a number below 1"),
                (At(3, 24), 5000, "a size without its blocks"),
                (At(3, 24), 0, "blocks without a size"),
                (At(3, 28), 1 << 20, "a huge size"),
                (At(3, 28), -1, "a size below 0"),
                (At(0, 24), 1, "a folder with a size"),
                (At(3, 40), int.MaxValue, "a huge number of rows"),
                (At(3, 40), 0, "no rows"),
                (At(3, 56), int.MaxValue, "a huge row"),
                (At(3, 56), -1, "a row below 0"),
                (At(3, 56), 0, "an empty row"),
                (At(3, 52), 1, "a block of two files"),
            }
        )
        {
            byte[] b = (byte[])good.Clone();
            BitConverter.GetBytes(value).CopyTo(b, at);
            BitConverter.GetBytes(good[4] + 1000).CopyTo(b, 4);
            b = Signed(b, 244);
            string names = Names(b, null, out string left);
            Check(
                names == "" && left.Contains("files.1.damaged"),
                "an index with " + what + ": " + names + ", " + left
            );
            // The other index is good and older. Then it counts, whatever the version of the wrong one says, and the next one goes over the wrong one.
            names = Names(b, good, out left);
            Check(
                names == "d/e/f s" && left == Three,
                "a good index beside one with " + what + ": " + names + ", " + left
            );
        }
        foreach (int length in new[] { 0, 15, 17, 240, 248, 4097, int.MaxValue, int.MinValue })
            Check(Names(Signed(good, length), null, out _) == "", "an index of " + length + " bytes");
        // Not damaged: a block that the file does not have reads as zeros.
        byte[] far = (byte[])good.Clone();
        BitConverter.GetBytes(int.MaxValue).CopyTo(far, At(3, 52));
        Check(Names(Signed(far, 244), null, out _) == "d/e/f s", "a block that is not there");
        // The last number that there is: they begin again.
        byte[] last = (byte[])good.Clone();
        BitConverter.GetBytes(int.MaxValue).CopyTo(last, At(3, 0));
        Check(Names(Signed(last, 244), null, out _) == "d/e/f s", "the last number");
        string ends = New();
        File.Copy(Path.Combine(root, "files.0"), Path.Combine(ends, "files.0"));
        File.WriteAllBytes(Path.Combine(ends, "files.1"), Signed(last, 244));
        string want = "d/e/f=\u0001 s=\u0002\u0002 ";
        for (int i = 0; i < 6; i++)
        {
            var x = new Services { Files = system, Folder = ends };
            x.WriteFile("z" + i, Text_("z"));
            x.Close();
            want += "z" + i + "=z ";
            Check(Has(ends) == want, "numbers that began again, change " + i + ": " + Has(ends));
        }
        // Two changes of one start: the second one was flushed in files.1, so that one alone has both.
        string alone = New();
        File.Copy(Path.Combine(root, "files.0"), Path.Combine(alone, "files.0"));
        File.WriteAllBytes(Path.Combine(alone, "files.1"), Signed(last, 244));
        var both_ = new Services { Files = system, Folder = alone };
        both_.WriteFile("p", Text_("p"));
        both_.WriteFile("q", Text_("q"));
        both_.Close();
        File.Delete(Path.Combine(alone, "files.2"));
        Check(Has(alone) == "d/e/f=\u0001 p=p q=q s=\u0002\u0002 ", "one of the two alone: " + Has(alone));
        // A later form, in the first part and in a change behind it: nothing is read and nothing touched.
        foreach (int at in new[] { 0, 4096 })
        {
            string later = CopyOf(ends);
            for (int i = 1; i < 3; i++)
            {
                byte[] b = File.ReadAllBytes(Path.Combine(later, "files." + i));
                if (at == 0 || BitConverter.ToInt32(b, at) == Sign)
                    b[at + 3] = (byte)'2';
                File.WriteAllBytes(Path.Combine(later, "files." + i), b);
            }
            long size = Size(later);
            string says = "";
            var x = new Services { Files = system, Folder = later };
            try
            {
                x.FileNames();
            }
            catch (IOException e)
            {
                says = e.Message;
            }
            Check(says.Contains("a later files.wasm"), "a later form at " + at + ": " + says);
            Check(EndOf(() => x.WriteFile("a", new byte[1])) == "IOException", "and nothing is written");
            Check(new App(x).Open("s", Reads) < 0, "a program gets an error");
            x.Close();
            Check(Size(later) == size && Disk(later) == Three, "nothing is touched: " + Disk(later));
        }
        // Any version may be there, and the next one is newer.
        foreach (uint version in new uint[] { 0, 1, int.MaxValue, 0x80000000, uint.MaxValue })
        {
            byte[] b = (byte[])good.Clone();
            BitConverter.GetBytes(version).CopyTo(b, 4);
            string names = Names(Signed(b, 244), null, out string left);
            Check(names == "d/e/f s" && left == Three, "version " + version + ": " + names);
        }
        // At random: never an exception, and never without end.
        var random = new Random(3);
        for (int i = 0; i < rounds; i++)
        {
            byte[] b = (byte[])good.Clone();
            for (int n = random.Next(1, 4); n > 0; n--)
                BitConverter
                    .GetBytes(random.Next(3) == 0 ? random.Next() : random.Next(-3, 6))
                    .CopyTo(b, 16 + 4 * random.Next(57));
            File.WriteAllBytes(Path.Combine(root, "files.1"), Signed(b, 244));
            File.Delete(Path.Combine(root, "files.2"));
            var x = new Services { Files = system, Folder = root };
            string end = EndOf(() =>
            {
                foreach (string name in x.FileNames())
                    x.ReadFile(name);
                x.WriteFile("new", new byte[3]);
                x.Close();
            });
            if (end != "")
            {
                Check(false, "a random index: " + end);
                break;
            }
        }
    }

    // A file system that lies: it comes from a server, and can do nothing but fill its three files up to the limit.
    static void Lies()
    {
        var b = new Build().Type("iiliii", "l").Add(2, "app", "door", 0, 0);
        string[] names =
        {
            "text iiii i",
            "time i l",
            "random ii ",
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
            ".start i i",
            ".flush i i",
            ".end i i",
            ".names i i",
            ".get i l",
            ".put i i",
        };
        for (int i = 0; i < names.Length; i++)
        {
            string[] p = names[i].Split(' ');
            // change(what, a, at, place, length, whose, any) goes through the door as it is.
            object[] code =
                p[0] == "change"
                    ? new object[] { 0x20, 0, 0x20, 1, 0x20, 2, 0xAC, 0x20, 3, 0x20, 4, 0x20, 5, 0x10, 0, 0xA7 }
                : p[2] == "" ? new object[0]
                : p[2] == "l" ? new object[] { 0x42, 3 }
                : new object[] { 0x41, 0 };
            b.Type(p[1], p[2]).Function(i + 1, null, code).Export(p[0], 0, i + 1);
        }
        var liar = new Module(b.Add(5, 0, 1).Export("memory", 2, 0).Bytes());
        string outer = New(),
            inner = Path.Combine(outer, "in");
        Directory.CreateDirectory(inner);
        var app = new App(
            new Services
            {
                Files = liar,
                Folder = inner,
                MaxBytes = 100000,
            }
        );
        var random = new Random(5);
        var ends = new Dictionary<string, int>();
        long kept = 0;
        int[] edges = { -2, -1, 0, 1, 2, 5, 6, 65535, 65536, 5000000, int.MaxValue, int.MinValue };
        for (int i = 0; i < 30000; i++)
        {
            int Any() => random.Next(4) == 0 ? edges[random.Next(edges.Length)] : random.Next(60000);
            int what = random.Next(3) == 0 ? random.Next(-1, 15) : random.Next(10, 13);
            // The end of the program is what it says.
            string end = EndOf(() =>
                app["change", what == 4 ? 9 : what, random.Next(-1, 7), Any(), Any(), Any(), random.Next(-1, 4), 0]
                    .ToString()
            );
            ends[end] = ends.TryGetValue(end, out int n) ? n + 1 : 1;
            if (i % 10 == 0)
                kept = Math.Max(kept, Size(inner));
            if (i % 1000 == 0)
                EndOf(() =>
                {
                    app.Services.FileNames();
                    app.Services.ReadFile("a");
                    app.Services.WriteFile("a", new byte[9]);
                });
        }
        string said = "";
        foreach (var one in ends)
            said += one.Key + ": " + one.Value + " ";
        Check(ends.Count == 2 && ends[""] > 3000 && ends["WasmTrap"] > 3000, "what comes out: " + said);
        app.Services.Close();
        Check(Directory.GetFileSystemEntries(outer).Length == 1, "nothing outside");
        foreach (string one in Directory.GetFiles(inner))
            Check(Path.GetFileName(one).StartsWith("files.", StringComparison.Ordinal), "a file " + one);
        // And as much again for what was damaged.
        Check(kept <= 2 * (100000 + (1 << 20)), "what is on the disk: " + kept);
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

    // What takes time costs steps. A write to the disk takes some milliseconds, and a step some nanoseconds.
    static void Costs()
    {
        var limits = new Limits();
        var app = new App(new Services { Files = system, Folder = New() }, limits);
        long Cost(Func<long> run)
        {
            app.Used = 0;
            if (run() < 0)
                return -1;
            return app.Used;
        }
        void Costs_(string what, long least, long most, Func<long> run)
        {
            long got = Cost(run);
            Check(got >= least && got <= most, what + " costs " + got + " steps");
        }
        int n = 0;
        app.Change(1, "first").ToString();
        app.Services.Close();
        Costs_("the first change, which writes the names again that it found", 400000, 450000, () =>
            app.Change(1, "folder" + n++)
        );
        Costs_("a folder", 200000, 230000, () => app.Change(1, "folder" + n++));
        Costs_("times", 200000, 230000, () => app["times", 3, 0, app.Text(0, "folder1"), 1, 1]);
        Costs_("a file", 200000, 230000, () => app.Open("file" + n++, Create | Writes));
        long f = app.Open("a", Create | Reads | Writes);
        Costs_("all on the disk, when it is there", 5000, 8000, () => app["size", f, -2]);
        app.Write(f, "x");
        Costs_("a new content", 400000, 450000, () => app["size", f, -2]);
        Same(app["size", f, -1], 1, "and it has its size");
        // The clock of the game runs another program, which changes something, while the first one makes a folder. Each pays for its own.
        var twice = new Services { Files = system, Folder = New() };
        var second = new App(twice, new Limits { Fuel = 10000000 });
        var first = new App(twice);
        second.Change(1, "x").ToString();
        long inside = 0;
        twice.Now = () =>
        {
            twice.Now = null;
            second.Used = 0;
            second.Change(1, "y").ToString();
            inside = second.Used;
            twice.ReadFile("z");
            return 1;
        };
        first.Used = 0;
        Same(first.Change(1, "z"), 0, "a change around another one");
        Check(inside > 200000 && inside < 230000, "the inner program pays " + inside);
        Check(
            first.Used > 400000 && first.Used < 480000,
            "the outer one pays " + first.Used + ", with the other program that its clock ran"
        );
        twice.Close();
        var many = new App(new Services { Files = system, Folder = New() }, limits);
        for (int i = 0; i < 100; i++)
            many.Change(1, "many" + (100 + i));
        many.Used = 0;
        many.Change(1, "folder").ToString();
        Check(many.Used > 220000 && many.Used < 300000, "a folder among 100 costs " + many.Used + " steps");
        Costs_("a write", 5000, 8000, () => app.Write(f, "x", 0));
        app.Instance.Memory.Write(30000, new byte[30000]);
        Costs_("a write of 30,000 bytes", 35000, 45000, () => app["move", f, 30000, 30000, 1, 0]);
        Costs_("reading them", 35000, 40000, () => app["move", f, 30000, 30000, 0, 0]);
        // Holes are not written.
        Costs_("a longer size", 5000, 20000, () => app["size", f, 1000000]);
        Costs_("a file that did not change", 5000, 15000, () =>
        {
            long g = app.Open("folder1", 0);
            return g < 0 ? g : app["close", g, -1];
        });
        // Closed by itself, and by the number that another one takes.
        foreach (bool other in new[] { false, true })
        {
            long g = app.Open("b", Create | Writes),
                r = app.Open("folder1", 0);
            app.Write(g, "y");
            Costs_("a changed file that is closed" + (other ? " by another" : ""), 400000, 450000, () =>
                app["close", other ? r : g, other ? g : -1]
            );
        }
        // Without the steps nothing begins, and the file system goes on.
        limits.Fuel = 150000;
        Check(
            End(() => app.Change(1, "poor").ToString()).StartsWith("Limit", StringComparison.Ordinal),
            "a change without steps for it"
        );
        limits.Fuel = 1 << 30;
        Same(app.Info("poor"), -44, "and nothing changed");
        Costs_("random bytes", 80000, 81000, () =>
        {
            app["random", 0, 10000].ToString();
            return 0;
        });
        // 300 names of 200 letters: a byte for a step, and all names for each part of a path.
        string wide = new string('w', 200);
        for (int i = 0; i < 300; i++)
            app.Change(1, i + wide);
        Costs_("a change with many names", 200000, 550000, () => app["times", 3, 0, app.Text(0, "folder1"), 1, 1]);
        string turns = "";
        for (int i = 0; i < 350; i++)
            turns += "folder1/../";
        turns += "folder1";
        Costs_("a path with 700 parts", 700 * 200, 700 * 1000, () => app.Info(turns));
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
        var app = new App(new Services { Files = system, Folder = folder });
        const int count = 60;
        for (int i = 0; i < count; i++)
        {
            app.Services.WriteFile("f" + (10 + i), new byte[i == 0 ? 0 : 1]);
            Same(app.Change(1, "d" + (10 + i)), 0, "a folder");
        }
        app.Services.WriteFile("save", Encoding.UTF8.GetBytes("old"));
        long open = app.Open("save", Writes);
        Fill();
        // The index has room for some more names. Then a new one is refused, and nothing of it stays.
        int more = 0;
        long full;
        while ((full = app.Change(1, "more" + more)) == 0 && more < 1000)
            more++;
        Check(full == -51, "new folders on a full disk: " + more + ", then " + full);
        while (more > 0)
            Same(app.Change(2, "more" + --more), 0, "and they go again");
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
        // A long name comes, the disk is full, and a short one goes: that index is longer than the one that it goes over.
        string second = Path.Combine(disk, "second");
        File.Delete(filler);
        Directory.CreateDirectory(second);
        var longer = new App(new Services { Files = system, Folder = second });
        for (int i = 0; i < 12; i++)
            longer.Change(1, "s" + i).ToString();
        for (int i = 0; i < 12; i++)
        {
            File.Delete(filler);
            Same(longer.Change(1, i + new string('€', 250)), 0, "a long name");
            Fill();
            Same(longer.Change(2, "s" + i), 0, "a short one goes on a full disk");
        }
        longer.Services.Close();
        Directory.Delete(second, true);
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
#if !WASM_NO_SAVED_START
        var start = new SavedStart(Path.Combine(disk, "state"), 1);
        for (int i = 0; i < 2; i++)
        {
            Check(
                start.Start(module, null, () => new Store(), one => one.Call("fill")).Memory[large - 1] == 1
                    && start.SaveError is IOException
                    && Room_(),
                "a state that finds no room"
            );
        }
#endif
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
        var app = new App(new Services { Files = system, Folder = root });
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
        var less = new Limit { Now = 50000, Most = was.Most };
        Same(setrlimit(size, ref less), 0, "a limit for files");
        try
        {
            int made = 0;
            long said;
            while ((said = app.Change(1, "folder" + made)) == 0 && made < 1000)
                made++;
            Check(made > 50 && said < 0, "folders until the index is too long: " + made + ", " + said);
            less.Now = most;
            Same(setrlimit(size, ref less), 0, "a lower one");
            Check(app["move", a, 0, most + 1, 1, 0] < 0, "a file whose bytes are too many");
            Check(EndOf(() => app.Services.WriteFile("long", new byte[most + 1])) == "IOException", "WriteFile");
#if !WASM_NO_SAVED_START
            var start = new SavedStart(Path.Combine(New(), "state"), 1);
            Check(
                EndOf(() => start.Start(module, null, () => new Store(), one => one.Call("fill"))) == ""
                    && start.SaveError is IOException,
                "a state that is too long"
            );
#endif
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
        foreach (string one in Three.Split(' '))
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
        var services = new Services { Files = system, Folder = New() };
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

    // The room that both lists of names keep for changes, whatever the limit is.
    const int Lists = 2 * 36 * 1024;

    static void Room()
    {
        string root = New();
        var services = new Services
        {
            Files = system,
            Folder = root,
            MaxBytes = 60000,
            MaxOpen = 10,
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
        Check(Size(root) <= 62000 + Lists, "what is on the disk: " + Size(root));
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
        app = new App(
            new Services
            {
                Files = system,
                Folder = small,
                MaxBytes = most,
            }
        );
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
        Check(
            made == most / 6144 && blocks <= most + Lists,
            made + " files of one byte take " + blocks + " bytes of the disk"
        );
        // At the edge of a block: the last byte of one costs nothing, and the first of the next one all of it.
        app = new App(
            new Services
            {
                Files = system,
                Folder = New(),
                MaxBytes = 6144,
            }
        );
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
                Files = system,
                Folder = inner,
                MaxBytes = 200000,
                MaxOpen = 8,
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
                app.Services.FileNames();
                if (Disk(inner) != Three)
                {
                    Check(false, "step " + i + ": on the disk is " + Disk(inner));
                    break;
                }
            }
            if (i % 500 == 0 && Size(inner) > 202000 + Lists)
            {
                Check(false, "step " + i + " made " + Size(inner) + " bytes");
                break;
            }
        }
        Same(Directory.GetFileSystemEntries(outer).Length, 1, "at random: nothing outside");
        Check(results.Count > 12, "kinds of errors: " + string.Join(" ", results));
        Check(Size(inner) <= 202000 + Lists, "at random: " + Size(inner) + " bytes");
        app.Services.Close();
    }

    // Without a file system C# answers, as files.c does when there is no folder: any calls in any order, and the memory after them.
    static void Alone()
    {
        var said = new[] { new StringBuilder(), new StringBuilder() };
        var both = new App[2];
        for (int i = 0; i < 2; i++)
        {
            StringBuilder to = said[i];
            int reads = 0;
            both[i] = new App(
                new Services
                {
                    Files = i == 0 ? system : null,
                    Arguments = new[] { "p", "", "ü€😀", "half " + '\uD83D' },
                    Environment = new[] { "a=b" },
                    Write = (s, b) => to.Append(s).Append(':').Append(b.Length).Append(' '),
                    Read = n => new byte[Math.Min(n, ++reads % 5 * 7)],
                    Now = () => 77,
                    Random = b => Array.Fill(b, (byte)b.Length),
                }
            );
        }
        string[] all =
            "text 2 kind 1 open 4 close 2 note 2 move 5 seek 3 size 2 change 7 entry 4 info 4 times 5 random 2".Split(
                ' '
            );
        long[] some = { 0, 0, 1, 1, 2, 3, 4, -1, -1, -2, 5, 64, 100, 5000, int.MaxValue, int.MinValue };
        var random = new Random(7);
        string bad = null,
            log = "";
        int answers = 0;
        for (int i = 0; i < 20000 && bad == null; i++)
        {
            int k = random.Next(all.Length / 2) * 2;
            var a = new long[all[k] == "text" ? 4 : int.Parse(all[k + 1])];
            for (int n = 0; n < a.Length; n++)
                a[n] = some[random.Next(some.Length)];
            // The streams are closed sooner or later.
            if (i % 200 == 0)
            {
                both[0].Services.Close();
                both[0] = new App(both[0].Services);
                both[1] = new App(both[1].Services);
                log = "";
            }
            var got = new string[2];
            for (int w = 0; w < 2; w++)
                try
                {
                    got[w] = both[w][all[k], a] + "";
                }
                catch (WasmTrap e)
                {
                    got[w] = e.Kind + "";
                }
            log += all[k] + " " + string.Join(" ", a) + " = " + got[0] + "\n";
            answers += got[0][0] != '-' && got[0][0] != 'M' ? 1 : 0;
            if (
                got[0] != got[1]
                || said[0].ToString() != said[1].ToString()
                || !both[0].Instance.Memory.Read(0, 131072).SequenceEqual(both[1].Instance.Memory.Read(0, 131072))
            )
                bad = log + "with the file system " + got[0] + ", without " + got[1];
        }
        Check(bad == null, "without a file system: " + bad);
        Check(answers > 2000, "only " + answers + " calls said something");
        both[1].Services.Flush();
        both[1].Services.Close();
        Services.End(both[1].Instance.Store);
        string[] ends =
        {
            EndOf(() => new App(new Services { Folder = New() })),
            EndOf(() => new Services { Folder = New() }.WriteFile("a", new byte[1])),
        };
        Check(string.Join(" ", ends) == "InvalidOperationException InvalidOperationException", string.Join(" ", ends));
    }

    static void Streams(Module plugin, Module system)
    {
        var said = new List<string>();
        var app = new App(
            new Services
            {
                Files = system,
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
        var plain = new App(new Services { Files = system });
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
            new Services { Files = system, Write = (s, b) => calls++ }.AddTo(new Imports()),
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
            Files = system,
            Sleep = (call, n) =>
            {
                nanoseconds = n;
                later = call.Later();
            },
        }.Start(new Module(b.Bytes()), plugin);
        Execution run = sleeper.Begin("go");
        Check(!run.Run(1000000) && run.IsWaiting && nanoseconds == 5000000, "a program that sleeps: " + nanoseconds);
        Check(!run.Run(1000000), "still asleep");
        later.Done();
        Check(run.Run(1000000) && run.Result == 0 && sleeper.Memory.ReadInt(200) == 1, "it wakes up");
        // A game that says nothing about it: a call that may wait does so, and any other goes on at once.
        sleeper = new Services { Files = system }.Start(new Module(b.Bytes()), plugin);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        run = sleeper.Begin("go");
        bool waits = !run.Run(1000000) && run.IsWaiting && !run.Run(1000000);
        while (!run.Run(1000000) && watch.ElapsedMilliseconds < 5000)
            System.Threading.Thread.Sleep(1);
        Check(
            waits && run.IsDone && run.Result == 0 && watch.Elapsed.TotalMilliseconds >= 5,
            "it sleeps by itself: " + watch.ElapsedMilliseconds
        );
        watch.Restart();
        for (int i = 0; i < 1000; i++)
            sleeper.Call("go");
        Check(watch.ElapsedMilliseconds < 4000, "a call that cannot wait: " + watch.ElapsedMilliseconds);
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
#if !WASM_NO_SNAPSHOTS
        // A state knows the function in the table, which has the number of the missing one.
        byte[] state = one.Save();
        one.Restore(state);
        Same(one.Call("table"), 20, "a state after the link");
#endif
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
        Check(one.WarmUp(), "Prepare after a link");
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
