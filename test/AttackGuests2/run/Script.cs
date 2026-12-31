// Scripts in QuickJS, in Lua and in Python: what they reach, how they wait, what they cost.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PocketWasm;

static class Script
{
    static string folder;
    static readonly Dictionary<string, Module> modules = new Dictionary<string, Module>();

    public static void From(string f)
    {
        folder = f;
    }

    /// <summary>js, lua, and python when test/Guests/python.sh has it.</summary>
    public static IEnumerable<string> Languages
    {
        get
        {
            return new[] { "js", "lua", "python" }.Where(l =>
                l != "python" || File.Exists(Path.Combine(folder, "python.wasm"))
            );
        }
    }

    public static string Of(string language, string js, string lua, string python)
    {
        return language == "lua" ? lua
            : language == "python" ? python
            : js;
    }

    public static ScriptHost New(Game game, string of, out Instance engine, Limits limits = null, Store store = null)
    {
        string file = Of(of, "quickjs.wasm", "lua.wasm", "python.wasm");
        if (!modules.TryGetValue(file, out Module module))
            modules[file] = module = new Module(File.ReadAllBytes(Path.Combine(folder, file)));
        var scripts = new ScriptHost().Add(game);
        Imports imports = scripts.AddTo(new Imports());
        if (of != "lua")
            new Wasi().AddTo(imports, module);
        engine = new Instance(
            module,
            imports,
            store ?? new Store(limits ?? new Limits { Fuel = 2000000000, Bytes = 128 << 20 })
        );
        if (module.ExportNames.Contains("_initialize"))
            engine.Call("_initialize");
        scripts.Start(engine);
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

    static string language;
    static Tests tests;

    static bool isLua
    {
        get { return language == "lua"; }
    }

    static bool isPython
    {
        get { return language == "python"; }
    }

    static string Of(string js, string lua, string python)
    {
        return Of(language, js, lua, python);
    }

    static ScriptHost New(Game game, Limits limits = null)
    {
        return New(game, language, out _, limits);
    }

    // What a script gives, in an engine of its own.
    static object Run(string js, string lua, string python = "")
    {
        return Get(() => New(new Game()).Run(Of(js, lua, python)));
    }

    public static int All(string from, string known, string of)
    {
        folder = from;
        language = of;
        tests = new Tests(known, of);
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
        if (isPython)
            Python();
        else if (!isLua)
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
                "local o = game.odd() return table.concat({ o.__proto__, o:constructor(), o:__index(), o:toString(), o:plain() }, ',')",
                "o = game.odd()\n','.join(map(str, [o.__proto__, o.constructor(), o.__index(), o.toString(), o.plain()]))"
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
                    "game.say('quest ' .. game.quest():number())",
                    "game.say(f'quest {game.quest().number()}')"
                )
            )
        );
        tests.Same("an object with a member then", string.Join("|", game.Said), "quest 6");

        // An object that was let go, made up or of another engine.
        game = new Game();
        ScriptHost one1 = New(game),
            two = New(new Game());
        one1.Run(Of("var mine = game.make()", "mine = game.make()", "mine = game.make()"));
        if (isPython)
            two.Run("def same(a, b): return a is b");
        var hero = (Hero)one1.Run(Of("mine", "return mine", "mine"));
        tests.Same(
            "an object of another engine by C#",
            Get(() => two.Call(Of("Object.is", "rawequal", "same"), hero, hero)),
            true
        );
        tests.Check("it is counted there", two.Objects >= 1);

        // The names of C# that errors show.
        tests.Check(
            "an exception of C# shows no place in C#",
            !(
                Run(
                    "try { game.raise('why') } catch (e) { String(e.stack) + Reflect.ownKeys(e).join() }",
                    "local ok, e = pcall(game.raise, 'why') return e",
                    "try: game.raise_('why')\nexcept GameError as e: r = repr(e) + str(e) + str(e.__dict__)\nr"
                ) + ""
            ).Contains("Game.cs"),
            ""
        );

        // A struct is a copy: what happens to one of its fields is not said to anybody.
        tests.Same(
            "a struct is a copy",
            Run(
                "const c = game.first(); c.x = 9; game.first().x",
                "local c = game.first() c.x = 9 return game.first().x",
                "c = game.first()\nc.x = 9\ngame.first().x"
            ),
            3.0
        );
    }

    // ---- what only Python has

    static void Python()
    {
        tests.Same(
            "names of a hero",
            Run("", "", "' '.join(sorted(n for n in dir(game.find()) if n[0] != '_'))"),
            "heal hp name self"
        );
        tests.Same(
            "a hidden member by its name",
            Run(
                "",
                "",
                "str([getattr(game.find(), n, None) for n in ('secret', 'Secret', 'get_Secret', 'Hp', 'raise')])"
            ),
            "[None, None, None, None, None]"
        );
        foreach (
            (string what, string code, string want) in new[]
            {
                ("a method of a vault for a hero", "type(game.vault()).label(game.find())", "object is not"),
                ("a field of a vault for a hero", "type(game.vault()).coins.__get__(game.find())", "TypeError"),
                ("a hero that becomes a vault", "game.find().__class__ = type(game.vault())", "TypeError"),
                ("a class made of Hero", "class Mine(type(game.find())): pass", "TypeError"),
                ("a hero that no game made", "type(game.find())()", "TypeError"),
                ("a hero by object.__new__", "object.__new__(type(game.find()))", "TypeError"),
                ("a new method for all heroes", "type(game.find()).heal = lambda self, x: 5", "TypeError"),
                ("a new field for a hero", "game.find().mine = 5", "AttributeError"),
                ("a setter that is hidden", "game.find().hp = 500", "AttributeError"),
                ("a copy of a hero", "import copy; copy.copy(game.make()).hp", "TypeError"),
                (
                    "compiled code by marshal",
                    "import marshal; exec(marshal.loads(marshal.dumps(compile('5', '', 'exec'))))",
                    "compiled"
                ),
                ("compiled code by replace", "def f(): return 5\nf.__code__.replace(co_code=b'\\0' * 8)", "compiled"),
                (
                    "compiled code by copy.replace",
                    "import copy\ndef f(): return 5\ncopy.replace(f.__code__, co_consts=())",
                    "compiled"
                ),
                (
                    "compiled code by its class",
                    "c = (lambda: 5).__code__; type(c)(0, 0, 0, 0, 1, 0, b'\\0' * 8, (), (), (), '', '', '', 1, b'', b'')",
                    "compiled"
                ),
                ("compiled code for the importer", "import _imp; _imp.get_frozen_object('x', b'c')", "TypeError"),
                (
                    "compiled code for a new importer",
                    "import sys\nold = sys.modules.pop('_imp')\nimport _imp\n_imp.get_frozen_object('x', b'\\x63' + b'\\0' * 90)",
                    "Error"
                ),
                (
                    "a function whose cells are missing",
                    "import types\ndef a(x): return lambda: x\ntypes.FunctionType(a(1).__code__, {})()",
                    "TypeError"
                ),
            }
        )
        {
            object got = Run("", "", code);
            tests.Check(what, (got + "").StartsWith("ScriptError") && (got + "").Contains(want), got + "");
        }
        tests.Same("exec and eval of text", Run("", "", "exec('x = 5')\neval('x + 1')"), 6.0);
        // What a script finds with the collector's help are lists of ours too. It can break them, and not the engine.
        foreach (
            string one in new[]
            {
                "import gc\nfor x in gc.get_objects():\n  if type(x) is dict and any(type(v).__name__ == 'Answer' for v in x.values()):\n    for k in list(x): x[k] = 5",
                "import gc\nfor x in gc.get_objects():\n  if type(x) is dict and any(type(v).__name__ == 'Answer' for v in x.values()): x.clear()",
                "import gc\nfor x in gc.get_objects():\n  if type(x).__name__ == 'Answer':\n    for y in gc.get_referents(x):\n      if type(y) is list: y[:] = [5]",
                "import gc\nfor x in gc.get_objects():\n  if type(x).__name__ == 'Answer':\n    for y in gc.get_referents(x):\n      if type(y) is list: y[:] = [5, 6, None, None]",
                "import gc\nfor x in gc.get_objects():\n  if type(x).__name__ == 'Answer':\n    for y in gc.get_referents(x):\n      if type(y) is list: y.append(y)",
                "import gc\nfor x in gc.get_objects():\n  if type(x).__name__ == 'Answer':\n    for y in gc.get_referents(x):\n      if type(y) is list: y[:] = [5, hole]",
                "import gc\nfor x in gc.get_objects():\n  if type(x) is list and not x and x is not hole: x.append(5)",
            }
        )
        {
            var game = new Game();
            ScriptHost s = New(game);
            s.Failed += e => { };
            string end = End(() =>
                s.Run(
                    "async def one(): game.say(await game.ask('a'))\nhole = []\nkept = [create_task(one()), create_task(one())]\nNone"
                )
            );
            end += End(() => s.Run(one));
            foreach (TaskCompletionSource<string> t in game.Asked)
                t.SetResult("yes");
            end += End(s.Update);
            tests.Check(
                "the engine lives after " + one.Substring(one.LastIndexOf('\n') + 1).Trim() + " in what gc shows",
                !end.Contains("unreachable")
                    && !end.Contains("outside")
                    && 2L.Equals(Get(() => s.Run("1 + 1 + len(hole)")))
                    // It finds no dictionary of open answers, so both come.
                    && (!one.Contains("is dict") || game.Said.Count == 2),
                end + " " + Get(() => s.Run("1 + 1 + len(hole)")) + ", " + game.Said.Count + " answers"
            );
        }
        tests.Same(
            "questions that wait are not in what gc shows",
            Run(
                "",
                "",
                "import gc\nkept = game.ask('a')\nlen([x for x in gc.get_objects() if type(x) is dict and any(v is kept for v in x.values()) and x is not globals()])"
            ),
            0L
        );
        // The engine takes a task for an answer of its own. In a number it would write over the value.
        {
            var game = new Game();
            ScriptHost s = New(game);
            s.Failed += e => { };
            s.Run(
                "import gc\nzero = float('0')\nasync def one(): await question\nquestion = game.ask('a')\nkept = create_task(one())\nfor y in gc.get_referents(question):\n  if type(y) is list: y[:] = [5, zero]\nNone"
            );
            foreach (TaskCompletionSource<string> t in game.Asked)
                t.SetResult("yes");
            End(s.Update);
            tests.Same("a number that a script put where a task waits", Get(() => s.Run("zero == 0.0")), true);
        }
        // Coroutines that a script handles itself.
        foreach (
            (string what, string code) in new[]
            {
                ("closes what waits", "c = one('a'); create_task(c); c.close()\nNone"),
                ("sends to what waits", "c = one('a'); create_task(c)\ntry: c.send(1)\nexcept Exception: pass\nNone"),
                (
                    "throws into what waits",
                    "c = one('a'); create_task(c)\ntry: c.throw(ValueError('x'))\nexcept ValueError: pass\nNone"
                ),
                ("runs one by hand", "c = one('a'); c.send(None); del c"),
                ("gives one to two tasks", "c = one('a'); create_task(c); create_task(c)\nNone"),
                ("waits for itself", "async def me(): await mine\nmine = create_task(me())\nNone"),
                (
                    "lets two wait for each other",
                    "async def a(): await y\nasync def b(): await x\nasync def go():\n  global x, y\n  await game.ask('a')\n  y = create_task(b()); x = create_task(a())\ngo()"
                ),
                ("forgets the answer", "game.ask('a')\nNone"),
            }
        )
        {
            var game = new Game();
            ScriptHost s = New(game);
            s.Failed += e => { };
            string end = End(() => s.Run("async def one(x): game.say(await game.ask(x))\n" + code));
            foreach (TaskCompletionSource<string> t in game.Asked)
                t.TrySetResult("yes");
            end += End(s.Update);
            object two = Get(() => s.Run("game.say(await game.ask('b'))"));
            game.Asked.Last().SetResult("then");
            end += End(s.Update);
            tests.Check(
                "a script " + what,
                !end.Contains("WasmTrap") && !s.IsWaiting && game.Said.Contains("then"),
                end + " " + string.Join("|", game.Said) + " " + s.IsWaiting + " " + two
            );
        }
        {
            var game = new Game();
            ScriptHost s = New(game);
            s.Run("async def f(): game.say(await create_task(game.ask('a')))\nf()");
            game.Asked[0].SetResult("yes");
            s.Update();
            tests.Same("a question as a task", string.Join("|", game.Said), "yes");
        }
        // C# names that Python has for itself.
        tests.Same(
            "a field of a struct whose name is a word of Python",
            Run("", "", "game.first().from_ + game.move(game.first())"),
            13.0
        );
    }

    static void Kinds()
    {
        tests.Same(
            "names that are words of Python",
            Run(
                "",
                "",
                "import dataclasses\n@dataclasses.dataclass\nclass C:\n  x: int\n  y: int\n  from_: int\ngame.move(C(1, 2, 3)) + game.move({'x': 1, 'y': 2, 'from': 3})"
            ),
            8.0
        );
        foreach (
            (string what, string code) in new[]
            {
                ("a set", "game.paint({1})"),
                ("a class made of set", "class S(set): pass\ngame.paint(S())"),
                ("a frozen set", "game.paint(frozenset())"),
                ("a generator", "game.paint(c for c in [])"),
                ("a map", "game.paint(map(int, []))"),
                ("a range", "game.paint(range(0))"),
                ("a deque", "import collections; game.paint(collections.deque())"),
                ("the keys of a dict", "game.paint({}.keys())"),
                ("a dict for a list", "game.paint({'a': 1})"),
                ("a date", "import datetime; game.text(datetime.date(2026, 1, 1))"),
                ("a Decimal", "import decimal; game.add(decimal.Decimal(1), 1)"),
                ("bytes for a text", "game.text(b'a')"),
                ("a case of an enum", "import enum\nclass E(enum.Enum): A = 1\ngame.text(E.A)"),
                ("an error", "game.text(ValueError('a'))"),
                ("a complex number", "game.add(1j, 1)"),
                ("NaN as a whole number", "game.add(float('nan'), 1)"),
                ("Infinity as a whole number", "game.add(float('inf'), 1)"),
                ("True as a number", "game.add(True, 1)"),
                ("2^31", "game.add(2 ** 31, 1)"),
                ("2^64", "game.add(2 ** 64, 1)"),
                ("a list with None in it", "game.paint([None])"),
                ("a class", "game.text(str)"),
                ("half a letter", "game.text('\\ud800')"),
            }
        )
        {
            object got = Run("", "", code);
            tests.Check(what, (got + "").StartsWith("ScriptError") && (got + "").Contains("TypeError"), got + "");
        }
    }

    // ---- values

    static void Values()
    {
        // Editors of Windows put a mark in front of a file.
        tests.Same(
            "a script with a BOM",
            Convert.ToString(Run("\uFEFF1 + 1", "\uFEFFreturn 1 + 1", "\uFEFF1 + 1")),
            "2"
        );
        // Two names in one text.
        tests.Check(
            "a case that is two names",
            (Run("game.play('easy hard')", "return game.play('easy hard')", "game.play('easy hard')") + "").StartsWith(
                "ScriptError"
            ),
            Run("game.play('easy hard')", "return game.play('easy hard')", "game.play('easy hard')") + ""
        );
        tests.Check(
            "a case with a blank behind it",
            (Run("game.play('hard ')", "return game.play('hard ')", "game.play('hard ')") + "").StartsWith(
                "ScriptError"
            ),
            Run("game.play('hard ')", "return game.play('hard ')", "game.play('hard ')") + ""
        );
        tests.Check(
            "an empty case",
            (Run("game.play('')", "return game.play('')", "game.play('')") + "").StartsWith("ScriptError"),
            Run("game.play('')", "return game.play('')", "game.play('')") + ""
        );
        tests.Check(
            "a field whose name is two names",
            (
                Run(
                    "game.paint([{ 'x y': 1, y: 2 }])",
                    "return game.paint({ { ['x y'] = 1, y = 2 } })",
                    "game.paint([{'x y': 1, 'y': 2}])"
                ) + ""
            ).StartsWith("ScriptError"),
            Run(
                "game.paint([{ 'x y': 1, y: 2 }])",
                "return game.paint({ { ['x y'] = 1, y = 2 } })",
                "game.paint([{'x y': 1, 'y': 2}])"
            ) + ""
        );

        // null that a script writes itself is a value, and in C# too.
        tests.Same("a default for what is left out", Run("game.level()", "return game.level()", "game.level()"), "5");
        tests.Same(
            "null in place of a default",
            Run("game.level(null)", "return game.level(nil)", "game.level(None)"),
            "none"
        );

        // Other kinds of things that hold values.
        if (isPython)
            Kinds();
        else if (!isLua)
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
                tests.Check(
                    what,
                    (got + "").StartsWith("ScriptError: script:1:") && (got + "").Contains(": TypeError"),
                    got + ""
                );
            }
        tests.Same(
            "a list of the largest kinds of texts",
            Run(
                "game.text('\\0\\uffff\\u{1f600}').length",
                "return utf8.len(game.text('\\0\\u{ffff}\\u{1f600}'))",
                "len(game.text('\\0\\uffff\\U0001f600'))"
            ),
            isLua || isPython ? 3.0 : 4.0
        );
    }

    // Arrays as arguments of Call, which C# itself can take for the list of arguments.
    static void Arrays()
    {
        ScriptHost s = New(new Game());
        s.Run(
            Of(
                "function count(...a) { return a.length + ' ' + (Array.isArray(a[0]) ? a[0].length : a[0]) }",
                "function count(...) local a = select(1, ...) return select('#', ...) .. ' ' .. (type(a) == 'table' and #a or tostring(a)) end",
                "def count(*a): return f'{len(a)} {len(a[0]) if isinstance(a[0], list) else a[0]}'"
            )
        );
        tests.Same("an array of numbers as an argument", s.Call("count", new[] { 1, 2, 3 }), "1 3");
        tests.Same("an array of texts as an argument", s.Call("count", new[] { "a", "b", "c" }), "1 3");
        // Two that are there: a table of nothing but nil has no length in Lua.
        tests.Same("an array of heroes as an argument", s.Call("count", new[] { new Hero(), new Hero() }), "1 2");
        tests.Same("a list of texts as an argument", s.Call("count", new List<string> { "a", "b", "c" }), "1 3");
        // An error of several lines.
        object got = Get(() =>
            s.Run(Of("throw new Error('one\\ntwo')", "error('one\\ntwo')", "raise Exception('one\\ntwo')"))
        );
        try
        {
            s.Run(Of("throw new Error('one\\ntwo')", "error('one\\ntwo')", "raise Exception('one\\ntwo')"));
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
                        "local ok, e = pcall(game.ask, 'a') game.say(ok and 'good' or e)",
                        "try:\n  await game.ask('a')\n  game.say('good')\nexcept GameError as e: game.say(str(e))"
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
                    "function other(x) return 'o' .. x end local a = game.ask('1') local b = game.call(a) local c = game.ask('2') game.say(a .. b .. c .. game.call('z'))",
                    "def other(x): return 'o' + x\nasync def go():\n  a = await game.ask('1')\n  b = game.call(a)\n  c = await game.ask('2')\n  game.say(a + b + c + game.call('z'))\ngo()"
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
                    "coroutine.wrap(function() game.say(game.ask('3')) end)() game.say(game.call(''))",
                    "async def three(): game.say(await game.ask('3'))\ncreate_task(three())\ngame.say(game.call(''))"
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
                        "local a = game.ask('') if a == '3' then error('three') end game.say(a)",
                        "a = await game.ask('')\nif a == '3': raise Exception('three')\ngame.say(a)"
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
                    "local a = game.ask('') game.say(a == nil and 'null' or #a .. '')",
                    "a = await game.ask('')\ngame.say('null' if a is None else str(len(a)))"
                )
            );
            s.Run(
                Of(
                    "(async () => { const a = await game.ask(''); game.say(a === null ? 'null' : a.length + '') })(); 1",
                    "local a = game.ask('') game.say(a == nil and 'null' or #a .. '')",
                    "a = await game.ask('')\ngame.say('null' if a is None else str(len(a)))"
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

        // Many scripts wait, and the game ends the scene. Four times as many take four times as long, and 16 times if each looked at all the others.
        // The best of up to five looks at both: .NET compiles in the first one.
        double few = double.MaxValue,
            most = double.MaxValue;
        for (int look = 0; look < 5 && (look == 0 || most >= 7 * few || most >= 2000); look++)
        {
            few = Math.Min(few, Wait(250));
            most = Math.Min(most, Wait(1000));
        }
        tests.Check(
            "1,000 scripts wait as cheaply as 250",
            most < 7 * few,
            most.ToString("0") + " ms, 250 of them " + few.ToString("0")
        );
        tests.Check("1,000 scripts in two seconds", most < 2000, most.ToString("0") + " ms");

        double Wait(int many)
        {
            var game = new Game();
            ScriptHost s = New(game);
            string waits = Of(
                "(async () => { const a = await game.ask(''); game.say(a); })(); 1",
                "local a = game.ask('') game.say(a)",
                "a = await game.ask('')\ngame.say(a)"
            );
            double cost = Cost.Milliseconds(() =>
            {
                for (int i = 0; i < many; i++)
                    s.Run(waits);
                s.Update();
            });
            long before = Allocated.Bytes;
            for (int i = 0; i < 100; i++)
                s.Update();
            long made = Allocated.Bytes - before;
            tests.Check("garbage of 100 frames while " + many + " scripts wait", made < 100, made + " bytes");
            cost += Cost.Milliseconds(() =>
            {
                for (int i = many - 1; i >= 0; i--)
                    game.Asked[i].SetResult(i + "");
                s.Update();
            });
            tests.Same(many + " scripts that wait", game.Said.Count + " " + s.IsWaiting, many + " False");
            return cost;
        }

        // And in steps, which are the same each time. Here a start that does its work twice shows, which takes 6 ms.
        var store = new Store(new Limits { Fuel = 2000000000, Bytes = 128 << 20 });
        var mine = new Game();
        ScriptHost its = null;
        long start = Cost.Steps(store, () => its = New(mine, language, out _, null, store)),
            thousand = Cost.Steps(store, () =>
            {
                for (int i = 0; i < 1000; i++)
                    its.Run(Of("1", "return 1", "1"));
            });
        // A quarter more than now. A new engine may need other numbers.
        tests.Check("steps of a start", start < int.Parse(Of("1010000", "299000", "776000")), start + "");
        tests.Check(
            "steps of 1,000 scripts",
            thousand < int.Parse(Of("16000000", "9070000", "74400000")),
            thousand + ""
        );
        tests.Note("1,000 scripts: " + most.ToString("0") + " ms");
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
            // Lua holds 19 MB, however often it asks. The rest is 50 bytes for each question.
            grew >= -1
                && grew < (language == "lua" ? 32 : 64),
            grew < -1
                ? "not measured: the collector of IL2CPP freed more meanwhile"
                : "C# holds " + grew + " MB, " + end
        );
        // JavaScript cannot give one up, and Unanswered counts what waits.
        if (how.EndsWith("gives up") && language != "js")
            tests.Same("a script may ask again after " + how, end, "");
        // The best of three: .NET compiles Update when it runs the first time.
        double best = double.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            best = Math.Min(best, Cost.Milliseconds(s.Update));
        }
        tests.Check("a frame after " + how, best < 2, best.ToString("0.0") + " ms for an Update in which nothing came");
        GC.KeepAlive(s);
    }

    static void Limited()
    {
        // What C# keeps for questions that nobody answers. The game gives one task for all, so the rest is ours.
        foreach (
            (string how, string js, string lua, string python) in new[]
            {
                (
                    "questions that nobody answers",
                    "for (let i = 0; i < 100000; i++) game.never(); game.call('')",
                    "for i = 1, 250000 do local c = coroutine.create(game.never) coroutine.resume(c) coroutine.close(c) end game.call('')",
                    "for i in range(100000):\n  try: game.never()\n  except GameError: pass\ngame.call('')"
                ),
                (
                    "questions that a script gives up",
                    "for (let i = 0; i < 100000; i++) game.never(); game.call('')",
                    "for i = 1, 250000 do local c = coroutine.create(game.never) coroutine.resume(c) pcall(coroutine.resume, c) end game.call('')",
                    "async def one():\n  try: await game.never()\n  except GameError: pass\nfor i in range(100000):\n  c = one()\n  create_task(c)\n  c.close()\ngame.call('')"
                ),
                (
                    "questions where nothing can wait",
                    null,
                    "local t = { 2, 1 } local f = function() game.never() end for i = 1, 250000 do pcall(table.sort, t, f) end game.call('')",
                    "for i in range(100000):\n  try: sorted([2, 1], key=lambda x: game.never())\n  except (GameError, TypeError): pass\ngame.call('')"
                ),
            }
        )
        {
            if (Of(js, lua, python) == null)
                continue;
            // On a thread of its own: where a collector takes any number for a reference, something of the one before could stay.
            var thread = new System.Threading.Thread(() => Unanswered(how, Of(js, lua, python)), 16 << 20);
            thread.Start();
            thread.Join();
        }

        // What a method of the game costs that throws, against a loop that only counts: seconds for the same fuel.
        {
            double time(string code)
            {
                ScriptHost s = New(new Game(), new Limits { Fuel = 200000000, Bytes = 64 << 20 });
                return Cost.Milliseconds(() => End(() => s.Run(code))) / 1000;
            }
            double plain = time(Of("for (;;);", "while true do end", "while True: pass"));
            foreach (
                (string how, string code) in new[]
                {
                    (
                        "throws",
                        Of(
                            "for (;;) try { game.raise('a') } catch (e) { }",
                            "while true do pcall(game.raise, 'a') end",
                            "while True:\n  try: game.raise_('a')\n  except GameError: pass"
                        )
                    ),
                    (
                        "gets a wrong value",
                        Of(
                            "for (;;) try { game.add('a') } catch (e) { }",
                            "while true do pcall(game.add, 'a') end",
                            "while True:\n  try: game.add('a')\n  except TypeError: pass"
                        )
                    ),
                    (
                        "is not there",
                        Of(
                            "const h = game.make(); for (;;) try { h.heal() } catch (e) { }",
                            "local h = game.make() while true do pcall(h.heal, h) end",
                            "h = game.make()\nwhile True:\n  try: h.heal()\n  except TypeError: pass"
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
            (string what, string js, string lua, string python) in new[]
            {
                (
                    "a text of 1 GB from the game",
                    "game.page(1 << 30).length",
                    "return #game.page(1 << 30)",
                    "len(game.page(1 << 30))"
                ),
                (
                    "a text of 1 GB to the game",
                    "game.text('x'.repeat(2 ** 30 - 100)).length",
                    "return #game.text(('x'):rep(2 ^ 30))",
                    "len(game.text('x' * 2 ** 30))"
                ),
                (
                    "a line of 100 MB",
                    "console.log('x'.repeat(100 << 20))",
                    "print(('x'):rep(100 << 20))",
                    "print('x' * (100 << 20))"
                ),
                (
                    "an error of 60 MB",
                    "throw new Error('x'.repeat(60 << 20))",
                    "error(('x'):rep(60 << 20))",
                    "raise Exception('x' * (60 << 20))"
                ),
                (
                    "a promise that fails with 60 MB",
                    "Promise.reject('x'.repeat(60 << 20)); 1",
                    "coroutine.wrap(function() error(('x'):rep(60 << 20)) end)()",
                    "async def f(): raise Exception('x' * (60 << 20))\ncreate_task(f())\nNone"
                ),
                (
                    "a list in itself",
                    "const a = []; a.push(a); game.paint(a)",
                    "local a = {} a[1] = a game.paint(a)",
                    "a = []\na.append(a)\ngame.paint(a)"
                ),
                (
                    "an object in itself",
                    "const a = {}; a.x = a; game.paint([a])",
                    "local a = {} a.x = a game.paint({ a })",
                    "a = {}\na['x'] = a\ngame.paint([a])"
                ),
                (
                    "a list in itself as the answer",
                    "const a = []; a.push(a, a); a",
                    "local a = {} a[1] = a a[2] = a return a",
                    "a = []\na += [a, a]\na"
                ),
                (
                    "a struct with a million items",
                    "game.paint(Array.from({ length: 1e6 }, (_, i) => ({ x: i, y: i })))",
                    "local t = {} for i = 1, 1000000 do t[i] = { x = i, y = i } end return game.paint(t)",
                    "game.paint([{'x': i, 'y': i} for i in range(1000000)])"
                ),
                (
                    "a million cells from the game",
                    "game.row(1000000).length",
                    "return #game.row(1000000)",
                    "len(game.row(1000000))"
                ),
                (
                    "a name of 10 MB",
                    "game['x'.repeat(1e7)]; 1",
                    "local x = game[('x'):rep(10000000)] return 1",
                    "getattr(game, 'x' * 10 ** 7, 1)"
                ),
                (
                    "a case of 10 MB",
                    "game.play('x'.repeat(1e7))",
                    "game.play(('x'):rep(10000000))",
                    "game.play('x' * 10 ** 7)"
                ),
            }
        )
        {
            var game = new Game();
            ScriptHost s = New(game, language, out Instance engine);
            s.Printed += t => { };
            s.Failed += e => { };
            s.Run(Of("1", "", ""));
            s.Checkpoint();
            long before = Allocated.Bytes;
            var watch = Stopwatch.StartNew();
            object got = Get(() => s.Run(Of(js, lua, python)));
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
            tests.Same(what + ", and then", Get(() => s.Run(Of("1 + 1", "return 1 + 1", "1 + 1"))), 2.0);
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
                    "keep = {} for i = 1, 9990 do keep[i] = game.make() end",
                    "keep = [game.make() for i in range(9990)]\nNone"
                )
            );
            var watch = Stopwatch.StartNew();
            object got = Get(() =>
                s.Run(
                    Of(
                        "let r = 0; for (let i = 0; i < 20000; i++) r += game.make().hp; r",
                        "local r = 0 for i = 1, 20000 do r = r + game.make().hp end return r",
                        "r = 0\nfor i in range(20000): r += game.make().hp\nr"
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
                s.MaxQuestions = count;
                s.Run(
                    Of(
                        "for (let i = 0; i < " + count + "; i++) game.never(); 1",
                        "for i = 1, " + count + " do coroutine.wrap(game.never)() end",
                        "async def one(): await game.never()\nfor i in range(" + count + "): create_task(one())\nNone"
                    )
                );
                game.Silence.SetResult("");
                // One Update gives as many as the steps of one call allow.
                return Cost.Milliseconds(() =>
                    {
                        while (s.IsWaiting)
                            s.Update();
                    })
                    * 1000
                    / count;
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
                    "function spin(n) for i = 1, n do end return n end",
                    "def spin(n):\n  for i in range(n): pass\n  return n"
                )
            );
            s.Checkpoint();
            int n = 1000;
            while (End(() => s.Call("spin", n * 2)) == "")
                n *= 2;
            double one = Cost.Milliseconds(() => s.Call("spin", n));
            s.Run(
                Of(
                    "for (let i = 0; i < 50; i++) (async () => { await game.ask(''); spin(" + n + ") })(); 1",
                    "for i = 1, 50 do coroutine.wrap(function() game.ask('') spin(" + n + ") end)() end",
                    "async def one():\n  await game.ask('')\n  spin("
                        + n
                        + ")\nfor i in range(50): create_task(one())\nNone"
                )
            );
            foreach (TaskCompletionSource<string> one1 in game.Asked)
                one1.SetResult("");
            string end = "";
            double all = Cost.Milliseconds(() => end = End(s.Update));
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
            ScriptHost s = New(game, language, out Instance engine);
            string script = Of(
                "(async () => { for (let i = 0; i < 200; i++) { const h = game.make(); h.self().heal(1); [h, { h }]; await game.number(i); } })(); 1",
                "for i = 1, 200 do local h = game.make() h:self():heal(1) local x = { h, { h = h } } game.number(i) end",
                "async def one():\n  for i in range(200):\n    h = game.make()\n    h.self().heal(1)\n    x = [h, {'h': h}]\n    await game.number(i)\none()"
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
                "x = 0 function frame(dt) x = x + game.add(1, 2) + game.gold end function find() return game.find().hp end function text() return #game.text('hello') end function cells() return #game.row(10) end function asks() game.number(1) end function enums() game.now = 'hard' local a, b = game.now, game.now end",
                "x = 0\ndef frame(dt):\n  global x\n  x += game.add(1, 2) + game.gold\ndef find(): return game.find().hp\ndef text(): return len(game.text('hello'))\ndef cells(): return len(game.row(10))\nasync def asks(): await game.number(1)\ndef enums():\n  game.now = 'hard'\n  a, b = game.now, game.now"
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
                ("cells", new object[0], 24 + 144),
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
