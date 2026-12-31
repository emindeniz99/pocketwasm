// Five partners of a game: a shop in C, a race in Rust, a quiz in JavaScript, a farm in Lua and a garden in Kotlin.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;

sealed class Partner
{
    public static readonly string[] Names =
    {
        "shop, C",
        "race, Rust",
        "quiz, JavaScript",
        "farm, Lua",
        "garden, Kotlin",
    };
    static readonly string[] files = { "shop", "race", "quickjs", "lua", "garden" };
    static readonly Dictionary<string, Module> modules = new Dictionary<string, Module>();
    public static string Folder;

    const string Quiz =
            @"let cars = Array.from({ length: 50 }, (_, i) => ({ x: i, y: 0 })), text = '';
function frame(n) { cars = cars.map(c => ({ x: c.x + 0.1, y: c.y * 0.99 + 0.1 })); const h = game.make(); quiz.points = n % 100; text = quiz.question(n); return h.heal(1) + game.gold + quiz.points + text.length + cars.filter(c => c.x > n % 50).length }
function answer(x) { return x * 5 } function burn() { last = 99; for (;;); } function trap() { throw new Error('the quiz broke') }
var all = []; function fill() { for (;;) all.push(new Uint8Array(1 << 20).fill(1)) }
function need(n) { return 'x'.repeat(n).length }
function partner(who, x) { try { return game.askPartner(who, x) } catch (e) { game.say(e.message); return -1 } }
function call(who, x) { return game.callPartner(who, x) }
var last = 0; function event() { (async () => { last = (await game.ask('quiz?')).length })() } function result() { return last }",
        Farm =
            @"local cars = {} for i = 1, 50 do cars[i] = { x = i, y = 0 } end
function frame(n) local count = 0 for i = 1, 50 do local c = cars[i] cars[i] = { x = c.x + 0.1, y = c.y * 0.99 + 0.1 } if c.x > n % 50 then count = count + 1 end end local h = game.make() farm.plants = n % 100 return h:heal(1) + game.gold + farm.plants + #farm.name(n) + count end
function answer(x) return x * 6 end function burn() last = 99 while true do end end function trap() error('the farm broke') end
all = {} function fill() while true do all[#all + 1] = ('x'):rep(1 << 20) .. #all end end
function need(n) return #('x'):rep(n) end
function partner(who, x) local ok, r = pcall(game.askPartner, who, x) if ok then return r end game.say(r) return -1 end
function call(who, x) return game.callPartner(who, x) end
last = 0 function event() last = #game.ask('farm?') end function result() return last end";

    public readonly int Kind;
    public readonly Store Store;

    // Those of its store. A game can change them before each call.
    public readonly Limits Limits;
    public readonly Instance Plugin;
    public readonly GuestHost Host;
    readonly ScriptHost scripts;

    // As the page says it: a class of the game and one of the partner in the same imports.
    public Partner(int kind, Game game, Store store, Limits limits = null)
    {
        Kind = kind;
        Store = store;
        Limits = limits;
        string file = files[kind];
        if (!modules.TryGetValue(file, out Module module))
            modules[file] = module = new Module(File.ReadAllBytes(Path.Combine(Folder, file + ".wasm")));
        Imports imports = new Imports();
        if (IsScript)
        {
            Host = scripts = new ScriptHost().Add(game).Add(kind == 2 ? (object)new Quiz() : new Farm());
            scripts.AddTo(imports);
        }
        else
        {
            Host = new GuestHost();
            game.AddTo(imports, Host);
            if (kind == 0)
                new Shop().AddTo(imports, Host);
            else if (kind == 1)
                new Race().AddTo(imports, Host);
            else
                new Garden().AddTo(imports, Host);
        }
        if (module.ImportNames.Any(n => n.Contains("wasi")))
            new Wasi { Write = (stream, bytes) => { } }.AddTo(imports, module);
        Lowered.AddTo(imports);
        Plugin = new Instance(module, imports, store);
        if (module.ExportNames.Contains("_initialize"))
            Plugin.Call("_initialize");
        if (scripts == null)
            return;
        scripts.Start(Plugin);
        scripts.Run(kind == 2 ? Quiz : Farm);
        scripts.Checkpoint();
    }

    public bool IsScript
    {
        get { return Kind == 2 || Kind == 3; }
    }

    public long Call(string name, params int[] a)
    {
        if (scripts == null)
            return a.Length == 0 ? (int)Plugin.Call(name)
                : a.Length == 1 ? (int)Plugin.Call(name, a[0])
                : (int)Plugin.Call(name, a[0], a[1]);
        object r =
            a.Length == 0 ? scripts.Call(name)
            : a.Length == 1 ? scripts.Call(name, a[0])
            : scripts.Call(name, a[0], a[1]);
        // A number of Lua is a long, one of JavaScript a double.
        return r == null ? 0 : Convert.ToInt64(r);
    }

    // The sums that a partner has after so many frames.
    public long Frames(int from, int count)
    {
        long r = 0;
        for (int i = from; i < from + count; i++)
            r = r * 31 + Call("frame", i);
        return r;
    }
}

/// <summary>All of them, in one store or in one each.</summary>
sealed class Crew
{
    public readonly Game Game = new Game();
    public readonly Partner[] All;

    public Crew(bool one, int count, long fuel, long bytes, int registers = 1 << 17)
    {
        Store shared = one
            ? new Store(
                new Limits
                {
                    Fuel = fuel,
                    Bytes = bytes * count,
                    Registers = registers,
                }
            )
            : null;
        All = Enumerable
            .Range(0, count)
            .Select(i =>
            {
                var limits = new Limits
                {
                    Fuel = fuel,
                    Bytes = bytes,
                    Registers = registers,
                };
                return new Partner(i % 5, Game, shared ?? new Store(limits), limits);
            })
            .ToArray();
        Game.Partner = (who, x) => (int)All[who].Call("answer", x);
    }
}
