// The class Kinds for scripts: script.js in QuickJS and script.lua in Lua, through the same C#.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WasmCore;
using static Tests.Checks;

namespace Tests
{
    sealed class Language
    {
        public string Name;
        public Module Module;
        public string Script; // the file
        public string Text;

        // The same in JavaScript or in Lua.
        public string Of(string js, string lua)
        {
            return Name == "Lua" ? lua : js;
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
            Imports imports = scripts.AddTo(new Imports());
            if (language.Name != "Lua")
                new Wasi().AddTo(imports, language.Module);
            return imports;
        }

        public static void Begin(Instance engine)
        {
            if (engine.Module.ExportNames.Contains("_initialize"))
                engine.Call("_initialize");
        }

        public Play(Language language, long fuel = 2000000000, byte[] state = null)
        {
            Kinds.Heroes.Add("Ada", new Hero { Name = "Ada" });
            Kinds.Heroes.Add("Boss", new Boss { Name = "Boss" });
            Scripts = new ScriptHost().Give(Kinds);
            Scripts.Printed += Printed.Add;
            Scripts.Failed += Failed.Add;
            Imports imports = Imports(language, Scripts);
            var store = new Store(new Limits { Fuel = fuel, Bytes = 64 << 20 });
            if (state != null)
            {
                Engine = Instance.Continue(state, language.Module, imports, store);
                Scripts.Use(Engine);
                return;
            }
            Engine = new Instance(language.Module, imports, store);
            Begin(Engine);
            Scripts.First(Engine);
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
            Errors(l);
            Later(l);
            Objects(l);
            Limits(l);
            States(l);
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
                l.Of("printed 1 true", "printed\t1\ttrue"),
                l.Name + ", what it printed"
            );
            Same(play.Failed.Count, 0, l.Name + ", errors that nobody waits for");

            // What scripts give to C#, and what they get.
            foreach (
                (string js, string lua, string shown) in new[]
                {
                    ("1 + 1", "return 1 + 1", "2"),
                    ("'a' + 'ü'", "return 'a' .. 'ü'", "'aü'"),
                    ("null", "return nil", "null"),
                    ("undefined", "", "null"),
                    ("[1, [true, null]]", "return {1, {true, false}}", l.Of("[1,[True,null]]", "[1,[True,False]]")),
                    ("({b: 1, a: {c: 'x'}})", "return {b = 1, a = {c = 'x'}}", "{a={c='x'},b=1}"),
                    ("2n ** 62n", "return 1 << 62", "4611686018427387904"),
                    ("kinds.find('Ada')", "return kinds.find('Ada')", "Tests.Hero"),
                    ("let q = 5; q * 2", "local q = 5 return q * 2", "10"),
                }
            )
                Same(Show(s.Run(l.Of(js, lua))), shown, l.Name + ", a value for C#, " + js);
            Same(Show(s.Call("add", 2, 3.5)), "5.5", l.Name + ", a call");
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
                l.Name == "Lua" || s.Run("new Uint8Array([1, 0, 255])") is byte[] b && b.Length == 3 && b[2] == 255,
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
                    "function bad(x)\n  kinds.pay(x)\nend\nfunction mine() error('mine') end"
                ),
                "shop"
            );
            ScriptError e = Error(() => s.Call("bad", 1000));
            Is(e != null && e.Message.Contains("not enough gold: 100"), l.Name + ", an exception of C#: " + e);
            Is(e != null && e.InnerException is InvalidOperationException, l.Name + ", the exception itself");
            Is(e != null && e.Calls.Contains("shop:2") && e.Calls.Contains("bad"), l.Name + ", the calls: " + e?.Calls);
            e = Error(() => s.Call("mine"));
            Is(
                e != null && e.Message.Contains("mine") && e.InnerException == null,
                l.Name + ", an error of the script: " + e
            );
            e = Error(() => s.Run(l.Of("let = 5 5", "local = 5"), "typo"));
            Is(
                e != null && (e.Message + e.Calls).Contains("typo:1"),
                l.Name + ", a typo: " + e?.Message + "|" + e?.Calls
            );
            e = Error(() => s.Call("nobody"));
            Is(e != null && e.Message.Contains("no function nobody"), l.Name + ", no such function: " + e);
            e = Error(() => s.Run(l.Of("throw null", "error()")));
            Is(e != null, l.Name + ", an error without a text");
            Same(
                s.Run(l.Of("var f = 1; f = () => f", "f = 1 f = function() return f end")),
                null,
                l.Name + ", a script that ends with a function"
            );
            e = Error(() => s.Call("f"));
            Is(e != null && e.Message.Contains("function cannot"), l.Name + ", a function for C#: " + e);
            Same(Show(s.Run(l.Of("kinds.gold", "return kinds.gold"))), "100", l.Name + ", after errors");

            // C# calls a script, which calls C#, and so on, with values under way on each level.
            play.Kinds.Back = n => n == 0 ? "end" : (string)s.Call("down", n, new string('x', 3000 * n));
            s.Run(
                l.Of(
                    "function down(n, x) { const r = kinds.back2(n - 1, [x]); return n + r + x.length; }",
                    "function down(n, x) local r = kinds.back2(n - 1 | 0, {x}) return (n | 0) .. r .. #x end"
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
            Same(k.Log[k.Log.Count - 1], l.Of("answer null", "answer nil"), l.Name + ", the first one");
            Is(!s.IsWaiting, l.Name + ", nothing left");

            // A call that the game began in the engine itself stands in the middle: no script may start there, and no answer comes in.
            s.Call("later", "three");
            Execution collects = play.Engine.Begin("guest_collect");
            Is(!collects.Run(100), l.Name + ", the engine stands in the middle");
            k.Asked[2].SetResult(13);
            s.Update();
            Is(s.IsWaiting && play.Failed.Count == 0, l.Name + ", an answer for an engine in the middle of its work");
            Is(
                Fails(() => s.Run("1")) is InvalidOperationException,
                l.Name + ", a script in the middle of another call"
            );
            while (!collects.Run(100000)) { }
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
                    "kinds.say(kinds.load('now')) local good, e = pcall(kinds.load, 'bad') kinds.say(e) kinds.later() kinds.say(kinds.load('x'))"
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
            for (int i = 0; i < 1000 && s.IsWaiting; i++, System.Threading.Thread.Sleep(1))
                s.Update();
            int asked = k.Asked.Count;
            s.MostQuestions = 1;
            s.Run(
                l.Of(
                    "kinds.ask('one', []); kinds.ask('two', []).catch(e => kinds.say(e.message)); 1",
                    "coroutine.wrap(function() kinds.ask('one', {}) end)() local good, e = pcall(kinds.ask, 'two', {}) kinds.say(e)"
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
            var play = new Play(l);
            ScriptHost s = play.Scripts;
            s.MostObjects = 100;
            // Forgotten at once: the engine tells C#, or C# asks it to look when there are too many.
            s.Run(
                l.Of(
                    "for (let i = 0; i < 5000; i++) kinds.make('x').hp",
                    "for i = 1, 5000 do local x = kinds.make('x').hp end"
                )
            );
            Same(play.Kinds.Count, 5000, l.Name + ", objects made");
            Is(s.Objects <= 100, l.Name + ", objects that stay: " + s.Objects);
            // In a circle, which counting does not find.
            s.Run(
                l.Of(
                    "for (let i = 0; i < 1000; i++) { const a = { x: kinds.make('x') }; a.a = a }",
                    "for i = 1, 1000 do local a = {x = kinds.make('x')} a.a = a end"
                )
            );
            // A quarter more, before C# asks the engine to collect.
            Is(s.Objects <= 125, l.Name + ", objects in circles: " + s.Objects);
            ScriptError e = Error(() =>
                s.Run(
                    l.Of(
                        "var all = []; for (;;) all.push(kinds.make('x'))",
                        "all = {} while true do all[#all + 1] = kinds.make('x') end"
                    )
                )
            );
            Is(e != null && e.Message.Contains("hold 100 objects"), l.Name + ", a script that keeps all: " + e);
            Is(s.Objects >= 100 && s.Objects <= 125, l.Name + ", all of them: " + s.Objects);
            s.Run(l.Of("all = null", "all = nil"));
            Same(
                Show(s.Run(l.Of("kinds.make('y').name", "return kinds.make('y').name"))),
                "'y'",
                l.Name + ", and on it goes"
            );
            Is(s.Objects < 100, l.Name + ", objects after it let go");
            // A list with more objects than fit is an error, and nobody gets the ones that were in it already.
            for (int i = 0; i < 150; i++)
                play.Kinds.Heroes["many" + i] = new Hero();
            Is(
                Error(() => s.Run(l.Of("kinds.all()", "kinds.all()")))?.Message.Contains("hold 100 objects") == true,
                l.Name + ", a list that is too long"
            );
            Is(s.Objects < 10, l.Name + ", objects of an answer that never came: " + s.Objects);
            // Given twice, and forgotten once: the engine says how often it got each one.
            while (play.Kinds.Heroes.Count > 60)
                play.Kinds.Heroes.Remove(play.Kinds.Heroes.Keys.First());
            s.Run(
                l.Of(
                    "{ const a = kinds.all(), b = kinds.all(); if (a[5] !== b[5]) throw 1 }",
                    "local a, b = kinds.all(), kinds.all() assert(a[5] == b[5])"
                )
            );
            play.Engine.Call("guest_collect");
            Same(s.Objects, 1, l.Name + ", objects that were given twice");
            play.Kinds.Heroes.Clear();
            play.Kinds.Heroes["Ada"] = new Hero { Name = "Ada" };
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
                l.Of("var x = 1; function gold() { return kinds.gold }", "x = 1 function gold() return kinds.gold end")
            );
            object ada = s.Run(l.Of("var ada = kinds.find('Ada'); ada", "ada = kinds.find('Ada') return ada"));
            s.Remember();
            int held = s.Objects;
            foreach (
                (string js, string lua, string what) in new[]
                {
                    ("for (;;);", "while true do end", "an endless loop"),
                    (
                        "for (;;) try { kinds.pay(1e9) } catch {}",
                        "while true do pcall(kinds.pay, 1e9) end",
                        "an endless loop that catches"
                    ),
                    (
                        "x = 2; const a = []; for (;;) a.push('y'.repeat(1e6) + a.length)",
                        "x = 2 local a = {} while true do a[#a + 1] = ('y'):rep(1000000) .. #a end",
                        "all of the memory"
                    ),
                    (
                        "x = 3; kinds.text('y'.repeat(6e6).repeat(4))",
                        "x = 3 kinds.text(('y'):rep(24000000))",
                        "a text that is too long"
                    ),
                    (
                        "x = 4; const make = () => { const h = kinds.make('x'); for (;;); }; make()",
                        "x = 4 local h = kinds.make('x') while true do end",
                        "stopped with an object in its hands"
                    ),
                }
            )
            {
                ScriptError e = Error(() => s.Run(l.Of(js, lua)));
                Is(e != null, l.Name + ", " + what + ": no error");
                Same(Show(s.Run(l.Of("x", "return x"))), "1", l.Name + ", afterwards it is as it was, " + what);
                Same(s.Objects, held, l.Name + ", its objects, " + what);
                Same(
                    Show(s.Run(l.Of("ada.name", "return ada.name"))),
                    "'Ada'",
                    l.Name + ", an object from before, " + what
                );
                Same(
                    s.Run(l.Of("kinds.find('Ada') === ada", "return kinds.find('Ada') == ada")),
                    true,
                    l.Name + ", the same object, " + what
                );
            }
            Same(Show(s.Call("gold")), "100", l.Name + ", after all limits");
            if (l.Name == "Lua")
            {
                // Stopped by a function of the collector, while C# writes a list that has an object from before.
                s.MostObjects = 50;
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
                Error(() => play.Scripts.Run(l.Of("for (;;);", "while true do end")))?.InnerException is WasmTrap,
                l.Name + ", stopped"
            );
            Is(Fails(() => play.Scripts.Run("")) is InvalidOperationException, l.Name + ", no script after that");
            // Calls from C# to scripts and back without end.
            play = new Play(l);
            play.Scripts.Remember();
            play.Kinds.Back = n => (string)play.Scripts.Call("down", n);
            play.Scripts.Run(
                l.Of(
                    "function down(n) { return kinds.back2(n, []) }",
                    "function down(n) return kinds.back2(n | 0, {}) end"
                )
            );
            Is(Error(() => play.Kinds.Back(1)) != null, l.Name + ", C# and scripts by turns without end");
        }

        static void States(Language l)
        {
            var play = new Play(l);
            play.Scripts.Run(
                l.Of(
                    "var x = 7, ada = kinds.find('Ada'), lib = () => kinds.gold + x;",
                    "x = 7 ada = kinds.find('Ada') function lib() return kinds.gold + x end"
                )
            );
            byte[] state = play.Engine.Save();
            play = new Play(l, 2000000000, state);
            Same(Show(play.Scripts.Call("lib")), "107", l.Name + ", a library from a saved state");
            Is(
                Error(() => play.Scripts.Run(l.Of("ada.name", "return ada.name")))?.Message.Contains("let go") == true,
                l.Name + ", an object from before"
            );
            // Its number belongs to another object now.
            Same(
                Show(
                    play.Scripts.Run(
                        l.Of(
                            "var both = [kinds.sword, kinds.find('Ada')]; both.map(x => x.name)",
                            "both = {kinds.sword, kinds.find('Ada')} return {both[1].name, both[2].name}"
                        )
                    )
                ),
                "['sword','Ada']",
                l.Name + ", new objects"
            );
            Is(
                Error(() => play.Scripts.Run(l.Of("ada.name", "return ada.name")))?.Message.Contains("let go") == true,
                l.Name + ", an object from before stands for a new one"
            );
        }
    }
}
