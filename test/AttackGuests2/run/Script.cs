// Scripts in QuickJS and in Lua: what they reach, how they wait, what they cost.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WasmCore;

static class Script
{
    static string folder;
    static readonly Dictionary<string, Module> modules = new Dictionary<string, Module>();

    public static void From(string f)
    {
        folder = f;
    }

    public static ScriptHost New(Game game, bool lua, out Instance engine, Limits limits = null, Store store = null)
    {
        string file = lua ? "lua.wasm" : "quickjs.wasm";
        if (!modules.TryGetValue(file, out Module module))
            modules[file] = module = new Module(File.ReadAllBytes(Path.Combine(folder, file)));
        var scripts = new ScriptHost().Give(game);
        Imports imports = scripts.AddTo(new Imports());
        if (!lua)
            new Wasi().AddTo(imports, module);
        engine = new Instance(
            module,
            imports,
            store ?? new Store(limits ?? new Limits { Fuel = 2000000000, Bytes = 128 << 20 })
        );
        if (module.ExportNames.Contains("_initialize"))
            engine.Call("_initialize");
        scripts.First(engine);
        return scripts;
    }

    public static string End(Action act)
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

    public static object Get(Func<object> f)
    {
        try
        {
            object r = f();
            return r is Hero ? r.GetType().Name : r;
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message.Split('\n')[0];
        }
    }

    static bool isLua;
    static Tests tests;

    static string Of(string js, string lua)
    {
        return isLua ? lua : js;
    }

    static ScriptHost New(Game game, Limits limits = null)
    {
        return New(game, isLua, out _, limits);
    }

    // What a script gives, in an engine of its own.
    static object Run(string js, string lua, Game game = null)
    {
        return Get(() => New(game ?? new Game()).Run(Of(js, lua)));
    }

    public static int All(string from, string known, bool lua)
    {
        folder = from;
        isLua = lua;
        tests = new Tests(known, lua ? "lua" : "js");
        Reach();
        Values();
        Arrays();
        Waits();
        Limited();
        Frames();
        return tests.Done();
    }

    // ---- what a script reaches

    static void Reach()
    {
        // Every name that an object of the game knows.
        if (!isLua)
        {
            tests.Same(
                "names of a hero",
                Run(
                    "const all = []; for (let o = game.find(); o && o !== Object.prototype; o = Object.getPrototypeOf(o)) all.push(...Reflect.ownKeys(o)); all.map(String).sort().join(' ')",
                    ""
                ),
                "heal hp name self"
            );
            tests.Same(
                "a hidden member by its name",
                Run("const h = game.find(); [h.secret, h.Secret, h['4711'], h.get_Secret, h.Hp].join()", ""),
                ",,,,"
            );
            // Hero has "heal" where Vault has "label" and "open".
            tests.Check(
                "a hero with the prototype of a vault",
                (
                    Run(
                        "const h = game.find(); Object.setPrototypeOf(h, Object.getPrototypeOf(game.vault())); try { const c = h.coins, l = h.label(); 'coins ' + c + ', label ' + l } catch (e) { e.message }",
                        ""
                    ) + ""
                ).Contains("object is not"),
                Run(
                    "const h = game.find(); Object.setPrototypeOf(h, Object.getPrototypeOf(game.vault())); try { const c = h.coins, l = h.label(); 'coins ' + c + ', label ' + l } catch (e) { e.message }",
                    ""
                ) + ""
            );
            tests.Same("a setter that is hidden", Run("const h = game.find(); h.hp = 500; h.hp", ""), 7.0);
            tests.Check(
                "a setter that is hidden, in strict code",
                (Run("'use strict'; game.find().hp = 500", "") + "").StartsWith("ScriptError"),
                ""
            );
            foreach (
                string one in new[]
                {
                    "import('fs').then(() => 1, e => 2); 1",
                    "try { new Function('return this')().game === game } catch (e) { 'no' }",
                    "typeof std + typeof os + typeof require + typeof process + typeof fetch + typeof WebAssembly",
                    "try { Atomics.wait(new Int32Array(new SharedArrayBuffer(8)), 0, 0, 10) } catch (e) { 'no' }",
                    "new Date().getTime() > 1e12",
                    "[...'abc'.matchAll(/./g)].length",
                    "structuredClone === undefined",
                    "queueMicrotask(() => {}); 1",
                    "performance.now()",
                    "new Error('x', { cause: game }).cause === game",
                }
            )
            {
                ScriptHost s = New(new Game());
                object got = Get(() => s.Run(one));
                tests.Same("the engine lives after " + one, Get(() => s.Run("1 + 1")), 2.0);
            }
        }
        else
        {
            tests.Same(
                "a hidden member by its name",
                Run("", "local h = game.find() return tostring(h.secret) .. tostring(h.Secret) .. tostring(h.Hp)"),
                "nilnilnil"
            );
            tests.Check(
                "a setter that is hidden",
                (Run("", "game.find().hp = 500") + "").Contains("no hp that a script can set"),
                Run("", "game.find().hp = 500") + ""
            );
            tests.Same(
                "getmetatable of a hero",
                Run("", "return tostring(getmetatable(game.find())) .. tostring(pcall(setmetatable, game.find(), {}))"),
                "falsefalse"
            );
            tests.Check(
                "a compiled script by load",
                (
                    Run("", "local f, why = load(string.dump(function() return 5 end)) return f and f() or why") + ""
                ).Contains("binary"),
                Run("", "local f, why = load(string.dump(function() return 5 end)) return f and f() or why") + ""
            );
            // A damaged compiled script: what it does to the engine, and what C# says.
            ScriptHost broken = New(new Game());
            object got = Get(() =>
                broken.Run(
                    "local d = string.dump(function(a, b) local t = {a, b} return t[1] + b end) local r = math.random for i = 1, 3000 do local at = r(30, #d) local s = d:sub(1, at - 1) .. string.char(r(0, 255)) .. d:sub(at + 1) local f = load(s, 'x', 'b') if f then pcall(f, 1, 2) end end return 'lives'"
                )
            );
            tests.Same("damaged compiled scripts", got, "lives");
            tests.Check(
                "dot in place of a colon on another hero",
                (Run("", "local a, b = game.make(), game.make() return a.heal(b, 5)") + "") != "x"
            );
        }

        // Class members named as the languages' own.
        tests.Same(
            "members named __proto__, constructor, __index and toString",
            Run(
                "const o = game.odd(); [o.__proto__, o.constructor(), o.__index(), o.toString(), o.plain()].join()",
                "local o = game.odd() return table.concat({ o.__proto__, o:constructor(), o:__index(), o:toString(), o:plain() }, ',')"
            ),
            "1,2,3,odd,4"
        );

        // A promise asks each result for "then".
        var game = new Game();
        ScriptHost q = New(game);
        End(() =>
            q.Run(
                Of(
                    "async function f() { return game.quest() } f().then(q => game.say('quest ' + q.number()), e => game.say(e.message)); 1",
                    "game.say('quest ' .. game.quest():number())"
                )
            )
        );
        tests.Same("an object with a member then", string.Join("|", game.Said), "quest 6");

        // An object that was let go, made up or of another engine.
        game = new Game();
        ScriptHost one1 = New(game),
            two = New(new Game());
        one1.Run(Of("var mine = game.make()", "mine = game.make()"));
        var hero = (Hero)one1.Run(Of("mine", "return mine"));
        tests.Same(
            "an object of another engine by C#",
            Get(() => two.Call(Of("Object.is", "rawequal"), hero, hero)),
            true
        );
        tests.Check("it is counted there", two.Objects >= 1);

        // The names of C# that errors show.
        tests.Check(
            "an exception of C# shows no place in C#",
            !(
                Run(
                    "try { game.raise('why') } catch (e) { String(e.stack) + Reflect.ownKeys(e).join() }",
                    "local ok, e = pcall(game.raise, 'why') return e"
                ) + ""
            ).Contains("Game.cs"),
            ""
        );

        // A struct is a copy: what happens to one of its fields is not said to anybody.
        tests.Same(
            "a struct is a copy",
            Run(
                "const c = game.first(); c.x = 9; game.first().x",
                "local c = game.first() c.x = 9 return game.first().x"
            ),
            3.0
        );
    }

    // ---- values

    static void Values()
    {
        // Two names in one text.
        tests.Check(
            "a case that is two names",
            (Run("game.play('easy hard')", "return game.play('easy hard')") + "").StartsWith("ScriptError"),
            Run("game.play('easy hard')", "return game.play('easy hard')") + ""
        );
        tests.Check(
            "a case with a blank behind it",
            (Run("game.play('hard ')", "return game.play('hard ')") + "").StartsWith("ScriptError"),
            Run("game.play('hard ')", "return game.play('hard ')") + ""
        );
        tests.Check(
            "an empty case",
            (Run("game.play('')", "return game.play('')") + "").StartsWith("ScriptError"),
            Run("game.play('')", "return game.play('')") + ""
        );
        tests.Check(
            "a field whose name is two names",
            (Run("game.paint([{ 'x y': 1, y: 2 }])", "return game.paint({ { ['x y'] = 1, y = 2 } })") + "").StartsWith(
                "ScriptError"
            ),
            Run("game.paint([{ 'x y': 1, y: 2 }])", "return game.paint({ { ['x y'] = 1, y = 2 } })") + ""
        );

        // null that a script writes itself is a value, and in C# too.
        tests.Same("a default for what is left out", Run("game.level()", "return game.level()"), "5");
        tests.Same("null in place of a default", Run("game.level(null)", "return game.level(nil)"), "none");

        // Other kinds of things that hold values.
        if (!isLua)
            foreach (
                (string what, string code) in new[]
                {
                    ("a Map", "game.paint(new Map([[1, { x: 1, y: 2 }]]))"),
                    ("a Set", "game.paint(new Set([{ x: 1, y: 2 }]))"),
                    ("a Date", "game.text(new Date())"),
                    ("a boxed text", "game.text(new String('a'))"),
                    ("NaN as a whole number", "game.add(NaN, 1)"),
                    ("Infinity as a whole number", "game.add(Infinity, 1)"),
                    ("a list with holes", "game.paint([, { x: 1, y: 2 }])"),
                    ("2^31", "game.add(2147483648, 1)"),
                    ("a symbol", "game.text(Symbol('a'))"),
                    ("a sum that is too large, in C#", "game.add(2147483647, 0) === 2147483647 ? game.text(5) : 1"),
                }
            )
            {
                object got = Run(code, "");
                tests.Check(what, (got + "").StartsWith("ScriptError: TypeError"), got + "");
            }
        tests.Same(
            "a list of the largest kinds of texts",
            Run("game.text('\\0\\uffff\\u{1f600}').length", "return utf8.len(game.text('\\0\\u{ffff}\\u{1f600}'))"),
            isLua ? 3.0 : 4.0
        );
    }

    // Arrays as arguments of Call, which C# itself can take for the list of arguments.
    static void Arrays()
    {
        ScriptHost s = New(new Game());
        s.Run(
            Of(
                "function count(...a) { return a.length + ' ' + (Array.isArray(a[0]) ? a[0].length : a[0]) }",
                "function count(...) local a = select(1, ...) return select('#', ...) .. ' ' .. (type(a) == 'table' and #a or tostring(a)) end"
            )
        );
        tests.Same("an array of numbers as an argument", s.Call("count", new[] { 1, 2, 3 }), "1 3");
        tests.Same("an array of texts as an argument", s.Call("count", new[] { "a", "b", "c" }), "1 3");
        // Two that are there: a table of nothing but nil has no length in Lua.
        tests.Same("an array of heroes as an argument", s.Call("count", new[] { new Hero(), new Hero() }), "1 2");
        tests.Same("a list of texts as an argument", s.Call("count", new List<string> { "a", "b", "c" }), "1 3");
        // An error of several lines.
        object got = Get(() => s.Run(Of("throw new Error('one\\ntwo')", "error('one\\ntwo')")));
        try
        {
            s.Run(Of("throw new Error('one\\ntwo')", "error('one\\ntwo')"));
        }
        catch (ScriptError e)
        {
            tests.Check(
                "an error of two lines",
                e.Message.Contains("one") && e.Calls.Contains("two"),
                e.Message + "|" + e.Calls
            );
        }
        tests.Same(
            "a number too large for a long",
            Get(() => s.Call("count", ulong.MaxValue)) is string t && t.StartsWith("Overflow"),
            true
        );
    }

    // ---- waiting

    static void Waits()
    {
        // C# throws in each way that an async method has.
        var cancelled = new TaskCompletionSource<string>();
        cancelled.SetCanceled();
        foreach (
            (string how, Func<string, Task<string>> answer, string want) in new (
                string,
                Func<string, Task<string>>,
                string
            )[]
            {
                ("at once", t => throw new InvalidOperationException("no window"), "no window"),
                (
                    "in a task that has ended",
                    t => Task.FromException<string>(new InvalidOperationException("no window")),
                    "no window"
                ),
                (
                    "two at a time",
                    t =>
                    {
                        var s = new TaskCompletionSource<string>();
                        s.SetException(
                            new Exception[] { new InvalidOperationException("no window"), new Exception("b") }
                        );
                        return s.Task;
                    },
                    "no window"
                ),
                ("by ending it", t => cancelled.Task, "canceled"),
                ("with no task", t => null, "no Task"),
            }
        )
        {
            var game = new Game { Answer = answer };
            ScriptHost s = New(game);
            string end = End(() =>
                s.Run(
                    Of(
                        "(async () => { try { await game.ask('a'); game.say('good') } catch (e) { game.say(e.message) } })(); 1",
                        "local ok, e = pcall(game.ask, 'a') game.say(ok and 'good' or e)"
                    )
                )
            );
            s.Update();
            string said = end + string.Join("|", game.Said);
            tests.Check("await while C# throws " + how, said.Contains(want), said);
        }

        // C# calls back into the same script while it waits, and from the answer itself.
        {
            var game = new Game();
            ScriptHost s = New(game);
            game.Back = what => s.Call("other", what);
            s.Run(
                Of(
                    "function other(x) { return 'o' + x } async function go() { const a = await game.ask('1'); const b = game.call(a); const c = await game.ask('2'); game.say(a + b + c + game.call('z')) } go(); 1",
                    "function other(x) return 'o' .. x end local a = game.ask('1') local b = game.call(a) local c = game.ask('2') game.say(a .. b .. c .. game.call('z'))"
                )
            );
            tests.Same("a call while the script waits", s.Call("other", "x"), "ox");
            game.Asked[0].SetResult("A");
            s.Update();
            game.Asked[1].SetResult("B");
            tests.Same("a call when the answer is there and not taken", s.Call("other", "y"), "oy");
            s.Update();
            tests.Same("waiting and calling back by turns", string.Join("|", game.Said), "AoABoz");

            // The method of the game looks for answers itself, in the middle of a script.
            game.Said.Clear();
            game.Back = what =>
            {
                game.Asked[game.Asked.Count - 1].SetResult("early");
                s.Update();
                return "back";
            };
            s.Run(
                Of(
                    "(async () => game.say(await game.ask('3')))(); game.say(game.call('')); 1",
                    "coroutine.wrap(function() game.say(game.ask('3')) end)() game.say(game.call(''))"
                )
            );
            s.Update();
            tests.Same(
                "Update from a method that a script called",
                string.Join("|", game.Said.OrderBy(x => x, StringComparer.Ordinal)),
                "back|early"
            );
        }

        // One of several answers ends in an error, and nobody listens to Failed.
        {
            var game = new Game();
            ScriptHost s = New(game);
            for (int i = 0; i < 10; i++)
                s.Run(
                    Of(
                        "(async () => { const a = await game.ask(''); if (a == '3') throw new Error('three'); game.say(a) })(); 1",
                        "local a = game.ask('') if a == '3' then error('three') end game.say(a)"
                    )
                );
            for (int i = 0; i < 10; i++)
                game.Asked[i].SetResult(i + "");
            string ends = "";
            for (int i = 0; i < 4; i++)
                ends += End(s.Update).Contains("three") ? "E" : "-";
            tests.Same("ten answers and one error", ends + string.Join("", game.Said), "E---012456789");
        }

        // The answer is an object, text of 1 MB, and nothing.
        {
            var game = new Game();
            ScriptHost s = New(game);
            s.Run(
                Of(
                    "(async () => { const a = await game.ask(''); game.say(a === null ? 'null' : a.length + '') })(); 1",
                    "local a = game.ask('') game.say(a == nil and 'null' or #a .. '')"
                )
            );
            s.Run(
                Of(
                    "(async () => { const a = await game.ask(''); game.say(a === null ? 'null' : a.length + '') })(); 1",
                    "local a = game.ask('') game.say(a == nil and 'null' or #a .. '')"
                )
            );
            game.Asked[0].SetResult(null);
            game.Asked[1].SetResult(new string('x', 1 << 20));
            s.Update();
            tests.Same("null and a large text as answers", string.Join("|", game.Said), "null|1048576");
        }

        // A script waits in a place where nothing can wait: the game has opened its window by then.
        if (isLua)
        {
            var game = new Game();
            ScriptHost s = New(game);
            s.Run("pcall(table.sort, { 1, 2, 3 }, function(a, b) game.ask('sort') return a < b end)");
            tests.Same("a question where nothing can wait", s.IsWaiting + " " + game.Questions.Count, "False 0");
            // Two scripts have one coroutine, one after the other.
            s.Run("mine = {} mine[coroutine.running()] = 'first'");
            tests.Same(
                "a script sees what another one kept for its coroutine",
                s.Run("return mine[coroutine.running()]"),
                null
            );
        }

        // A thousand scripts wait, and the game ends the scene. Up to three looks at the time, for other work on the machine makes one of them slow.
        long fastest = long.MaxValue;
        for (int look = 0; look < 3 && fastest >= 2000; look++)
        {
            var game = new Game();
            ScriptHost s = New(game);
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 1000; i++)
                s.Run(
                    Of(
                        "(async () => { const a = await game.ask(''); game.say(a); })(); 1",
                        "local a = game.ask('') game.say(a)"
                    )
                );
            s.Update();
            long before = Allocated.Bytes;
            for (int i = 0; i < 100; i++)
                s.Update();
            long made = Allocated.Bytes - before;
            tests.Check("garbage of 100 frames while 1,000 scripts wait", made < 100, made + " bytes");
            for (int i = 999; i >= 0; i--)
                game.Asked[i].SetResult(i + "");
            s.Update();
            tests.Same("1,000 scripts that wait", game.Said.Count + " " + s.IsWaiting, "1000 False");
            fastest = Math.Min(fastest, watch.ElapsedMilliseconds);
        }
        tests.Check("1,000 scripts in two seconds", fastest < 2000, fastest + " ms");
    }

    // ---- limits

    static long Living()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return GC.GetTotalMemory(true);
    }

    // A function of its own, so that nothing of the one before is left.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Unanswered(string how, string script)
    {
        var game = new Game();
        // An engine of 32 MB. C# may hold as much again, and not many times as much.
        ScriptHost s = New(game, new Limits { Bytes = 32 << 20 });
        long at = Living(),
            grew = 0;
        // While the script runs: a stopped one gives everything back.
        game.Back = what => grew = Living() - at >> 20;
        string end = End(() => s.Run(script));
        tests.Note(how + ": C# holds " + grew + " MB, " + end);
        tests.Check(
            "memory of C# for " + how,
            grew >= -1 && grew < 64,
            grew < -1
                ? "not measured: the collector of IL2CPP freed more meanwhile"
                : "C# holds " + grew + " MB, " + end
        );
        // The best of three: .NET compiles Update when it runs the first time.
        double best = double.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            var watch = Stopwatch.StartNew();
            s.Update();
            best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
        }
        tests.Check("a frame after " + how, best < 2, best.ToString("0.0") + " ms for an Update in which nothing came");
        GC.KeepAlive(s);
    }

    static void Limited()
    {
        // What C# keeps for questions that nobody answers. The game gives one task for all, so the rest is ours.
        foreach (
            (string how, string js, string lua) in new[]
            {
                (
                    "questions that nobody answers",
                    "for (let i = 0; i < 100000; i++) game.never(); game.call('')",
                    "for i = 1, 1000000 do local c = coroutine.create(game.never) coroutine.resume(c) coroutine.close(c) end game.call('')"
                ),
                (
                    "questions that a script gives up",
                    "for (let i = 0; i < 100000; i++) game.never(); game.call('')",
                    "for i = 1, 1000000 do local c = coroutine.create(game.never) coroutine.resume(c) pcall(coroutine.resume, c) end game.call('')"
                ),
                (
                    "questions where nothing can wait",
                    null,
                    "local t = { 2, 1 } local f = function() game.never() end for i = 1, 1000000 do pcall(table.sort, t, f) end game.call('')"
                ),
            }
        )
        {
            if (Of(js, lua) == null)
                continue;
            // On a thread of its own: where a collector takes any number for a reference, something of the one before could stay.
            var thread = new System.Threading.Thread(() => Unanswered(how, Of(js, lua)), 16 << 20);
            thread.Start();
            thread.Join();
        }

        // What a method of the game costs that throws, against a loop that only counts: seconds for the same fuel.
        {
            double time(string code)
            {
                ScriptHost s = New(new Game(), new Limits { Fuel = 200000000, Bytes = 64 << 20 });
                var watch = Stopwatch.StartNew();
                End(() => s.Run(code));
                return watch.Elapsed.TotalSeconds;
            }
            double plain = time(Of("for (;;);", "while true do end"));
            foreach (
                (string how, string code) in new[]
                {
                    (
                        "throws",
                        Of("for (;;) try { game.raise('a') } catch (e) { }", "while true do pcall(game.raise, 'a') end")
                    ),
                    (
                        "gets a wrong value",
                        Of("for (;;) try { game.add('a') } catch (e) { }", "while true do pcall(game.add, 'a') end")
                    ),
                    (
                        "is not there",
                        Of(
                            "const h = game.make(); for (;;) try { h.heal() } catch (e) { }",
                            "local h = game.make() while true do pcall(h.heal, h) end"
                        )
                    ),
                }
            )
            {
                double it = time(code);
                tests.Note(how + ": " + it.ToString("0.0") + " s, a plain loop " + plain.ToString("0.0") + " s");
                tests.Check(
                    "time of a loop whose method " + how,
                    it < plain * 10,
                    it.ToString("0.0") + " s for the fuel of a plain loop of " + plain.ToString("0.0") + " s"
                );
            }
        }

        // Large texts and lists.
        foreach (
            (string what, string js, string lua) in new[]
            {
                ("a text of 1 GB from the game", "game.page(1 << 30).length", "return #game.page(1 << 30)"),
                (
                    "a text of 1 GB to the game",
                    "game.text('x'.repeat(2 ** 30 - 100)).length",
                    "return #game.text(('x'):rep(2 ^ 30))"
                ),
                ("a line of 100 MB", "console.log('x'.repeat(100 << 20))", "print(('x'):rep(100 << 20))"),
                ("an error of 60 MB", "throw new Error('x'.repeat(60 << 20))", "error(('x'):rep(60 << 20))"),
                (
                    "a promise that fails with 60 MB",
                    "Promise.reject('x'.repeat(60 << 20)); 1",
                    "coroutine.wrap(function() error(('x'):rep(60 << 20)) end)()"
                ),
                ("a list in itself", "const a = []; a.push(a); game.paint(a)", "local a = {} a[1] = a game.paint(a)"),
                (
                    "an object in itself",
                    "const a = {}; a.x = a; game.paint([a])",
                    "local a = {} a.x = a game.paint({ a })"
                ),
                (
                    "a list in itself as the answer",
                    "const a = []; a.push(a, a); a",
                    "local a = {} a[1] = a a[2] = a return a"
                ),
                (
                    "a struct with a million items",
                    "game.paint(Array.from({ length: 1e6 }, (_, i) => ({ x: i, y: i })))",
                    "local t = {} for i = 1, 1000000 do t[i] = { x = i, y = i } end return game.paint(t)"
                ),
                ("a million cells from the game", "game.row(1000000).length", "return #game.row(1000000)"),
                ("a name of 10 MB", "game['x'.repeat(1e7)]; 1", "local x = game[('x'):rep(10000000)] return 1"),
                ("a case of 10 MB", "game.play('x'.repeat(1e7))", "game.play(('x'):rep(10000000))"),
            }
        )
        {
            var game = new Game();
            ScriptHost s = New(game, isLua, out Instance engine);
            s.Printed += t => { };
            s.Failed += e => { };
            s.Run(Of("1", ""));
            s.Remember();
            long before = Allocated.Bytes;
            var watch = Stopwatch.StartNew();
            object got = Get(() => s.Run(Of(js, lua)));
            long ms = watch.ElapsedMilliseconds,
                made = Allocated.Bytes - before;
            string said = (got + "").Length > 120 ? (got + "").Substring(0, 120) : got + "";
            tests.Check(what + " ends", !said.StartsWith("OutOfMemory") && !said.StartsWith("Overflow"), said);
            // The limit of the store is 128 MB. What the game makes itself, 2 GB of text, is the game's.
            tests.Check(
                what + ", bytes of C#",
                what.EndsWith("from the game") || made < 1L << 30,
                (made >> 20) + " MB, " + said
            );
            tests.Same(what + ", and then", Get(() => s.Run(Of("1 + 1", "return 1 + 1"))), 2.0);
            if (ms > 3000)
                tests.Note(what + ": " + ms + " ms, " + (made >> 20) + " MB, " + said);
        }

        // A full table: every new object asks the engine to look through all it has.
        {
            var game = new Game();
            ScriptHost s = New(game);
            s.Run(
                Of(
                    "var keep = []; for (let i = 0; i < 9990; i++) keep.push(game.make()); 1",
                    "keep = {} for i = 1, 9990 do keep[i] = game.make() end"
                )
            );
            var watch = Stopwatch.StartNew();
            object got = Get(() =>
                s.Run(
                    Of(
                        "let r = 0; for (let i = 0; i < 20000; i++) r += game.make().hp; r",
                        "local r = 0 for i = 1, 20000 do r = r + game.make().hp end return r"
                    )
                )
            );
            tests.Same("objects made and forgotten beside a nearly full table", got, 140000.0);
            tests.Note("20,000 objects beside 9,990 that stay: " + watch.ElapsedMilliseconds + " ms");
        }

        // How long an Update takes for one answer, when there are few and when there are many.
        {
            double each(int count)
            {
                var game = new Game();
                ScriptHost s = New(game);
                s.MostQuestions = count;
                s.Run(
                    Of(
                        "for (let i = 0; i < " + count + "; i++) game.never(); 1",
                        "for i = 1, " + count + " do coroutine.wrap(game.never)() end"
                    )
                );
                game.Silence.SetResult("");
                var watch = Stopwatch.StartNew();
                // One Update gives as many as the steps of one call allow.
                while (s.IsWaiting)
                    s.Update();
                return watch.Elapsed.TotalMilliseconds * 1000 / count;
            }
            each(1000);
            double few = each(3000),
                many = each(60000);
            tests.Note(
                "an answer among 3,000: " + few.ToString("0.0") + " µs, among many: " + many.ToString("0.0") + " µs"
            );
            tests.Check(
                "time of an answer among many",
                many < few * 5,
                many.ToString("0") + " µs, among 3,000 " + few.ToString("0") + " µs"
            );
        }

        // Each answer goes on with the steps of a whole call, and one Update gives all that came.
        {
            const long fuel = 30000000;
            var game = new Game();
            ScriptHost s = New(game, new Limits { Fuel = fuel, Bytes = 64 << 20 });
            // Counts how far a loop comes, and stays below it.
            s.Run(
                Of(
                    "function spin(n) { for (let i = 0; i < n; i++); return n }",
                    "function spin(n) for i = 1, n do end return n end"
                )
            );
            s.Remember();
            int n = 1000;
            while (End(() => s.Call("spin", n * 2)) == "")
                n *= 2;
            var watch = Stopwatch.StartNew();
            s.Call("spin", n);
            double one = watch.Elapsed.TotalMilliseconds;
            s.Run(
                Of(
                    "for (let i = 0; i < 50; i++) (async () => { await game.ask(''); spin(" + n + ") })(); 1",
                    "for i = 1, 50 do coroutine.wrap(function() game.ask('') spin(" + n + ") end)() end"
                )
            );
            foreach (TaskCompletionSource<string> one1 in game.Asked)
                one1.SetResult("");
            watch.Restart();
            string end = End(s.Update);
            double all = watch.Elapsed.TotalMilliseconds;
            int frames = 1;
            for (; end == "" && s.IsWaiting && frames < 1000; frames++)
                end = End(s.Update);
            tests.Check(
                "the other answers come in later frames",
                end == "" && !s.IsWaiting && frames > 5 && frames <= 50,
                frames + " frames, " + end
            );
            tests.Check(
                "one Update while 50 answers are there",
                all < one * 10 + 50,
                all.ToString("0") + " ms in one frame, the longest call has " + one.ToString("0") + " ms, " + end
            );
        }

        // Forgets everything, for a long time.
        {
            var game = new Game();
            ScriptHost s = New(game, isLua, out Instance engine);
            string script = Of(
                "(async () => { for (let i = 0; i < 200; i++) { const h = game.make(); h.self().heal(1); [h, { h }]; await game.number(i); } })(); 1",
                "for i = 1, 200 do local h = game.make() h:self():heal(1) local x = { h, { h = h } } game.number(i) end"
            );
            for (int i = 0; i < 50; i++)
                s.Run(script);
            long size = engine.Memory.Size,
                at = Living();
            for (int i = 0; i < 300; i++)
                s.Run(script);
            tests.Check(
                "memory of an engine whose scripts forget",
                engine.Memory.Size - size <= 1 << 20,
                "grew by " + (engine.Memory.Size - size >> 10) + " KB"
            );
            tests.Check("memory of C# then", Living() - at < 2 << 20, (Living() - at >> 10) + " KB");
        }
    }

    // ---- frames

    static void Frames()
    {
        var game = new Game();
        ScriptHost s = New(game);
        s.Run(
            Of(
                "let x = 0; function frame(dt) { x += game.add(1, 2) + game.gold; } function find() { return game.find().hp } function text() { return game.text('hello').length } function cells() { return game.row(10).length } function enums() { game.now = 'hard'; game.now; game.now; } async function asks() { await game.number(1) }",
                "x = 0 function frame(dt) x = x + game.add(1, 2) + game.gold end function find() return game.find().hp end function text() return #game.text('hello') end function cells() return #game.row(10) end function asks() game.number(1) end function enums() game.now = 'hard' local a, b = game.now, game.now end"
            )
        );
        foreach (
            (string name, object[] arguments, long most) in new (string, object[], long)[]
            {
                ("frame", new object[] { 0.016 }, 0),
                // The result in its box.
                ("find", new object[0], 24),
                // Two texts of 5 letters less one that the game gives back, and the box.
                ("text", new object[0], 24 + 32),
                // The array of the game itself.
                ("cells", new object[0], 24 + 104),
                // A task of a number that .NET keeps ready: -1 to 8.
                ("asks", new object[0], 0),
                // One is set and two are read.
                ("enums", new object[0], 0),
            }
        )
        {
            for (int i = 0; i < 2000; i++)
                s.Call(name, arguments);
            long before = Allocated.Bytes;
            for (int i = 0; i < 1000; i++)
            {
                s.Call(name, arguments);
                s.Update();
            }
            long each = (Allocated.Bytes - before) / 1000;
            tests.Check("garbage of a frame that calls " + name, each <= most, each + " bytes, expected " + most);
        }
    }
}
