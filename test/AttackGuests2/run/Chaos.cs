// Small pieces of scripts in any order, that call each other through C#, wait, fail and forget, with an engine that goes back to a saved state now and then. At the end nothing may be left: no object, no question, and the engine works.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PocketWasm;

static class Chaos
{
    static readonly string[] Js =
    {
        "g[K] = game.make(); 1",
        "g[K] = [game.boss(), { h: game.make(), v: game.vault() }]; 1",
        "delete g[K]; 1",
        "g[K] = game.find().self(); 1",
        "g[K]",
        "[game.make(), g[K]]",
        "game.take(game.make())",
        "game.paint([{ x: game.make(), y: 1 }])",
        "game.heal(1)",
        "throw game.make()",
        "throw new Error('x')",
        "(async () => { const h = game.make(); g[K] = await game.ask('a'); h.heal(1); g[K] = h })(); 1",
        "(async () => { const h = game.make(); await game.ask('a'); throw h })(); 1",
        "(async () => { const h = [game.make()]; try { await game.try('a') } finally { game.call('K') } g[K] = h })(); 1",
        "Promise.race([game.ask('a'), game.ask('b')]).then(x => { g[K] = game.make() }); 1",
        "Promise.reject(game.make()); 1",
        "game.call('K')",
        "g[K] = game.call('K'); game.take({ get hp() { return 1 } })",
        "{ const h = game.make(); game.take(new Proxy(h, {})) }",
        "g[K] = new WeakRef(game.make()); 1",
        "r.register(game.make(), K); 1",
        "{ const a = [game.make(), game.make()]; a.push(a); a }",
        "game.paint({ get length() { return game.call('K') } })",
        "for (let i = 0; i < 300; i++) game.make(); 1",
        "{ const h = game.make(); g[K] = () => h; g[K]() }",
        "Object.setPrototypeOf(game.make(), null)",
        "game.vault().open.call(game.make(), 1)",
        "game.row(3000).map(c => c.x).length",
        "{ const h = game.make(); h.me = h; h.game = game; g[K] = h; 1 }",
        "{ const h = game.make(); h.me = h; 1 }",
    };

    static readonly string[] Lua =
    {
        "g[K] = game.make()",
        "g[K] = { game.boss(), { h = game.make(), v = game.vault() } }",
        "g[K] = nil",
        "g[K] = game.find():self()",
        "return g[K]",
        "return { game.make(), g[K] }",
        "return game.take(game.make())",
        "return game.paint({ { x = game.make(), y = 1 } })",
        "return game.heal(1)",
        "error(game.make())",
        "error('x')",
        "local h = game.make() g[K] = game.ask('a') h:heal(1) g[K] = h",
        "local h = game.make() game.ask('a') error(h)",
        "local h = { game.make() } local ok = pcall(game.try, 'a') game.call('K') g[K] = h",
        "local h = game.make() coroutine.wrap(function() game.ask('a') g[K] = h end)()",
        "coroutine.wrap(function() local h = game.make() game.ask('a') error(h) end)()",
        "return game.call('K')",
        "g[K] = game.call('K') game.take({ hp = 1 })",
        "local h = game.make() game.take(setmetatable({}, { __index = h }))",
        "g[K] = setmetatable({ game.make() }, { __mode = 'v' })",
        "setmetatable({ game.make() }, { __gc = function(t) g[K] = t[1] end })",
        "local a = { game.make(), game.make() } a[3] = a return a",
        "setmetatable({}, { __gc = function() game.make() pcall(game.call, 'K') end })",
        "for i = 1, 300 do game.make() end",
        "local h <close> = setmetatable({ game.make() }, { __close = function() game.call('K') end }) game.ask('a')",
        "g[K] = coroutine.create(function() game.ask('a') end) coroutine.resume(g[K])",
        "local c = coroutine.create(function() local h <close> = setmetatable({}, { __close = function() game.make() end }) game.ask('a') end) coroutine.resume(c) coroutine.close(c)",
        "return #game.row(3000)",
        "collectgarbage('step') collectgarbage('generational')",
        "collectgarbage('incremental') return game.make(), game.make()",
        "table.sort({ 3, 2, 1 }, function(a, b) game.call('K') return a < b end)",
        "return (('abc'):gsub('.', function(c) game.make() return game.call('K') end))",
        "goto e ::e:: return debug, io, os",
    };

    static readonly string[] Python =
    {
        "g[K] = game.make()",
        "g[K] = [game.boss(), {'h': game.make(), 'v': game.vault()}]",
        "g.pop(K, None)",
        "g[K] = game.find().self()",
        "g.get(K)",
        "[game.make(), g.get(K)]",
        "game.take(game.make())",
        "game.paint([{'x': game.make(), 'y': 1}])",
        "game.heal(1)",
        "raise game.make()",
        "raise ValueError('x', game.make())",
        "h = game.make()\ng[K] = await game.ask('a')\nh.heal(1)\ng[K] = h",
        "async def f():\n  h = game.make()\n  await game.ask('a')\n  raise ValueError(h)\ncreate_task(f())\nNone",
        "h = [game.make()]\ntry: await game.try_('a')\nfinally: game.call('K')\ng[K] = h",
        "async def f(a): g[K] = [await a, game.make()]\na = game.ask('a')\ncreate_task(f(a)); create_task(f(a))\nNone",
        "async def f(): await g[K]\ng[K] = create_task(f())\nNone",
        "game.call('K')",
        "g[K] = game.call('K')\ngame.take({'hp': 1})",
        "import weakref\nclass W: pass\nw = W(); w.h = game.make(); weakref.finalize(w, game.call, 'K'); g[K] = weakref.ref(w); del w",
        "class D:\n  def __del__(self): g[K] = game.make(); game.call('K')\nd = D(); d.me = d; del d",
        "a = [game.make(), game.make()]\na.append(a)\na",
        "class L(list):\n  def __len__(self): return int(game.call('K') or 0)\ngame.paint(L([1]))",
        "for i in range(300): game.make()",
        "h = game.make()\ng[K] = lambda: h\ng[K]()",
        "g[K] = game.vault().open\ng[K](1)",
        "async def f():\n  try: await game.ask('a')\n  finally: game.make(); game.call('K')\nc = f(); create_task(c); c.close()",
        "async def f():\n  h = game.make()\n  await game.ask('a')\ng[K] = f(); g[K].send(None)",
        "len(game.row(3000))",
        "import gc; gc.collect(K % 3)",
        "sorted([3, 2, 1], key=lambda x: game.call('K'))",
        "def f(n): return game.call('K') if n == 0 else f(n - 1)\nf(40)",
        "def f(): yield game.make(); game.call('K'); yield game.make()\ng[K] = f(); next(g[K])",
        "import contextlib\nwith contextlib.suppress(Exception): [game.make(), game.heal(1)]",
        "del h",
    };

    public static int All(string folder, string known)
    {
        var tests = new Tests(known, "chaos");
        Script.From(folder);
        // Of 55 faults in the engines and in ScriptHost this notices 15, the last one of them at seed 9.
        int seeds = Environment.GetEnvironmentVariable("LONG") == "1" ? 40 : 12;
        foreach (string l in Script.Languages)
        foreach (bool goesBack in new[] { false, true })
        {
            int wrong = 0,
                pieces = 0,
                compared = 0;
            string shown = "";
            for (int seed = 0; seed < seeds && wrong == 0; seed++)
            {
                string bad = One(seed, l, goesBack, ref pieces, ref compared);
                if (bad != "")
                {
                    wrong++;
                    shown = "seed " + seed + ": " + bad;
                }
            }
            tests.Check(l + (goesBack ? ", with states that come back" : ""), wrong == 0, shown);
            if (goesBack)
                tests.Check(l + ", states that were compared", compared * 2 > seeds * 7, compared + " of " + seeds * 8);
            tests.Note(pieces + " pieces");
        }
        return tests.Done();
    }

    static void Fails(Action f)
    {
        try
        {
            f();
        }
        catch (ScriptError) { }
    }

    static string One(int seed, string l, bool goesBack, ref int pieces, ref int compared)
    {
        var random = new Random(seed);
        string[] all =
            l == "python" ? Python
            : l == "lua" ? Lua
            : Js;
        var game = new Game();
        ScriptHost s = Script.New(game, l, out Instance engine, new Limits { Fuel = 30000000, Bytes = 64 << 20 });
        s.MaxObjects = 2000;
        s.Printed += t => { };
        s.Failed += e => { };
        s.Run(
            Script.Of(
                l,
                "var g = {}, r = new FinalizationRegistry(() => {}); function f(...a) { g[1] = a; return a }",
                "g = {} function f(...) g[1] = ... return ... end",
                "g = {}\ndef f(*a):\n  g[1] = a\n  return a"
            )
        );
        string bad = "",
            last = "";
        int deep = 0,
            done = 0,
            left = -1;
        object Do()
        {
            done++;
            try
            {
                switch (random.Next(12))
                {
                    case 0:
                        s.Update();
                        return null;
                    case 1:
                        return s.Call("f", new Hero(), game.Ada, new object[] { new Boss(), 1 });
                    case 2:
                        return s.Call("none", new Hero());
                    case 3:
                        return s.Call("f", new Hero(), new object());
                    case 4:
                        if (game.Asked.Count == 0)
                            return null;
                        int at = random.Next(game.Asked.Count);
                        if (random.Next(3) == 0)
                            game.Asked[at].SetException(new InvalidOperationException("closed"));
                        else
                            game.Asked[at].SetResult("yes");
                        game.Asked.RemoveAt(at);
                        return null;
                    default:
                        last = all[random.Next(all.Length)].Replace("K", random.Next(12) + "");
                        return s.Run(last);
                }
            }
            catch (ScriptError e)
            {
                // Stopped by itself: the engine went back, and will be remembered anew behind the errors that follow.
                if (e.InnerException is WasmTrap)
                    left = -1;
                return null;
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (InvalidOperationException e) when (e.Message.StartsWith("a script cannot run while"))
            {
                return null;
            }
        }
        game.Back = what =>
        {
            if (++deep > 4)
            {
                deep--;
                return "";
            }
            try
            {
                return Do() is string t ? t : "";
            }
            finally
            {
                deep--;
            }
        };
        try
        {
            for (int i = 0; i < 400; i++)
            {
                Do();
                if (goesBack && i % 50 == 20)
                {
                    s.Checkpoint();
                    left = s.Objects;
                }
                if (goesBack && i % 50 == 45)
                {
                    try
                    {
                        s.Run(
                            Script.Of(
                                l,
                                "for (;;) g[1] = game.make()",
                                "while true do g[1] = game.make() end",
                                "while True: g[1] = game.make()"
                            )
                        );
                    }
                    catch (ScriptError) { }
                    if (left >= 0)
                    {
                        compared++;
                        if (s.Objects != left)
                            return "a state came back with " + s.Objects + " objects in place of " + left;
                    }
                    // The errors for scripts that had their answer, and then the engine is remembered.
                    for (int k = 0; k < 3; k++)
                        Fails(s.Update);
                }
            }
            // Nothing new from here on, also from functions of the collector.
            game.Back = what => "";
            foreach (var one in game.Asked)
                one.TrySetResult("end");
            for (int i = 0; i < 1000 && s.IsWaiting; i++)
            {
                s.Update();
                foreach (var one in game.Asked)
                    one.TrySetResult("end");
            }
            if (s.IsWaiting)
                bad = "questions are left";
            s.Run(
                Script.Of(
                    l,
                    "g = null; r = null; f = null; 1",
                    "g = {} f = nil collectgarbage() collectgarbage()",
                    "for n in [n for n in globals() if n[0] != '_' and n not in ('game', 'GameError', 'create_task')]: del globals()[n]\ng = {}"
                )
            );
            // A function of the collector can put something back.
            for (int i = 0; i < 8; i++)
            {
                s.Run(Script.Of(l, "1", "g = {}", "g = {}"));
                engine.Function("guest_collect").Call();
            }
            if (s.Objects > 1)
                bad += " objects are left: " + (s.Objects - 1);
            object two = s.Run(Script.Of(l, "1 + 1", "return 1 + 1", "1 + 1"));
            if (Convert.ToDouble(two) != 2)
                bad += " 1 + 1 is " + two;
        }
        catch (Exception e)
        {
            bad = "after " + last + ": " + e.GetType().Name + ": " + e.Message;
        }
        pieces += done;
        return bad;
    }
}
