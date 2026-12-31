// What the pages promise, measured on a device: SQLite, HarfBuzz, Yoga, Rapier, Kotlin with both collectors, and QuickJS that has started already. One line for each number.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;
using PocketWasm.Samples;

static class Promises
{
    static Action<string> say;
    static string from, to;
    static byte[] File_(string name) { return File.ReadAllBytes(Path.Combine(from, name + ".bin")); }
    static string F(double x) { return x < 0.1 ? x.ToString("0.0000") : x < 10 ? x.ToString("0.00") : x.ToString("0.0"); }
    static double Ms(long ticks) { return ticks * 1000.0 / Stopwatch.Frequency; }
    static double Took(Action f) { long t = Stopwatch.GetTimestamp(); f(); return Ms(Stopwatch.GetTimestamp() - t); }
    static long Held() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); return GC.GetTotalMemory(true); }
    static string MB(long bytes) { return (bytes / 1e6).ToString("0.0") + " MB"; }

    // The median, the longest and how many.
    static void Many(string what, int rounds, Action<int> f)
    {
        var all = new double[rounds];
        for (int i = 0; i < rounds; i++) { int k = i; all[i] = Took(() => f(k)); }
        double first = all[0]; Array.Sort(all);
        say(what + " | middle " + F(all[rounds / 2]) + " | longest " + F(all[rounds - 1]) + " | first " + F(first) + " | of " + rounds);
    }
    static void Once(string what, Action f) { say(what + " | once " + F(Took(f))); }

    static void Part(string name, Action f)
    {
        say("== " + name); GC.Collect(); double t = 0;
        try { t = Took(f); } catch (Exception e) { say("WRONG " + name + ": " + e.ToString().Replace("\n", " / ")); }
        say("-- " + name + ", " + (t / 1000).ToString("0.0") + " s");
    }

    public static void Run(string files, string folder, Action<string> line)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; from = files; to = folder; say = line;
        if (Directory.Exists(to)) Directory.Delete(to, true); Directory.CreateDirectory(to);
        Part("sqlite", Database); Part("sqlite in a file", InFile); Part("harfbuzz", Text); Part("yoga", Windows); Part("rapier", Bodies);
        Part("kotlin", Kotlin); Part("kotlin, another sweep", Sweep); Part("lower on the device", Lower); Part("quickjs", Scripts); Part("checks", Checks);
    }

    // The same work as a game does it: once in a frame. The app calls each for some hundred frames on its main thread.
    public static IEnumerable<KeyValuePair<string, Action<int>>> Paced(string files)
    {
        from = files; Func<string, Action<int>, KeyValuePair<string, Action<int>>> one = (n, f) => new KeyValuePair<string, Action<int>>(n, f);
        yield return one("nothing", i => { });
        var rapier = new Module(File_("rapier"));
        foreach (int count in new[] { 20, 50, 100 })
        {
            var p = new Physics(rapier, 0, -9.81f); p.Add(0, -0.5f, 100, 1, isFixed: true); var all = new List<long>(); int wide = count == 20 ? 4 : 10;
            for (int i = 0; i < count; i++) all.Add(p.Add(i % wide * 1.1f, i / wide * 1.05f + 0.6f, 1, 1)); all.Add(p.Add(1.7f, count / wide * 1.05f + 7, 1.5f, bounce: 0.5f));
            yield return one("rapier, " + (count + 1) + " bodies, a step and all places", i => { p.Step(); foreach (long b in all) p.Place(b, out float x, out float y, out float angle); });
        }
        foreach (string way in new[] { "game", "game-lowered", "game-swept" })
        {
            Instance k = Begin(new Module(File_(way)), way != "game", new Store(new Limits { Fuel = 2000000000, Bytes = 256 << 20 })); if (k.Export("_initialize") != null) k.Call("_initialize"); k.Call("begin", 1000); yield return one("kotlin, " + way + ", 1000 monsters, 100 move", i => k.Call("frame", 100));
        }
        var l = new Layout(new Module(File_("yoga"))); long window = l.New(), part = 0; for (int i = 0; i < 25; i++) { long row = l.New(); l.Choose(row, "FlexDirection", Layout.Row); l.Set(row, "Height", 40); for (int k = 0; k < 3; k++) { part = l.New(); l.Set(part, "Width", 48); l.Put(part, row); } l.Put(row, window); }
        yield return one("yoga, 101 parts, one changed", i => { l.Set(part, "Width", 40 + i % 9); l.Do(window, 400, 4000); });
        var s = new Shaper(new Module(File_("harfbuzz")), File_("font")); yield return one("harfbuzz, a new line of 40 letters", i => s.Shape("The quick brown fox jumps over the dog " + i % 10));
        Sqlite db = Sqlite.Open(new Module(File_("sqlite"))); db.Run(Table); Fill(db); Statement ask = db.Prepare("SELECT name, power FROM item WHERE id = ?"); yield return one("sqlite, 5 lookups", i => { for (int k = 0; k < 5; k++) if (ask.Bind((i * 5 + k) * 41 % 10000 + 1).Next()) ask.Double(1); });
        yield return one("sqlite, one row changed by itself", i => db.Run("UPDATE item SET power = power + 1 WHERE id = ?", i * 7 + 1));
        QuickJs js = new QuickJs(); js.Give("log", x => null); Module m = new Module(File_("started100")); Imports im = js.AddTo(new Imports { MissingFunctionsTrap = true }); new Wasi().AddTo(im, m); js.Use(new Instance(m, im, new Store())); js.Run("function tick(i) { let s = 0; for (let k = 0; k < 100; k++) s += all[(i * 7 + k) % all.length].cost; return s }"); yield return one("quickjs, a function over 100 objects, by its text", i => js.Run("tick(" + i + ")"));
    }

    static void Fill(Sqlite db)
    {
        db.Together(() => { using (Statement add = db.Prepare("INSERT INTO item(name, power) VALUES(?, ?)")) for (int i = 0; i < 10000; i++) add.Run("sword " + i * 7919 % 10007, i * 0.5); });
    }
    static void Ask(string where, Sqlite db)
    {
        double sum = 0;
        using (Statement one = db.Prepare("SELECT name, power FROM item WHERE id = ?"))
        {
            Once(where + "1,000 lookups by number", () => { for (int i = 0; i < 1000; i++) if (one.Bind(i * 37 % 10000 + 1).Next()) sum += one.Double(1); });
            Many(where + "one lookup by number", 1000, i => { if (one.Bind(i * 41 % 10000 + 1).Next()) sum += one.Double(1); });
        }
        Many(where + "count of 10,000 rows with a rule", 5, i => db.Value("SELECT count(*) FROM item WHERE power > ?", 100 + i));
        Many(where + "the 20 strongest, by an index", 50, i => { if (db.Rows("SELECT name, power FROM item ORDER BY power DESC LIMIT 20").Count != 20) throw new Exception("not 20"); });
        Many(where + "one new row by itself", 30, i => db.Run("INSERT INTO item(name, power) VALUES(?, ?)", "new " + i, i));
        Many(where + "one row changed by itself", 30, i => db.Run("UPDATE item SET power = power + 1 WHERE id = ?", i * 97 + 1));
    }
    const string Table = "CREATE TABLE item(id INTEGER PRIMARY KEY, name TEXT, power REAL)", Index = "CREATE INDEX by_power ON item(power)";

    static void Database()
    {
        byte[] file = File_("sqlite"); long before = Held(); Module m = null; Many("sqlite: read and check the module", 3, i => m = new Module(file)); say("sqlite: the module holds " + MB(Held() - before)); before = Held();
        Sqlite db = null; Once("sqlite: open", () => db = Sqlite.Open(m)); db.Run(Table); Once("sqlite: 10,000 rows in one transaction", () => Fill(db)); Once("sqlite: an index on them", () => db.Run(Index)); Ask("sqlite: ", db);
        say("sqlite: the open database holds " + MB(Held() - before)); byte[] saved = null; Many("sqlite: save as bytes", 5, i => saved = db.Save()); say("sqlite: " + saved.Length + " bytes"); db.Dispose();
        Many("sqlite: open the bytes again, and the first lookup", 5, i => { using (Sqlite again = Sqlite.Open(m, saved)) again.Value("SELECT power FROM item WHERE id = 5"); });
    }

    static void InFile()
    {
        byte[] file = File_("sqlitefile"); Module m = null; Many("file: read and check the module", 3, i => m = new Module(file)); var wasi = new Module(File_("wasi")); string folder = Path.Combine(to, "db"); Directory.CreateDirectory(folder);
        var services = new Services { Folder = folder }; Sqlite db = null; Once("file: open a new one", () => db = Sqlite.OpenFile(m, wasi, services, "game.db")); db.Run(Table);
        Once("file: 10,000 rows in one transaction", () => Fill(db)); Once("file: an index on them", () => db.Run(Index)); Ask("file: ", db); Once("file: close", () => { db.Dispose(); services.Close(); });
        Many("file: open it again, and the first lookup", 5, i => { var s = new Services { Folder = folder }; using (Sqlite again = Sqlite.OpenFile(m, wasi, s, "game.db")) if ((double)again.Value("SELECT power FROM item WHERE id = 5000") < 1) throw new Exception("lost"); s.Close(); });
    }

    static void Text()
    {
        byte[] file = File_("harfbuzz"), font = File_("font"); long before = Held(); Module m = null; Many("harfbuzz: read and check the module", 3, i => m = new Module(file)); Shaper s = null; Many("harfbuzz: begin with a font of 757 KB", 3, i => s = new Shaper(m, font)); say("harfbuzz: module, font and shaper hold " + MB(Held() - before));
        foreach (var one in new[] { ("a word of 5 letters", "sword"), ("a line of 40 letters", "The quick brown fox jumps over the dogs."), ("an Arabic line of 40 letters", "السلام عليكم ورحمة الله وبركاته يا أصدقاء"), ("200 letters", string.Concat(Enumerable.Repeat("The quick brown fox jumps over the dogs.", 5))) })
            Many("harfbuzz: " + one.Item1, 100, i => { if (s.Shape(one.Item2).Length == 0) throw new Exception("nothing"); });
    }

    static void Windows()
    {
        byte[] file = File_("yoga"); Module m = null; Many("yoga: read and check the module", 3, i => m = new Module(file)); Layout l = null; Once("yoga: begin", () => l = new Layout(m));
        Func<int, long> make = rows =>
        {
            long window = l.New(); l.Edge(window, "Padding", Layout.All, 16);
            for (int i = 0; i < rows; i++) { long row = l.New(); l.Choose(row, "FlexDirection", Layout.Row); l.Set(row, "Height", 40); for (int k = 0; k < 3; k++) { long part = l.New(); if (k == 1) l.Set(part, "FlexGrow", 1); else l.Set(part, "Width", 48); l.Put(part, row); } l.Put(row, window); }
            return window;
        };
        foreach (int rows in new[] { 2, 25, 100 })
        {
            string what = "yoga: a window of " + (1 + rows * 4) + " parts, "; long window = 0; Once(what + "made", () => window = make(rows)); Many(what + "another width", 40, i => l.Do(window, 400 + i % 2 * 50, 4000));
            long more = l.New(); l.Put(more, window); Many(what + "one part changed", 40, i => { l.Set(more, "Height", 10 + i); l.Do(window, 400, 4000); }); l.Free(window);
        }
        say("yoga: done");
    }

    static void Bodies()
    {
        byte[] file = File_("rapier"); long before = Held(); Module m = null; Many("rapier: read and check the module", 3, i => m = new Module(file)); say("rapier: the module holds " + MB(Held() - before));
        foreach (int count in new[] { 20, 50, 100, 200 })
        {
            Physics p = null; var all = new List<long>(); before = Held();
            Once("rapier: a world with " + (count + 1) + " bodies", () =>
            {
                p = new Physics(m, 0, -9.81f); p.Add(0, -0.5f, 100, 1, isFixed: true); int wide = count == 20 ? 4 : 10;
                for (int i = 0; i < count; i++) all.Add(p.Add(i % wide * 1.1f, i / wide * 1.05f + 0.6f, 1, 1)); all.Add(p.Add(1.7f, count / wide * 1.05f + 7, 1.5f, bounce: 0.5f));
            });
            Many("rapier: a step with " + (count + 1) + " bodies, falling", 120, i => p.Step()); Many("rapier: a step with " + (count + 1) + " bodies, later", 180, i => p.Step());
            uint sum = 0; Many("rapier: all " + (count + 1) + " places", 20, i => { foreach (long one in all) { p.Place(one, out float x, out float y, out float angle); if (i == 0) foreach (float f in new[] { x, y, angle }) sum = sum * 31 + (uint)Bits.Of(f); } }); say("rapier: bits of the places " + sum.ToString("x8") + ", the world holds " + MB(Held() - before));
        }
    }

    static Instance Begin(Module m, bool isLowered, Store store) { var imports = new Imports(); if (isLowered) Lowered.AddTo(imports); new Wasi().AddTo(imports, m); return new Instance(m, imports, store); }
    static void Kotlin()
    {
        var results = new List<string>();
        foreach (bool lowered in new[] { false, true })
        {
            string w = lowered ? "kotlin, lowered: " : "kotlin, own collector: "; byte[] file = File_(lowered ? "game-lowered" : "game"); Module m = null; Many(w + "read and check", 5, i => m = new Module(file)); string result = "";
            foreach (int monsters in new[] { 1000, 10000 })
            {
                long before = Held(); var store = new Store(new Limits { Fuel = 2000000000, Bytes = 256 << 20 }); Instance one = null; string n = w + monsters + " monsters, ";
                if (monsters == 1000) { Many(w + "start", 5, i => { one = Begin(m, lowered, new Store()); if (one.Export("_initialize") != null) one.Call("_initialize"); one.Call("begin", 1); }); }
                one = Begin(m, lowered, store); if (one.Export("_initialize") != null) one.Call("_initialize"); Once(n + "made", () => one.Call("begin", monsters));
                if (monsters == 1000) { Function add = one.Function("add"); var given = new long[] { 3, 4 }; Once(w + "10,000 calls of add", () => { for (int i = 0; i < 10000; i++) add.Call(given); }); }
                foreach (int moving in new[] { 20, 100 })
                {
                    Pauses.Zero(); long last = 0; Many(n + moving + " of them move, a frame", 2000, i => last = one.Call("frame", moving)); result += last + " ";
                    say(n + moving + " move: " + Pauses.Count + " collections, longest " + F(Ms(Pauses.Longest)) + " ms, middle " + F(Ms(Pauses.Count == 0 ? 0 : Pauses.Sum / Pauses.Count)) + " ms");
                }
                say(n + "the store counts " + MB(store.BytesUsed) + ", C# holds " + MB(Held() - before)); GC.KeepAlive(one);
            }
            results.Add(result);
            var words = new Module(File_(lowered ? "words-lowered" : "words")); string said = null;
            Pauses.Zero(); Many(w + "20,000 words counted and sorted", 5, i => { var s = new StringBuilder(); var imports = new Imports(); if (lowered) Lowered.AddTo(imports); var wasi = new Wasi(); wasi.Write = (stream, b) => s.Append(Encoding.UTF8.GetString(b)); wasi.AddTo(imports, words); int code = Wasi.Run(new Instance(words, imports, new Store(new Limits { Fuel = 20000000000, Bytes = 256 << 20 }))); said = code + " " + s; });
            say(w + "words: " + Pauses.Count + " collections in 5 runs, longest " + F(Ms(Pauses.Longest)) + " ms"); results.Add(said);
        }
        say(results[0] == results[2] && results[1] == results[3] ? "kotlin: both give the same: " + results[0] : "WRONG kotlin: " + string.Join(" // ", results));
    }

    // Today's translation and one whose collector gives a page without a live object back whole, by turns.
    static void Sweep()
    {
        var results = new HashSet<string>();
        for (int turn = 0; turn < 2; turn++)
            foreach (string way in new[] { "lowered", "swept" })
            {
                Module m = new Module(File_("game-" + way)), words = new Module(File_("words-" + way)); string result = "";
                foreach (int monsters in new[] { 100, 1000, 10000 })
                {
                    Instance one = Begin(m, true, new Store(new Limits { Fuel = 2000000000, Bytes = 256 << 20 })); if (one.Export("_initialize") != null) one.Call("_initialize"); one.Call("begin", monsters); string n = "sweep, " + way + ": " + monsters + " monsters, 100 move";
                    Pauses.Zero(); long last = 0; Many(n + ", a frame", monsters == 10000 ? 500 : 2000, i => last = one.Call("frame", 100)); result += last + " "; say(n + ": longest pause " + F(Ms(Pauses.Longest)) + " ms, all of them " + F(Ms(Pauses.Sum)) + " ms");
                }
                Pauses.Zero(); Many("sweep, " + way + ": 20,000 words", 3, i => { var s = new StringBuilder(); Imports imports = Lowered.AddTo(new Imports()); var wasi = new Wasi(); wasi.Write = (stream, b) => s.Append(Encoding.UTF8.GetString(b)); wasi.AddTo(imports, words); Wasi.Run(new Instance(words, imports, new Store(new Limits { Fuel = 20000000000, Bytes = 256 << 20 }))); if (i == 0) result += s; }); say("sweep, " + way + ": words, longest pause " + F(Ms(Pauses.Longest)) + " ms"); results.Add(result);
            }
        say(results.Count == 1 ? "sweep: all give the same" : "WRONG sweep: " + string.Join(" // ", results));
    }

    static void Lower()
    {
        Module tool = null; byte[] t = File_("lower"); Many("lower: read and check the tool", 2, i => tool = new Module(t));
        foreach (string name in new[] { "game", "words" })
        {
            byte[] module = File_(name), made = null;
            Many("lower: " + name + ", " + module.Length / 1000 + " KB", 2, i =>
            {
                var one = new Instance(tool, null, new Store(new Limits { Bytes = 256 << 20, Fuel = 50000000 + 3000L * module.Length })); int at = (int)one.Call("room", module.Length); one.Memory.Write(at, module);
                long two = one.Call("lower", module.Length, 512, 0, 0); made = one.Memory.Read(one.Memory.ReadInt((int)two), one.Memory.ReadInt((int)two + 4)).ToArray();
            });
            say(made.AsSpan().SequenceEqual(File_(name + "-lowered")) ? "lower: the same file as on the computer" : "WRONG lower: another file, " + made.Length);
        }
    }

    static void Scripts()
    {
        const string Ask = "all.reduce((s, x) => s + x.cost, 0)"; byte[] plainFile = File_("quickjs"); int run = 0;
        foreach (int classes in new[] { 0, 10, 100, 400 })
        {
            string library = File.ReadAllText(Path.Combine(from, "library" + classes + ".js")), n = "quickjs, library of " + (library.Length + 500) / 1000 + " KB, "; byte[] startedFile = File_("started" + classes); object want = null;
            foreach (string way in new[] { "plain", "saved", "started" })
            {
                QuickJs scripts = null; Func<Module, Imports> imports = m => { scripts = new QuickJs(); scripts.Give("log", x => null); Imports i = scripts.AddTo(new Imports { MissingFunctionsTrap = true }); new Wasi().AddTo(i, m); return i; };
                Action<Instance> first = x => { x.Call("_initialize"); scripts.First(x); scripts.Run(library); }; Func<Store> store = () => new Store();
                string folder = null; Instance on = null; bool saved = false;
                Action<bool> start = fresh =>
                {
                    var loader = new Loader(folder, null); Module m = fresh ? loader.Keep("scripts", 1, way == "started" ? startedFile : plainFile) : loader.Find("scripts"); Imports i = imports(m);
                    if (way == "saved") { var s = new SavedStart(Path.Combine(folder, "state"), 1); on = s.Start(m, i, store, first); saved = s.WasSaved; if (s.WasSaved) scripts.Use(on); }
                    else { on = new Instance(m, i, store()); if (way == "plain") first(on); else scripts.Use(on); }
                };
                Many(n + way + ", first start", 3, k => { folder = Path.Combine(to, "js" + run++); Directory.CreateDirectory(folder); start(true); }); if (saved) throw new Exception("saved already");
                Many(n + way + ", later starts", 7, k => start(false)); if (way == "saved" && !saved) throw new Exception("not a saved start");
                object got = null; double best = 1e9, all = 0; for (int k = 0; k < 5; k++) { start(false); double t = Took(() => got = scripts.Run(Ask)); best = Math.Min(best, t); all += t; } say(n + way + ", its first script | middle " + F(all / 5) + " | best " + F(best));
                if (want == null) want = got; else if (!Equals(want, got)) say("WRONG " + n + way + ": " + got + " and not " + want);
                on = null; scripts = null; Held(); long before = Held(); start(false); Held(); say(n + way + ", holds " + MB(Held() - before) + ", files " + MB(Directory.GetFiles(folder).Sum(f => new FileInfo(f).Length))); GC.KeepAlive(on);
            }
        }
    }

    static void Checks()
    {
        Func<string, string> f = x => Path.Combine(from, x + ".bin"); var was = Console.Out; var said = new StringWriter();
        try
        {
            Console.SetOut(said); int a = 0, b = 0; double t, u;
            t = Took(() => a = ReadyProgram.Main(new[] { f("zstd"), f("markdown"), f("harfbuzz"), f("font"), f("rapier"), f("yoga"), f("oniguruma"), f("box2d"), f("webp") })); u = Took(() => b = SqliteProgram.Main(new[] { f("sqlite"), f("sqlitefile"), f("wasi"), Path.Combine(to, "checks") }));
            Console.SetOut(was);
            foreach (string line in said.ToString().Split('\n')) if (line.Trim() != "") say("sample: " + line.TrimEnd());
            say((a == 0 && b == 0 ? "samples: right" : "WRONG samples: " + a + " " + b) + ", " + (t / 1000).ToString("0.0") + " s and " + (u / 1000).ToString("0.0") + " s");
        }
        finally { Console.SetOut(was); }
    }
}
