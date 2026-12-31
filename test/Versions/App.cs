// One version of the core and its game. write FOLDER ENGINES: leaves every kind of file that a phone or a server keeps. read FOLDER ENGINES: takes what another version left, and says of each: right, anew (it was known as foreign, and why), or WRONG.
using System;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;

[Guest]
public partial class Hero
{
    public int Hp { get; set; } = 7;

    public int Heal(int by) => Hp += by;
}

[Guest("game")]
public partial class Game
{
    [GuestHidden]
    public Hero Ada = new Hero();

    public Hero Find() => Ada;

    public string Say(string text, int count, double half, bool yes) => text + " " + count + " " + half + " " + yes;

    public long Big() => 1L << 40;

    public int[] Row(int[] x) => x.Select(i => i + 1).ToArray();
}

static class App
{
    static string folder,
        engines;
    static int wrong;

    static void Says(string what, string got, string want = "right")
    {
        bool isGood = got == want || got.StartsWith("anew");
        if (!isGood)
            wrong++;
        Console.WriteLine((isGood ? "  " : "WRONG ") + what + ": " + got);
    }

    static string Try(Func<string> act)
    {
        try
        {
            return act();
        }
        catch (Exception e)
        {
            return (e is WasmTrap || e is IOException ? "anew, " : "an exception that nobody expects, ")
                + e.GetType().Name
                + ": "
                + e.Message.Split('\n')[0];
        }
    }

    static string At(string name) => Path.Combine(folder, name);

    static byte[] Module_(string name) => File.ReadAllBytes(Path.Combine(engines, name + ".wasm"));

    // ---- a plain module: globals, a table, the memory, dropped segments, a reference of the game

    static Instance Plain(string name, byte[] state = null)
    {
        var module = new Module(Module_(name));
        var imports = new Imports().Add("game", "seven", ":i", c => 7);
        return state == null
            ? new Instance(module, imports, new Store())
            : Instance.FromState(state, module, imports, new Store());
    }

    // The module looks at itself: 0, or the number of the first thing that is not as "change" left it.
    static string Looks(Instance i) =>
        i.Call("looks") is long n && n == 0 ? "right" : "number " + i.Call("looks") + " is another one";

    static readonly string[] plain = { "plain", "vector", "outside", "inside" };

    // ---- an engine for scripts

    static ScriptHost Scripts(string engine, out Module module, out Imports imports)
    {
        var s = new ScriptHost().Add(new Game());
        module = new Module(Module_(engine));
        imports = s.AddTo(new Imports());
        new Wasi().AddTo(imports, module);
        return s;
    }

    static string Asks(ScriptHost s, bool lua)
    {
        object got = s.Run(
            lua
                ? "local r = game.row({1, 2}) return game.say('a', 3, 1.5, true) .. ' ' .. game.find():heal(2) .. ' ' .. math.tointeger(game.big()) .. ' ' .. r[2] .. ' ' .. kept"
                : "game.say('a', 3, 1.5, true) + ' ' + game.find().heal(2) + ' ' + game.big() + ' ' + game.row([1, 2])[1] + ' ' + kept"
        );
        return got + "" == "a 3 1.5 True 9 1099511627776 3 yes" ? "right" : "" + got;
    }

    static string Engine(string file, string start, out bool wasSaved)
    {
        bool lua = file.StartsWith("lua");
        ScriptHost s = Scripts(file, out Module module, out Imports imports);
        void First(Instance i)
        {
            if (module.ExportNames.Contains("_initialize"))
                i.Call("_initialize");
            s.Start(i);
            s.Run(lua ? "kept = 'yes'" : "var kept = 'yes'");
        }
        Func<Store> store = () => new Store(new Limits { Fuel = 100000000, Bytes = 64 << 20 });
        wasSaved = false;
        if (start == null)
            First(new Instance(module, imports, store()));
        else
        {
            var saved = new SavedStart(start, 1);
            saved.Start(module, imports, store, First, s.StartRestored);
            wasSaved = saved.WasRestored;
        }
        return Asks(s, lua);
    }

    // The start uses a text of the game, and the next version of the game has another one.
    static string Library()
    {
        string got = "";
        foreach (string text in new[] { "one", "one", "two" })
        {
            var start = new SavedStart(At("library"), SavedStart.VersionOf(text));
            var module = new Module(Module_("plain"));
            Instance i = start.Start(
                module,
                new Imports().Add("game", "seven", ":i", c => 7),
                () => new Store(),
                x => x.Memory.Write(8, Encoding.UTF8.GetBytes(text))
            );
            got += Encoding.UTF8.GetString(i.Memory.Read(8, 3)) + (start.WasRestored ? " saved " : " ");
        }
        return got == "one one saved two " ? "right" : got;
    }

    // ---- what tools/scripts and tools/lower made

    static string Event()
    {
        string said = "";
        object question = null;
        PocketWasm.Scripts.JzScript script = null;
        script = new PocketWasm.Scripts.JzScript(
            new Module(Module_("event")),
            new System.Collections.Generic.Dictionary<string, Func<object[], object>>
            {
                { "part", x => x[0] + "" == "answer" && x[1] + "" == "ok" ? 1.0 : 0.0 },
                { "say", x => (said += x[0] + "|" + x[1] + "|" + x[2]) + "!" },
                { "bytes", x => (double)((byte[])x[0]).Sum(b => b) },
                {
                    "ask",
                    x =>
                    {
                        question = x[1];
                        return null;
                    }
                },
            }
        );
        script.Start();
        string got = script.Call("start", "{\"name\":\"Ada\",\"list\":[1,2,3.5]}", null) + "";
        script.Answer(question, "an answer with é in it");
        string want = "{\"back\":\"Ada é 3|2.5|True!\",\"sum\":253,\"last\":3.5,\"none\":true}";
        return got != want ? got
            : script.Call("hears") + "" != "ok|answer with é in it" ? "hears " + script.Call("hears")
            : script.Call("short") + "" != "ok" ? "short: " + script.Call("short")
            : "right";
    }

    static string Heap()
    {
        var imports = new Imports();
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
        Lowered.AddTo(imports);
#endif
        long got = new Instance(new Module(Module_("heap")), imports, new Store(new Limits { Bytes = 16 << 20 })).Call(
            "work"
        );
        return got == 1501500 ? "right" : got + "";
    }

    // ---- files of a program

    static Services Files(string name)
    {
        Directory.CreateDirectory(At(name));
        return new Services { Files = new Module(Module_("files")), Folder = At(name) };
    }

    static int Main(string[] a)
    {
        folder = a[1];
        engines = a[2];
        // The engine of the other version, as a server still has it.
        string others = a.Length > 3 ? a[3] : null;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        if (a[0] == "write")
        {
            foreach (string name in plain)
            {
                string end = Try(() =>
                {
                    Instance i = Plain(name);
                    i.Call("change");
                    File.WriteAllBytes(At(name + ".state"), i.Save());
                    new Loader(folder, null).Keep("kept-" + name, 1, Module_(name));
                    return "right";
                });
                Console.WriteLine("  leaves " + name + ": " + end);
            }
            foreach (string engine in new[] { "lua", "quickjs" })
                Console.WriteLine(
                    "  leaves " + engine + ": " + Try(() => Engine(engine, At(engine + ".start"), out _))
                );
            Services s = Files("files");
            for (int i = 0; i < 40; i++)
                s.WriteFile("notes/" + i % 9, Encoding.UTF8.GetBytes("note " + i));
            s.Close();
            return 0;
        }
        foreach (string name in plain)
        {
            if (File.Exists(At(name + ".state")))
                Says("the state of " + name, Try(() => Looks(Plain(name, File.ReadAllBytes(At(name + ".state"))))));
            Says(
                "the kept module " + name,
                Try(() =>
                {
                    // What the game does when it is not there: it downloads.
                    Module m = new Loader(folder, null).Find("kept-" + name, 1, 1);
                    if (m == null)
                        return "anew, none that this version takes";
                    // The same file as a download.
                    string end = Try(() => new Module(Module_(name)) + "");
                    if (end.StartsWith("anew"))
                        return "taken, and a download is refused: " + end;
                    var i = new Instance(m, new Imports().Add("game", "seven", ":i", c => 7), new Store());
                    i.Call("change");
                    // The game has begun, and nobody downloads another one now.
                    if (name == "inside")
                        try
                        {
                            i.Call("later", 4);
                        }
                        catch (WasmTrap e)
                        {
                            return "taken, and ends in the middle of the game: " + e.Message;
                        }
                    return Looks(i);
                })
            );
        }
        foreach (string engine in new[] { "lua", "quickjs" })
        {
            bool wasSaved = false;
            string got = Try(() => Engine(engine, At(engine + ".start"), out wasSaved));
            Says("the saved start of " + engine, got == "right" && !wasSaved ? "anew, by itself" : got);
        }
        if (File.Exists(Path.Combine(engines, "event.wasm")))
        {
            Says("an event", Try(Event));
            Says("a translated module with objects", Try(Heap));
        }
        Says("another library in a saved start", Try(Library));
        Says(
            "files of Services",
            Try(() =>
            {
                Services s = Files("files");
                string all = string.Join(
                    "|",
                    s.FileNames()
                        .Where(n => n.Contains("/"))
                        .OrderBy(n => n)
                        .Select(n => Encoding.UTF8.GetString(s.ReadFile(n)))
                );
                s.WriteFile("notes/0", Encoding.UTF8.GetBytes("note 36"));
                s.Close();
                return all == "note 36|note 37|note 38|note 39|note 31|note 32|note 33|note 34|note 35" ? "right" : all;
            })
        );
        if (others != null)
        {
            engines = others;
            foreach (string engine in new[] { "lua", "quickjs" })
                Says("the engine of the other version, " + engine, Try(() => Engine(engine, null, out _)));
            string to = Path.GetFileName(others) + ".files";
            Says(
                "files.wasm of the other version",
                Try(() =>
                {
                    Services s = Files(to);
                    s.WriteFile("a", new byte[] { 1, 2, 3 });
                    s.Close();
                    s = Files(to);
                    string r =
                        s.ReadFile("a")?.Length == 3 && s.FileNames().Length == 1 ? "right" : "not what was written";
                    s.Close();
                    return r;
                })
            );
        }
        return wrong;
    }
}
