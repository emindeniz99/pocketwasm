// Scripts in QuickJS, in Lua and in Python.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PocketWasm;

[Guest("empty")]
public partial class Empty { }

static class Script
{
    static string folder;
    static readonly Dictionary<string, Module> modules = new Dictionary<string, Module>();
    static string language;
    static bool isLua,
        isPython;

    static void Speak(string one)
    {
        language = one;
        isLua = one == "lua";
        isPython = one == "python";
    }

    static string Of(string js, string lua, string python)
    {
        return isLua ? lua
            : isPython ? python
            : js;
    }

    static Module Engine()
    {
        string file = Of("quickjs.wasm", "lua.wasm", "python.wasm");
        lock (modules)
            return modules.TryGetValue(file, out Module m)
                ? m
                : modules[file] = new Module(File.ReadAllBytes(Path.Combine(folder, file)));
    }

    static Instance Start(ScriptHost scripts, Limits limits = null)
    {
        Module module = Engine();
        Imports imports = scripts.AddTo(new Imports());
        if (!isLua)
            new Wasi().AddTo(imports, module);
        var engine = new Instance(
            module,
            imports,
            new Store(limits ?? new Limits { Fuel = 2000000000, Bytes = 128 << 20 })
        );
        if (module.ExportNames.Contains("_initialize"))
            engine.Call("_initialize");
        scripts.Start(engine);
        return engine;
    }

    static ScriptHost New(Game game, Limits limits = null)
    {
        var scripts = new ScriptHost().Add(game);
        Start(scripts, limits);
        return scripts;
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

    static object Get(Func<object> f)
    {
        try
        {
            return f();
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message.Split('\n')[0];
        }
    }

    public static int All(string from, string known, string one)
    {
        folder = from;
        Speak(one);
        var tests = new Tests(known, language);
        Leaks(tests);
        Handlers(tests);
        Middle(tests);
        Values(tests);
        Many(tests);
        Ends(tests);
        if (isLua)
            Lua(tests);
        else if (isPython)
            Python(tests);
        else
            Js(tests);
        Threads(tests);
        return tests.Done();
    }

    static void Leaks(Tests tests)
    {
        // A game calls onHit of each script, and this script has none.
        var game = new Game();
        ScriptHost s = New(game);
        s.MaxObjects = 500;
        int before = s.Objects;
        for (int i = 0; i < 300; i++)
            End(() => s.Call("onHit", new Hero()));
        s.Run(Of("1", "collectgarbage()", "import gc; gc.collect()"));
        tests.Same("objects for a function that no script has", s.Objects - before, 0);
        for (int i = 0; i < 300; i++)
            End(() => s.Call("onHit", new Hero()));
        tests.Same(
            "objects after 600 such calls",
            Get(() => s.Run(Of("game.make().hp", "return game.make().hp", "game.make().hp"))),
            7.0
        );

        // A script waits, and is not there any more when the answer comes.
        if (isLua)
        {
            game = new Game();
            s = New(game);
            s.Run("co = coroutine.create(function() game.ask() end) coroutine.resume(co) coroutine.close(co)");
            game.Asked[0].SetResult(new Hero());
            before = s.Objects;
            s.Update();
            s.Run("collectgarbage()");
            tests.Same("an object for a coroutine that was closed", s.Objects - before, 0);
        }

        // Arguments that cannot be given, behind one that can.
        game = new Game();
        s = New(game);
        s.Run(Of("function f() { }", "function f() end", "def f(): pass"));
        before = s.Objects;
        End(() => s.Call("f", new Hero(), new object()));
        tests.Same("an object before an argument that cannot be given", s.Objects - before, 0);
        End(() => s.Call("f", new Hero(), new[] { new Hero(), new Hero() }));
        s.Run(Of("1", "collectgarbage()", "import gc; gc.collect()"));
        tests.Same("objects that a function does not take", s.Objects - before, 0);
    }

    static void Handlers(Tests tests)
    {
        // Nobody looks at Failed: the page calls it an event, so it is no duty.
        var game = new Game();
        ScriptHost s = New(game);
        s.Run(
            Of(
                "async function go() { game.say('a'); await null; game.say('b'); }",
                "function go() game.say('a') game.read() game.say('b') end",
                "async def go(): game.say('a'); await game.read(); game.say('b')"
            )
        );
        int texts = 0;
        string go()
        {
            game.Said.Clear();
            string end = End(() => s.Call("go"));
            if ((isLua || isPython) && end == "")
            {
                game.Texts[texts++].SetResult("");
                end = End(s.Update);
            }
            return end + string.Join("", game.Said);
        }
        tests.Same("a script that waits", go(), "ab");
        void fail()
        {
            if (isLua)
            {
                s.Run("coroutine.wrap(function() game.read() error('lost') end)()");
                game.Texts[texts++].SetResult("");
                s.Update();
            }
            else if (isPython)
                s.Run("async def lost(): raise ValueError('lost')\ncreate_task(lost()); 1");
            else
                s.Run("Promise.reject(new Error('lost')); 1");
        }
        string first = End(fail);
        tests.Check("an error that nobody waits for, without Failed", first.StartsWith("ScriptError"), first);
        tests.Same("a script that waits, after an error without Failed", go(), "ab");
        for (int i = 0; i < 300; i++)
            End(fail);
        tests.Same("a script that waits, after 300 errors without Failed", go(), "ab");

        // The game's own window for lines of scripts fails.
        game = new Game();
        s = New(game);
        s.Failed += e => { };
        s.Printed += t => throw new InvalidOperationException("no window");
        texts = 0;
        s.Run(
            Of(
                "async function go() { game.say('a'); await null; game.say('b'); }",
                "function go() game.say('a') game.read() game.say('b') end",
                "async def go(): game.say('a'); await game.read(); game.say('b')"
            )
        );
        first = End(() => s.Run(Of("console.log('x')", "print('x')", "print('x')")));
        tests.Check("Printed throws", first.Contains("no window"), first);
        tests.Same("a script that waits, after Printed threw", go(), "ab");
        for (int i = 0; i < 300; i++)
            End(() => s.Run(Of("console.log('x')", "print('x')", "print('x')")));
        tests.Same("a script that waits, after Printed threw 300 times", go(), "ab");
        for (int i = 0; i < 20000; i++)
            End(() => s.Run(Of("console.log('x')", "print('x')", "print('x')")));
        tests.Same(
            "a sum, after Printed threw 20,000 times",
            Get(() => s.Run(Of("1 + 1", "return 1 + 1", "1 + 1"))),
            2.0
        );
    }

    static void Middle(Tests tests)
    {
        // A method of the game calls a script and goes on without it when that fails. The script inside is stopped at a limit that is not the fuel.
        var game = new Game();
        ScriptHost s = New(game, new Limits { Fuel = 2000000000, Bytes = 32 << 20 });
        s.Failed += e => { };
        s.Run(
            Of(
                "async function go() { game.say('a'); await null; game.say('b'); } function outer() { return game.call(1); } function inner() { return game.call(2); }",
                "function go() game.say('a') game.read() game.say('b') end function outer() return game.call(1) end function inner() return game.call(2) end",
                "async def go(): game.say('a'); await game.read(); game.say('b')\ndef outer(): return game.call(1)\ndef inner(): return game.call(2)"
            )
        );
        Exception caught = null;
        game.Back = n =>
        {
            if (n == 2)
                throw new WasmTrap(TrapKind.Limit, "a plugin that this method uses is out of fuel");
            try
            {
                return (string)s.Call("inner");
            }
            catch (Exception e)
            {
                caught = e;
                return "without it";
            }
        };
        string end = End(() =>
            tests.Same("the method goes on without a script that was stopped", s.Call("outer"), "without it")
        );
        tests.Note(
            "the inner call ended in "
                + caught?.GetType().Name
                + ", the outer one in "
                + (end == "" ? "its value" : end)
        );
        string said = End(() => s.Call("go"));
        if ((isLua || isPython) && game.Texts.Count > 0)
        {
            game.Texts[0].SetResult("");
            said += End(s.Update);
        }
        tests.Same(
            "a script that waits, after a stopped script in the middle",
            said + string.Join("", game.Said),
            "ab"
        );

        // A plugin of the game traps in a method that scripts call.
        game = new Game();
        s = New(game);
        var plugin = new Instance(
            new Module(File.ReadAllBytes(Path.Combine(folder, "plug.wasm"))),
            new Game().AddTo(new Imports(), new GuestHost())
        );
        game.Back = n => plugin.Call("trap") + "";
        object got = Get(() =>
            s.Run(
                Of(
                    "try { game.call(1) } catch (e) { 'caught' }",
                    "local good = pcall(game.call, 1) return good and 'no error' or 'caught'",
                    "try: r = game.call(1)\nexcept GameError: r = 'caught'\nr"
                )
            )
        );
        tests.Same("a script catches that a plugin of the game trapped", got, "caught");
        tests.Same(
            "scripts after a plugin of the game trapped",
            Get(() => s.Run(Of("1 + 1", "return 1 + 1", "1 + 1"))),
            2.0
        );

        // Checkpoint in the middle: a method of the game that a script calls when its libraries are there.
        game = new Game();
        s = New(game, new Limits { Fuel = 50000000, Bytes = 64 << 20 });
        s.Failed += e => { };
        game.Back = n =>
        {
            s.Checkpoint();
            return "";
        };
        end = End(() =>
            s.Run(
                Of(
                    "async function go() { game.say('a'); await null; game.say('b'); } var x = 5; game.call(1)",
                    "function go() game.say('a') game.read() game.say('b') end x = 5 game.call(1)",
                    "async def go(): game.say('a'); await game.read(); game.say('b')\nx = 5; game.call(1)"
                )
            )
        );
        if (end == "")
        {
            End(() => s.Run(Of("for (;;);", "while true do end", "while True: pass")));
            string one = End(() => s.Call("go"));
            if ((isLua || isPython) && game.Texts.Count > 0)
            {
                game.Texts[0].SetResult("");
                one += End(s.Update);
            }
            tests.Same(
                "a script that waits, after Checkpoint in the middle of a call",
                one + string.Join("", game.Said),
                "ab"
            );
        }
        else
            tests.Check(
                "Checkpoint in the middle of a call says no",
                end.Contains("Error") || end.Contains("Exception"),
                end
            );

        // Something waited when Checkpoint was called.
        game = new Game();
        s = New(game, new Limits { Fuel = 50000000, Bytes = 64 << 20 });
        s.Run(
            Of(
                "(async () => { game.say(await game.read()) })()",
                "game.say(game.read())",
                "game.say(await game.read())"
            )
        );
        s.Checkpoint();
        End(() => s.Run(Of("for (;;);", "while true do end", "while True: pass")));
        game.Texts[0].SetResult("it came");
        s.Update();
        tests.Same(
            "an answer for a script from before Checkpoint, after another one was stopped",
            string.Join("", game.Said),
            "it came"
        );
    }

    static void Values(Tests tests)
    {
        var game = new Game();
        ScriptHost s = New(game);
        foreach (
            string x in new[]
            {
                "9007199254740991",
                "9007199254740993",
                "-9007199254740993",
                "9007199254740995",
                "9223372036854775807",
            }
        )
        {
            object got = Get(() => s.Run(Of(x + "n", "return " + x, x)));
            tests.Same("the whole number " + x, got is double d && d < 9e18 ? (long)d : got, x);
        }
        s.Run(
            Of(
                "function give(x) { return x } function size(x) { return x.length }",
                "function give(x) return x end function size(x) return #x end",
                "def give(x): return x\ndef size(x): return len(x)"
            )
        );
        // What a script gets for half a letter has one letter in its place, as every other text of C#.
        tests.Same("half a letter for a script", s.Call("give", "a\ud83db"), "a\ufffdb");
        if (isPython)
            tests.Check(
                "half a letter as an argument",
                (Get(() => s.Run("game.text('a\\ud83db')")) + "").Contains("half a letter")
            );
        else if (!isLua)
        {
            tests.Same("half a letter from a script", ((string)s.Run("'a\\ud83db'")).Length, 3);
            tests.Same("half a letter as an argument", s.Run("game.text('a\\ud83db').length"), 3.0);
        }
        tests.Same("a letter of nothing", s.Call("give", "a\0b"), "a\0b");
        tests.Same(
            "a class that extends one of ours through one without a mark",
            Get(() => s.Run(Of("game.worst().name", "return game.worst().name", "game.worst().name"))),
            "boss"
        );
        tests.Same(
            "a class without members",
            Get(() => s.Run(Of("typeof game.key", "return type(game.key)", "type(game.key).__name__"))),
            Of("object", "userdata", "Key")
        );
        tests.Same(
            "a struct with a field at",
            Get(() =>
                s.Run(
                    Of(
                        "const t = game.shot(); t.at * 1000 + t.x",
                        "local t = game.shot() return t.at * 1000 + t.x",
                        "t = game.shot(); t.at * 1000 + t.x"
                    )
                )
            ),
            77005.0
        );
        // C# does not know there how guests write its names, and says so.
        tests.Check("an enum for a script", (Get(() => s.Call("give", Rarity.Rare)) + "").Contains("as a text"));
        tests.Same("a list of whole numbers for a script", ((object[])s.Call("give", new[] { 1, 2, 3 })).Length, 3);
        tests.Check("a row of rows for a script", (Get(() => s.Call("give", new int[2, 3])) + "").Contains("Int32[,]"));
        // Any IDictionary would cost each game 1 KB, zipped.
        tests.Check(
            "a dictionary of numbers for a script",
            (Get(() => s.Call("give", new Dictionary<string, int> { ["a"] = 1 })) + "").Contains(
                "a Dictionary<string, object>"
            )
        );

        // Deep things.
        tests.Same(
            "records in records and back",
            Get(() =>
                s.Run(
                    Of("game.dig(game.holes(5)[4])", "return game.dig(game.holes(5)[5])", "game.dig(game.holes(5)[4])")
                )
            ),
            8.0
        );
        tests.Same(
            "a field too much",
            Get(() =>
                s.Run(
                    Of(
                        "game.dig({ a: 1, steps: [], shot: { at: 1, x: 2, y: [[{}]] }, names: ['a'], more: { a: [1] } })",
                        "return game.dig({a = 1, steps = {}, shot = {at = 1, x = 2, y = {{{}}}}, names = {'a'}, more = {a = {1}}})",
                        "game.dig(dict(a=1, steps=[], shot=dict(at=1, x=2, y=[[{}]]), names=['a'], more=dict(a=[1])))"
                    )
                )
            ),
            3.0
        );
        tests.Check(
            "a field that is missing",
            (
                Get(() =>
                    s.Run(
                        Of(
                            "game.dig({ a: 1, steps: [], shot: { at: 1 }, names: [] })",
                            "return game.dig({a = 1, steps = {}, shot = {at = 1}, names = {}})",
                            "game.dig(dict(a=1, steps=[], shot=dict(at=1), names=[]))"
                        )
                    )
                ) + ""
            ).Contains("has no x")
        );
        tests.Check(
            "an object in place of a record",
            (
                Get(() =>
                    s.Run(
                        Of(
                            "game.move({ hero: game.key, x: 1 })",
                            "return game.move({hero = game.key, x = 1})",
                            "game.move(dict(hero=game.key, x=1))"
                        )
                    )
                ) + ""
            ).Contains("should be a Hero")
        );
        tests.Check(
            "a circle",
            (
                Get(() =>
                    s.Run(
                        Of(
                            "const c = {}; c.c = c; game.move(c)",
                            "local c = {} c.c = c game.move(c)",
                            "c = {}; c['c'] = c; game.move(c)"
                        )
                    )
                ) + ""
            ).Contains("100 deep")
        );

        string end;
        // An object that only the answer holds.
        s.Run(
            Of(
                "function pick() { return game.make() } function picks() { return [game.make(), { a: game.make() }] }",
                "function pick() return game.make() end function picks() return {game.make(), {a = game.make()}} end",
                "def pick(): return game.make()\ndef picks(): return [game.make(), dict(a=game.make())]"
            )
        );
        for (int i = 0; i < 50; i++)
        {
            object one = Get(() => s.Call("pick"));
            if (!(one is Hero) || i == 49)
            {
                tests.Same("a new object as an answer", one, "Hero");
                break;
            }
        }
        tests.Check(
            "a list of new objects as an answer",
            Get(() => s.Call("picks")) is object[] two
                && two[0] is Hero
                && ((Dictionary<string, object>)two[1])["a"] is Hero
        );

        // Somebody forgot to look whether the file was there.
        ScriptHost nobody = New(new Game());
        end = End(() => nobody.Run(null));
        tests.Check("Run(null) is an error of C#", end.StartsWith("Argument"), end);
        tests.Same("scripts after Run(null)", Get(() => nobody.Run(Of("1 + 1", "return 1 + 1", "1 + 1"))), 2.0);

        // The game's windows for lines and errors run scripts themselves.
        nobody = New(game = new Game());
        nobody.Printed += t => game.Said.Add(t + nobody.Call("size", t));
        nobody.Failed += e => game.Said.Add("failed" + nobody.Call("size", "ab"));
        nobody.Run(
            Of(
                "function size(x) { return x.length } const long = 'z'.repeat(3000); console.log('one'); Promise.reject(new Error(long)); Promise.reject(1); [game.text(long).length]",
                "function size(x) return #x end print('one') coroutine.wrap(function() game.read() error('x') end)()",
                "def size(x): return len(x)\nprint('one')\nasync def bad(): await game.read(); raise ValueError('x')\nbad()"
            )
        );
        if (isLua || isPython)
            game.Texts[0].SetResult("");
        nobody.Update();
        tests.Same(
            "a script that runs while another one prints or fails",
            string.Join("|", game.Said),
            Of("one3|failed2|failed2", "one3|failed2", "one3|failed2")
        );

        // One ScriptHost without a class, for scripts that only get what Call gives.
        var none = new ScriptHost();
        end = End(() => Start(none));
        tests.Same(
            "scripts without a class",
            end == "" ? Get(() => none.Run(Of("1 + 1", "return 1 + 1", "1 + 1"))) : end,
            2.0
        );
        var empty = new ScriptHost().Add(new Empty());
        end = End(() => Start(empty));
        tests.Same(
            "a class that has nothing yet",
            end == "" ? Get(() => empty.Run(Of("1 + 1", "return 1 + 1", "1 + 1"))) : end,
            2.0
        );

        // The same object for two engines.
        ScriptHost other = New(new Game());
        s.Run(
            Of(
                "var h; function keep(x) { h = x; return h.heal(1) }",
                "function keep(x) h = x return h:heal(1) end",
                "def keep(x): global h; h = x; return h.heal(1)"
            )
        );
        other.Run(
            Of(
                "var h; function keep(x) { h = x; return h.heal(1) }",
                "function keep(x) h = x return h:heal(1) end",
                "def keep(x): global h; h = x; return h.heal(1)"
            )
        );
        var hero = new Hero();
        tests.Same(
            "one object in two engines",
            s.Call("keep", hero) + " " + other.Call("keep", hero) + " " + s.Run(Of("h.hp", "return h.hp", "h.hp")),
            "8 9 9"
        );
    }

    static void Many(Tests tests)
    {
        // Lists of a million, both ways.
        var game = new Game();
        ScriptHost s = New(game, new Limits { Fuel = 20000000000, Bytes = 256 << 20 });
        s.MaxBytes = 64 << 20;
        var clock = Stopwatch.StartNew();
        tests.Same(
            "a million numbers to C#",
            Get(() =>
                s.Run(
                    Of(
                        "game.sum(new Array(1000000).fill(1))",
                        "local t = {} for i = 1, 1000000 do t[i] = 1 end return game.sum(t)",
                        "game.sum([1] * 1000000)"
                    )
                )
            ),
            1000000.0
        );
        tests.Same(
            "a million numbers to a script",
            Get(() => s.Run(Of("game.row(1000000).length", "return #game.row(1000000)", "len(game.row(1000000))"))),
            1000000.0
        );
        tests.Same(
            "20,000 records to a script and one back",
            Get(() =>
                s.Run(
                    Of(
                        "game.dig(game.holes(20000)[19999])",
                        "return game.dig(game.holes(20000)[20000])",
                        "game.dig(game.holes(20000)[19999])"
                    )
                )
            ),
            8.0
        );
        tests.Note("lists of a million: " + clock.ElapsedMilliseconds + " ms");

        // What C# makes of an answer: MaxBytes is the limit that the page names.
        foreach (
            (string what, string js, string lua, string python) in new[]
            {
                (
                    "empty objects",
                    "const o = {}; new Array(900000).fill(o)",
                    "local o, t = {a = nil}, {} for i = 1, 900000 do t[i] = o end return t",
                    "[{}] * 900000"
                ),
                (
                    "objects with one field",
                    "const o = { a: 1 }; new Array(220000).fill(o)",
                    "local o, t = {a = 1}, {} for i = 1, 220000 do t[i] = o end return t",
                    "[{'a': 1}] * 220000"
                ),
                (
                    "lists with one number",
                    "const o = [1]; new Array(400000).fill(o)",
                    "local o, t = {1}, {} for i = 1, 400000 do t[i] = o end return t",
                    "[[1]] * 400000"
                ),
            }
        )
        {
            s.MaxBytes = 16 << 20;
            s.Run(
                Of(
                    "function big() { " + js.Replace("; new", "; return new") + " }",
                    "function big() " + lua + " end",
                    "def big(): return " + python
                )
            );
            long before = Allocated.Bytes;
            object got = Get(() => s.Call("big"));
            long made = Allocated.Bytes - before;
            tests.Check(
                "what C# makes for " + what,
                made < 4L * s.MaxBytes,
                (made >> 20) + " MB for a limit of 16 MB" + (got is string ? ", " + got : "")
            );
        }

        // What an answer costs a script, when it has 1 MB.
        game.Page = new string('z', 1 << 20);
        s = New(game, new Limits { Fuel = 300000000, Bytes = 64 << 20 });
        s.Checkpoint();
        string end = "";
        double cost = Cost.Milliseconds(() =>
            end = End(() =>
                s.Run(Of("for (;;) game.load()", "while true do game.load() end", "while True: game.load()"))
            )
        );
        tests.Check("a script that asks for a page of 1 MB until its fuel ends", cost < 20000, cost + " ms, " + end);

        // Questions without end. The game answers them all at once.
        game = new Game();
        s = New(game, new Limits { Fuel = 100000000000, Bytes = 256 << 20 });
        s.MaxQuestions = 20000;
        s.Run(
            Of(
                "for (let i = 0; i < 20000; i++) game.ask()",
                "for i = 1, 20000 do coroutine.wrap(game.ask)() end",
                "async def one(): await game.ask()\nfor i in range(20000): create_task(one())"
            )
        );
        foreach (TaskCompletionSource<Hero> one in game.Asked)
            one.SetResult(null);
        cost = Cost.Milliseconds(() => end = End(s.Update));
        tests.Check("20,000 answers at once", cost < 5000, cost + " ms " + end);
        tests.Check("nothing waits then", !s.IsWaiting);

        // Garbage of a call.
        game = new Game();
        s = New(game);
        s.Run(
            Of(
                "function many(n) { let r = 0; for (let i = 0; i < n; i++) r += game.low(1); return r }",
                "function many(n) local r = 0 for i = 1, n do r = r + game.low(1) end return r end",
                "def many(n):\n  r = 0\n  for i in range(n): r += game.low(1)\n  return r"
            )
        );
        s.Call("many", 1000);
        long bytes = Allocated.Bytes;
        s.Call("many", 20000);
        tests.Check(
            "garbage of a call with numbers",
            Allocated.Bytes - bytes < 5000,
            "bytes: " + (Allocated.Bytes - bytes)
        );
    }

    static void Ends(Tests tests)
    {
        // Stopped in the middle of a script that C# called from a callback, while something waits, with and without a state.
        foreach (bool remembers in new[] { true, false })
        {
            string how = remembers ? ", with Checkpoint" : ", without Checkpoint";
            var game = new Game();
            ScriptHost s = New(game, new Limits { Fuel = 100000000, Bytes = 64 << 20 });
            s.Failed += e => { };
            s.Run(
                Of(
                    "var h = game.find(); function down(n) { game.ask(); game.make(); if (n == 0) for (;;); return game.call(n - 1) }",
                    "h = game.find() function down(n) coroutine.wrap(game.ask)() game.make() if n == 0 then while true do end end return game.call(n - 1 | 0) end",
                    "h = game.find()\nasync def ask(): await game.ask()\ndef down(n):\n  create_task(ask()); game.make()\n  while n == 0: pass\n  return game.call(n - 1)"
                )
            );
            if (remembers)
                s.Checkpoint();
            int held = s.Objects;
            game.Back = n => (string)s.Call("down", n);
            string end = End(() => s.Call("down", 5));
            tests.Check("stopped five calls deep" + how, end.StartsWith("ScriptError"), end);
            foreach (TaskCompletionSource<Hero> one in game.Asked)
                one.SetResult(new Hero());
            tests.Same("answers after the end" + how, End(s.Update), "");
            if (remembers)
            {
                tests.Same("objects after the end", s.Objects, held);
                tests.Same("a script after the end", Get(() => s.Run(Of("h.name", "return h.name", "h.name"))), "Ada");
            }
            else
                tests.Check("no script after the end", End(() => s.Run("")).StartsWith("ScriptError"));
        }
    }

    /// <summary>C# and scripts by turns without end, on a thread with so many KB. A process of its own: .NET ends it when the stack ends.</summary>
    public static int Stack(string from, string one, int kb)
    {
        folder = from;
        Speak(one);
        string end = "";
        int most = 0;
        var thread = new Thread(
            () =>
            {
                var game = new Game();
                ScriptHost s = New(game);
                s.Run(
                    Of(
                        "function down(n) { return game.call(n + 1) }",
                        "function down(n) return game.call(n + 1 | 0) end",
                        "def down(n): return game.call(n + 1)"
                    )
                );
                game.Back = n =>
                {
                    most = Math.Max(most, n);
                    return (string)s.Call("down", n);
                };
                end = End(() => s.Call("down", 1));
            },
            kb << 10
        );
        thread.Start();
        thread.Join();
        Console.WriteLine(language + ", " + kb + " KB: " + most + " turns, then " + end);
        return end.StartsWith("ScriptError") ? 0 : 1;
    }

    static void Threads(Tests tests)
    {
        string wrong = "";
        Module warm = Engine();
        Parallel.For(0, 6, i =>
        {
            var game = new Game();
            ScriptHost s = New(game);
            s.Run(
                Of(
                    "function f(n, t) { const a = []; for (let i = 0; i < n; i++) a.push(game.make()); return game.text(t + a.length) }",
                    "function f(n, t) local a = {} for i = 1, n do a[i] = game.make() end return game.text(t .. #a) end",
                    "def f(n, t):\n  a = [game.make() for i in range(n)]\n  return game.text(t + str(len(a)))"
                )
            );
            for (int k = 0; k < 100; k++)
                if ((string)s.Call("f", 20, "t" + i + " ") != "t" + i + " 20")
                    wrong = "thread " + i;
        });
        tests.Same("six threads with an engine each", wrong, "");
    }

    static void Lua(Tests tests)
    {
        // The table is full. Lua collects, and a function for that asks for the very object that C# is about to give.
        var game = new Game();
        ScriptHost s = New(game);
        // 50 with the quarter for those that nobody holds any more.
        s.MaxObjects = 40;
        object got = Get(() =>
            s.Run(
                "collectgarbage('stop') setmetatable({}, {__gc = function() other = game.find() end}) for i = 1, 49 do game.make() end local good, e = pcall(function() one = game.find() end) return good and tostring(other == one) or e"
            )
        );
        tests.Same("a function of the collector asks for the object that is under way", got, "true");
        tests.Same("objects then", s.Objects, 2);

        // Depth in C: a pattern whose function begins the next one, a comparison that sorts, a parser, a text that loads.
        foreach (
            (string what, string code) in new[]
            {
                ("gsub in gsub", "local function f() return (('a'):gsub('a', f)) end return (pcall(f))"),
                (
                    "sort in sort",
                    "local function f() table.sort({3, 2, 1}, function(a, b) f() return a < b end) end return (pcall(f))"
                ),
                ("load in load", "local function f() load(function() f() return nil end) end return (pcall(f))"),
                (
                    "tostring in tostring",
                    "local t = setmetatable({}, {}) getmetatable(t).__tostring = function() return tostring(t) end return (pcall(tostring, t))"
                ),
                (
                    "game in format in game",
                    "local t = setmetatable({}, {}) getmetatable(t).__tostring = function() game.text('x') return string.format('%s', t) end return (pcall(tostring, t))"
                ),
                ("coroutines in coroutines", "local function f() coroutine.wrap(f)() end return (pcall(f))"),
                ("a parser", "return (load('return ' .. ('('):rep(150) .. '1' .. (')'):rep(150))) ~= nil"),
                ("a long parser", "return (load('return ' .. ('('):rep(100000) .. '1' .. (')'):rep(100000))) == nil"),
                ("a table in a table", "return (load('return ' .. ('{'):rep(190) .. '1' .. ('}'):rep(190))) ~= nil"),
                (
                    "a pattern",
                    "return (pcall(string.rep('a', 300000).find, string.rep('a', 300000), string.rep('a?', 300000) .. 'b'))"
                ),
            }
        )
        {
            s = New(new Game(), new Limits { Fuel = 1000000000, Bytes = 64 << 20 });
            s.Failed += e => { };
            got = Get(() => s.Run(code));
            tests.Check("deep in C, " + what, got is bool, got + "");
            tests.Same(
                "after that, " + what,
                Get(() =>
                    s.Run(
                        "local t = {} for i = 1, 100 do t[i] = tostring(i) end table.sort(t) return table.concat(t):len() + game.low(1)"
                    )
                ),
                193.0
            );
        }

        // An error whose own text fails.
        game = new Game();
        s = New(game);
        var failed = new List<string>();
        s.Failed += e => failed.Add(e.Message);
        s.Run("coroutine.wrap(function() game.read() error('x') end)()");
        game.Texts[0].SetResult("");
        s.Update();
        tests.Same("an error of a script's own coroutine after it waited", failed.Count, 1);
        End(() => s.Run("game.read() error(setmetatable({}, {__tostring = function() error('no text') end}))"));
        game.Texts[1].SetResult("");
        s.Update();
        tests.Same("an error whose text fails, after waiting", failed.Count, 2);
        got = Get(() => s.Run("error(setmetatable({}, {__tostring = function() error('no text') end}))"));
        tests.Check("an error whose text fails", (got + "").StartsWith("ScriptError"), got + "");
        tests.Same("afterwards", Get(() => s.Run("return 1 + 1")), 2.0);

        // Scripts play with the coroutine that C# made for them.
        foreach (
            string code in new[]
            {
                "coroutine.close(coroutine.running())",
                "me = coroutine.running() return 1",
                "return coroutine.status(me)",
                "return (coroutine.resume(me))",
                "coroutine.close(me)",
                "coroutine.wrap(function() coroutine.close(me) end)()",
                "coroutine.yield(1)",
                "coroutine.yield(coroutine.yield(game.find()))",
                "local w = coroutine.wrap(function() coroutine.yield(me) end) w() w()",
                "me = coroutine.running() game.read()",
                "return (coroutine.resume(me, 1, true, 2))",
                "coroutine.close(me)",
            }
        )
            End(() => s.Run(code));
        foreach (TaskCompletionSource<string> one in game.Texts)
            one.TrySetResult("late");
        string end = End(s.Update);
        tests.Same("after a script played with its coroutines", end + Get(() => s.Run("return 1 + 1")), "2");

        // A list with names too.
        tests.Check(
            "a table that is a list and has names",
            (Get(() => s.Run("return {1, 2, x = 3}")) is object[] l) == false,
            "x is lost without a word"
        );
        tests.Check(
            "a list with a hole",
            Get(() => s.Run("local t = {} t[1] = 1 t[2] = 2 t[4] = 4 return t")) is object[] holes
                && (holes.Length == 4 || holes.Length == 2)
        );

        // Memory ends while an answer is taken, and the script catches that.
        game = new Game { Page = new string('p', 4 << 20) };
        s = New(game, new Limits { Fuel = 5000000000, Bytes = 48 << 20 });
        for (int i = 0; i < 200; i++)
            game.Team.Add(new Hero());
        got = Get(() =>
            s.Run(
                "local a, n = {}, 0 for i = 1, 200 do if not pcall(function() a[#a + 1] = game.load() end) then n = n + 1 end end a = nil collectgarbage() return n"
            )
        );
        // guest.h stops the script then, and says so.
        tests.Check(
            "memory ends while answers are taken",
            got is double || (got + "").StartsWith("ScriptError"),
            got + ""
        );
    }

    static void Python(Tests tests)
    {
        // The collector runs a function of a script while a list of the game is read, and that one calls the game.
        var game = new Game();
        ScriptHost s = New(game);
        s.MaxObjects = 50;
        s.Run(
            "import gc, weakref\nclass Litter:\n  def __del__(self): game.text('x' * 5000)\ndef litter():\n  a = Litter(); a.me = a\ndef run():\n  for i in range(300):\n    for j in range(20): litter()\n    if game.low(1) != 1 or len(game.holes(50)) != 50 or game.find() is not game.find(): return i\n  return 'good'"
        );
        tests.Same("functions of the collector that call the game", Get(() => s.Call("run")), "good");
        tests.Same(
            "a weak hand",
            Get(() => s.Run("w = {}\nimport weakref\ntry: weakref.ref(game.make())\nexcept TypeError: w = 'none'\nw")),
            "none"
        );

        // Depth in C.
        foreach (
            (string what, string code) in new[]
            {
                ("a function in itself", "def f(): return f() + 1\ntry: f()\nexcept RecursionError: r = 'caught'\nr"),
                (
                    "a key that sorts",
                    "def f(x): return sorted([3, 2, 1], key=f)\ntry: f(1)\nexcept RecursionError: r = 'caught'\nr"
                ),
                (
                    "a text of an object",
                    "class A:\n  def __repr__(self): return f'{[self]}'\ntry: repr(A())\nexcept RecursionError: r = 'caught'\nr"
                ),
                (
                    "game in repr in game",
                    "class A:\n  def __repr__(self): game.text('x'); return repr([self])\ntry: repr(A())\nexcept RecursionError: r = 'caught'\nr"
                ),
                ("lists in lists", "d = []\nfor i in range(100000): d = [d]\nd = None\n'good'"),
                (
                    "a text of lists in lists",
                    "d = []\nfor i in range(100000): d = [d]\ntry: repr(d)\nexcept RecursionError: r = 'caught'\nr"
                ),
                ("JSON", "import json\ntry: json.loads('[' * 200000)\nexcept RecursionError: r = 'caught'\nr"),
                (
                    "a script with brackets",
                    "try: eval('(' * 100000)\nexcept (SyntaxError, MemoryError, RecursionError): r = 'caught'\nr"
                ),
                (
                    "a script with minus signs",
                    "try: eval('-' * 100000 + '1')\nexcept (SyntaxError, MemoryError, RecursionError): r = 'caught'\nr"
                ),
                (
                    "a regular expression",
                    "import re\ntry: re.compile('(' * 50000 + ')' * 50000)\nexcept (re.error, RecursionError, OverflowError): r = 'caught'\nr"
                ),
                (
                    "tasks that wait for each other",
                    "async def one(): return await game.read()\nasync def next(t): return await t\nt = create_task(one())\nfor i in range(20000): t = create_task(next(t))\n'good'"
                ),
            }
        )
        {
            s = New(game = new Game(), new Limits { Fuel = 5000000000, Bytes = 64 << 20 });
            s.Failed += e => { };
            object got = Get(() => s.Run(code));
            tests.Check("deep in C, " + what, got is string g && !g.StartsWith("ScriptError"), got + "");
            foreach (TaskCompletionSource<string> one in game.Texts)
                one.SetResult("late");
            string end = End(s.Update);
            tests.Same(
                "after that, " + what,
                end + Get(() => s.Run("''.join(map(str, sorted([3, 1, 2]))) + str(game.low(1))")),
                "1231"
            );
        }

        // What a script can do to the row of bytes and to the names that it shares with the bridge.
        foreach (
            string code in new[]
            {
                "GameError = create_task = None",
                "del game, GameError",
                "import sys; sys.stdout = None; print('x')",
                "import sys; sys.stdout.write(5)",
                "import sys; sys.modules.clear()",
                "import builtins; builtins.__import__ = None",
                "globals().clear()",
                "raise SystemExit(3)",
                "raise KeyboardInterrupt",
                "exit()",
                "import os; os._exit(3)",
                "import os; os.abort()",
                "class E(Exception):\n  def __str__(self): raise self\nraise E()",
                "class E(Exception):\n  def __str__(self): return 5\nraise E()",
                "raise SyntaxError('mine', (None, None, None, None))",
                "e = SyntaxError(); del e.msg; raise e",
                "import gc; [setattr(o, 'x', 1) for o in gc.get_objects() if type(o).__module__ == 'game']",
                "import gc; [o.close() for o in gc.get_objects() if type(o).__name__ == 'coroutine']",
                "async def f(): await f.me\nf.me = f(); f.me",
                "async def f(): await t\nt = create_task(f()); 1",
                "a = create_task((lambda: (yield))())",
                "import sys; sys.setrecursionlimit(10 ** 9)\ndef f(): return f() + 1\nf()",
                "import time; time.sleep(1)",
                "import threading; threading.Thread(target=print).start()",
                "import random; random.SystemRandom().random()",
            }
        )
        {
            s = New(game = new Game(), new Limits { Fuel = 2000000000, Bytes = 64 << 20 });
            s.Failed += e => { };
            s.Run("def give(x): return x");
            s.Checkpoint();
            string said = Get(() => s.Run(code)) + "";
            tests.Note(code.Split('\n')[0] + ": " + said);
            tests.Same("a sum, after " + code, Get(() => s.Run("1 + 1")), 2.0);
        }
    }

    static void Js(Tests tests)
    {
        var game = new Game();
        ScriptHost s = New(game);
        var failed = new List<string>();
        s.Failed += e => failed.Add(e.Message);
        game.Back = n => n == 0 ? (string)s.Call("again", "x") : "back " + n;
        s.Run("function again(x) { return x + game.text('inner') }");
        foreach (
            (string what, string code, object want) in new (string, string, object)[]
            {
                (
                    "a getter that calls the game",
                    "game.move({ get hero() { game.text('x'.repeat(5000)); return game.find() }, x: 1 }); 1",
                    1.0
                ),
                ("a getter that calls C#, which calls a script", "game.text((() => game.call(0))())", "xinner"),
                (
                    "a getter that does that among arguments",
                    "game.dig({ a: 1, get names() { return [game.call(0), game.call(0)] }, steps: [], shot: { get at() { game.call(0); return 1 }, x: 2 } })",
                    4.0
                ),
                (
                    "a list that gets shorter",
                    "const a = [1, 2, 3, 4]; Object.defineProperty(a, 1, { get() { a.length = 2; return 5 } }); try { game.sum(a) } catch (e) { e.message }",
                    "sum: argument 1 should be a whole number from -2147483648 to 2147483647 and is null"
                ),
                ("a list that is a proxy", "game.sum(new Proxy([1, 2, 3], {}))", 6.0),
                (
                    "a proxy that was taken back",
                    "const { proxy, revoke } = Proxy.revocable([], {}); revoke(); try { game.sum(proxy); 'no error' } catch (e) { 'an error' }",
                    "an error"
                ),
                (
                    "a list of a million places",
                    "try { const a = []; a.length = 2 ** 32 - 1; game.sum(a) } catch (e) { e.message }",
                    "a list for the game is too long"
                ),
                ("a list with holes", "try { game.sum([1, , 3]) } catch (e) { 'an error' }", "an error"),
                (
                    "an object made of a hero",
                    "const h = Object.create(game.find()); try { h.name } catch (e) { 'an error' }",
                    "an error"
                ),
                (
                    "a member of another class",
                    "const g = Object.getOwnPropertyDescriptor(Object.getPrototypeOf(game.find()), 'name').get; try { g.call(game.key) } catch (e) { 'an error' }",
                    "an error"
                ),
                (
                    "a member without its object",
                    "const { heal } = game.find(); try { heal(1) } catch (e) { 'an error' }",
                    "an error"
                ),
                (
                    "the class of a hero",
                    "try { new (game.find().constructor)(); Object.getPrototypeOf(game.find()).x = 1; Object.getPrototypeOf(game.find()).x === undefined } catch (e) { false }",
                    true
                ),
                ("two hands on one hero", "game.find() === game.find()", true),
                ("one hero", "const a = game.find(); a === game.find()", true),
                ("a weak hand", "const w = new WeakRef(game.make()); typeof w.deref()", "undefined"),
                (
                    "a note on a hero",
                    "const m = new WeakMap(), h1 = game.find(); h1.note = 5; m.set(h1, 6); h1.note + m.get(game.find())",
                    11.0
                ),
                (
                    "bytes in the middle of others",
                    "try { game.text(new Uint8Array([1, 2]).subarray(1)) } catch (e) { e.message }",
                    "text: argument 1 should be a text and is bytes"
                ),
                (
                    "no bytes",
                    "try { game.text(new Uint8Array(0)) } catch (e) { e.message }",
                    "text: argument 1 should be a text and is bytes"
                ),
                (
                    "this in a function with a dot",
                    "globalThis.shop = { price: 5, open() { return this && this.price } }; 1",
                    1.0
                ),
                ("a number that is no whole one", "try { game.low(1.5) } catch (e) { 'an error' }", "an error"),
                ("not a number", "try { game.low(NaN) } catch (e) { 'an error' }", "an error"),
                ("minus zero", "Object.is(game.low(-0), 0)", true),
                (
                    "a prototype with more",
                    "Object.prototype.extra = 1; const r = game.dig({ a: 1, names: [], steps: [], shot: { at: 1, x: 2 } }); delete Object.prototype.extra; r",
                    2.0
                ),
                (
                    "a field named __proto__",
                    "game.dig(JSON.parse('{\"__proto__\": 1, \"a\": 1, \"names\": [], \"steps\": [], \"shot\": { \"at\": 1, \"x\": 2 }}'))",
                    2.0
                ),
                (
                    "setters of others",
                    "Object.defineProperty(Object.prototype, 'at', { set() { throw 1 }, configurable: true }); const q = game.shot().at; delete Object.prototype.at; q",
                    77.0
                ),
            }
        )
            tests.Same(what, Get(() => s.Run("{ " + code + " }")), want);
        tests.Same("a function with a dot that uses this", Get(() => s.Call("shop.open")), 5.0);

        // What stands behind an await runs before Run comes back, when no answer of the game is missing.
        const string later = "async function later(x) { await null; await 0; game.text('' + x); return x + 1 } ";
        foreach (
            (string code, object want) in new (string, object)[]
            {
                (later + "later(1); 5", 5.0),
                (later + "later(2)", 3.0),
                ("new Promise(() => {})", null),
                ("(async () => { await null; throw new Error('gone') })()", "ScriptError: script:1:38: Error: gone"),
                ("(async () => { try { await Promise.reject(4) } catch (e) { return e } })()", 4.0),
                ("Promise.reject(1).catch(() => {}); 9", 9.0),
                ("(function f() { Promise.resolve().then(f) })()", "ScriptError: the script was stopped"),
                ("Promise.resolve().then(() => { for (;;); }); 1", "ScriptError: the script was stopped"),
            }
        )
        {
            ScriptHost one = New(new Game(), new Limits { Fuel = 200000000, Bytes = 64 << 20 });
            one.Failed += e => { };
            one.Checkpoint();
            object got = Get(() => one.Run(code));
            // An error has more behind these words.
            string is_ = (got ?? "null") + "",
                should = (want ?? "null") + "";
            tests.Check(
                "behind an await: " + code,
                want is string ? is_.StartsWith(should) : is_ == should,
                "got " + is_ + ", want " + should
            );
            tests.Same("after it: " + code, Get(() => one.Run("1 + 1")), 2.0);
        }
        // Whatever a script does, the next one runs.
        foreach (
            string code in new[]
            {
                "let a = []; for (;;) a.push(a.slice())",
                "'x'.repeat(2 ** 30)",
                "new Uint8Array(2 ** 31)",
                "let l = []; l.push(l); JSON.stringify(l)",
                "throw null",
                "throw { toString() { throw 5 } }",
                "}{",
                "import('x')",
                "/(a+)+$/.test('a'.repeat(40) + 'b')",
                "let d = []; for (let i = 0; i < 1e5; i++) d = [d]; JSON.stringify(d)",
                "[].concat(...new Array(1e6))",
                "Object.prototype.toString = null; globalThis.text = 5; Array.prototype.map = null",
            }
        )
        {
            ScriptHost one = New(new Game(), new Limits { Fuel = 200000000, Bytes = 64 << 20 });
            one.Failed += e => { };
            one.Checkpoint();
            string end = Get(() => one.Run(code)) + "";
            tests.Check(
                "a script that ends badly: " + code,
                !end.Contains("Exception") && !end.Contains("Trap") && 2.0.Equals(Get(() => one.Run("1 + 1"))),
                end
            );
        }

        s.Run(
            "var seen = 0; const r = new FinalizationRegistry(() => { seen++; game.text('gone') }); for (let i = 0; i < 100; i++) r.register(game.make(), 1); 1"
        );
        s.Run("1");
        tests.Check("functions for what is gone", Get(() => s.Run("seen")) is double seen, "");

        // Depth: scripts, regular expressions, JSON, and values for the game near the end of the stack.
        foreach (
            (string what, string code) in new[]
            {
                (
                    "a function in itself",
                    "function f() { return f() + 1 } try { f() } catch (e) { e.constructor.name }"
                ),
                (
                    "values at the end of the stack",
                    "let deep = []; for (let i = 0; i < 95; i++) deep = [deep]; let n = 0; function f() { n++; try { f() } catch (e) { } try { game.sum(deep) } catch (e) { } } f(); 'good'"
                ),
                (
                    "game and script by turns",
                    "function f() { const o = { get hero() { return f() }, x: 1 }; game.move(o) } try { f() } catch (e) { 'caught' }"
                ),
                ("JSON", "let t = '['.repeat(200000); try { JSON.parse(t) } catch (e) { 'caught' }"),
                ("a script with brackets", "try { eval('('.repeat(100000)) } catch (e) { 'caught' }"),
                (
                    "a regular expression",
                    "try { new RegExp('('.repeat(50000) + ')'.repeat(50000)).test('a'); 'good' } catch (e) { 'caught' }"
                ),
                ("a list in lists", "let d = []; for (let i = 0; i < 100000; i++) d = [d]; d = null; 'good'"),
                (
                    "lists of a script",
                    "try { eval('['.repeat(100000) + '1' + ']'.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "objects of a script",
                    "try { eval('({a:'.repeat(100000) + '1' + '})'.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "indexes",
                    "try { eval('a['.repeat(100000) + '1' + ']'.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "calls",
                    "try { eval('f('.repeat(100000) + '1' + ')'.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                ("signs", "try { eval('- '.repeat(100000) + '1' + ''.repeat(100000)); 'good' } catch (e) { 'caught' }"),
                (
                    "typeof",
                    "try { eval('typeof '.repeat(100000) + '1' + ''.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "assignments",
                    "try { eval('a = '.repeat(100000) + '1' + ''.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "choices",
                    "try { eval('1 ? '.repeat(100000) + '1' + ': 2'.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "powers",
                    "try { eval('2 ** '.repeat(100000) + '1' + ''.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "functions in functions",
                    "try { eval('(function () { return '.repeat(100000) + '1' + '})'.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "async functions",
                    "try { eval('(async () => '.repeat(100000) + '1' + '())'.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "texts in texts",
                    "try { eval('`${'.repeat(100000) + '1' + '}`'.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "classes",
                    "try { eval('(class { a = '.repeat(100000) + '1' + '})'.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "values of arguments",
                    "try { eval('(a = '.repeat(100000) + '1' + ' => 1)'.repeat(100000)); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "values into JSON",
                    "let d = []; for (let i = 0; i < 100000; i++) d = [d]; try { JSON.stringify(d) } catch (e) { 'caught' }"
                ),
                (
                    "a flat list of lists",
                    "let d = []; for (let i = 0; i < 100000; i++) d = [d]; try { d.flat(Infinity); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "has of a proxy",
                    "let p = {}; for (let i = 0; i < 100000; i++) p = new Proxy(p, {}); try { 'a' in p; 'good' } catch (e) { 'caught' }"
                ),
                (
                    "keys of a proxy",
                    "let p = {}; for (let i = 0; i < 100000; i++) p = new Proxy(p, {}); try { Object.keys(p); 'good' } catch (e) { 'caught' }"
                ),
                (
                    "prototype of a proxy",
                    "let p = {}; for (let i = 0; i < 100000; i++) p = new Proxy(p, {}); try { Object.getPrototypeOf(p); 'good' } catch (e) { 'caught' }"
                ),
            }
        )
        {
            ScriptHost t = New(new Game(), new Limits { Fuel = 5000000000, Bytes = 64 << 20 });
            t.Failed += e => { };
            object got = Get(() => t.Run(code));
            tests.Check("deep in C, " + what, got is string g && !g.StartsWith("ScriptError"), got + "");
            tests.Same("after that, " + what, Get(() => t.Run("[3, 1, 2].sort().join('') + game.low(1)")), "1231");
        }
        tests.Same("errors that nobody waited for", string.Join("|", failed), "");

        // quickjs-fast keeps the shapes of small objects for a while, and a shape holds its prototype. An object of the game in there goes when it went before: at once, or for a class with the next collection.
        s = New(new Game());
        s.Run("(() => { const o = Object.create({ mine: game.make() }); o.a = 1 })()");
        tests.Same("an object of the game in a prototype that went", s.Objects, 1);
        s.Run("(() => { class A { static mine = game.make(); constructor() { this.a = 1 } } new A })()");
        tests.Same("an object of the game in a class that went", s.Objects, 2);
        s.Collect();
        tests.Same("the same after a collection", s.Objects, 1);

        // What games do most, and where an engine takes short ways: quickjs.patch of today, the one of before, or QuickJS itself some day. Each must end where the long one ends.
        foreach (
            (string what, string code, string want) in new[]
            {
                (
                    "a list that changes while it is given",
                    "let w; const make = () => { const l = [{ valueOf() { w.deref().length = 0; return 1 } }, { valueOf() { return 3 } }, { valueOf() { return 4 } }]; w = new WeakRef(l); return l }; Math.max.apply(null, make()) + ' ' + Reflect.apply(Math.max, null, make())",
                    "4 4"
                ),
                (
                    "lists with another iterator",
                    "[...[0]]; const p = Array.prototype, was = p[Symbol.iterator]; p[Symbol.iterator] = function* () { yield 7 }; const r = [...[1, 2]] + ' ' + Math.max(...[1, 2]); p[Symbol.iterator] = was; r + ' ' + [...[1, 2]]",
                    "7 7 1,2"
                ),
                (
                    "lists with another next",
                    "const p = Object.getPrototypeOf([][Symbol.iterator]()), was = p.next; p.next = () => ({ done: true }); let n = 0; for (const x of [1, 2]) n++; const r = [...[1, 2]].length + ' ' + n; p.next = was; r",
                    "0 0"
                ),
                (
                    "a list that grows and shrinks in its loop",
                    "const l = [1, 2, 3]; let n = 0; for (const x of l) { n += x; if (x == 2) l.push(9); if (x == 9) l.length = 1 } let m = 0; for (const x of [1, , 3]) m += x ?? 100; n + ' ' + m",
                    "15 104"
                ),
                (
                    "a list with holes, from its prototype",
                    "Array.prototype[1] = 5; const r = [...[1, , 3]] + ' ' + Math.max(...[1, , 3]); delete Array.prototype[1]; const l = [1, 2]; l.length = 4; r + ' ' + [...[1, , 3]] + ' ' + [...l].length",
                    "1,5,3 5 1,,3 4"
                ),
                (
                    "a list that is put together of holes and other lists",
                    "const h = [, ...[1, 2]], t = [1, , ...[2, 3], , ...[], ...'ab', ...new Set([4])], many = Array.from({ length: 5000 }, (_, i) => i), all = [...many, ...many, 7]; [h.length, 0 in h, h[2], t.length, 1 in t, t[3], t.at(-1), all.length, all[9999], all.at(-1)].join()",
                    "3,false,2,8,false,3,4,10001,4999,7"
                ),
                (
                    "fields that go and come",
                    "const o = {}; for (let i = 0; i < 3000; i++) o['p' + i % 1500] = i; for (let i = 0; i < 1500; i += 2) delete o['p' + i]; o.p0 = 'new'; Object.keys(o).length + ' ' + o.p1 + ' ' + o.p2 + ' ' + Object.keys(o).pop()",
                    "751 1501 undefined p0"
                ),
                (
                    "names of symbols, and texts",
                    "const t = 'he' + 'ro', a = Symbol('hero'), b = Symbol('hero'); [a.description === t, a.description === b.description, a === b, 'a' + 1 === 'a1', 'a1' === 'a2']",
                    "[True, True, False, True, False]"
                ),
                (
                    "numbers side by side",
                    "[0.5 < 1, 1 <= 0.5, NaN < 1, NaN >= NaN, NaN != NaN, -0 === 0, 2 ** 31 > 2147483647, 1.5 == 1.5, 1 == 1.5]",
                    "[True, False, False, False, True, True, True, True, False]"
                ),
                (
                    "let counts",
                    "let i = 2147483646, r = []; for (let k = 0; k < 3; k++) { i++; r.push(i) } let t = '5'; t++; let u = 1n; u++; try { v++; let v = 1 } catch (e) { r.push(e.name) } const c = 1; try { c++ } catch (e) { r.push(e.name) } r.push(t, String(u)); r.join()",
                    "2147483647,2147483648,2147483649,ReferenceError,TypeError,6,2"
                ),
                (
                    "literals",
                    "const o = { a: 1, a: 2, ['b']: 3, get c() { return 4 }, c: 5, __proto__: { d: 6 } }; Object.freeze(o); [o.a, o.b, o.c, o.d, Object.keys(o).join('')].join()",
                    "2,3,5,6,abc"
                ),
                (
                    "classes that go",
                    "let n = 0; for (let r = 0; r < 300; r++) { class A { constructor() { this.x = r; this.y = 1 } } const a = new A, b = new A; delete a.x; b.z = 1; n += Object.keys(a).length + Object.keys(b).length + (b instanceof A) } n + ''",
                    "1500"
                ),
            }
        )
        {
            ScriptHost t = New(new Game());
            t.Failed += e => { };
            tests.Same("short ways, " + what, Show(Get(() => t.Run("{ " + code + " }"))), want);
        }
    }

    static string Show(object v)
    {
        return v is System.Collections.IEnumerable all && !(v is string)
            ? "[" + string.Join(", ", all.Cast<object>()) + "]"
            : v + "";
    }
}
