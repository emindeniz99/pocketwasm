// What a programmer of a game meets by accident. accident ENGINES KNOWN PART [FOLDER]: numbers, dead, kotlin FILE.wasm, holds FILE.wasm or versions FOLDER. files FOLDER writes the files for guests.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using PocketWasm;

static class Program
{
    static Tests t;
    static string folder;
    static readonly Dictionary<string, Module> modules = new Dictionary<string, Module>();

    static string End(Action act)
    {
        try
        {
            act();
            return "";
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message.Split('\n')[0];
        }
    }

    static string Get(Func<object> f)
    {
        string r = "";
        string end = End(() => r = Convert.ToString(f() ?? "null", System.Globalization.CultureInfo.InvariantCulture));
        return end == "" ? r : end;
    }

    static ScriptHost New(Game game, string engine, long fuel = 500000000)
    {
        if (!modules.TryGetValue(engine, out Module module))
            modules[engine] = module = new Module(File.ReadAllBytes(Path.Combine(folder, engine + ".wasm")));
        var scripts = new ScriptHost().Add(game);
        var i = new Instance(
            module,
            new Wasi().AddTo(scripts.AddTo(new Imports()), module),
            new Store(new Limits { Fuel = fuel, Bytes = 64 << 20 })
        );
        i.Call("_initialize");
        scripts.Start(i);
        return scripts;
    }

    static void Numbers()
    {
        foreach (string engine in new[] { "quickjs", "lua" })
        {
            bool lua = engine == "lua";
            var game = new Game();
            ScriptHost s = New(game, engine);
            string Js(string code)
            {
                return lua
                    ? code.Replace("game.", "game:")
                        .Replace("game:id", "game.id")
                        .Replace("{points: ", "{points = ")
                        .Replace("id: ", "id = ")
                        .Replace("[", "{")
                        .Replace("]", "}")
                    : code;
            }
            string Do(string code)
            {
                game.Got = "";
                string end = End(() => s.Run(Js(code)));
                return game.Got != "" ? game.Got : end;
            }
            string name = engine + ": ",
                range = "should be a whole number from -2147483648 to 2147483647";
            foreach (string big in new[] { "2147483648", "3000000000", "9007199254740991", "-2147483649" })
            {
                t.Check(
                    name + big + " for an int",
                    Do("game.whole(" + big + ")").Contains("argument 1 " + range),
                    Do("game.whole(" + big + ")")
                );
                t.Check(
                    name + big + " for an int?",
                    Do("game.maybe(" + big + ")").Contains(range),
                    Do("game.maybe(" + big + ")")
                );
                t.Check(
                    name + big + " in a struct",
                    Do("game.shoot({points: " + big + ", id: 1})").Contains("points, " + range),
                    Do("game.shoot({points: " + big + ", id: 1})")
                );
                t.Check(
                    name + big + " in a list",
                    Do("game.many([1, " + big + "])").Contains(range),
                    Do("game.many([1, " + big + "])")
                );
            }
            t.Same(name + "10 / 2 for an int", Do("game.whole(10 / 2)"), "int 5");
            t.Check(name + "5 / 2 for an int", Do("game.whole(5 / 2)").Contains("whole number"));
            // The numbers of players and orders.
            foreach (long id in new[] { 9007199254740991, 9007199254740993, long.MaxValue, long.MinValue })
            {
                game.Id = id;
                string end = End(() =>
                    s.Run(Js(lua ? "local x = game.id game.id = x" : "{ const x = game.id; game.id = x }"))
                );
                t.Same(name + "the long " + id + " there and back", game.Id + end, id + "");
                t.Same(
                    name + "the long " + id + " in a struct",
                    Do("game.shoot({points: 1, id: game.id})"),
                    "shot 1 " + id
                );
                t.Note(
                    name
                        + id
                        + " + 1: "
                        + Get(() => s.Run(lua ? "return game.id + 1" : "game.id + 1"))
                        + "; as text "
                        + Get(() => s.Run(lua ? "return 'id' .. game.id" : "'id' + game.id"))
                        + (
                            lua
                                ? ""
                                : "; JSON "
                                    + Get(() => s.Run("JSON.stringify({ id: game.id })"))
                                    + "; === itself written in the script "
                                    + Get(() => s.Run("game.id === " + id))
                        )
                );
            }
            t.Note(
                name
                    + "the script's own 9007199254740993 for a long: "
                    + Do("game.shoot({points: 1, id: 9007199254740993})")
            );
            t.Note(
                name
                    + "9007199254740993 for a double: "
                    + Do("game.exact(9007199254740993)")
                    + "; 16777217 for a float: "
                    + Do("game.rough(16777217)")
                    + "; 1e39 for a float: "
                    + Do("game.rough(1e39)")
            );
            // What the game gets back.
            string three = lua ? "return 3000000000" : "3000000000",
                small = lua ? "return 30" : "30";
            t.Same(
                name + "3000000000 with Convert.ToInt32",
                Get(() => Convert.ToInt32(s.Run(three))).Split(':')[0],
                "OverflowException"
            );
            t.Note(
                name
                    + "30 as (int) "
                    + Get(() => (int)s.Run(small)).Split(':')[0]
                    + ", as (long) "
                    + Get(() => (long)s.Run(small)).Split(':')[0]
                    + ", as (double) "
                    + Get(() => (double)s.Run(small)).Split(':')[0]
                    + "; 3000000000 as (int)(double) "
                    + Get(() =>
                        (int)
                            (double)
                                s.Run(
                                    "3000000000" == "" ? ""
                                    : lua ? "return 3000000000.0"
                                    : three
                                )
                    )
            );
            string wrap = lua ? "return 9223372036854775807 + 1" : "9223372036854775807n + 1n";
            t.Note(name + "the largest long + 1: " + Get(() => s.Run(wrap)));
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference Spawn(Game game, ScriptHost s, string code)
    {
        game.Ada = new Hero();
        s.Run(code);
        var r = new WeakReference(game.Ada);
        UnityObject.Destroy(game.Ada);
        game.Ada = null;
        return r;
    }

    static bool IsAlive(WeakReference r)
    {
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        return r.IsAlive;
    }

    static void Dead()
    {
        foreach (string engine in new[] { "quickjs", "lua" })
        {
            bool lua = engine == "lua";
            string name = engine + ": ";
            string Code(string js)
            {
                return lua
                    ? js.Replace("game.", "game:")
                        .Replace("hero.w", "hero:w")
                        .Replace("hero.heal", "hero:heal")
                        .Replace("null", "nil")
                        .Replace("?", " and ")
                        .Replace(" : ", " or ")
                        .Replace("===", "==")
                    : js;
            }
            string give = lua ? "return " : "";
            var game = new Game();
            ScriptHost s = New(game, engine);
            s.Run(Code("hero = game.find()"));
            UnityObject.Destroy(game.Ada);
            t.Check(
                name + "a destroyed hero whose method uses Unity",
                Get(() => s.Run(give + Code("hero.where()"))).Contains("the game has destroyed this Hero"),
                Get(() => s.Run(give + Code("hero.where()")))
            );
            t.Same(name + "the script goes on after that", Get(() => s.Run(give + "1 + 1")), "2");
            t.Check(
                name + "a destroyed hero whose method uses only C#",
                Get(() => s.Run(give + Code("hero.heal(1)"))).Contains("the game has destroyed this Hero"),
                Get(() => s.Run(give + Code("hero.heal(1)")))
            );
            // In C# the same line says that there is none.
            t.Same(name + "C#: game.Find() == null", game.Find() == null, true);
            t.Same(
                name + "a method that gives a destroyed hero gives none",
                Get(() => s.Run(give + Code("game.find() === null"))),
                "True"
            );
            s.Run(Code("game.take(hero)"));
            t.Same(name + "a destroyed hero as an argument", game.Got, "a destroyed one");

            // Who holds it.
            WeakReference held = Spawn(game, s, Code("hero = game.find()"));
            t.Note(
                name + "a destroyed hero that a script still has is " + (IsAlive(held) ? "kept" : "gone") + " in C#"
            );
            s.Run("hero = " + (lua ? "nil" : "null"));
            t.Note(name + "right after the script forgot it: " + (IsAlive(held) ? "kept" : "gone"));
            int frames = 0;
            for (; frames < 2000 && IsAliveNow(held); frames++)
            {
                s.Update();
                s.Run(lua ? "local x = { 1, 2 }" : "[1, 2]");
                if (frames % 50 == 0)
                    IsAlive(held);
            }
            t.Check(
                name + "it goes some frames after the script forgot it",
                !IsAlive(held),
                "kept for 2,000 frames with a small script in each"
            );
            t.Note(name + "after " + frames + " frames");
            // A level with a thousand heroes, again and again.
            string end = End(() =>
            {
                for (int level = 0; level < 30; level++)
                    s.Run(
                        lua
                            ? "all = {} for i = 1, 1000 do all[i] = game:find() end"
                            : "all = []; for (let i = 0; i < 1000; i++) all.push(game.find())"
                    );
            });
            game.Ada = new Hero();
            end += End(() =>
            {
                for (int i = 0; i < 40000; i++)
                {
                    game.Ada = new Hero();
                    if (i % 100 == 0)
                        s.Run(lua ? "last = nil" : "last = null");
                    s.Run(lua ? "last = game:find()" : "last = game.find()");
                }
            });
            t.Same(name + "40,000 heroes one after the other", end, "");
            t.Check(name + "how many of them C# keeps", s.Objects < 12600, s.Objects + "");
            t.Note(name + s.Objects + " of them are kept");

            // The engine goes back after an endless script. What the script got since then is let go.
            game = new Game();
            s = New(game, engine, 20000000);
            s.Run(
                lua
                    ? "hero = nil function use() return hero.hp end"
                    : "var hero = null; function use() { return hero.hp }"
            );
            s.Checkpoint();
            s.Run(Code("hero = game.find()"));
            t.Check(
                name + "an endless script is stopped",
                End(() => s.Run(lua ? "while true do end" : "for (;;) {}")).Contains("stopped")
            );
            t.Check(
                name + "then the script has what it had at Checkpoint",
                Get(() => s.Call("use")).Contains(lua ? "nil value" : "null"),
                Get(() => s.Call("use"))
            );
            // And one that it held then.
            game = new Game();
            s = New(game, engine, 20000000);
            s.Run(
                lua
                    ? "hero = game:find() function use() return hero.hp end"
                    : "var hero = game.find(); function use() { return hero.hp }"
            );
            s.Checkpoint();
            s.Run("hero = " + (lua ? "nil" : "null"));
            End(() => s.Run(lua ? "while true do end" : "for (;;) {}"));
            t.Same(name + "a hero from before Checkpoint is there again", Get(() => s.Call("use")), "7");
        }
    }

    static bool IsAliveNow(WeakReference r)
    {
        return r.IsAlive;
    }

    // ---- Kotlin

    static Instance Plugin(Module module, Game game, out GuestHost host, bool main = true)
    {
        host = new GuestHost();
        var i = new Instance(
            module,
            new Wasi().AddTo(game.AddTo(new Imports(), host), module),
            new Store(new Limits { Fuel = 2000000000, Bytes = 64 << 20 })
        );
        if (main)
            Wasi.Run(i);
        return i;
    }

    static void Kotlin(string file)
    {
        var module = new Module(File.ReadAllBytes(file));
        var game = new Game { Id = 41 };
        Instance i = Plugin(module, game, out GuestHost host);
        string Do(string f, params long[] a)
        {
            return Get(() => i.Call(f, a));
        }
        t.Same("objects that are closed", Do("closes", 100000) + ", " + host.Objects, "700000, 0");
        t.Same("lists of objects that are closed", Do("lists", 20000) + ", " + host.Objects, "420000, 0");
        t.Same("close twice", Do("twice"), "1");
        t.Same(
            "an object lent in a struct is still ours",
            Do("strikes") + " " + game.Got + " " + host.Objects,
            "7 strike 5 0"
        );
        t.Note("two times the same hero with ==: " + Do("same"));
        t.Same("texts of all kinds there and back: how many are wrong", Do("texts"), "0");
        t.Same("half a letter", Do("half"), "3");
        t.Same("a refusal that is caught", Do("caught"), "1");
        t.Same("a value of the file", Do("counts") + " " + Do("started"), "11 42");

        // The room for arguments, with calls in calls.
        var market = new Market(i);
        game.Inside = () => { };
        t.Same("what the plugin offers", market.Greet("Ada").Length + " " + market.Price("sword"), "2010 30");
        t.Same("its error", Get(() => market.Price("axe")), "GuestFailed: no axe");
        int deep = 0;
        bool good = true;
        game.Inside = () =>
        {
            if (deep++ < 5)
                good &= market.Greet("n" + deep).StartsWith("hello n");
        };
        t.Same("a text of the plugin while the game calls it back five deep", Do("texts") + " " + good, "0 True");
        game.Inside = null;
        Execution waits = i.Begin("waits");
        bool done = waits.Run(100000000);
        for (int k = 0; k < 50; k++)
            market.Greet("other " + k);
        game.Asked.SetResult("the answer");
        for (int k = 0; k < 10 && !done; k++)
        {
            host.Update();
            done = waits.Run(100000000);
        }
        t.Same("an answer after fifty other calls", done ? waits.Result + "" : "none", "1");
        Do("work", 1000);
        long before = i.Store.BytesUsed;
        t.Same("a long day", Do("work", 30000), "60000");
        t.Check(
            "its memory stays",
            i.Store.BytesUsed - before < 1 << 20,
            (i.Store.BytesUsed - before) / 1024 + " KB more"
        );

        // What goes wrong, and what the programmer reads.
        void Says(string name, string f, params string[] words)
        {
            i = Plugin(module, game, out host);
            string says = Do(f);
            t.Check(name, words.All(says.Contains), says);
        }
        Says("a hero that is closed says so", "late", "closed");
        Says("a refusal that nobody catches says why", "refused", "no price");
        Says("an exception of Kotlin says its words", "throws", "my own words");
        t.Note("a place behind the end of a list: " + Do("broken"));
        i = Plugin(module, game, out host);
        string reads = Get(() => i.Call("reads", 20000));
        t.Check(
            "game.boss.hp in each frame, which leaves an object open each time",
            !reads.StartsWith("WasmTrap"),
            "after " + host.Objects + " frames: " + reads
        );
        i = Plugin(module, game, out host);
        Do("keep");
        UnityObject.Destroy(game.Ada);
        Do("gives");
        t.Same("a destroyed hero that a plugin gives back", game.Got, "a destroyed one");
        game.Ada = new Hero();

        // Without main.
        i = Plugin(module, game, out host, false);
        market = new Market(i);
        string first = Get(() => market.Greet("x"));
        t.Check(
            "who forgets Wasi.Run hears what is missing",
            first.Contains("main") || first.Contains("market"),
            first
        );
        i = Plugin(module, game, out host, false);
        t.Note("values of the file without main: " + Do("counts") + " " + Do("started"));

        // Objects with garbage collection are in no state. The message has to say so, for WasmSavedStart shows it at each start.
        i = Plugin(module, game, out host);
        string save = End(() => i.Save());
        t.Check(
            "Save of a plugin in Kotlin says why it does not work",
            save.Contains("garbage") || save.Contains("objects"),
            save
        );
    }

    // A state of a compiled plugin with a hero in it, taken by a game that has met others first.
    static void Holds(string file)
    {
        var module = new Module(File.ReadAllBytes(file));
        Instance New(Game game, byte[] state = null)
        {
            Imports imports = game.AddTo(new Imports(), new GuestHost());
            return state == null ? new Instance(module, imports) : Instance.FromState(state, module, imports);
        }
        var ada = new Game { Ada = new Hero { Hp = 100 } };
        Instance i = New(ada);
        i.Call("keep");
        t.Same("a plugin that keeps a hero", i.Call("uses"), 100L);
        byte[] state = i.Save();
        var game = new Game { Ada = new Hero { Hp = 1 } };
        i = New(game, state);
        string alone = Get(() => i.Call("uses"));
        t.Check("a hero out of a saved state, in a game that gave none yet", alone.StartsWith("WasmTrap"), alone);
        i = New(game, state);
        i.Call("meets");
        string other = Get(() => i.Call("uses"));
        t.Check(
            "a hero out of a saved state, when the game gave another one since",
            other.StartsWith("WasmTrap"),
            "the plugin's hero had 100 hp, and this one has " + other + ": another hero, without a word"
        );
    }

    // ---- a state of an engine from before, for each next version of the class. versions.sh wrote what they said.

    static void Versions(string said)
    {
        // Those whose members have other numbers or names than before.
        var refused = new HashSet<string>(
            "gone renamed order added result-later hero-order hidden field-order field-renamed field-added later".Split(
                ' '
            )
        );
        t.Same("17 versions in two engines", Directory.GetFiles(said).Length, 34);
        foreach (string file in Directory.GetFiles(said).OrderBy(f => f, StringComparer.Ordinal))
        {
            string name = Path.GetFileName(file),
                version = name.Substring(0, name.LastIndexOf('-'));
            var lines = File.ReadAllLines(file)
                .ToDictionary(l => l.Substring(0, l.IndexOf(' ')), l => l.Substring(l.IndexOf(' ') + 1));
            bool isRefused = refused.Contains(version);
            t.Check(
                name + ": a state of before is " + (isRefused ? "refused" : "taken"),
                isRefused
                    ? lines["state"].StartsWith("WasmTrap: the engine was started for another version")
                    : lines["state"] == "taken",
                lines["state"]
            );
            t.Check(
                name + ": a saved start " + (isRefused ? "begins anew" : "goes on"),
                lines["start"] == (isRefused ? "anew" : "from the file"),
                lines["start"]
            );
            t.Check(
                name + ": who forgets Use hears it",
                lines["without"].Contains("call Start or StartRestored"),
                lines["without"]
            );
            if (!isRefused)
                foreach (string what in new[] { "act", "heal", "best" })
                    if (version != "same" && !version.StartsWith("enum"))
                        t.Note(name + " " + what + ": " + lines[what]);
            if (version == "same")
                t.Same(
                    name + ": all goes on",
                    lines["act"]
                        + ", "
                        + lines["heal"]
                        + " "
                        + lines["best"]
                        + " "
                        + lines["cost"]
                        + " "
                        + lines["level"],
                    "1 did sell 5;, 8 30 4 low"
                );
            if (version == "same")
                t.Check(
                    name + ": a hero that the state held is gone, and says so",
                    lines["old"].Contains("let go"),
                    lines["old"]
                );
        }
    }

    static int Main(string[] a)
    {
#if GUEST_FILES
        if (a[0] == "files")
        {
            PocketWasm.Generated.GuestFiles.Write(a[1]);
            return 0;
        }
#endif
        folder = a[0];
        t = new Tests(a[1], "accident-" + a[2]);
        if (a[2] == "numbers")
            Numbers();
        else if (a[2] == "dead")
            Dead();
        else if (a[2] == "kotlin")
            Kotlin(a[3]);
        else if (a[2] == "holds")
            Holds(a[3]);
        else
            Versions(a[3]);
        return t.Done();
    }
}
