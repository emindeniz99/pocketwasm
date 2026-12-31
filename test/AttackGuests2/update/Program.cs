// FOLDER KNOWN: a new version of a plugin or script while the old one is in use. files FOLDER writes game.wit. app FOLDER FILE: the next version of the app goes on from a state that this one saved.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using PocketWasm;

static class Program
{
    static string folder;
    static Tests tests;
    static readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>();

    static byte[] Bytes(string name)
    {
        return files.TryGetValue(name, out byte[] b)
            ? b
            : files[name] = File.ReadAllBytes(Path.Combine(folder, name + ".wasm"));
    }

    static readonly Dictionary<string, Module> modules = new Dictionary<string, Module>();

    static Module Of(string name)
    {
        return modules.TryGetValue(name, out Module m) ? m : modules[name] = new Module(Bytes(name));
    }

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

    // ---- a plugin, as the page starts it

    static Instance Plugin(int version, Game game, GuestHost host, Store store = null, Module module = null)
    {
        module = module ?? Of("plugin" + version);
        var p = new Instance(module, new Wasi().AddTo(game.AddTo(new Imports(), host), module), store ?? new Store());
        p.Call("_initialize");
        return p;
    }

    static bool Finish(Execution x, GuestHost host)
    {
        for (int i = 0; i < 1000 && !x.Run(1000000); i++)
            host.Update();
        return x.IsDone;
    }

    static void Plugins()
    {
        // Each version with a store and a host of its own.
        var game = new Game();
        GuestHost one = new GuestHost(),
            two = new GuestHost();
        Instance v1 = Plugin(1, game, one);
        v1.Call("earn", 37);
        int hero = (int)v1.Call("hire");
        Execution waits = v1.Begin("event");
        waits.Run(1000000);
        Execution middle = v1.Begin("spin", 1000000);
        middle.Run(1000);
        Instance v2 = Plugin(2, game, two);
        tests.Same("version 2 while a call of version 1 waits and one stands in the middle", v2.Call("version"), 2L);
        tests.Check("an object of version 1 for version 2", End(() => v2.Call("heal", hero)).Contains("no Hero"));
        Execution also = v2.Begin("event");
        also.Run(1000000);
        game.Asked[1].SetResult("two");
        game.Asked[0].SetResult("one");
        tests.Check("version 2 gets its answer", Finish(also, two));
        tests.Check("version 1 comes to its end", Finish(middle, one) && Finish(waits, one));
        tests.Same("each has its own answer", string.Join("|", game.Said), "2 two, gold 5, hp 0|1 one, gold 42, hp 11");
        tests.Same("nothing waits in version 1 then", one.IsWaiting, false);

        // What it kept, and what version 2 knows more.
        v1.Call("save");
        tests.Same("version 2 takes the state of version 1", v2.Call("load"), 4201L);
        v2.Call("save");
        tests.Same("version 1 takes the state of version 2", v1.Call("load"), 4201L);

        // Functions that come and go.
        string end = End(() => v2.Call("old"));
        tests.Check("a function that version 2 does not have", end.StartsWith("WasmTrap") && end.Contains("old"), end);

        // Version 3 ends at its start. Version 1 plays on.
        v1 = Plugin(1, game = new Game(), one = new GuestHost());
        v1.Call("earn", 1);
        waits = v1.Begin("event");
        waits.Run(1000000);
        end = End(() => Plugin(3, game, new GuestHost()));
        tests.Check("a version that ends at its start", end.StartsWith("WasmTrap"), end);
        game.Asked[0].SetResult("still");
        tests.Check("version 1 after that", Finish(waits, one));
        tests.Same("what version 1 says", game.Said.Last(), "1 still, gold 6, hp 0");

        // A state of version 1 for the module of version 2.
        byte[] state = v1.Save();
        end = End(() =>
            Instance.FromState(state, Of("plugin2"), new Wasi().AddTo(game.AddTo(new Imports()), Of("plugin2")))
        );
        tests.Check("the memory of version 1 for version 2", end.Contains("not one of this module"), end);

        // Version 1 asks the game to take the next one, in the middle of a call.
        game = new Game();
        v1 = Plugin(1, game, new GuestHost());
        Instance next = null;
        game.Reload = () => next = Plugin(2, game, new GuestHost());
        tests.Same(
            "a new version in the middle of a call of the old one",
            v1.Call("swap") + " " + next?.Call("version"),
            "5 2"
        );
    }

    // One store for all versions, and one host.
    static void OneStore()
    {
        var game = new Game();
        var store = new Store();
        Instance v1 = Plugin(1, game, new GuestHost(), store);
        Execution middle = v1.Begin("spin", 1000000);
        middle.Run(1000);
        string end = End(() => Plugin(2, game, new GuestHost(), store).Call("version"));
        tests.Check("version 2 in the store of a paused version 1 says why not", end.Contains("another store"), end);
        // How often a game can update until its store is full.
        store = new Store();
        int swaps = 0;
        for (end = ""; swaps < 1000 && end == ""; swaps++)
            end = End(() => Plugin(1 + swaps % 2, game, new GuestHost(), store));
        tests.Check("1,000 updates in one store", end == "", "after " + (swaps - 1) + ": " + end);

        // The host of version 1 for version 2.
        var host = new GuestHost();
        v1 = Plugin(1, game, host);
        int hero = (int)v1.Call("hire");
        Instance v2 = null;
        end = End(() => v2 = Plugin(2, game, host));
        tests.Check(
            "a host that version 1 had is refused for version 2",
            end != "",
            (End(() => v2.Call("heal", hero)) == "" ? "version 2 heals the hero of version 1, " : "")
                + host.Objects
                + " object of version 1 stays"
        );
    }

    // ---- what stays

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference[] Leave(Game game, string kind)
    {
        if (kind == "plugin")
        {
            var host = new GuestHost();
            Instance p = Plugin(1, game, host);
            p.Call("hire");
            p.Begin("event").Run(1000000);
            p.Begin("spin", 1000000).Run(1000);
            return new[] { new WeakReference(p), new WeakReference(host), new WeakReference(p.Store) };
        }
        ScriptHost s = Scripts(game, kind == "lua", out Instance engine);
        s.Run(kind == "lua" ? Lua1 : Js1);
        s.Checkpoint();
        s.Call("event");
        s.Call("event");
        return new[] { new WeakReference(engine), new WeakReference(s), new WeakReference(engine.Store) };
    }

    static void Stays()
    {
        foreach (string kind in new[] { "plugin", "js", "lua" })
        {
            // The game lives on, with windows that nobody closes.
            var game = new Game();
            var all = new List<WeakReference>();
            for (int i = 0; i < 20; i++)
                all.AddRange(Leave(game, kind));
            for (int i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            int alive = all.Count(w => w.IsAlive);
            // The last one can stand on the stack still.
            tests.Check(
                "20 old versions that a game let go of in the middle, " + kind,
                alive <= 3,
                alive + " of " + all.Count + " stay"
            );
            tests.Check("the game has its windows still, " + kind, game.Asked.Count >= 20);
            GC.KeepAlive(game);
        }
    }

    // ---- scripts

    const string Js1 =
            @"const price = 5; let state = { gold: 5, heroes: [game.make()], id: 2n ** 60n, name: 'ä', none: null, list: [], sub: { a: [1, 2.5] } };
function version() { return 1 } function old() { return 1 }
function earn(n) { state.gold += n; return state.gold }
async function event() { const a = await game.ask('?'); state.heroes[0].heal(1); game.say(version() + ' ' + a + ' ' + state.gold + ' ' + state.heroes[0].hp) }
function save() { return state } function swap() { game.swap(); return state.gold }",
        Js2 =
            @"const price = 6; let state = { gold: 5, gems: 1 };
function version() { return 2 } function fresh() { return 2 }
async function event() { const a = await game.ask('?'); game.say(version() + ' ' + a + ' ' + state.gold) }
function load(s) { state = { gems: 1, ...s }; return [state.gold, state.gems, state.heroes[0].hp, typeof state.id, state.id === 2n ** 60n, state.name, state.none, Array.isArray(state.list), state.sub.a[1]].join() }
function show() { return 'gold ' + state.gold }",
        Lua1 =
            @"price = 5 state = { gold = 5, heroes = { game.make() }, id = 1 << 60, name = 'ä', list = {}, sub = { a = { 1, 2.5 } } }
function version() return 1 end function old() return 1 end
function earn(n) state.gold = state.gold + n return state.gold end
function event() local a = game.ask('?') state.heroes[1]:heal(1) game.say(version() .. ' ' .. a .. ' ' .. state.gold .. ' ' .. state.heroes[1].hp) end
function save() return state end function swap() game.swap() return state.gold end",
        Lua2 =
            @"price = 6 state = { gold = 5, gems = 1 }
function version() return 2 end function fresh() return 2 end
function event() local a = game.ask('?') game.say(version() .. ' ' .. a .. ' ' .. state.gold) end
function load(s) state = s state.gems = state.gems or 1 return table.concat({ string.format('%d', state.gold), state.gems, state.heroes[1].hp, math.type(state.id), tostring(state.id == 1 << 60), state.name, tostring(state.none), tostring(#state.list == 0), state.sub.a[2] }, ',') end
function show() return 'gold ' .. state.gold end";

    static ScriptHost Scripts(Game game, bool lua, out Instance engine, Store store = null)
    {
        Module module = Of(lua ? "lua" : "quickjs");
        var s = new ScriptHost().Add(game);
        Imports imports = s.AddTo(new Imports());
        if (!lua)
            new Wasi().AddTo(imports, module);
        engine = new Instance(module, imports, store ?? new Store(new Limits { Fuel = 200000000 }));
        if (module.ExportNames.Contains("_initialize"))
            engine.Call("_initialize");
        s.Start(engine);
        return s;
    }

    static void Script(bool lua)
    {
        string of = lua ? ", lua" : ", js",
            first = lua ? Lua1 : Js1,
            second = lua ? Lua2 : Js2;
        // An engine for each version.
        var game = new Game();
        ScriptHost v1 = Scripts(game, lua, out _);
        v1.Run(first);
        v1.Checkpoint();
        v1.Call("earn", 37);
        v1.Call("event");
        ScriptHost v2 = Scripts(game, lua, out _);
        v2.Run(second);
        tests.Same("version 2 while version 1 waits" + of, v2.Call("version"), 2.0);
        v2.Call("event");
        game.Asked[0].SetResult("one");
        game.Asked[1].SetResult("two");
        v2.Update();
        v1.Update();
        tests.Same("each has its own answer" + of, string.Join("|", game.Said), "2 two 5|1 one 42 11");
        tests.Same("nothing waits then" + of, v1.IsWaiting || v2.IsWaiting, false);
        object state = v1.Call("save");
        object got = null;
        string end = End(() => got = v2.Call("load", state));
        tests.Same(
            "the state of version 1 in version 2" + of,
            end + got,
            lua ? "42,1,11,integer,true,ä,nil,true,2.5" : "42,1,11,bigint,true,ä,,true,2.5"
        );
        tests.Same("a whole number of the state as a text" + of, v2.Call("show"), "gold 42");
        // Version 1 runs for ever after the change. It goes back to its own state, and version 2 sees nothing of it.
        end = End(() => v1.Run(lua ? "while true do end" : "for (;;);"));
        tests.Check("version 1 is stopped after the change" + of, end.Contains("stopped"), end);
        tests.Same("version 2 after that" + of, v2.Call("version") + " " + v1.Call("earn", 0), "2 5");

        // Version 1 asks for the next one in the middle of a call.
        game = new Game();
        v1 = Scripts(game, lua, out _);
        v1.Run(first);
        ScriptHost next = null;
        game.Reload = () =>
        {
            next = Scripts(game, lua, out _);
            next.Run(second);
        };
        tests.Same(
            "a new version in the middle of a call of the old one" + of,
            v1.Call("swap") + " " + next?.Call("version"),
            "5 2"
        );

        // Version 2 fails in the middle of its first lines, in an engine of its own: version 1 plays on.
        ScriptHost bad = Scripts(game, lua, out _);
        end = End(() => bad.Run(second + (lua ? " error('no')" : "; throw new Error('no')")));
        tests.Check("a version that fails at its start" + of, end.StartsWith("ScriptError"), end);
        tests.Same("version 1 after that" + of, v1.Call("earn", 1), 6.0);

        // The other way: version 2 into the engine of version 1. What a game sees then.
        end = End(() => v1.Run(second));
        tests.Note("version 2 in the engine of version 1" + of + ": " + (end == "" ? "runs" : end));
        tests.Note(
            "  version() is "
                + v1.Call("version")
                + ", old() of version 1: "
                + (End(() => v1.Call("old")) == "" ? "is there still" : "is gone")
        );
    }

    // ---- files

    static void Files()
    {
        string place = Path.Combine(Path.GetTempPath(), "update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(place);
        var loader = new Loader(place, null);
        var game = new Game();
        // As the page writes it: Find ?? Keep, then start.
        loader.Keep("event", 1, Bytes("plugin1"));
        tests.Check("version 1 is there", loader.Find("event", 1) != null);
        Module three = loader.Find("event", 3) ?? loader.Keep("event", 3, Bytes("plugin3"));
        string end = End(() => Plugin(3, game, new GuestHost(), null, three));
        tests.Check("version 3 ends at its start", end.StartsWith("WasmTrap"), end);
        // No network now.
        tests.Check(
            "version 1 is on the device when version 3 does not start",
            loader.Find("event", 1, 1) != null,
            "Keep of version 3 took the file of version 1 away, before anybody started version 3"
        );
        // A way that works: start it, and keep it then.
        loader.Keep("event", 1, Bytes("plugin1"), 1);
        three = loader.Read("event", 3, Bytes("plugin3"));
        End(() => Plugin(3, game, new GuestHost(), null, three));
        tests.Check(
            "version 1 stays when Read and a start come before Keep",
            loader.Find("event", 1) is Module m && End(() => Plugin(1, game, new GuestHost(), null, m)) == ""
        );
        Module two = loader.Read("event", 2, Bytes("plugin2"));
        tests.Same("a good version 2", End(() => Plugin(2, game, new GuestHost(), null, two)), "");
        loader.Keep("event", 2, Bytes("plugin2"));
        tests.Same(
            "version 2 is kept",
            Plugin(2, game, new GuestHost(), null, loader.Find("event", 1)).Call("version"),
            2L
        );

        // A saved start of version 1, and the module of version 2, and back.
        var saved = new SavedStart(Path.Combine(place, "start"), 1);
        long from(int version, out bool was)
        {
            Module module = Of("plugin" + version);
            Instance p = saved.Start(
                module,
                new Wasi().AddTo(game.AddTo(new Imports(), new GuestHost()), module),
                () => new Store(),
                i =>
                {
                    i.Call("_initialize");
                    i.Call("earn", version * 10);
                }
            );
            was = saved.WasRestored;
            return p.Call("version") * 1000 + p.Call("gold");
        }
        long a = from(1, out bool w1),
            b = from(1, out bool w2),
            c = from(2, out bool w3),
            d = from(2, out bool w4),
            e = from(1, out bool w5);
        tests.Same(
            "saved starts of 1, 1, 2, 2 and 1",
            $"{a} {b} {c} {d} {e} {w1} {w2} {w3} {w4} {w5}",
            "1015 1015 2025 2025 1015 False True False True False"
        );

        // A saved start with the library of a script: the module is the same, and only the script is new. The page says to raise the version.
        foreach (int version in new[] { 7, 8 })
        {
            var start = new SavedStart(Path.Combine(place, "library"), 7);
            ScriptHost s = null;
            Imports imports = null;
            void begin()
            {
                s = new ScriptHost().Add(game);
                imports = s.AddTo(new Imports());
            }
            begin();
            Instance engine = start.Start(
                Of("lua"),
                imports,
                () => new Store(),
                i =>
                {
                    i.Call("_initialize");
                    s.Start(i);
                    s.Run("function library() return " + version + " end");
                }
            );
            if (start.WasRestored)
                s.StartRestored(engine);
            if (version == 8)
                tests.Note(
                    "a new library with the old number of SavedStart: the engine has library " + s.Call("library")
                );
        }
        Console.WriteLine("  files in " + place);
    }

    // ---- the next version of the app

    static int App(string file)
    {
#if APP2
        tests = new Tests(Environment.GetEnvironmentVariable("KNOWN"), "app");
#endif
        foreach (bool lua in new[] { false, true })
        {
            var game = new Game();
            Module module = Of(lua ? "lua" : "quickjs");
            var s = new ScriptHost().Add(game);
            Imports imports = s.AddTo(new Imports());
            if (!lua)
                new Wasi().AddTo(imports, module);
            string path = file + (lua ? ".lua" : ".js"),
                buy = lua ? "function buy() return game.pay(30) end" : "function buy() { return game.pay(30) }";
            // As the page says: the game never says that its classes changed.
            var start = new SavedStart(path + ".start", 1);
            var again = new ScriptHost().Add(game);
            Imports its = again.AddTo(new Imports());
            if (!lua)
                new Wasi().AddTo(its, module);
            void begin()
            {
                start.Start(
                    module,
                    its,
                    () => new Store(),
                    i =>
                    {
                        if (module.ExportNames.Contains("_initialize"))
                            i.Call("_initialize");
                        again.Start(i);
                        again.Run(buy);
                    },
                    again.StartRestored
                );
            }
            begin();
#if APP1
            var engine = new Instance(module, imports);
            if (module.ExportNames.Contains("_initialize"))
                engine.Call("_initialize");
            s.Start(engine);
            s.Run(buy);
            File.WriteAllBytes(path, engine.Save());
#else
            tests.Same(
                "a saved start of the last version of the app, " + (lua ? "lua" : "js"),
                start.WasRestored + " " + again.Call("buy") + " " + game.Gold,
                "False paid 70"
            );
            again = new ScriptHost().Add(game);
            its = again.AddTo(new Imports());
            if (!lua)
                new Wasi().AddTo(its, module);
            begin();
            tests.Same(
                "the start after that, " + (lua ? "lua" : "js"),
                start.WasRestored + " " + again.Call("buy") + " " + game.Gold,
                "True paid 40"
            );
            object got = null;
            string end = End(() =>
            {
                s.StartRestored(Instance.FromState(File.ReadAllBytes(path), module, imports));
                got = s.Call("buy");
            });
            tests.Check(
                "a state that the last version of the app saved, " + (lua ? "lua" : "js"),
                end.Contains("another version of the game") && game.Gold == 40,
                "the script calls pay(30), and C# runs " + got + "(30): the player has " + game.Gold + " gold. " + end
            );
#endif
        }
#if APP2
        return tests.Done();
#else
        return 0;
#endif
    }

    static int Main(string[] a)
    {
        if (a[0] == "files")
        {
            PocketWasm.Generated.GuestFiles.Write(a[1]);
            return 0;
        }
        if (a[0] == "made")
            return Made.Try(a[1], a[2]);
        if (a[0] == "app")
        {
            folder = a[1];
            return App(a[2]);
        }
        folder = a[0];
        tests = new Tests(a[1], "update");
        Plugins();
        OneStore();
        Stays();
        Script(false);
        Script(true);
        Files();
        return tests.Done();
    }
}
