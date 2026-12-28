// Scripts that wait and hold objects, in an engine that is stopped and goes back, again and again: thousands of steps at random, with the rules of proof/Scripts.tla as the judge. What a script does for the game is a line that it prints: the game keeps it when the engine goes back.
#if !WASM_BROWSER || !UNITY_WEBGL
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WasmCore;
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
                    + "async function quest(i) { var x = await kinds.ask('' + i, []); console.log('got ' + i + ' ' + x); while (x > 1e6); }"
                    + "function hold(slot, name) { held[slot] = name == null ? null : kinds.make(name) }"
                    + "function name(slot) { return held[slot] && held[slot].name }"
                    + "function spin() { hold(0, 'lost'); quest(-1); for (;;); }",
                "held = {}"
                    + " function quest(i) local x = kinds.ask(i .. '', {}) print('got ' .. i .. ' ' .. x) while x > 1000000 do end end"
                    + " function hold(slot, name) held[slot] = name and kinds.make(name) end"
                    + " function name(slot) return held[slot] and held[slot].name end"
                    + " function spin() hold(0, 'lost') coroutine.resume(coroutine.create(quest), -1) while true do end end",
                "held = [None, None, None]\n"
                    + "async def quest(i):\n  x = await kinds.ask(str(i), [])\n  print('got', i, x)\n  while x > 1000000: pass\n"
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
            Walk(l, 1, 1500);
        }

        // The case of the second review, and what stands beside it.
        static void Simple(Language l)
        {
            var play = new Play(l, 20000000);
            ScriptHost s = play.Scripts;
            List<TaskCompletionSource<int?>> asked = play.Kinds.Asked;
            s.Run(Library(l));
            for (int i = 0; i < 4; i++)
                s.Call("quest", i);
            s.Remember();
            asked[0].SetResult(0);
            s.Update();
            Same(string.Join("|", play.Printed), "got 0 0", l.Name + ", an answer after Remember");
            // Question 4 came after Remember, so nobody knows it when the engine went back.
            s.Call("quest", 4);
            for (int round = 0; round < 2; round++)
            {
                Is(Fails(() => s.Call("spin")) is ScriptError, l.Name + ", stopped");
                s.Update();
                Same(play.Printed.Count, 1, l.Name + ", an answer that a script had comes again after a stop");
            }
            asked[4].SetResult(4);
            // Ended before the engine went back, and given after it: 2 is given for the first time.
            asked[2].SetResult(2);
            s.Update();
            Same(string.Join("|", play.Printed), "got 0 0|got 2 2", l.Name + ", an answer for who waited since before");
            // The script had this answer, and was stopped behind it.
            asked[1].SetResult(Endless + 1);
            Is(Fails(s.Update) is ScriptError, l.Name + ", stopped behind an answer");
            for (int i = 0; i < 3; i++)
                s.Update();
            Same(
                string.Join("|", play.Printed),
                "got 0 0|got 2 2|got 1 1000001",
                l.Name + ", an answer behind which the script was stopped"
            );
            Is(s.IsWaiting, l.Name + ", one still waits");
            asked[3].SetResult(3);
            s.Update();
            Same(play.Printed.Last(), "got 3 3", l.Name + ", the last one gets its answer after three stops");
            Is(!s.IsWaiting, l.Name + ", nobody waits");
            if (l.Name != "Lua")
                return;
            // One script resumes another one that waits. That is no answer, and after a stop it gets the one that it never had.
            s.Run("one = coroutine.create(quest) coroutine.resume(one, 5)");
            s.Remember();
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
            var over = new HashSet<int>();
            var ended = new Dictionary<int, int>();
            Has now = new Has(),
                kept = null,
                disk = null;
            byte[] state = null;
            bool isStopped = false;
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
                now.Waits.RemoveAll(over.Contains);
                isStopped = false;
            }
            void Remember()
            {
                play.Scripts.Remember();
                kept = now.Copy();
            }

            Remember();
            for (int step = 0; step < steps; step++)
            {
                int what = random.Next(100),
                    slot = random.Next(1, 3);
                did = "seed " + seed + ", step " + step + ", kind " + what;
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
                    var gets = new List<string>();
                    bool stops = false;
                    if (!isStopped)
                        foreach (int i in now.Waits.ToArray())
                        {
                            if (!ended.TryGetValue(i, out int x) || stops)
                                continue;
                            gets.Add("got " + i + " " + x);
                            now.Waits.Remove(i);
                            over.Add(i);
                            stops = x > Endless;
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
                                holds = c.Wait();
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
                        state = play.Engine.Save();
                        disk = now.Copy();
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
            Is(over.Count > 50, l.Name + ", at random, " + over.Count + " answers only");
        }
    }
}
#endif
