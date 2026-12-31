// Scripts that wait and hold objects, in an engine that is stopped and goes back, again and again: thousands of steps at random, with the rules of proof/Scripts.tla as the judge. What a script does for the game is a line that it prints: the game keeps it when the engine goes back.
#if !WASM_BROWSER || !UNITY_WEBGL
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PocketWasm;
using static Tests.Checks;

namespace Tests
{
    static class Again
    {
        // Above this an answer sends its script into a loop without end.
        const int Endless = 1000000;

        static string Library(Language l)
        {
            return l.Of(
                "var held = [null, null, null];"
                    + "async function quest(i) { try { var x = await kinds.ask('' + i, []) } catch (e) { console.log('lost ' + i); while (i % 10 == 9); return } console.log('got ' + i + ' ' + x); while (x > 1e6); }"
                    + "async function plain(i) { await kinds.ask('' + i, []); console.log('plain ' + i) }"
                    + "function hold(slot, name) { held[slot] = name == null ? null : kinds.make(name) }"
                    + "function name(slot) { return held[slot] && held[slot].name }"
                    + "function spin() { hold(0, 'lost'); quest(-1); for (;;); }",
                "held = {}"
                    + " function quest(i) local ok, x = pcall(kinds.ask, i .. '', {}) if not ok then print('lost ' .. i) while i % 10 == 9 do end return end print('got ' .. i .. ' ' .. x) while x > 1000000 do end end"
                    + " function plain(i) kinds.ask(i .. '', {}) print('plain ' .. i) end"
                    + " function hold(slot, name) held[slot] = name and kinds.make(name) end"
                    + " function name(slot) return held[slot] and held[slot].name end"
                    + " function spin() hold(0, 'lost') coroutine.resume(coroutine.create(quest), -1) while true do end end",
                "held = [None, None, None]\n"
                    + "async def quest(i):\n  try: x = await kinds.ask(str(i), [])\n  except GameError:\n    print('lost', i)\n    while i % 10 == 9: pass\n    return\n  print('got', i, x)\n  while x > 1000000: pass\n"
                    + "async def plain(i):\n  await kinds.ask(str(i), [])\n  print('plain', i)\n"
                    + "def hold(slot, name): held[slot] = name and kinds.make(name)\n"
                    + "def name(slot): return held[slot] and held[slot].name\n"
                    + "def spin():\n  hold(0, 'lost')\n  create_task(quest(-1))\n  while True: pass"
            );
        }

        // What the engine and C# must have together.
        sealed class Has
        {
            public List<int> Waits = new List<int>();
            public string[] Held = new string[3];

            public Has Copy()
            {
                return new Has { Waits = Waits.ToList(), Held = (string[])Held.Clone() };
            }
        }

        const string Gone = "let go";

        public static void All(Language l)
        {
            Simple(l);
            Walk(l, 1, 2500);
        }

        // The case of the second review, and what stands beside it.
        static void Simple(Language l)
        {
            var play = new Play(l, 20000000);
            ScriptHost s = play.Scripts;
            List<TaskCompletionSource<int?>> asked = play.Kinds.Asked;
            string said()
            {
                string r = string.Join("|", play.Printed);
                play.Printed.Clear();
                return r;
            }
            s.Run(Library(l));
            for (int i = 0; i < 4; i++)
                s.Call(i == 3 ? "plain" : "quest", i);
            s.Checkpoint();
            asked[0].SetResult(0);
            s.Update();
            Same(said(), "got 0 0", l.Name + ", an answer after Checkpoint");
            // Question 4 came after Checkpoint, so nobody knows it when the engine went back.
            s.Call("quest", 4);
            asked[1].SetResult(1);
            Is(Fails(() => s.Call("spin")) is ScriptError, l.Name + ", stopped");
            asked[4].SetResult(4);
            s.Update();
            Same(said(), "lost 0", l.Name + ", an error for who had the answer, and the others wait one Update");
            s.Update();
            Same(said(), "got 1 1", l.Name + ", an answer for who waited since before");
            // The engine was remembered behind the error, and before the answer to 1.
            Is(Fails(() => s.Call("spin")) is ScriptError, l.Name + ", stopped again");
            for (int i = 0; i < 3; i++)
                s.Update();
            Same(said(), "lost 1", l.Name + ", an error comes once");
            // The script had this answer, and was stopped behind it.
            asked[2].SetResult(Endless + 2);
            Is(Fails(s.Update) is ScriptError, l.Name + ", stopped behind an answer");
            for (int i = 0; i < 3; i++)
                s.Update();
            Same(said(), "got 2 1000002|lost 2", l.Name + ", an answer behind which the script was stopped");
            Is(s.IsWaiting, l.Name + ", one still waits");
            asked[3].SetResult(3);
            s.Update();
            Same(said(), "plain 3", l.Name + ", the last one gets its answer after three stops");
            Is(!s.IsWaiting, l.Name + ", nobody waits");
            // One that does not catch the error: the game hears of it.
            Is(play.Failed.Count == 0, l.Name + ", nothing to tell the game");
            Is(Fails(() => s.Call("spin")) is ScriptError, l.Name + ", stopped for the last time");
            s.Update();
            Is(
                said() == "" && play.Failed.Count == 1 && play.Failed[0].Message.Contains("does not come again"),
                l.Name + ", the game hears of a script that was left behind"
            );
            Is(!s.IsWaiting, l.Name + ", nobody was left behind");
            if (l.Name != "Lua")
                return;
            // One script resumes another one that waits. That is no answer, and after a stop it gets the one that it never had.
            s.Run("one = coroutine.create(quest) coroutine.resume(one, 5)");
            s.Checkpoint();
            s.Run("coroutine.resume(one)");
            Is(!s.IsWaiting, "Lua, a question that was given up");
            Is(Fails(() => s.Call("spin")) is ScriptError, "Lua, stopped after that");
            asked.Last(x => !x.Task.IsCompleted && x != asked.Last()).TrySetResult(5);
            s.Update();
            Same(play.Printed.Last(), "got 5 5", "Lua, a question that was given up before the engine went back");
        }

        static void Walk(Language l, int seed, int steps)
        {
            var random = new Random(seed);
            var play = new Play(l, 20000000);
            play.Scripts.Run(Library(l));
            // Which question each number of the game is: scripts that are gone asked too.
            var tasks = new List<TaskCompletionSource<int?>>();
            var given = new List<int>();
            var ended = new Dictionary<int, int>();
            Has now = new Has(),
                kept = null,
                disk = null;
            byte[] state = null;
            bool isStopped = false,
                isOutdated = false;
            int errors = 0;
            Pending holds = null;
            Execution partner = null;
            int names = 0;
            string did = "";

            void Stops(Action f)
            {
                Is(Fails(f) is ScriptError, l.Name + ", at random, no error: " + did);
                isStopped = true;
                Back();
            }
            void Back()
            {
                if (!isStopped || partner != null)
                    return;
                now = kept.Copy();
                // First those that had their answer, for an error. Who had that too waits for ever.
                now.Waits = kept.Waits.Where(i => given[i] == 1).Concat(kept.Waits.Where(i => given[i] == 0)).ToList();
                isStopped = isOutdated = false;
            }
            void Remember()
            {
                play.Scripts.Checkpoint();
                kept = now.Copy();
                isOutdated = false;
            }
            // Each script and each Update remember first what the errors did.
            void Settle()
            {
                if (isOutdated && !isStopped && partner == null)
                {
                    kept = now.Copy();
                    isOutdated = false;
                }
            }

            Remember();
            for (int step = 0; step < steps; step++)
            {
                int what = random.Next(100),
                    slot = random.Next(1, 3);
                did = "seed " + seed + ", step " + step + ", kind " + what;
                if (what < 40)
                    Settle();
                // The next script or the next Update takes the engine back.
                if (isStopped && partner == null && (what < 65 || what >= 85))
                {
                    // The object can be from before a start of the app.
                    Fails(() => play.Scripts.Call("name", slot));
                    Back();
                }
                if (isStopped && (what < 45 || what >= 85 && what < 93))
                {
                    Is(
                        Fails(() => play.Scripts.Call("name", slot)) != null,
                        l.Name + ", at random, a script in a stopped engine: " + did
                    );
                    continue;
                }
                if (what < 20)
                {
                    play.Scripts.Call("quest", tasks.Count);
                    now.Waits.Add(tasks.Count);
                    tasks.Add(play.Kinds.Asked.Last());
                    given.Add(0);
                }
                else if (what < 30)
                {
                    string name = random.Next(3) == 0 ? null : "n" + names++;
                    play.Scripts.Call("hold", slot, name);
                    now.Held[slot] = name;
                    if (random.Next(2) == 0)
                        play.Engine.Call("guest_collect");
                }
                else if (what < 40)
                    Stops(() => play.Scripts.Call("spin"));
                else if (what < 45)
                {
                    if (partner == null)
                        Remember();
                }
                else if (what < 65)
                {
                    int i = random.Next(-3, 0) + tasks.Count;
                    if (i >= 0 && !ended.ContainsKey(i))
                        tasks[i].SetResult(ended[i] = random.Next(5) == 0 ? Endless + i : i);
                }
                else if (what < 85)
                {
                    Back();
                    Settle();
                    var gets = new List<string>();
                    bool stops = false,
                        isError = false;
                    if (!isStopped)
                        foreach (int i in now.Waits.ToArray())
                        {
                            if (!ended.TryGetValue(i, out int x))
                                continue;
                            if (stops || isError && given[i] == 0)
                                break;
                            now.Waits.Remove(i);
                            isError = given[i]++ > 0;
                            isOutdated |= isError;
                            errors += isError ? 1 : 0;
                            gets.Add(isError ? "lost " + i : "got " + i + " " + x);
                            stops = isError ? i % 10 == 9 : x > Endless;
                        }
                    play.Printed.Clear();
                    if (stops)
                        Stops(play.Scripts.Update);
                    else
                        play.Scripts.Update();
                    Same(
                        string.Join("|", play.Printed),
                        string.Join("|", gets),
                        l.Name + ", at random, answers: " + did
                    );
                }
                else if (what < 90)
                {
                    if (partner == null)
                    {
                        var one = new Instance(Compiled.Partner, new Imports().Add("partner", "ask", ":", c =>
                            {
                                holds = c.Later();
                                return 0;
                            }), play.Engine.Store);
                        partner = one.Begin("wait");
                        partner.Run(1000);
                    }
                }
                else if (what < 93)
                {
                    if (partner == null)
                    {
#if !WASM_NO_SNAPSHOTS
                        state = play.Engine.Save();
                        disk = now.Copy();
#endif
                    }
                }
                else if (what < 98)
                {
                    if (partner != null)
                    {
                        holds.Done();
                        Is(partner.Run(1000), l.Name + ", at random, the partner: " + did);
                        partner = null;
                    }
                }
                else if (state != null)
                {
                    // The app starts anew.
                    play = new Play(l, 20000000, state);
                    now = disk.Copy();
                    now.Waits.Clear();
                    for (int i = 0; i < 3; i++)
                        now.Held[i] = now.Held[i] == null ? null : Gone;
                    partner = null;
                    isStopped = false;
                    Remember();
                }
                if (isStopped)
                    continue;
                Settle();
                Same(play.Scripts.IsWaiting, now.Waits.Count > 0, l.Name + ", at random, whether one waits: " + did);
                for (int i = 1; i < 3; i++)
                {
                    object name = null;
                    Exception e = Fails(() => name = play.Scripts.Call("name", i));
                    Same(
                        e == null ? name
                            : e.Message.Contains(Gone) ? Gone
                            : e.Message,
                        now.Held[i],
                        l.Name + ", at random, an object: " + did
                    );
                }
            }
            Is(
                given.Count(x => x > 0) > 50 && errors > 20,
                l.Name + ", at random, " + given.Count(x => x > 0) + " answers and " + errors + " errors only"
            );
        }
    }
}
#endif
