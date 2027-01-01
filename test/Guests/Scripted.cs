// The class Kinds for scripts: script.js in QuickJS, script.lua in Lua and script.py in CPython, through the same C#.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;
using PocketWasm.Generated;
using static Tests.Checks;

namespace Tests
{
    sealed class Language
    {
        public string Name;
        public Module Module,
            Bare;
        public string Script; // the file
        public string Text;
        public string Older; // what docs/lua.md gives scripts for older versions

        // The same in JavaScript, Lua or Python.
        public string Of(string js, string lua, string python)
        {
            return Name == "Lua" ? lua
                : Name == "Python" ? python
                : js;
        }
    }

    sealed class Play
    {
        public readonly Kinds Kinds = new Kinds();
        public readonly ScriptHost Scripts;
        public readonly Instance Engine;
        public readonly List<string> Printed = new List<string>();
        public readonly List<ScriptError> Failed = new List<ScriptError>();

        public static Imports Imports(Language language, ScriptHost scripts)
        {
            return scripts.AddTo(new Imports());
        }

        public static void Begin(Instance engine)
        {
            if (engine.Module.ExportNames.Contains("_initialize"))
                engine.Call("_initialize");
        }

        public Play(Language language, long fuel = 2000000000, byte[] state = null, Action<ScriptHost> set = null)
        {
            Kinds.Heroes.Add("Ada", new Hero { Name = "Ada" });
            Kinds.Heroes.Add("Boss", new Boss { Name = "Boss" });
            Scripts = new ScriptHost().Add(Kinds);
            Scripts.Printed += Printed.Add;
            Scripts.Failed += Failed.Add;
            set?.Invoke(Scripts);
            Imports imports = Imports(language, Scripts);
            var store = new Store(new Limits { Fuel = fuel, Bytes = 64 << 20 });
#if !WASM_NO_SNAPSHOTS
            if (state != null)
            {
                Engine = Instance.FromState(state, language.Module, imports, store);
                Scripts.StartRestored(Engine);
                return;
            }
#endif
            Engine = new Instance(language.Module, imports, store);
            Begin(Engine);
            Scripts.Start(Engine);
        }
    }

    static class Scripted
    {
        static string Show(object x)
        {
            return x == null ? "null"
                : x is string s ? "'" + s + "'"
                : x is Dictionary<string, object> fields
                    ? "{"
                        + string.Join(
                            ",",
                            fields.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Key + "=" + Show(f.Value))
                        )
                        + "}"
                : x is System.Collections.IList list ? "[" + string.Join(",", list.Cast<object>().Select(Show)) + "]"
                : x is IFormattable f ? f.ToString(null, System.Globalization.CultureInfo.InvariantCulture)
                : x.ToString();
        }

        static ScriptError Error(Action f)
        {
            return Fails(f) as ScriptError;
        }

        public static void All(Language l)
        {
            Values(l);
            NoNumber(l);
            Sleeps(l);
            Errors(l);
            Later(l);
            Objects(l);
            GivenUp(l);
            Collects(l);
            Keys(l);
            Hashes(l);
#if !WASM_BROWSER || !UNITY_WEBGL
            // An instance in the browser's own engine cannot be saved, so ScriptHost.Checkpoint does not work there.
            Limits(l);
            Time(l);
#if !WASM_NO_SNAPSHOTS
            States(l);
            Versions(l);
#endif
            Cut(l);
            Again.All(l);
            Starts.All(l);
#endif
            Gone.Scripts(l);
        }

        static void Values(Language l)
        {
            var play = new Play(l);
            ScriptHost s = play.Scripts;
            object said = s.Run(l.Text, l.Script);
            foreach (object one in said as object[] ?? new object[0])
                Is(false, l.Name + ": " + one);
            Is(said is string good && good.EndsWith(" good"), l.Name + ", the checks of the script: " + Show(said));
            Same(play.Kinds.Log[play.Kinds.Log.Count - 1], "from script", l.Name + ", what it said");
            Same(
                play.Printed.LastOrDefault(),
                l.Of("printed 1 true", "printed\t1\ttrue", "printed 1 True"),
                l.Name + ", what it printed"
            );
            Same(play.Failed.Count, 0, l.Name + ", errors that nobody waits for");

            if (l.Older != null)
            {
                s.Run(l.Older);
                Same(
                    Show(
                        s.Run(
                            "local a, b = unpack({3, 4}) return {a, b, loadstring('return 5')(), math.pow(2, 3), bit32.band(6, 3), bit32.bor(6, 3), bit32.bxor(6, 3), bit32.lshift(1, 4), bit32.rshift(16, 2)}"
                        )
                    ),
                    "[3,4,5,8,2,7,5,16,4]",
                    "Lua, the lines for older scripts"
                );
            }

            // What scripts give to C#, and what they get.
            foreach (
                (string js, string lua, string python, string shown) in new[]
                {
                    ("1 + 1", "return 1 + 1", "1 + 1", "2"),
                    ("'a' + 'ü'", "return 'a' .. 'ü'", "'a' + 'ü'", "'aü'"),
                    ("null", "return nil", "None", "null"),
                    ("undefined", "", "x = 1", "null"),
                    (
                        "[1, [true, null]]",
                        "return {1, {true, false}}",
                        "[1, (True, None)]",
                        l.Of("[1,[True,null]]", "[1,[True,False]]", "[1,[True,null]]")
                    ),
                    (
                        "({b: 1, a: {c: 'x'}})",
                        "return {b = 1, a = {c = 'x'}}",
                        "{'b': 1, 'a': {'c': 'x'}}",
                        "{a={c='x'},b=1}"
                    ),
                    ("2n ** 62n", "return 1 << 62", "1 << 62", "4611686018427387904"),
                    ("kinds.find('Ada')", "return kinds.find('Ada')", "kinds.find('Ada')", "Tests.Hero"),
                    ("let q = 5; q * 2", "local q = 5 return q * 2", "q = 5\nq * 2", "10"),
                }
            )
                Same(Show(s.Run(l.Of(js, lua, python))), shown, l.Name + ", a value for C#, " + js);
            Same(Show(s.Call("add", 2, 3.5)), "5.5", l.Name + ", a call");
            // JavaScript has one kind of number, and a BigInt. The others tell a whole number from one with a point.
            foreach (
                (string js, string lua, string python, object right) in new (string, string, string, object)[]
                {
                    ("42", "return 42", "42", l.Of("double", "long", "long")),
                    ("[42][0] + 0.5", "return 42.5", "42.5", "double"),
                    ("6 / 2", "return 6 // 2", "6 // 2", l.Of("double", "long", "long")),
                    ("4.0", "return 4.0", "4.0", "double"),
                    ("42n", "return 1 << 53", "1 << 53", "long"),
                    ("2n ** 60n", "return 1 << 60", "1 << 60", "long"),
                }
            )
                Same(
                    s.Run(l.Of(js, lua, python)).GetType() == typeof(long) ? "long" : "double",
                    right,
                    l.Name + ", the type of " + l.Of(js, lua, python)
                );
            // A script inside of a value on its way changes nothing for what comes behind it.
            if (l.Name == "JavaScript")
            {
                play.Kinds.Back = n => s.Run("" + n) + "";
                var mixed = (object[])s.Run("[1, { get inner() { return kinds.back2(5, []) } }, 2]");
                Is(
                    mixed[0] is double && mixed[2] is double,
                    "JavaScript, numbers around a script inside: " + Show(mixed)
                );
            }
            s.Run(
                l.Of(
                    "globalThis.shown = s => 'gold ' + s.gold; 1",
                    "function shown(s) return 'gold ' .. s.gold end",
                    "def shown(s): return 'gold ' + str(s['gold'])"
                )
            );
            // The state of a script goes to the next version through C#, and 42 stays 42.
            Same(
                Show(s.Call("shown", s.Run(l.Of("({gold: 42})", "return {gold = 42}", "{'gold': 42}")))),
                "'gold 42'",
                l.Name + ", a whole number by way of C#"
            );
            foreach (
                object one in new object[]
                {
                    null,
                    true,
                    1.5,
                    7,
                    -3L,
                    (byte)200,
                    1.25f,
                    "größter 🛡",
                    new[] { 1, 2 },
                    new List<string> { "a", "b" },
                    new object[] { "x", 1.0 },
                    new Dictionary<string, object> { ["a"] = 1, ["b"] = new[] { "c" } },
                    play.Kinds.Heroes["Ada"],
                }
            )
                Same(Show(s.Call("give", one)), Show(one), l.Name + ", there and back");
            Same(Show(s.Call("give", new Point { X = 1, Y = 2 })), "{x=1,y=2}", l.Name + ", a struct for a script");
            Same(
                s.Call("give", play.Kinds.Heroes["Boss"]),
                play.Kinds.Heroes["Boss"],
                l.Name + ", an object there and back"
            );
            // Lua has texts for bytes, so what is no text of UTF-8 comes through as bytes only where the game asks for them.
            Is(
                l.Name == "Lua"
                    || s.Run(l.Of("new Uint8Array([1, 0, 255])", "", "bytes([1, 0, 255])")) is byte[] b
                        && b.Length == 3
                        && b[2] == 255,
                l.Name + ", bytes"
            );
            Same(Show(s.Call("shop.open", "it")), "'it is open'", l.Name + ", a function with a dot");
            Is(Fails(() => s.Call("give", new object())) is ArgumentException, l.Name + ", a type that nobody marked");
            Same(Show(s.Call("give", 1)), "1", l.Name + ", after that");
        }

        static void Errors(Language l)
        {
            var play = new Play(l);
            ScriptHost s = play.Scripts;
            s.Run(
                l.Of(
                    "function bad(x) {\n  kinds.pay(x);\n}\nfunction mine() { throw new RangeError('mine') }",
                    "function bad(x)\n  kinds.pay(x)\nend\nfunction mine() error('mine') end",
                    "def bad(x):\n  kinds.pay(x)\ndef mine(): raise ValueError('mine')"
                ),
                "shop"
            );
            ScriptError e = Error(() => s.Call("bad", 1000));
            Is(e != null && e.Message.Contains("not enough gold: 100"), l.Name + ", an exception of C#: " + e);
            Is(e != null && e.InnerException is InvalidOperationException, l.Name + ", the exception itself");
            Is(e != null && e.Calls.Contains("shop:2") && e.Calls.Contains("bad"), l.Name + ", the calls: " + e?.Calls);
            // The log of a phone often has the message and nothing else. The function of C# has no place, so it is that of its caller.
            Is(e != null && e.Message.StartsWith("shop:2:"), l.Name + ", the place in the message: " + e?.Message);
            e = Error(() => s.Call("mine"));
            Is(
                e != null && e.Message.Contains("mine") && e.InnerException == null,
                l.Name + ", an error of the script: " + e
            );
            e = Error(() => s.Run(l.Of("let = 5 5", "local = 5", "x = 5 5"), "typo"));
            Is(e != null && e.Message.StartsWith("typo:1:"), l.Name + ", a typo: " + e?.Message + "|" + e?.Calls);
            e = Error(() => s.Call("nobody"));
            Is(e != null && e.Message.Contains("no function nobody"), l.Name + ", no such function: " + e);
            e = Error(() => s.Run(l.Of("throw null", "error()", "raise ValueError")));
            Is(e != null, l.Name + ", an error without a text");
            Same(
                s.Run(l.Of("var f = 1; f = () => f", "f = 1 f = function() return f end", "f = lambda: f\nf")),
                null,
                l.Name + ", a script that ends with a function"
            );
            e = Error(() => s.Call("f"));
            Is(e != null && e.Message.Contains("function cannot"), l.Name + ", a function for C#: " + e);
            Same(Show(s.Run(l.Of("kinds.gold", "return kinds.gold", "kinds.gold"))), "100", l.Name + ", after errors");

            // C# calls a script, which calls C#, and so on, with values under way on each level.
            play.Kinds.Back = n => n == 0 ? "end" : (string)s.Call("down", n, new string('x', 3000 * n));
            s.Run(
                l.Of(
                    "function down(n, x) { const r = kinds.back2(n - 1, [x]); return n + r + x.length; }",
                    "function down(n, x) local r = kinds.back2(n - 1 | 0, {x}) return (n | 0) .. r .. #x end",
                    "def down(n, x):\n  r = kinds.back2(n - 1, [x])\n  return f'{n}{r}{len(x)}'"
                )
            );
            Same(play.Kinds.Back(3), "321end300060009000", l.Name + ", calls inside of calls");
        }

        static void Later(Language l)
        {
            var play = new Play(l);
            ScriptHost s = play.Scripts;
            Kinds k = play.Kinds;
            s.Run(l.Text, l.Script);
            k.Log.Clear();
            Same(s.Call("later", "one"), null, l.Name + ", a script that waits gives nothing");
            Same(s.Call("later", "two"), null, l.Name + ", a second one");
            Same(string.Join("|", k.Log), "Buy?: one|Buy?: two", l.Name + ", both asked");
            k.Asked[1].SetResult(2);
            Is(k.Log.Count == 2, l.Name + ", it goes on before Update");
            s.Update();
            Same(k.Log[k.Log.Count - 1], "answer 2", l.Name + ", the second one first");
            k.Asked[0].SetResult(null);
            s.Update();
            Same(k.Log[k.Log.Count - 1], l.Of("answer null", "answer nil", "answer None"), l.Name + ", the first one");
            Is(!s.IsWaiting, l.Name + ", nothing left");

            // A call that the game began in the engine itself stands in the middle: no script may start there, and no answer comes in.
            s.Call("later", "three");
            Execution collects = play.Engine.Begin("guest_collect");
            bool canStop = true;
#if WASM_BROWSER && UNITY_WEBGL
            // The browser runs each call to its end.
            canStop = false;
#endif
            Is(collects.Run(100) != canStop, l.Name + ", the engine stands in the middle");
            k.Asked[2].SetResult(13);
            s.Update();
            Is(
                s.IsWaiting == canStop && (play.Failed.Count == 0) == canStop,
                l.Name + ", an answer for an engine in the middle of its work"
            );
            if (canStop)
            {
                Is(
                    Fails(() => s.Run("1")) is InvalidOperationException,
                    l.Name + ", a script in the middle of another call"
                );
                while (!collects.Run(100000)) { }
            }
            s.Update();
            Is(
                play.Failed.Count == 1 && play.Failed[0].Message.Contains("bad luck"),
                l.Name + ", an error after waiting"
            );
            s.Call("later", "four");
            k.Asked[3].SetException(new InvalidOperationException("the window broke"));
            s.Update();
            Is(
                play.Failed.Count == 2
                    && play.Failed[1].Message.Contains("the window broke")
                    && play.Failed[1].InnerException is InvalidOperationException,
                l.Name + ", a task that failed: " + play.Failed.LastOrDefault()
            );

            k.Log.Clear();
            s.Run(
                l.Of(
                    "kinds.say(await kinds.load('now')); try { await kinds.load('bad') } catch (e) { kinds.say(e.message) } await kinds.later(); kinds.say(await kinds.load('x'));",
                    "kinds.say(kinds.load('now')) local good, e = pcall(kinds.load, 'bad') kinds.say(e) kinds.later() kinds.say(kinds.load('x'))",
                    "kinds.say(await kinds.load('now'))\ntry: await kinds.load('bad')\nexcept GameError as e: kinds.say(str(e))\nawait kinds.later()\nkinds.say(await kinds.load('x'))"
                )
            );
            Same(string.Join("|", k.Log), "page now|no such page", l.Name + ", answers that are there at once");
            k.Text2.SetResult(new string('y', 100000));
            s.Update();
            Same(k.Log.Last().Length, 100000, l.Name + ", a long answer later");
            if (l.Name == "Lua")
            {
                // A coroutine of the script itself, one that a script resumes in place of the game, and one that nothing can stop.
                k.Log.Clear();
                s.Run(
                    "co = coroutine.create(function() kinds.say('got ' .. kinds.ask('own', {})) end) assert(coroutine.resume(co)) kinds.say(coroutine.status(co))"
                );
                k.Asked[4].SetResult(5);
                s.Update();
                Same(string.Join("|", k.Log), "own: |suspended|got 5", "Lua, a coroutine of the script");
                s.Run(
                    "co = coroutine.create(function() kinds.ask('own', {}) end) coroutine.resume(co) local good, e = coroutine.resume(co, 1, true, 2) kinds.say(e)"
                );
                Is(k.Log.Last().Contains("a script resumed it"), "Lua, resumed by the script: " + k.Log.Last());
                k.Asked[5].SetResult(5);
                s.Update();
                ScriptError e = Error(() =>
                    s.Run("table.sort({1, 2, 3}, function(a, b) return kinds.ask('sort', {}) end)")
                );
                Is(e != null && e.Message.Contains("nothing can wait here"), "Lua, waiting where nothing can: " + e);
                Is(k.Asked.Count == 6 && !s.IsWaiting, "Lua, the game heard of a question that nobody can wait for");
            }
            else if (l.Name == "Python")
            {
                // Two at a time, one that waits for the other, and two that wait for the same answer.
                k.Log.Clear();
                s.Run(
                    "async def one(name):\n  r = await kinds.ask(name, [])\n  kinds.say(f'{name} {r}')\n  return r\n"
                        + "async def two():\n  a, b = create_task(one('a')), create_task(one('b'))\n  c = create_task(sum_of(a, b))\n  kinds.say(f'both {await b} {await a} {await c}')\n"
                        + "async def sum_of(a, b): return await a + await b\ntwo()"
                );
                k.Asked[4].SetResult(5);
                s.Update();
                k.Asked[5].SetResult(6);
                s.Update();
                Same(string.Join("|", k.Log), "a: |b: |a 5|b 6|both 6 5 11", "Python, tasks");
                Same(Show(s.Run("async def five(): return 5\nfive()")), "5", "Python, a coroutine that is ready");
                Same(Show(s.Run("await five()")), "5", "Python, await outside of a function");
                s.Run("await kinds.ask('last', [])");
                k.Asked[6].SetResult(7);
                s.Update();
                Same(Show(s.Run("x = 1")), "null", "Python, nothing left of a script that waited");
                Is(
                    Error(() => s.Run("async def early(): raise ValueError('early')\nearly()"))
                        ?.Message.Contains("early") == true,
                    "Python, a coroutine that failed"
                );
                int before = play.Failed.Count;
                s.Run("create_task(early())\nNone");
                Is(
                    play.Failed.Count == before + 1 && play.Failed.Last().Message.Contains("early"),
                    "Python, a task that nobody looks at"
                );
                s.Run("try: await create_task(early())\nexcept ValueError as e: kinds.say(str(e))");
                Same(k.Log.Last(), "early", "Python, the error of a task");
                Same(play.Failed.Count, before + 1, "Python, an error that somebody took");
                Is(
                    Error(() => s.Run("class Odd:\n  def __await__(self): yield 1\nawait Odd()"))
                        ?.Message.Contains("can only wait for") == true,
                    "Python, waiting for something else"
                );
            }
            else
            {
                Same(
                    Show(s.Run("await kinds.get('good').catch(e => e.message)")),
                    "null",
                    "JavaScript, a script that waits"
                );
                Same(Show(s.Run("(async () => 5)()")), "5", "JavaScript, a promise that is ready");
                Same(Show(s.Run("await null; 6")), "6", "JavaScript, a script that waited for nothing");
                Is(
                    Error(() => s.Run("(async () => { throw new Error('early') })()"))?.Message.Contains("early")
                        == true,
                    "JavaScript, a promise that failed"
                );
                int before = play.Failed.Count;
                s.Run("Promise.reject(new Error('lost')); 1");
                Is(
                    play.Failed.Count == before + 1 && play.Failed.Last().Message.Contains("lost"),
                    "JavaScript, a promise that nobody looks at"
                );
            }
            // One question more than there may be: the game does not hear of it.
            for (int i = 0; i < 1000 && s.IsWaiting; i++, Kinds.Frame())
                s.Update();
            int asked = k.Asked.Count;
            s.MaxQuestions = 1;
            s.Run(
                l.Of(
                    "kinds.ask('one', []); kinds.ask('two', []).catch(e => kinds.say(e.message)); 1",
                    "coroutine.wrap(function() kinds.ask('one', {}) end)() local good, e = pcall(kinds.ask, 'two', {}) kinds.say(e)",
                    "kinds.ask('one', [])\ntry: await kinds.ask('two', [])\nexcept GameError as e: kinds.say(str(e))"
                )
            );
            Is(
                k.Asked.Count == asked + 1 && k.Log.Last().Contains("wait for 1 answers"),
                l.Name + ", too many questions: " + k.Log.Last()
            );
            Is(Show(s.Call("add", 1, 2)) == "3", l.Name + ", a call beside too many questions");
            k.Asked[asked].SetResult(1);
            s.Update();
            Same(Show(s.Call("add", 1, 2)), "3", l.Name + ", afterwards");
        }

        static void Objects(Language l)
        {
            if (l.Name == "Lua")
            {
                // It throws away what it began with, and has a function of it still.
                Play own = new Play(l);
                own.Scripts.Run("text = kinds.text kinds = nil collectgarbage() collectgarbage()");
                Same(
                    Show(own.Scripts.Run("return text('a')")),
                    "'a'",
                    "Lua, a function of an object that the script threw away"
                );
            }
            var play = new Play(l);
            ScriptHost s = play.Scripts;
            s.MaxObjects = 100;
            // Forgotten at once: the engine tells C#, or C# asks it to look when there are too many.
            s.Run(
                l.Of(
                    "for (let i = 0; i < 5000; i++) kinds.make('x').hp",
                    "for i = 1, 5000 do local x = kinds.make('x').hp end",
                    "for i in range(5000): kinds.make('x').hp"
                )
            );
            Same(play.Kinds.Count, 5000, l.Name + ", objects made");
            Is(s.Objects <= 100, l.Name + ", objects that stay: " + s.Objects);
            s.Run(
                l.Of(
                    "for (let i = 0; i < 5000; i++) kinds.strength([], kinds.make('x'))",
                    "for i = 1, 5000 do kinds.strength({}, kinds.make('x')) end",
                    "for i in range(5000): kinds.strength([], kinds.make('x'))"
                )
            );
            Is(s.Objects <= 100, l.Name + ", objects that were arguments: " + s.Objects);
            // Lua's collector comes when it wants, and Mono and IL2CPP look at the stack without knowing its types.
            if (l.Name != "Lua" && Environment.Version.Major >= 5)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                Is(!play.Kinds.Made.IsAlive, l.Name + ", C# still holds an object that the script forgot");
            }
            // In a circle, which counting does not find.
            s.Run(
                l.Of(
                    "for (let i = 0; i < 1000; i++) { const a = { x: kinds.make('x') }; a.a = a }",
                    "for i = 1, 1000 do local a = {x = kinds.make('x')} a.a = a end",
                    "for i in range(1000):\n  a = [kinds.make('x')]\n  a.append(a)"
                )
            );
            // A quarter more, before C# asks the engine to collect.
            Is(s.Objects <= 125, l.Name + ", objects in circles: " + s.Objects);
            ScriptError e = Error(() =>
                s.Run(
                    l.Of(
                        "var all = []; for (;;) all.push(kinds.make('x'))",
                        "all = {} while true do all[#all + 1] = kinds.make('x') end",
                        "many = []\nwhile True: many.append(kinds.make('x'))"
                    )
                )
            );
            Is(e != null && e.Message.Contains("hold 100 objects"), l.Name + ", a script that keeps all: " + e);
            Is(s.Objects >= 100 && s.Objects <= 125, l.Name + ", all of them: " + s.Objects);
            // The game gives one more in a call of its own. It is the script that keeps too many.
            s.Run(l.Of("function take(x) { return 1 }", "function take(x) return 1 end", "def take(x): return 1"));
            e = null;
            for (int i = 0; i < 40 && e == null; i++)
            {
                Exception more = Fails(() => s.Call("take", new Hero()));
                Is(more == null || more is ScriptError, l.Name + ", an object of the game above the most: " + more);
                e = more as ScriptError;
                if (e == null)
                    s.Run(
                        l.Of(
                            "try { all.push(kinds.make('x')) } catch {}",
                            "pcall(function() all[#all + 1] = kinds.make('x') end)",
                            "try: many.append(kinds.make('x'))\nexcept: pass"
                        )
                    );
            }
            Is(e != null && e.Message.Contains("hold 100 objects"), l.Name + ", one more object of the game: " + e);
            Same(Convert.ToInt32(s.Call("take", 5)), 1, l.Name + ", a call without an object after that");
            s.Run(l.Of("all = null", "all = nil", "many = a = None"));
            Same(
                Show(s.Run(l.Of("kinds.make('y').name", "return kinds.make('y').name", "kinds.make('y').name"))),
                "'y'",
                l.Name + ", and on it goes"
            );
            Is(s.Objects < 100, l.Name + ", objects after it let go");
            // A list with more objects than fit is an error, and nobody gets the ones that were in it already.
            for (int i = 0; i < 150; i++)
                play.Kinds.Heroes["many" + i] = new Hero();
            Is(
                Error(() => s.Run(l.Of("kinds.all()", "kinds.all()", "kinds.all()")))
                    ?.Message.Contains("hold 100 objects") == true,
                l.Name + ", a list that is too long"
            );
            Is(s.Objects < 10, l.Name + ", objects of an answer that never came: " + s.Objects);
            // Given twice, and forgotten once: the engine says how often it got each one.
            while (play.Kinds.Heroes.Count > 60)
                play.Kinds.Heroes.Remove(play.Kinds.Heroes.Keys.First());
            s.Run(
                l.Of(
                    "{ const a = kinds.all(), b = kinds.all(); if (a[5] !== b[5]) throw 1 }",
                    "local a, b = kinds.all(), kinds.all() assert(a[5] == b[5])",
                    "def twice():\n  a, b = kinds.all(), kinds.all()\n  assert a[5] is b[5]\ntwice()"
                )
            );
            play.Engine.Call("guest_collect");
            Same(s.Objects, 1, l.Name + ", objects that were given twice");
            play.Kinds.Heroes.Clear();
            play.Kinds.Heroes["Ada"] = new Hero { Name = "Ada" };
            if (l.Name == "Python")
            {
                // Ada is on her way to Python in a list, and the table is full before its end. Python then lets go of her in a circle.
                for (int i = 0; i < 80; i++)
                    play.Kinds.Heroes["h" + i] = new Hero { Name = "h" + i };
                Same(
                    Show(
                        s.Run(
                            "def often():\n  for i in range(20):\n    for j in range(95): a = [kinds.make('x')]; a.append(a)\n    a = [kinds.find('Ada')]; a.append(a); a = None\n"
                                + "    if [h.name for h in kinds.all()] != ['Ada'] + [f'h{n}' for n in range(80)]: return i\n  return 'good'\noften()"
                        )
                    ),
                    "'good'",
                    "Python, an object that is let go and given again"
                );
            }
            if (l.Name == "Lua")
            {
                // A function that runs while the engine collects, and calls the game.
                s.Run(
                    "all = {} for i = 1, 200 do setmetatable({}, {__gc = function() kinds.say('gone') kinds.texts({'a', 'b'}) end}) end for i = 1, 300 do kinds.make('z') end"
                );
                Is(
                    play.Kinds.Log.Count(x => x == "gone") == 200,
                    "Lua, functions that run when a table is collected: " + play.Kinds.Log.Count
                );
                // An object that is forgotten and given again before Lua has finished with the old one.
                Same(
                    Show(
                        s.Run(
                            "for i = 1, 20000 do local a = kinds.find('Ada') if a.name ~= 'Ada' then return i end a = nil if i % 7 == 0 then collectgarbage('step', 100) end end return 'good'"
                        )
                    ),
                    "'good'",
                    "Lua, the same object again and again"
                );
                // Many of them: Lua finishes only some at a time, and the game gives them again meanwhile.
                for (int i = 0; i < 80; i++)
                    play.Kinds.Heroes["h" + i] = new Hero { Name = "h" + i };
                play.Kinds.Heroes.Remove("Ada");
                Same(
                    Show(
                        s.Run(
                            "for i = 1, 500 do for n, h in ipairs(kinds.all()) do if h.name ~= 'h' .. n - 1 then return i end end end return 'good'"
                        )
                    ),
                    "'good'",
                    "Lua, many objects again and again"
                );
                // The table is full in the middle of a list. The functions that run then call the game before the list is done.
                Same(
                    Show(
                        s.Run(
                            "for i = 1, 50 do for j = 1, 95 do kinds.make('x') end for j = 1, 5 do setmetatable({}, {__gc = function() kinds.text('litter') end}) end "
                                + "local list = kinds.all() if #list ~= 80 or list[80].name ~= 'h79' then return i end end return 'good'"
                        )
                    ),
                    "'good'",
                    "Lua, a list while the engine collects"
                );
                // The same while Lua reads an answer.
                Same(
                    Show(
                        s.Run(
                            "for i = 1, 300 do for j = 1, 20 do setmetatable({}, {__gc = function() kinds.text(('litter'):rep(500)) end}) end local a = {} for j = 1, 100 do a[j] = ('text ' .. i * j):rep(20) end "
                                + "local b = kinds.texts(a) for j = 1, 100 do if a[j] ~= b[j] then return i end end end return 'good'"
                        )
                    ),
                    "'good'",
                    "Lua, an answer while functions of the collector run"
                );
            }
        }

        static void Limits(Language l)
        {
            var play = new Play(l, 50000000);
            ScriptHost s = play.Scripts;
            s.Run(
                l.Of(
                    "var x = 1; function gold() { return kinds.gold }",
                    "x = 1 function gold() return kinds.gold end",
                    "x = 1\ndef gold(): return kinds.gold"
                )
            );
            object ada = s.Run(
                l.Of(
                    "var ada = kinds.find('Ada'); ada",
                    "ada = kinds.find('Ada') return ada",
                    "ada = kinds.find('Ada')\nada"
                )
            );
            s.Checkpoint();
            int held = s.Objects;
            foreach (
                (string js, string lua, string python, string what) in new[]
                {
                    ("for (;;);", "while true do end", "while True: pass", "an endless loop"),
                    (
                        "for (;;) try { kinds.pay(1e9) } catch {}",
                        "while true do pcall(kinds.pay, 1e9) end",
                        "while True:\n  try: kinds.pay(10 ** 9)\n  except: pass",
                        "an endless loop that catches"
                    ),
                    (
                        "x = 2; const a = []; for (;;) a.push('y'.repeat(1e6) + a.length)",
                        "x = 2 local a = {} while true do a[#a + 1] = ('y'):rep(1000000) .. #a end",
                        "x = 2\nb = []\nwhile True: b.append('y' * 1000000)",
                        "all of the memory"
                    ),
                    (
                        "x = 3; kinds.text('y'.repeat(6e6).repeat(4))",
                        "x = 3 kinds.text(('y'):rep(24000000))",
                        "x = 3\nkinds.text('y' * 24000000)",
                        "a text that is too long"
                    ),
                    (
                        "x = 4; const make = () => { const h = kinds.make('x'); for (;;); }; make()",
                        "x = 4 local h = kinds.make('x') while true do end",
                        "x = 4\nh = kinds.make('x')\nwhile True: pass",
                        "stopped with an object in its hands"
                    ),
                    (
                        "x = 5; for (let i = 0; i < 50; i++) kinds.find('Ada').hp; for (;;);",
                        "x = 5 for i = 1, 50 do last = kinds.find('Ada') end while true do end",
                        "x = 5\nfor i in range(50): last = kinds.find('Ada')\nwhile True: pass",
                        "stopped after it got the same object often"
                    ),
                    (
                        "ada = null; { const a = []; for (let i = 0; i < 5; i++) a.push(kinds.make('other')); for (;;); }",
                        "ada = nil collectgarbage() collectgarbage() local a = {} for i = 1, 5 do a[i] = kinds.make('other') end while true do end",
                        "ada = None\na = [kinds.make('other') for i in range(5)]\nwhile True: pass",
                        "others in the places of those that it had"
                    ),
                }
            )
            {
                ScriptError e = Error(() => s.Run(l.Of(js, lua, python)));
                Is(e != null, l.Name + ", " + what + ": no error");
                // Python gives a script an error when the memory ends, and stays well.
                if (l.Name == "Python" && e != null && e.Message.EndsWith("MemoryError"))
                    s.Run("x, b = 1, None");
                Same(Show(s.Run(l.Of("x", "return x", "x"))), "1", l.Name + ", afterwards it is as it was, " + what);
                Same(s.Objects, held, l.Name + ", its objects, " + what);
                Same(
                    Show(s.Run(l.Of("ada.name", "return ada.name", "ada.name"))),
                    "'Ada'",
                    l.Name + ", an object from before, " + what
                );
                Same(
                    s.Run(
                        l.Of("kinds.find('Ada') === ada", "return kinds.find('Ada') == ada", "kinds.find('Ada') is ada")
                    ),
                    true,
                    l.Name + ", the same object, " + what
                );
            }
            Same(Show(s.Call("gold")), "100", l.Name + ", after all limits");
            // It counts from before the scripts that were stopped, so the last one who forgets it lets it go.
            s.Run(
                l.Of("ada = null", "ada = nil collectgarbage() collectgarbage()", "import gc\nada = None\ngc.collect()")
            );
            Same(s.Objects, held - 1, l.Name + ", an object from before that it forgets");
            s.Run(l.Of("ada = kinds.find('Ada')", "ada = kinds.find('Ada')", "ada = kinds.find('Ada')"));
            if (l.Name == "Lua")
            {
                // Stopped by a function of the collector, while C# writes a list that has an object from before.
                s.MaxObjects = 50;
                for (int i = 0; i < 60; i++)
                    play.Kinds.Heroes["more" + i] = new Hero();
                Is(
                    Error(() =>
                        s.Run("setmetatable({}, {__gc = function() while true do end end}) kinds.all()")
                    )?.InnerException is WasmTrap,
                    "Lua, stopped in a list"
                );
                Same(s.Objects, held, "Lua, its objects, stopped in a list");
                Same(Show(s.Run("return ada.name")), "'Ada'", "Lua, an object from before, stopped in a list");
            }

            // Without a state to go back to, it ends.
            play = new Play(l, 50000000);
            Is(
                Error(() =>
                    play.Scripts.Run(l.Of("for (;;);", "while true do end", "while True: pass"))
                )?.InnerException is WasmTrap,
                l.Name + ", stopped"
            );
            Is(Error(() => play.Scripts.Run("")) != null, l.Name + ", no script after that");
            // Calls from C# to scripts and back without end. A mistake that is made easily, so it ends one call and not all scripts, long before the engine has to be stopped: there is no state to go back to here.
            play = new Play(l);
            int turns = 0;
            play.Kinds.Back = n =>
            {
                turns++;
                return (string)play.Scripts.Call("down", n);
            };
            play.Scripts.Run(
                l.Of(
                    "function down(n) { return kinds.back2(n, []) }",
                    "function down(n) return kinds.back2(n | 0, {}) end",
                    "def down(n): return kinds.back2(n, [])"
                )
            );
            const string nested =
                "a script and the game call each other more than 30 times inside of each other: MaxNested";
            ScriptError ended = Error(() => play.Kinds.Back(1));
            Is(
                ended != null && ended.Message.Contains(nested),
                l.Name + ", C# and scripts by turns without end: " + ended
            );
            Same(turns, 31, l.Name + ", as often as it may");
            // The log of a phone cuts long lines off, and thirty places in front of the reason are one.
            Same(
                ended.Message,
                l.Of("script:1:39: Error: ", "script:1: ", "script:1: ") + nested,
                l.Name + ", the place where it began, once"
            );
            play.Scripts.Run(
                l.Of(
                    "function own(n) { try { return n ? kinds.back3(n - 1) : kinds.back2(1, 5) } catch (e) { throw new Error('own: ' + e.message) } }",
                    "function own(n) local ok, e = pcall(n > 0 and kinds.back2 or error, n > 0 and 1 or 'deep', {}) error('own: ' .. tostring(e)) end",
                    "def own(n):\n  try: kinds.back2(1, [])\n  except Exception as e: raise ValueError(f'own: {e}')"
                ),
                "words"
            );
            string words = Error(() => play.Scripts.Call("own", 1))?.Message ?? "";
            Is(
                words.StartsWith("words:") && words.Contains("own: "),
                l.Name + ", what a script says to an error on its way stays: " + words
            );
            Same(
                Show(
                    play.Scripts.Run(
                        l.Of(
                            "try { down(1) } catch (e) { 'caught ' + String(e).includes('MaxNested') }",
                            "local ok, e = pcall(down, 1) return 'caught ' .. tostring(not ok and tostring(e):find('MaxNested') ~= nil)",
                            "try:\n  down(1)\nexcept Exception as e:\n  r = 'caught ' + str('MaxNested' in str(e)).lower()\nr"
                        )
                    )
                ),
                "'caught true'",
                l.Name + ", and the script can catch it"
            );
            turns = 0;
            play.Scripts.MaxNested = 7;
            Is(
                Error(() => play.Kinds.Back(1)) != null && turns == 8,
                l.Name + ", as often as the game wants: " + turns
            );
            Same(
                Show(play.Scripts.Run(l.Of("6 * 7", "return 6 * 7", "6 * 7"))),
                "42",
                l.Name + ", and the engine goes on"
            );
            // Without this limit, that of the store ends the engine. Lua has one of its own before it, 200, and that is an error like others.
            play.Scripts.Checkpoint();
            play.Scripts.MaxNested = int.MaxValue;
            Is(
                Error(() => play.Kinds.Back(1)) is ScriptError last
                    && last.InnerException is WasmTrap == (l.Name != "Lua"),
                l.Name + ", C# and scripts by turns, and the store ends it"
            );
        }

        // The kinds of a later version of the game, with a member more or with the last one under another name.
        sealed class LaterKinds : IGuest
        {
            public GuestType Type { get; }

            public LaterKinds(GuestType now, bool isRenamed)
            {
                string text = isRenamed ? now.Text.Substring(0, now.Text.Length - 1) + "z" : now.Text + "\nm gift";
                Type = new GuestType(now.Root, text, null, now.Uses);
            }

            public void Call(int member, Packed p) { }
        }

        // A question that a coroutine of Lua gives up makes room for the next one. In Python it keeps its place until the game answers.
        static void GivenUp(Language l)
        {
            if (l.Name != "Lua")
                return;
            var play = new Play(l);
            play.Scripts.MaxQuestions = 50;
            play.Scripts.Failed += e => { };
            play.Scripts.Run(
                "for i = 1, 200 do local c = coroutine.create(function() kinds.ask('no', {}) end) coroutine.resume(c) pcall(coroutine.resume, c) end"
            );
            Same(play.Kinds.Asked.Count, 200, l.Name + ", questions that a script gave up");
        }

        // The game says when: behind a loading screen, and not in the middle of a fight.
        static void Collects(Language l)
        {
            var play = new Play(l);
            ScriptHost s = play.Scripts;
            string forget = l.Of(
                "for (let i = 0; i < 50; i++) { const a = { x: kinds.make('x') }; a.a = a }",
                "for i = 1, 50 do local a = {x = kinds.make('x')} a.a = a end",
                "for i in range(50):\n  a = [kinds.make('x')]\n  a.append(a)\na = None"
            );
            s.Run(forget);
            Is(s.Objects > 40, l.Name + ", circles stay until somebody collects: " + s.Objects);
            s.Collect();
            Is(s.Objects <= 2, l.Name + ", objects behind Collect: " + s.Objects);
            // A method of the game that a script calls, while the script holds an object and writes the next argument.
            play.Kinds.Back = n =>
            {
                s.Collect();
                return "well";
            };
            s.Run(forget);
            Same(
                s.Run(
                    l.Of(
                        "{ const ada = kinds.make('Ada'); kinds.back2(1, []) + ada.name }",
                        "local ada = kinds.make('Ada') return kinds.back2(1, {}) .. ada.name",
                        "ada = kinds.make('Ada')\nkinds.back2(1, []) + ada.name"
                    )
                ),
                "wellAda",
                l.Name + ", Collect inside of a script"
            );
            Is(s.Objects <= 3, l.Name + ", objects behind that: " + s.Objects);
            Is(Fails(() => new ScriptHost().Collect()) is InvalidOperationException, l.Name + ", Collect before Start");
#if !WASM_NO_PIECES && (!WASM_BROWSER || !UNITY_WEBGL)
            // The engine's malloc only grows: a script that ended kept its memory for ever. Python has a malloc of its own above that, and does not give it back.
            if (l.Name != "Python")
            {
                var large = new Play(l);
                string much = l.Of(
                    "{ let t = []; for (let i = 0; i < 20000; i++) t.push({ id: 'item' + i, tags: ['a' + i % 7, 'b'] }); globalThis.sum = t.length }",
                    "do local t = {} for i = 1, 20000 do t[i] = { id = 'item' .. i, tags = { 'a' .. i % 7, 'b' } } end sum = #t end",
                    ""
                );
                for (int i = 0; i < 3; i++)
                {
                    large.Scripts.Run(much);
                    long most = large.Engine.Memory.BytesHeld;
                    large.Scripts.Collect();
                    long less = large.Engine.Memory.BytesHeld;
                    Is(
                        most > 3 << 20 && less < 1 << 20,
                        l.Name + ", memory behind Collect, " + i + ": " + most + " -> " + less
                    );
                    Same(
                        large.Scripts.Run(l.Of("sum", "return sum", "")) + "",
                        "20000",
                        l.Name + ", a script behind it"
                    );
                }
            }
#endif
#if !WASM_NO_SNAPSHOTS && (!WASM_BROWSER || !UNITY_WEBGL)
            // It counts as a call: a heap that is too large for the steps of one stops, and the engine goes back.
            var limits = new Limits { Fuel = 2000000000, Bytes = 64 << 20 };
            var small = new ScriptHost();
            var engine = new Instance(l.Module, Play.Imports(l, small), new Store(limits));
            Play.Begin(engine);
            small.Start(engine);
            small.Run(
                l.Of(
                    "var many = Array.from({ length: 20000 }, (_, i) => ({ i }))",
                    "many = {} for i = 1, 20000 do many[i] = {i} end",
                    "many = [[i] for i in range(20000)]"
                )
            );
            small.Checkpoint();
            limits.Fuel = 100000;
            var e = Fails(small.Collect) as ScriptError;
            Is(e != null && e.InnerException is WasmTrap, l.Name + ", Collect with too few steps: " + e);
            limits.Fuel = 2000000000;
            Same(
                Convert.ToInt32(small.Run(l.Of("many.length", "return #many", "len(many)"))),
                20000,
                l.Name + ", a script behind that"
            );
#endif
        }

        // QuickJS-ng 0.18 chose the place of a key in a Map by the last bits of its double, which are 0 in whole numbers: all stood in one row. A script that keeps functions by number had a jerk after some windows.
        // 2^14 names that a script chose so that Mono has one hash for all: its seed is the same on each computer, and .NET takes another one each time. Without a hash of our own a table of them takes as long as all pairs of them.
        static void Hashes(Language l)
        {
            var one = new StringBuilder();
            var two = new StringBuilder();
            uint p = 12874512,
                q = 0,
                luck = 1;
            uint draw() => luck = luck * 1664525 + 1013904223;
            // Two letters that go as they are into the text of a script.
            uint letters() => 0x4E00 + draw() % 0x5000 | 0x4E00 + (draw() >> 8) % 0x5000 << 16;
            bool isGood(uint x) => (x & 0xFFFF) - 0x4E00 < 0x5000 && (x >> 16) - 0x4E00 < 0x5000;
            uint turn(uint x, int by) => x << by | x >> 32 - by;
            void mix()
            {
                q ^= p;
                p = turn(p, 20) + q;
                q = turn(q, 9) ^ p;
                p = turn(p, 27) + q;
                q = turn(q, 19);
            }
            string text(uint a, uint b) => new string(new[] { (char)a, (char)(a >> 16), (char)b, (char)(b >> 16) });
            for (int round = 0; round < 14; round++)
            {
                // The hash has two halves. Two letters go into one of them, so it takes two pairs that give the same in the other, and two letters more that make up for the difference.
                uint hadP = p,
                    hadQ = q;
                var seen = new Dictionary<uint, (uint Letters, uint Half)>();
                for (bool isFound = false; !isFound; )
                {
                    uint x = letters();
                    p = hadP + x;
                    q = hadQ;
                    mix();
                    if (!seen.TryGetValue(q, out (uint Letters, uint Half) old))
                    {
                        seen.Add(q, (x, p));
                        continue;
                    }
                    for (int i = 0; i < 200 && !isFound && old.Letters != x; i++)
                    {
                        uint more = letters(),
                            other = more + p - old.Half;
                        if (!isGood(other))
                            continue;
                        isFound = true;
                        string comma = round > 0 ? "," : "";
                        one.Append(comma).Append(text(x, more));
                        two.Append(comma).Append(text(old.Letters, other));
                        p += more;
                        mix();
                    }
                }
            }
            string code = l.Of(
                "var a = 'ONE'.split(','), b = 'TWO'.split(','), k = ['']; for (let i = 0; i < 14; i++) k = k.flatMap(s => [s + a[i], s + b[i]]); var o = {}; for (const s of k) o[s] = 0; o",
                "local a, b, k = {}, {}, { '' } for s in ('ONE'):gmatch('[^,]+') do a[#a + 1] = s end for s in ('TWO'):gmatch('[^,]+') do b[#b + 1] = s end for i = 1, 14 do local n = {} for _, s in ipairs(k) do n[#n + 1] = s .. a[i] n[#n + 1] = s .. b[i] end k = n end local o = {} for _, s in ipairs(k) do o[s] = 0 end return o",
                "k = ['']\nfor a, b in zip('ONE'.split(','), 'TWO'.split(',')):\n    k = [s + x for s in k for x in (a, b)]\n{s: 0 for s in k}"
            );
            var play = new Play(l);
            TimeSpan time(string a, string b)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var all = (Dictionary<string, object>)play.Scripts.Run(code.Replace("ONE", a).Replace("TWO", b));
                Same(all.Count, 1 << 14, l.Name + ", names that a script chose");
#if ENABLE_MONO
                // Another Mono can have another hash, and then this says nothing.
                if (b == two.ToString())
                    Same(all.Keys.Select(x => x.GetHashCode()).Distinct().Count(), 1, "their hashes");
#endif
                return watch.Elapsed;
            }
            // The same work with names that have other hashes.
            string others = one.ToString().Replace(",", "a,") + "a";
            time(one.ToString(), others);
            TimeSpan usual = time(one.ToString(), others),
                chosen = time(one.ToString(), two.ToString());
            Is(
                chosen < usual + usual + TimeSpan.FromSeconds(1),
                l.Name + ", names with one hash take " + chosen + ", and others " + usual
            );
        }

        static void Keys(Language l)
        {
            if (l.Name != "JavaScript")
                return;
            var play = new Play(l);
            Func<string, long> steps = f =>
            {
                play.Scripts.Call(f);
                return play.Engine.Store.MaxSteps - play.Engine.Store.Fuel;
            };
            foreach (
                string key in new[]
                {
                    "i",
                    "-i",
                    "i * 1024",
                    "1767200000000 + i * 1000",
                    "i + 0.5",
                    "i / 10",
                    "BigInt(i)",
                    "'k' + i",
                    "({ i })",
                }
            )
            {
                play.Scripts.Run(
                    "{ const few = Array.from({ length: 200 }, (_, i) => "
                        + key
                        + "), many = Array.from({ length: 6400 }, (_, i) => "
                        + key
                        + "), a = new Map(few.map(k => [k, 1])), b = new Map(many.map(k => [k, 1])), look = (m, keys) => { let n = 0; for (let i = 0; i < 200; i++) n += m.get(keys[i * (keys.length / 200)]); return n }; globalThis.few = () => look(a, few); globalThis.many = () => look(b, many) }"
                );
                long few = steps("few"),
                    many = steps("many");
                Is(
                    many < few * 2 && few < 200 * 1200,
                    "JavaScript, a Map with the keys " + key + ": " + few + " steps with 200, " + many + " with 6,400"
                );
            }
            // For a report of a fault: every app can ask, also one from before.
            string name = play.Scripts.Run("console.engine") as string;
            Is(
                name != null
                    && name.StartsWith("QuickJS-ng 0.")
                    && (name.EndsWith(", the original") || name.EndsWith(", fast: changed by quickjs.patch")),
                "JavaScript, which engine it is: " + name
            );
            // A text that a script put together is the same key as one that came whole. QuickJS-ng 0.18 did not find it above 8,192 letters.
            Same(
                play.Scripts.Run(
                    "{ const made = 'x'.repeat(9000) + 'y', whole = JSON.parse(JSON.stringify(made)), m = new Map(); for (let i = 0; i < 1000; i++) m.set('k' + i, i); m.set(made, 'a'); const s = new Set(m.keys()), r = [m.get(whole), s.has(whole)]; m.set(whole, 'b'); [...r, m.get(made), m.size, s.add(whole).size].join() }"
                ),
                "a,true,b,1001,1001",
                "JavaScript, a Map with a long text that was put together"
            );
            // Each new name must not cost what all names before it cost.
            play.Scripts.Run(
                "var fill = n => { const o = {}; for (let i = 0; i < n; i++) o['a' + i] = i; return Object.keys(o).length }, small = () => fill(500), large = () => fill(4000)"
            );
            long one = steps("small"),
                eight = steps("large");
            Is(
                eight < one * 12,
                "JavaScript, an object with many names: " + one + " steps for 500, " + eight + " for 4,000"
            );
        }

        // 0/0 has a sign on x64 and none on ARM64, so this has both: a server and a phone write the same text.
        static void NoNumber(Language l)
        {
            Same(
                new Play(l).Scripts.Run(
                    l.Of(
                        "{ const x = Infinity - Infinity; [x, -x, `${x}`, (-x).toFixed(1)].join(' ') }",
                        "local x, t = math.huge - math.huge, {} for _, how in ipairs { '%s', '%f', '%5.1f', '%.14g', '%E', '%a' } do t[#t + 1] = how:format(x) t[#t + 1] = how:format(-x) end return table.concat(t, ' ') .. (x .. '') .. (-x .. '')",
                        "x = float('inf') - float('inf')\nf'{x} {-x} {x:.1f} {-x:.1f} ' + '%f' % -x"
                    )
                ),
                l.Of(
                    "NaN NaN NaN NaN",
                    "nan nan nan nan   nan   nan nan nan NAN NAN nan nannannan",
                    "nan nan nan nan nan"
                ),
                l.Name + ", what is no number, as text"
            );
        }

        // What unity/first-script.md lets a game say to a script that has a function for it, and to one that has none.
        static void Sleeps(Language l)
        {
            ScriptHost s = new Play(l).Scripts;
            string tell = l.Of(
                "globalThis.app_event?.(1)",
                "if app_event then app_event(1) end",
                "if \"app_event\" in globals(): app_event(1)"
            );
            Same(s.Run(tell), null, l.Name + ", a script that wants to hear nothing");
            s.Run(
                l.Of(
                    "let heard = 0; function app_event(what) { heard = what }",
                    "heard = 0 function app_event(what) heard = what end",
                    "heard = 0\ndef app_event(what):\n    global heard\n    heard = what"
                )
            );
            s.Run(tell);
            Same(
                s.Run(l.Of("heard", "return heard", "heard")) + "",
                "1",
                l.Name + ", a script hears that the app sleeps"
            );
        }

        // The engines have the time and the start of their random numbers from ScriptHost, and ask nobody else.
        static void Time(Language l)
        {
            Is(l.Module.ImportNames.Where((x, i) => i % 2 == 0).All(x => x == "guest"), l.Name + ", it asks for more");
            ScriptHost a = new Play(l).Scripts,
                b = new Play(l).Scripts;
            string chance = l.Of("Math.random()", "return math.random()", "import random\nrandom.random()");
            // JavaScript begins with the time.
            System.Threading.Thread.Sleep(2);
            Is((double)a.Run(chance) != (double)b.Run(chance), l.Name + ", two engines with the same chance");
            // A server plays again what a player did: with the seed and the clock of the player each step is the same.
            var said = new List<string>();
            foreach (int seed in new[] { 7, 7, 8 })
            {
                var play = new Play(l, set: s =>
                {
                    double now = 1767225600000 + seed;
                    s.Seed = seed;
                    s.Clock = () => now += 5;
                });
                string drawn = "";
                for (int i = 0; i < 3; i++)
                    drawn += play.Scripts.Run(chance) + " ";
                said.Add(
                    drawn
                        + play.Scripts.Run(l.Of("Date.now()", "return 0", "import time\ntime.time()"))
                        + ", steps left "
                        + play.Engine.Store.Fuel
                );
            }
            Same(said[1], said[0], l.Name + ", the same seed and clock");
            Is(said[2] != said[0], l.Name + ", another seed: " + said[2]);
            if (l.Name == "Lua")
                return; // it has no os.time
            // To the millisecond.
            var exact = new Play(l, set: s => s.Clock = () => 1798747194082);
            Same(
                Convert.ToDouble(exact.Scripts.Run(l.Of("Date.now()", "", "import time\ntime.time_ns() // 1000000"))),
                1798747194082d,
                l.Name + ", the time of the game"
            );
            double now = (double)a.Run(l.Of("Date.now() / 1000", "", "import time\ntime.time()"));
            Is(
                Math.Abs(now - (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds) < 60,
                l.Name + ", the time: " + now
            );
            string clock = l.Of("performance.now() / 1000", "", "time.monotonic()");
            double before = (double)a.Run(clock);
            System.Threading.Thread.Sleep(20);
            double passed = (double)a.Run(clock) - before;
            Is(passed > 0.015 && passed < 30, l.Name + ", its clock: " + passed);
        }

#if !WASM_NO_SNAPSHOTS
        static void Versions(Language l)
        {
            var play = new Play(l);
            byte[] state = play.Engine.Save();
            foreach (bool isRenamed in new[] { false, true })
            {
                ScriptHost later = new ScriptHost().Add(new LaterKinds(((IGuest)play.Kinds).Type, isRenamed));
                Imports imports = Play.Imports(l, later);
                Traps(
                    TrapKind.Unlinkable,
                    "another version of the game",
                    () => later.StartRestored(Instance.FromState(state, l.Module, imports)),
                    l.Name + ", a state with other members"
                );
                Anew(l, isRenamed);
                Anew(l, isRenamed, true);
                // The same object can start an engine anew, as SavedStart does it then.
                var engine = new Instance(l.Module, imports);
                Play.Begin(engine);
                Is(Fails(() => later.Start(engine)) == null, l.Name + ", a new start after that");
            }
        }

        // What a game does behind Use can say that the state is of no use, also after a script ran. The start begins from the front with the same ScriptHost, and does not end the game at each start.
        static void Anew(Language l, bool stops, bool two = false)
        {
#if !WASM_NO_SAVED_START
            string folder = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "anew-" + Guid.NewGuid().ToString("N")
            );
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    ScriptHost scripts = new ScriptHost().Add(new Kinds());
                    int time = i,
                        looks = 0;
                    // As after a battery that ended in the middle of saving: the second file goes on where the first was refused.
                    if (two && i == 1)
                        foreach (string one in System.IO.Directory.GetFiles(folder, "engine.?"))
                            System.IO.File.Copy(one, one.EndsWith("0") ? folder + "/engine.1" : folder + "/engine.0");
                    var saved = new SavedStart(folder + "/engine", 1);
                    Exception e = Fails(() =>
                        saved.Start(
                            l.Module,
                            Play.Imports(l, scripts),
                            () => new Store(new Limits { Fuel = 20000000 }),
                            engine =>
                            {
                                Play.Begin(engine);
                                scripts.Start(engine);
                            },
                            engine =>
                            {
                                scripts.StartRestored(engine);
                                scripts.Run(l.Of("var x = 1", "x = 1", "x = 1"));
                                if (looks++ > 0)
                                    return;
                                if (time == 1 && stops)
                                    Fails(() =>
                                        scripts.Run(l.Of("while (true) {}", "while true do end", "while True: pass"))
                                    );
                                if (time == 1)
                                    throw new WasmTrap(TrapKind.Unlinkable, "of another day");
                            }
                        )
                    );
                    Is(
                        e == null && saved.WasRestored == (i == 2 || two && i == 1),
                        l.Name + ", a state that the game refuses behind Use, " + i + ": " + e
                    );
                    Is(
                        Fails(() => scripts.Run(l.Of("var y = 2", "y = 2", "y = 2"))) == null,
                        l.Name + ", a script after it, " + i
                    );
                }
            }
            finally
            {
                System.IO.Directory.Delete(folder, true);
            }
#endif
        }
#endif

        // The engine cannot go back while a partner in its store waits for the game.
        static void Cut(Language l)
        {
            foreach (bool frame in new[] { false, true })
            {
                var play = new Play(l, 200000000);
                play.Scripts.Run(l.Of("var x = 1", "x = 1", "x = 1"));
                play.Scripts.Checkpoint();
                Pending answer = null;
                var partner = new Instance(Compiled.Partner, new Imports().Add("partner", "ask", ":", c =>
                    {
                        answer = c.Later();
                        return 0;
                    }), play.Engine.Store);
                Execution waits = partner.Begin("wait");
                Is(!waits.Run(1000) && waits.IsWaiting, l.Name + ", a partner waits");
                Is(
                    Error(() =>
                        play.Scripts.Run(l.Of("x = 2; for (;;);", "x = 2 while true do end", "x = 2\nwhile True: pass"))
                    )
                        ?.Message.Contains("stopped") == true,
                    l.Name + ", stopped beside a partner"
                );
                for (int i = 0; i < 2; i++)
                {
                    Exception e = Fails(() => play.Scripts.Run(l.Of("x", "return x", "x")));
                    Is(
                        e is ScriptError && e.Message.Contains("goes back to what it remembered"),
                        l.Name + ", a script in an engine that was cut off: " + e
                    );
                    play.Scripts.Update();
                }
                answer.Done();
                Is(waits.Run(1000), l.Name + ", the partner has its answer");
                if (frame)
                {
                    // A frame is enough: the next call of the partner comes too late to hold it up.
                    play.Scripts.Update();
                    partner.Begin("wait").Run(1000);
                }
                Same(
                    Show(play.Scripts.Run(l.Of("x", "return x", "x"))),
                    "1",
                    l.Name + ", back behind the partner, by a frame " + frame
                );
            }
        }

#if !WASM_NO_SNAPSHOTS
        static void States(Language l)
        {
            // Everybody has the same module that started before, and the same saved state.
            string chance = "import random\nstr(random.random())";
            if (l.Bare != null)
            {
                Play one = new Play(l),
                    two = new Play(l);
                Is(!Equals(one.Scripts.Run(chance), two.Scripts.Run(chance)), l.Name + ", chance after the start");
                byte[] saved = one.Engine.Save();
                one = new Play(l, 2000000000, saved);
                two = new Play(l, 2000000000, saved);
                Is(!Equals(one.Scripts.Run(chance), two.Scripts.Run(chance)), l.Name + ", chance after a saved state");
            }
            // The module of a language that comes started, before that.
            if (l.Bare != null)
                Same(
                    Show(
                        new Play(new Language { Name = l.Name, Module = l.Bare }).Scripts.Run(
                            "import json\njson.dumps([kinds.gold, 1])"
                        )
                    ),
                    "'[100.0, 1]'",
                    l.Name + ", not started before"
                );
            var play = new Play(l);
            play.Scripts.Run(
                l.Of(
                    "var x = 7, ada = kinds.find('Ada'), lib = () => kinds.gold + x;",
                    "x = 7 ada = kinds.find('Ada') function lib() return kinds.gold + x end",
                    "x = 7\nada = kinds.find('Ada')\nlib = lambda: kinds.gold + x"
                )
            );
            byte[] state = play.Engine.Save();
            play = new Play(l, 2000000000, state);
            Same(Show(play.Scripts.Call("lib")), "107", l.Name + ", a library from a saved state");
            Is(
                Error(() => play.Scripts.Run(l.Of("ada.name", "return ada.name", "ada.name")))
                    ?.Message.Contains("let go") == true,
                l.Name + ", an object from before"
            );
            // Its number belongs to another object now.
            Same(
                Show(
                    play.Scripts.Run(
                        l.Of(
                            "var both = [kinds.sword, kinds.find('Ada')]; both.map(x => x.name)",
                            "both = {kinds.sword, kinds.find('Ada')} return {both[1].name, both[2].name}",
                            "both = [kinds.sword, kinds.find('Ada')]\n[x.name for x in both]"
                        )
                    )
                ),
                "['sword','Ada']",
                l.Name + ", new objects"
            );
            Is(
                Error(() => play.Scripts.Run(l.Of("ada.name", "return ada.name", "ada.name")))
                    ?.Message.Contains("let go") == true,
                l.Name + ", an object from before stands for a new one"
            );
        }
#endif
    }
}
