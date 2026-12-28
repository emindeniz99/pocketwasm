// Scripts, calls and the start of an engine over many frames: what comes out is the same as at once, and nothing comes in between.
#if !WASM_BROWSER || !UNITY_WEBGL
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WasmCore;
using static Tests.Checks;

namespace Tests
{
    static class Steps
    {
        // With so few steps in a frame it stands at many places, also between an answer of C# and the moment when the engine fetches it.
        static int Go(ScriptRun run, long slice)
        {
            int frames = 1;
            for (; !run.Run(slice); frames++)
                if (frames > 3000000)
                    throw new Exception("a run that does not end");
            return frames;
        }

        static ScriptError Error(Action f)
        {
            return Fails(f) as ScriptError;
        }

        public static void All(Language l)
        {
            Start(l);
            Alike(l);
            Order(l);
            Inside(l);
            Stops(l);
            Wrong(l);
            Partner(l);
            Frames(l);
            Kept(l);
            Walk(l, 1, 3000, false);
            Walk(l, 2, 3000, true);
        }

        // The engine starts in small steps, and scripts that were begun before it was done come behind it.
        static void Start(Language l)
        {
            foreach (long slice in new[] { 20000L, 997, 61 })
            {
                var kinds = new Kinds();
                kinds.Heroes.Add("Ada", new Hero { Name = "Ada" });
                ScriptHost s = new ScriptHost().Give(kinds);
                var engine = new Instance(
                    l.Module,
                    s.AddTo(new Imports()),
                    new Store(new Limits { Fuel = 2000000000, Bytes = 64 << 20 })
                );
                Play.Begin(engine);
                ScriptRun start = s.Begin(engine),
                    first = s.Begin(
                        l.Of(
                            "function more(x) { return x + 1 }",
                            "function more(x) return x + 1 end",
                            "def more(x): return x + 1"
                        )
                    ),
                    second = s.BeginCall("more", 6);
                Is(
                    Fails(() => start.Result.ToString()) is InvalidOperationException,
                    l.Name + ", a result before the end"
                );
                int frames = Go(start, slice);
                Is(frames > (l.Name == "Python" ? 0 : 60000 / slice), l.Name + ", a start in " + frames + " frames");
                Is(start.Result == null && !first.IsDone, l.Name + ", a start alone");
                if (slice == 61)
                    s.Run("");
                else
                    for (int i = 0; i < 100000 && !second.IsDone; i++)
                        s.Update();
                Is(first.IsDone && second.IsDone, l.Name + ", what was begun before the engine was there");
                Same(second.Result + "", "7", l.Name + ", a call that was begun before the engine was there");
                Same(
                    s.Run(l.Of("kinds.find('Ada').name", "return kinds.find('Ada').name", "kinds.find('Ada').name")),
                    "Ada",
                    l.Name + ", a script behind it"
                );
            }
        }

        // Every kind of value, each way, with a stop at many places. Answers that take more than the engine has room for are fetched in a second step.
        static void Alike(Language l)
        {
            string script = l.Of(
                "let r = []; for (let i = 0; i < 40; i++) { const long = 'é'.repeat(i * 60); r.push(kinds.make('n' + long).name.length, kinds.find('Ada').name); try { kinds.pay(1e9) } catch (e) { r.push(e.message) } } JSON.stringify(r)",
                "local r = {} for i = 0, 39 do local long = ('é'):rep(i * 60) r[#r + 1] = #kinds.make('n' .. long).name r[#r + 1] = kinds.find('Ada').name local ok, e = pcall(kinds.pay, 1e9) r[#r + 1] = e end return table.concat(r, ',')",
                "r = []\nfor i in range(40):\n  r += [len(kinds.make('n' + 'é' * (i * 60)).name), kinds.find('Ada').name]\n  try: kinds.pay(10 ** 9)\n  except GameError as e: r.append(str(e))\nstr(r)"
            );
            var at_once = new Play(l);
            object wanted = at_once.Scripts.Run(script);
            foreach (long slice in new[] { 5000L, 331, 7 })
            {
                var play = new Play(l);
                ScriptRun run = play.Scripts.Begin(script);
                int frames = Go(run, slice);
                Is(frames > 3, l.Name + ", a script in " + frames + " frames");
                Same(run.Result, wanted, l.Name + ", a script in steps of " + slice);
                Same(
                    play.Scripts.Objects,
                    at_once.Scripts.Objects,
                    l.Name + ", the objects of a script in steps of " + slice
                );
                Same(run.Error, null, l.Name + ", no error");
            }
        }

        static void Order(Language l)
        {
            var play = new Play(l);
            ScriptHost s = play.Scripts;
            string log(string what)
            {
                return l.Of("console.log('" + what + "');", "print('" + what + "')", "print('" + what + "')\n");
            }
            string longer = l.Of(
                "for (let i = 0; i < 60000; i++);",
                " for i = 1, 60000 do end ",
                "for i in range(60000): pass\n"
            );
            var ends = new List<string>();
            foreach (string name in new[] { "one", "two", "three" })
            {
                ScriptRun run = s.Begin(log(name + " begins") + longer + log(name + " ends"), name);
                run.Ended += x => ends.Add(name + " " + (x == run) + x.IsDone);
            }
            Same(play.Printed.Count, 0, l.Name + ", nothing runs before its frame");
            s.MillisecondsPerFrame = 0;
            for (int i = 0; i < 100 && play.Printed.Count == 0; i++)
                s.Update();
            Same(string.Join("|", play.Printed), "one begins", l.Name + ", only the first has begun");
            // One that runs at once comes behind all of them, as on a device where they were done long ago.
            s.Run(log("now"));
            Same(
                string.Join("|", play.Printed),
                "one begins|one ends|two begins|two ends|three begins|three ends|now",
                l.Name + ", the order"
            );
            Same(string.Join("|", ends), "one TrueTrue|two TrueTrue|three TrueTrue", l.Name + ", each end once");

            // An answer waits for the end of the script that stands.
            play.Printed.Clear();
            s.Run(
                l.Of(
                    "async function asks() { console.log('got ' + await kinds.ask('?', [])) } asks(); 0",
                    "coroutine.wrap(function() print('got ' .. kinds.ask('?', {})) end)()",
                    "async def asks(): print('got', await kinds.ask('?', []))\ncreate_task(asks())\nNone"
                )
            );
            ScriptRun stands = s.Begin(longer + log("done"));
            stands.Run(1000);
            play.Kinds.Asked.Last().SetResult(5);
            for (int i = 0; i < 3; i++)
                s.Update();
            Same(play.Printed.Count, 0, l.Name + ", no answer while one stands");
            Is(s.IsWaiting && !stands.IsDone, l.Name + ", both wait");
            for (int i = 0; i < 100000 && !stands.IsDone; i++)
                s.Update();
            s.Update();
            Same(string.Join("|", play.Printed), "done|got 5", l.Name + ", the answer behind it");

            // Remember too: a state in the middle of a script would be of no use.
            stands = s.Begin(l.Of("var y = 0;", "y = 0", "y = 0\n") + longer + l.Of("y = 1", "y = 1", "y = 1"));
            stands.Run(1000);
            s.Remember();
            Is(stands.IsDone, l.Name + ", Remember ends the row");
            s.MillisecondsPerFrame = 2;
            // An end can begin and run the next one.
            string said = "";
            s.Begin("").Ended += x =>
            {
                said += s.Run(l.Of("y", "return y", "y"));
                s.Begin("").Ended += z => said += " next";
            };
            for (int i = 0; i < 10; i++)
                s.Update();
            Same(said, "1 next", l.Name + ", out of an end");

            // It comes right behind that one, and the rest of the row takes its time as before.
            play.Printed.Clear();
            s.Begin(log("a")).Ended += x =>
            {
                s.Run(log("b"));
                s.Remember();
            };
            ScriptRun rest = s.Begin(longer + log("c"));
            for (int i = 0; i < 10000 && play.Printed.Count < 2; i++)
                rest.Run(1000);
            Same(string.Join("|", play.Printed) + rest.IsDone, "a|bFalse", l.Name + ", between two of the row");
            rest.Run(1000);
            rest.Stop();
            Same(s.Run(l.Of("y", "return y", "y")) + "", "1", l.Name + ", back to what was remembered there");
            s.Begin(longer).Ended += x => said = "" + s.Run(log("e"));
            s.Begin(log("f")).Ended += x => rest = s.Begin(longer);
            s.Run(log("g"));
            Same(
                string.Join("|", play.Printed),
                "a|b|e|f|g",
                l.Name + ", and a call at once ends all, also what an end began"
            );
            Is(rest.IsDone, l.Name + ", what an end began");
        }

        // A method of the game that a script in the middle of its work called uses scripts itself.
        static void Inside(Language l)
        {
            var play = new Play(l);
            ScriptHost s = play.Scripts;
            string said = "";
            ScriptRun later = null,
                run = null;
            play.Kinds.Back = n =>
            {
                s.Update();
                said += "b" + s.Call("twice", n) + run.RunFor(5);
                later = later ?? s.BeginCall("twice", 50);
                Is(
                    Fails(run.Stop) is InvalidOperationException,
                    l.Name + ", a script stopped by a method that it called"
                );
                return "" + n;
            };
            s.Run(
                l.Of(
                    "function twice(n) { return n * 2 } function go() { let r = ''; for (let i = 1; i < 4; i++) r += kinds.back2(i, []); return r }",
                    "function twice(n) return n * 2 end function go() local r = '' for i = 1, 3 do r = r .. kinds.back2(i, {}) end return r end",
                    "def twice(n): return n * 2\ndef go(): return ''.join(kinds.back2(i, []) for i in range(1, 4))"
                )
            );
            run = s.BeginCall("go");
            Go(run, 50);
            Same(run.Result, "123", l.Name + ", a script whose methods call scripts");
            Same(said, "b2Falseb4Falseb6False", l.Name + ", what they got");
            Is(
                !later.IsDone && later.RunFor(100) && Equals(later.Result + "", "100"),
                l.Name + ", one that a method began"
            );

            // It asks for an answer over many frames, and gets it in there at once: a script that stands in a method cannot stop. Then the outer one never ends, and the engine goes back. JavaScript would go on behind the outer one, so nobody sees its answer.
            play = new Play(l, 3000000);
            s = play.Scripts;
            s.Run(
                l.Of(
                    "async function asks() { try { console.log('got ' + await kinds.ask('?', [])) } catch (e) { console.log('lost') } }",
                    "function asks() local ok, x = pcall(kinds.ask, '?', {}) print(ok and 'got ' .. x or 'lost') end",
                    "async def asks():\n  try: print('got', await kinds.ask('?', []))\n  except GameError: print('lost')"
                )
            );
            Go(s.BeginCall("asks"), 20000);
            s.Remember();
            play.Kinds.Asked[0].SetResult(5);
            play.Kinds.Back = n =>
            {
                s.Update();
                return string.Join("|", play.Printed);
            };
            Is(
                Error(() =>
                    s.Run(
                        l.Of(
                            "console.log(kinds.back2(1, [])); for (;;);",
                            "print(kinds.back2(1, {})) while true do end",
                            "print(kinds.back2(1, []))\nwhile True: pass"
                        )
                    )
                ) != null,
                l.Name + ", stopped behind an answer in a method"
            );
            for (int i = 0; i < 5; i++)
                s.Update();
            Same(
                string.Join("|", play.Printed),
                l.Of("|lost", "got 5|got 5|lost", "got 5|got 5|lost"),
                l.Name + ", an answer in a method"
            );
        }

        static void Stops(Language l)
        {
            var play = new Play(l, 3000000);
            ScriptHost s = play.Scripts;
            string x = l.Of("x", "return x", "x"),
                endless = l.Of("x = 2; for (;;);", "x = 2 while true do end", "x = 2\nwhile True: pass");
            s.Run(l.Of("var x = 1", "x = 1", "x = 1"));
            s.Remember();
            // All frames together have the steps of one call.
            ScriptRun run = s.Begin(endless),
                next = s.Begin(x);
            int ended = 0;
            run.Ended += r => ended++;
            int frames = Go(run, 20000);
            Is(frames > 100 && frames < 200, l.Name + ", an endless script in " + frames + " frames");
            Is(
                run.Error.Message.StartsWith("the script was stopped: ") && run.Error.InnerException is WasmTrap,
                l.Name + ", its error: " + run.Error.Message
            );
            Is(Error(() => run.Result.ToString()) == run.Error, l.Name + ", its result");
            Is(play.Failed.Count == 1 && play.Failed[0] == run.Error && ended == 1, l.Name + ", who hears of it");
            Go(next, 20000);
            Same(next.Result + "", "1", l.Name + ", the next one after a stop");
            // The game gives up: one that waits for its turn, and one in the middle.
            ScriptRun first = s.Begin(endless),
                second = s.Begin(endless);
            next = s.Begin(x);
            first.Run(1000);
            second.Stop();
            Is(
                second.IsDone && second.Error != null && !first.IsDone && Equals(s.IsWaiting, false),
                l.Name + ", one that never began"
            );
            first.Run(1000);
            first.Stop();
            first.Stop();
            Is(first.IsDone && first.Error.Message.Contains("gave it up"), l.Name + ", one in the middle");
            Same(play.Failed.Count, 1, l.Name + ", the game knows that it gave up");
            Go(next, 20000);
            Same(next.Result + "", "1", l.Name + ", the next one after the game gave up");
            // At each place in a script: what it had changed is gone, and the engine is whole.
            for (int i = 1; i < 40; i++)
            {
                run = s.Begin(
                    l.Of(
                        "x = 3; for (let i = 0; i < 1000; i++) kinds.find('Ada').name + i",
                        "x = 3 for i = 1, 1000 do local n = kinds.find('Ada').name .. i end",
                        "x = 3\nfor i in range(1000): kinds.find('Ada').name + str(i)"
                    )
                );
                for (int k = 0; k < i && !run.IsDone; k++)
                    run.Run(i * 137);
                run.Stop();
                if (Show(s.Run(x)) != "1" || s.Objects != 1)
                {
                    Is(
                        false,
                        l.Name + ", given up at place " + i + ": x " + Show(s.Run(x)) + ", " + s.Objects + " objects"
                    );
                    break;
                }
            }
            // Without Remember no script runs after a stop, and each one that stands in the row says so.
            play = new Play(l, 3000000);
            run = play.Scripts.Begin(endless);
            next = play.Scripts.Begin(x);
            Go(next, 20000);
            Is(
                run.Error != null && next.Error.Message.Contains("Remember"),
                l.Name + ", the row after a stop for good"
            );
        }

        static string Show(object x)
        {
            return x + "";
        }

        static void Wrong(Language l)
        {
            var play = new Play(l);
            ScriptHost s = play.Scripts;
            Is(Fails(() => new ScriptHost().Begin("")) is InvalidOperationException, l.Name + ", no engine");
            Is(Fails(() => s.Begin((string)null)) is ArgumentNullException, l.Name + ", no script");
            Is(Fails(() => s.Begin(play.Engine)) is InvalidOperationException, l.Name + ", a second start");
            ScriptRun wrong = s.Begin(l.Of("nobody()", "nobody()", "nobody()"), "shop"),
                argument = s.BeginCall("x", new object()),
                right = s.Begin(l.Of("1", "return 1", "1"), null);
            Go(right, 20000);
            Is(wrong.Error.Message.StartsWith("shop:1"), l.Name + ", an error with its place: " + wrong.Error.Message);
            Is(argument.Error != null, l.Name + ", an argument that no script can get");
            Same(right.Result + "", "1", l.Name + ", the one behind them");
            Same(play.Failed.Count, 2, l.Name + ", both are told");
            // An exception of a listener does not go through the engine, and comes when the script is done.
            s.Printed += t => throw new InvalidOperationException("the listener");
            ScriptRun prints = s.Begin(l.Of("console.log(1); 5", "print(1) return 5", "print(1)\n5"));
            Is(Fails(() => prints.RunFor(1000))?.Message == "the listener", l.Name + ", an exception of a listener");
            Same(prints.Result + "", "5", l.Name + ", its script");
            // Nobody listens to Failed: Update throws it, as for a script behind an await.
            var alone = new ScriptHost().Give(new Kinds());
            var engine = new Instance(l.Module, alone.AddTo(new Imports()));
            Play.Begin(engine);
            alone.First(engine);
            ScriptRun fails = alone.Begin(l.Of("nobody()", "nobody()", "nobody()"));
            Is(Error(() => fails.RunFor(1000)) == fails.Error && fails.IsDone, l.Name + ", nobody listens");
        }

        // Another plugin of the same store.
        static void Partner(Language l)
        {
            var play = new Play(l, 200000000);
            ScriptHost s = play.Scripts;
            string longer = l.Of(
                "for (let i = 0; i < 60000; i++); 5",
                "for i = 1, 60000 do end return 5",
                "for i in range(60000): pass\n5"
            );
            Pending answer = null;
            var partner = new Instance(Compiled.Partner, new Imports().Add("partner", "ask", ":", c =>
                {
                    answer = c.Wait();
                    return 0;
                }), play.Engine.Store);
            // It waits for the game, so scripts may come in, and it goes on behind them.
            Execution waits = partner.Begin("wait");
            Is(!waits.Run(1000) && waits.IsWaiting, l.Name + ", a partner waits");
            ScriptRun run = s.Begin(longer);
            run.Run(1000);
            Is(!run.IsDone, l.Name + ", a script stands beside a partner");
            answer.Done();
            Is(!waits.Run(1000), l.Name + ", the partner waits for its turn");
            Go(run, 20000);
            Same(run.Result + "", "5", l.Name + ", a script beside a partner");
            Is(waits.Run(1000), l.Name + ", the partner goes on behind it");
            // It stands in the middle, so nothing can begin.
            waits = partner.Begin("long");
            Is(!waits.Run(1000), l.Name + ", a partner stands");
            run = s.Begin(longer);
            Is(!run.RunFor(5) && run.Error == null, l.Name + ", a script behind a partner");
            Is(Fails(() => s.Run("")) is InvalidOperationException, l.Name + ", one at once behind a partner");
            Is(waits.Run(10000000), l.Name + ", the partner is done");
            Go(run, 20000);
            Same(run.Result + "", "5", l.Name + ", and the script goes on");
        }

        // What one Update does.
        static void Frames(Language l)
        {
            var play = new Play(l);
            ScriptHost s = play.Scripts;
            s.MillisecondsPerFrame = 0;
            // The time of a frame is over, also when each script needs next to nothing.
            ScriptRun[] shorts = Enumerable.Range(0, 5).Select(i => s.Begin("")).ToArray();
            int most = 0;
            for (int i = 0; i < 1000 && !shorts[4].IsDone; i++)
            {
                int those = shorts.Count(x => x.IsDone);
                s.Update();
                most = Math.Max(most, shorts.Count(x => x.IsDone) - those);
            }
            Same(most, 1, l.Name + ", short scripts in a frame whose time is over");
            s.Run(
                l.Of(
                    "var n = 0, end = 0; function work() { for (let i = 0; i < 60000; i++); }"
                        + "async function asks() { await kinds.ask('?', []); work(); end = 1 } async function again() { for (;;) { kinds.pay(0); await kinds.ask('?', []); n++ } }",
                    "n, done = 0, 0 function asks() kinds.ask('?', {}) for i = 1, 60000 do end done = 1 end function again() while true do kinds.pay(0) kinds.ask('?', {}) n = n + 1 end end",
                    "n = 0\ndone = 0\nasync def asks():\n  global done\n  await kinds.ask('?', [])\n  for i in range(60000): pass\n  done = 1\nasync def again():\n  global n\n  while True:\n    kinds.pay(0)\n    await kinds.ask('?', [])\n    n += 1"
                )
            );
            // Behind its answer it goes on over many frames too.
            Go(s.BeginCall("asks"), 20000);
            play.Kinds.Asked.Last().SetResult(1);
            ScriptRun after = s.Begin(l.Of("end", "return done", "done"));
            int frames = 0;
            for (; frames < 1000 && !after.IsDone; frames++)
                s.Update();
            Is(frames > 10 && frames < 1000, l.Name + ", behind an answer it goes on over " + frames + " frames");
            Same(after.Result + "", "1", l.Name + ", what was begun later comes later");
            // Two that give each other their answers get one each in a frame, so that others have their turn.
            s.MillisecondsPerFrame = 2000;
            play.Kinds.Paying = () => play.Kinds.Asked.Last().TrySetResult(1);
            Go(s.BeginCall("again"), 20000);
            Go(s.BeginCall("again"), 20000);
            string n = l.Of("n", "return n", "n");
            int before = Convert.ToInt32(s.Run(n));
            for (int i = 0; i < 5; i++)
                s.Update();
            Same(Convert.ToInt32(s.Run(n)) - before, 10, l.Name + ", one answer for each in a frame");

            // A start that the game gave up, in the middle or before its turn, leaves nothing to run in.
            foreach (bool stands in new[] { true, false })
            {
                s = new ScriptHost().Give(new Kinds());
                s.Failed += e => { };
                var engine = new Instance(l.Module, s.AddTo(new Imports()));
                Play.Begin(engine);
                ScriptRun start = s.Begin(engine),
                    next = s.Begin("");
                Is(!stands || !start.Run(100), l.Name + ", a start stands");
                start.Stop();
                Is(
                    next.Run(100000) && next.Error != null,
                    l.Name + ", a script in an engine that has not started, " + stands
                );
                Is(Error(() => s.Run("")) != null, l.Name + ", another one, " + stands);
            }
        }

        // A saved start in halves: another thread reads the file, and the first start goes on over many frames until it is saved.
        static void Kept(Language l)
        {
#if !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
            string folder = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "kept-" + Guid.NewGuid().ToString("N")
            );
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                foreach (string what in new[] { "first", "again", "again, not prepared", "refused", "again" })
                {
                    string name = l.Name + ", a start in halves, " + what;
                    ScriptHost s = new ScriptHost().Give(new Kinds());
                    Imports imports = Play.Imports(l, s);
                    var saved = new SavedStart(folder + "/engine", 1);
                    Func<Store> store = () => new Store(new Limits { Fuel = 2000000000 });
                    if (!what.Contains("not prepared"))
                        Task.Run(() => saved.Prepare(l.Module, imports, store)).Wait();
                    int looks = 0;
                    Instance engine = saved.Continue(l.Module, imports, store, x =>
                    {
                        looks++;
                        s.Use(x);
                        if (what == "refused")
                            throw new WasmTrap(TrapKind.Unlinkable, "of another day");
                    });
                    Is(
                        engine != null == what.StartsWith("again") && saved.WasSaved == (engine != null),
                        name + ": " + (engine != null)
                    );
                    Same(looks, what == "first" ? 0 : 1, name + ", who looked at it");
                    if (engine == null)
                    {
                        engine = new Instance(l.Module, imports, store());
                        Play.Begin(engine);
                        s.Begin(engine);
                        ScriptRun library = s.Begin(l.Of("var gold = 7", "gold = 7", "gold = 7"));
                        library.Run(1000);
                        saved.Keep(engine);
                        Is(saved.NotSaved is InvalidOperationException, name + ", a state in the middle of the start");
                        Go(library, 20000);
                        saved.Keep(engine);
                        Is(saved.NotSaved == null, name + ", saved: " + saved.NotSaved);
                    }
                    Same(s.Run(l.Of("gold", "return gold", "gold")) + "", "7", name + ", the library");
                }
            }
            finally
            {
                System.IO.Directory.Delete(folder, true);
            }
#endif
        }

        // ---- everything at random, by the rules of proof/Scripts.tla. The scripts keep books in the engine, which go back with it: what ran, whose answer is open, and which object they hold.
        static string Books(Language l)
        {
            return l.Of(
                "var ran = [], waits = {}, held = [null, null], names = [null, null];"
                    + "function work(n) { for (let i = 0; i < n; i++); }"
                    + "function step(id, n, slot, name) { work(n); ran.push(id); held[slot] = name == null ? null : kinds.make(name); names[slot] = name; work(n); return id * 2 }"
                    + "async function quest(i, n) { work(n); waits[i] = 1; let x; try { x = await kinds.ask('' + i, []) } catch (e) { console.log('lost ' + i); work(n); delete waits[i]; return } console.log('got ' + i + ' ' + x); work(n); while (x > 1e6); delete waits[i] }"
                    + "function spin(n) { work(n); held[0] = kinds.make('lost'); names[0] = 'lost'; ran.push(-1); for (;;); }"
                    + "function books() { let bad = 0; for (let i = 0; i < 2; i++) if (held[i] && held[i].name != names[i]) bad++; return ran.join(' ') + '|' + Object.keys(waits).join(' ') + '|' + bad }",
                "ran, waits, held, names = {}, {}, {}, {}"
                    + " function work(n) for i = 1, n do end end"
                    + " function step(id, n, slot, name) work(n) ran[#ran + 1] = id held[slot] = name and kinds.make(name) names[slot] = name work(n) return id * 2 end"
                    + " function quest(i, n) work(n) waits[i] = 1 local ok, x = pcall(kinds.ask, i .. '', {}) if not ok then print('lost ' .. i) work(n) waits[i] = nil return end print('got ' .. i .. ' ' .. x) work(n) while x > 1000000 do end waits[i] = nil end"
                    + " function spin(n) work(n) held[0] = kinds.make('lost') names[0] = 'lost' ran[#ran + 1] = -1 while true do end end"
                    + " function books() local bad, w = 0, {} for i = 0, 1 do if held[i] and held[i].name ~= names[i] then bad = bad + 1 end end for i in pairs(waits) do w[#w + 1] = i end return table.concat(ran, ' ') .. '|' .. table.concat(w, ' ') .. '|' .. bad end",
                "ran = []\nwaits = {}\nheld = [None, None]\nnames = [None, None]\n"
                    + "def work(n):\n  for i in range(n): pass\n"
                    + "def step(id, n, slot, name):\n  work(n)\n  ran.append(id)\n  held[slot] = name and kinds.make(name)\n  names[slot] = name\n  work(n)\n  return id * 2\n"
                    + "async def quest(i, n):\n  work(n)\n  waits[i] = 1\n  try: x = await kinds.ask(str(i), [])\n  except GameError:\n    print('lost', i)\n    work(n)\n    del waits[i]\n    return\n  print('got', i, x)\n  work(n)\n  while x > 1000000: pass\n  del waits[i]\n"
                    + "def spin(n):\n  work(n)\n  held[0] = kinds.make('lost')\n  names[0] = 'lost'\n  ran.append(-1)\n  while True: pass\n"
                    + "def books():\n  bad = 0\n  for i in range(2):\n    if held[i] and held[i].name != names[i]: bad += 1\n  return ' '.join([str(x) for x in ran]) + '|' + ' '.join([str(x) for x in waits]) + '|' + str(bad)"
            );
        }

        static void Walk(Language l, int seed, int steps, bool withPartner)
        {
            const int endless = 1000000;
            var random = new Random(seed);
            var play = new Play(l, 3000000);
            ScriptHost s = play.Scripts;
            string did = "";
            void Holds(bool isRight, string what)
            {
                if (!isRight)
                    throw new Exception(
                        "WRONG " + l.Name + ", frames at random, seed " + seed + ", " + did + ": " + what
                    );
            }

            var begun = new List<ScriptRun>();
            // What ran to its end, and where in this list the engine went back.
            var ran = new List<int>();
            var stops = new List<int>();
            int sure = 0,
                next = 0,
                stood = 0,
                gone = 0;
            int[] got = new int[steps],
                lost = new int[steps];
            var ended = new HashSet<int>();
            var numbers = new List<int>();
            Pending holds = null;
            Execution partner = null;

            bool IsStop(Exception e)
            {
                bool isStop = e is ScriptError && e.Message.StartsWith("the script was stopped");
                if (isStop)
                {
                    stops.Add(ran.Count);
                    gone++;
                }
                return isStop;
            }
            s.Printed += line =>
            {
                string[] w = line.Split(' ');
                int i = int.Parse(w[1]);
                if (w[0] == "lost")
                    lost[i]++;
                else
                {
                    got[i]++;
                    Holds(int.Parse(w[2]) % endless == i, "the answer to another question");
                }
                Holds(got[i] < 2 && lost[i] < 2, "a second answer to " + i);
            };
            s.Failed += e => IsStop(e);
            void Add(ScriptRun run, int id)
            {
                begun.Add(run);
                run.Ended += x =>
                {
                    Holds(x == run && begun.Remove(run) && run.IsDone, "an end that comes twice");
                    if (run.Error != null)
                        return;
                    if (id < 0)
                        return;
                    ran.Add(id);
                    // Right behind it, in front of the others.
                    if (random.Next(4) == 0 && partner == null)
                    {
                        int mine = next++;
                        s.Call("step", mine, 5, 1, "m" + mine);
                        ran.Add(mine);
                        if (random.Next(2) == 0)
                            begun.FirstOrDefault()?.Run(100);
                        if (random.Next(4) == 0)
                        {
                            mine = next++;
                            s.Call("step", mine, 5, 1, null);
                            ran.Add(mine);
                        }
                    }
                    Holds(Convert.ToInt32(run.Result) == id * 2, "the result of another call");
                };
            }
            // Ends the row, and compares the books with what C# saw.
            bool Reads()
            {
                string text;
                try
                {
                    text = (string)s.Call("books");
                }
                catch (ScriptError e)
                {
                    Holds(partner != null && e.Message.Contains("stopped"), "no books: " + e.Message);
                    return false;
                }
                Holds(begun.Count == 0, "a call in front of what was begun");
                string[] parts = text.Split('|');
                int[] list(string x) => x.Split(' ').Where(y => y != "").Select(int.Parse).ToArray();
                int[] now = list(parts[0]);
                Same(parts[2], "0", l.Name + ", an object of another number");
                // What is not there was lost when the engine went back, and with it all that came between.
                int at = 0,
                    end = 0;
                for (int i = 0; i < ran.Count; i++)
                    if (at < now.Length && now[at] == ran[i])
                    {
                        Holds(i >= end, "a script of before a stop came back");
                        at++;
                    }
                    else
                    {
                        Holds(i >= sure && stops.Any(x => x > i), "a script is lost: " + ran[i]);
                        end = Math.Max(end, stops.First(x => x > i));
                    }
                Holds(at == now.Length, "a script ran that did not end");
                ran = now.ToList();
                stops.Clear();
                sure = Math.Min(sure, ran.Count);
                foreach (int i in list(parts[1]))
                    Holds(lost[i] == 0 || partner != null || withPartner, "a script waits for ever for " + i);
                return true;
            }
            void PartnerGoesOn()
            {
                if (partner != null && partner.Run(1000))
                    partner = null;
            }

            s.Run(Books(l));
            s.Remember();
            for (int step = 0; step < steps; step++)
            {
                int what = random.Next(100),
                    size = random.Next(4) == 0 ? random.Next(3000) : random.Next(100);
                did = "step " + step + ", kind " + what;
                s.MillisecondsPerFrame = random.Next(3) * 0.1;
                if (what < 15)
                {
                    Add(s.BeginCall("step", next, size, random.Next(2), random.Next(3) == 0 ? null : "n" + next), next);
                    next++;
                }
                else if (what < 27)
                {
                    // A question begun like this gets its answer over many frames, and one of a call gets it at once.
                    int i = numbers.Count;
                    numbers.Add(i);
                    if (random.Next(3) > 0)
                        Add(s.BeginCall("quest", i, size), -1);
                    else
                        try
                        {
                            s.Call("quest", i, size);
                        }
                        catch (ScriptError e)
                        {
                            Holds(partner != null, e.Message);
                        }
                }
                else if (what < 30)
                    Add(s.BeginCall("spin", size), -1);
                else if (what < 50)
                {
                    if (begun.Count > 0)
                        stood += begun[random.Next(3) == 0 ? begun.Count - 1 : 0].Run(random.Next(1, 3000)) ? 0 : 1;
                }
                else if (what < 70)
                {
                    try
                    {
                        s.Update();
                    }
                    catch (ScriptError e)
                    {
                        Holds(IsStop(e), "an error of Update: " + e.Message);
                    }
                }
                else if (what < 82)
                {
                    TaskCompletionSource<int?>[] open = play.Kinds.Asked.Where(x => !x.Task.IsCompleted).ToArray();
                    if (open.Length > 0)
                        Answers(play, open[random.Next(open.Length)], random.Next(6) == 0);
                }
                else if (what < 87)
                    Reads();
                else if (what < 90)
                {
                    if (partner == null && Reads())
                    {
                        s.Remember();
                        sure = ran.Count;
                    }
                }
                else if (what < 94)
                {
                    if (begun.Count > 0)
                    {
                        ScriptRun one = begun[random.Next(begun.Count)];
                        one.Stop();
                        Holds(one.Error != null && !begun.Contains(one), "one that was given up");
                        IsStop(one.Error);
                    }
                }
                else if (what < 97)
                {
                    if (withPartner && partner == null)
                    {
                        partner = new Instance(Compiled.Partner, new Imports().Add("partner", "ask", ":", c =>
                            {
                                holds = c.Wait();
                                return 0;
                            }), play.Engine.Store).Begin("wait");
                        partner.Run(1000);
                    }
                }
                else if (partner != null && holds != null)
                {
                    holds.Done();
                    holds = null;
                }
                if (holds == null)
                    PartnerGoesOn();
            }
            did = "at the end";
            holds?.Done();
            for (int i = 0; i < 20000 && (partner != null || begun.Count > 0 || s.IsWaiting); i++)
            {
                PartnerGoesOn();
                foreach (TaskCompletionSource<int?> x in play.Kinds.Asked.Where(x => !x.Task.IsCompleted).ToArray())
                    Answers(play, x, false);
                try
                {
                    s.Update();
                }
                catch (ScriptError e)
                {
                    Holds(IsStop(e), "an error of Update: " + e.Message);
                }
            }
            Holds(partner == null && begun.Count == 0 && !s.IsWaiting, "one still waits");
            Holds(Reads(), "no books");
            string left = ((string)s.Call("books")).Split('|')[1];
            Holds(withPartner || left == "", "scripts wait for ever: " + left);
            foreach (string i in left.Split(' ').Where(x => x != ""))
                Holds(got[int.Parse(i)] + lost[int.Parse(i)] > 0, "no answer and no error for " + i);
            Is(
                stood > steps / 20 && gone > 20 && got.Sum() > 50 && lost.Sum() > 5,
                l.Name
                    + ", frames at random: "
                    + stood
                    + " that stood, "
                    + gone
                    + " stops, "
                    + got.Sum()
                    + " answers, "
                    + lost.Sum()
                    + " errors"
            );
        }

        // The number in the question is the answer to it.
        static void Answers(Play play, TaskCompletionSource<int?> one, bool isEndless)
        {
            int i = int.Parse(play.Kinds.Log[play.Kinds.Asked.IndexOf(one)].Split(':')[0]);
            one.SetResult(isEndless ? 1000000 + i : i);
        }
    }
}
#endif
