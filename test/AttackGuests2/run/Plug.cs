// A compiled plugin with the bindings of wit-bindgen, and calls of it that are paused.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WasmCore;

static class Plug
{
    static Module module;

    static Instance Start(Game game, GuestHost host, Limits limits = null, Store store = null)
    {
        Imports imports = game.AddTo(new Imports(), host);
        if (module.ImportNames.Any(n => n.Contains("wasi")))
            new Wasi().AddTo(imports, module);
        var r = new Instance(module, imports, store ?? new Store(limits ?? new Limits()));
        if (module.ExportNames.Contains("_initialize"))
            r.Call("_initialize");
        return r;
    }

    static string End(Action act)
    {
        return Script.End(act);
    }

    public static int All(string folder, string known)
    {
        var tests = new Tests(known, "plug");
        Script.From(folder);
        module = new Module(File.ReadAllBytes(Path.Combine(folder, "plugin.wasm")));
        Numbers(tests);
        Late(tests);
        Broken(tests);
        Shared(tests);
        Sizes(tests);
        foreach (string of in new[] { "", ", Rust" })
        {
            if (of != "")
                module = new Module(File.ReadAllBytes(Path.Combine(folder, "rust.wasm")));
            foreach (bool any in new[] { false, true })
                Calls(tests, any, of);
        }
        return tests.Done();
    }

    static void Numbers(Tests tests)
    {
        var game = new Game();
        var host = new GuestHost();
        Instance a = Start(game, host),
            b = Start(new Game(), new GuestHost());
        tests.Check(
            "an object let go twice",
            End(() => a.Call("twice")).Contains("no object"),
            End(() => a.Call("twice"))
        );
        int hero = (int)a.Call("make"),
            boss = (int)a.Call("boss"),
            vault = (int)a.Call("vault");
        tests.Same("a boss as a hero", a.Call("heal", boss), 8L);
        tests.Check("a hero as a boss", End(() => a.Call("rage", hero)).Contains("no Boss"));
        tests.Check("a vault as a hero", End(() => a.Call("heal", vault)).Contains("no Hero"));
        tests.Check("a vault as an argument", End(() => a.Call("take", vault)).Contains("no Hero"));
        tests.Check("a number of another plugin", End(() => b.Call("heal", hero)).Contains("no Hero"));
        int reached = 0;
        foreach (int n in Enumerable.Range(-3, 2000).Concat(new[] { int.MinValue, int.MaxValue, 1 << 30, 65536 }))
            if (n != hero && n != boss && End(() => a.Call("heal", n)) == "")
                reached++;
        tests.Same("numbers that somebody made up", reached, 0);
        tests.Check(
            "a vault let go as a hero",
            End(() => a.Call("drop", vault)) != "",
            "the plugin drops an object of another class"
        );
    }

    static void Late(Tests tests)
    {
        // Two calls of one plugin. The first waits for a text, the second stands in the middle of its work when the text comes.
        var game = new Game();
        var host = new GuestHost();
        Instance p = Start(game, host);
        Execution first = p.Begin("ask");
        first.Run(100000);
        Execution second = p.Begin("spin", 100000);
        second.Run(1000);
        game.Asked[0].SetResult("hello");
        string end = End(host.Update);
        tests.Same("an answer comes while another call stands in the middle", end, "");
        while (!second.Run(100000)) { }
        end = End(() =>
        {
            for (int i = 0; i < 100 && !first.Run(100000); i++)
                host.Update();
        });
        tests.Same(
            "the call that waited for it",
            end + (first.IsDone && first.Results != null ? first.Result : -1),
            "5"
        );

        // The same with an error as the answer.
        game = new Game();
        host = new GuestHost();
        p = Start(game, host);
        first = p.Begin("try");
        first.Run(100000);
        second = p.Begin("spin", 100000);
        second.Run(1000);
        game.Asked[0].SetException(new InvalidOperationException("closed"));
        end = End(host.Update);
        while (!second.Run(100000)) { }
        end += End(() =>
        {
            for (int i = 0; i < 100 && !first.Run(100000); i++)
                host.Update();
        });
        tests.Same("a failed answer then", end + (first.IsDone && first.Results != null ? first.Result : -1), "-6");

        // A plugin's method answers at once and later by turns.
        game = new Game();
        int n = 0;
        game.Answer = t =>
        {
            if (++n % 2 == 0)
                return Task.FromResult("now");
            var s = new TaskCompletionSource<string>();
            game.Asked.Add(s);
            return s.Task;
        };
        host = new GuestHost();
        p = Start(game, host);
        for (int i = 0; i < 6; i++)
        {
            Execution x = p.Begin("ask");
            while (!x.Run(100000))
            {
                game.Asked[game.Asked.Count - 1].SetResult("later");
                host.Update();
            }
            tests.Same("answers now and later by turns, " + i, x.Result, i % 2 == 0 ? 5L : 3L);
        }
        // Without Begin.
        game = new Game();
        p = Start(game, new GuestHost());
        end = End(() => p.Call("ask"));
        tests.Check("a question in a plain Call", end.Contains("Begin"), end);
        tests.Same("afterwards", p.Call("heap"), 1L);
    }

    static void Broken(Tests tests)
    {
        // The window fails each time, and the plugin has no way to say so. The page: the call of the plugin ends.
        var game = new Game
        {
            Answer = t => Task.Delay(0).ContinueWith<string>(x => throw new InvalidOperationException("no window")),
        };
        var host = new GuestHost();
        Instance p = Start(game, host);
        uint want = (uint)p.Call("spin", 10);
        string last = "";
        int i = 0;
        for (; i < 20000 && last == ""; i++)
        {
            Execution x = p.Begin("ask");
            string end = "";
            // By time and not by turns: a busy machine needs longer than a million of them to end a task.
            var patience = Stopwatch.StartNew();
            while (end == "" && !x.IsDone && patience.ElapsedMilliseconds < 20000)
                end = End(() =>
                {
                    x.Run(100000);
                    host.Update();
                });
            if (!end.Contains("no window"))
                last = end == "" ? "nothing is said" : end;
        }
        tests.Check("a plugin whose questions fail 20,000 times", last == "", "after " + i + ": " + last);
        tests.Same("the plugin then", End(() => p.Call("heap")) + (last == "" ? (uint)p.Call("spin", 10) : want), want);

        // The game gives up a call that waits, again and again.
        game = new Game();
        host = new GuestHost();
        p = Start(game, host);
        last = "";
        for (i = 0; i < 20000 && last == ""; i++)
        {
            last = End(() =>
            {
                Execution x = p.Begin("work", 1, 3, -1);
                x.Run(100000);
                x.Stop();
            });
            game.Asked.Clear();
        }
        tests.Check("a plugin whose calls are stopped 20,000 times", last == "", "after " + i + ": " + last);
        tests.Same("questions of calls that were stopped", host.IsWaiting, false);

        // Without Begin nothing can wait, so each call ends in the middle, with its stack in use.
        p = Start(new Game(), new GuestHost());
        for (i = 0; i < 20000; i++)
            End(() => p.Call("work", 1, 3, -1));
        tests.Same("a plugin whose plain calls fail 20,000 times", End(() => p.Call("spin", 10)), "");
        tests.Same("what it says then", (uint)p.Call("spin", 10), want);
    }

    static void Shared(Tests tests)
    {
        // A plugin and an engine for scripts in one store: the plugin stands in the middle when the frame gives scripts their answers.
        foreach (string of in Script.Languages)
        {
            var game = new Game();
            var store = new Store(new Limits());
            var host = new GuestHost();
            Instance p = Start(game, host, null, store);
            ScriptHost s = Script.New(game, of, out _, null, store);
            s.Run(
                Script.Of(
                    of,
                    "(async () => game.say(await game.ask('a')))(); 1",
                    "game.say(game.ask('a'))",
                    "game.say(await game.ask('a'))"
                )
            );
            Execution x = p.Begin("spin", 100000);
            x.Run(1000);
            game.Asked[0].SetResult("answer");
            string end = End(s.Update);
            while (!x.Run(1000000)) { }
            end = End(s.Update);
            tests.Same(
                "an answer for a script while a plugin of its store is paused, " + of,
                string.Join("", game.Said),
                "answer"
            );
        }
    }

    static void Sizes(Tests tests)
    {
        var game = new Game();
        Instance p = Start(game, new GuestHost());
        tests.Same("300,000 cells to the game", End(() => p.Call("paint", 300000)), "");
        string end = End(() => p.Call("paint", 3000000));
        tests.Check("3 million cells", end.StartsWith("WasmTrap"), end);
        p = Start(game, new GuestHost());
        tests.Same("a million cells from the game", p.Call("row", 1000000), 1000000L);
        double time(string name)
        {
            Instance q = Start(new Game(), new GuestHost(), new Limits { Fuel = 50000000 });
            var watch = Stopwatch.StartNew();
            End(() => q.Call(name));
            return watch.Elapsed.TotalSeconds;
        }
        double plain = time("for ever"),
            fails = time("fails");
        tests.Note(
            "a method that throws: " + fails.ToString("0.0") + " s, a plain loop " + plain.ToString("0.00") + " s"
        );
        tests.Check(
            "time of a loop whose method throws",
            fails < plain * 5,
            fails.ToString("0.0") + " s for the fuel of a plain loop of " + plain.ToString("0.00") + " s"
        );
        for (int i = 0; i < 100; i++)
            p.Call("frame", 1);
        long before = Allocated.Bytes;
        for (int i = 0; i < 1000; i++)
            p.Call("frame", 1);
        // params long[] and nothing else.
        tests.Check(
            "garbage of a frame",
            (Allocated.Bytes - before) / 1000 <= 32,
            (Allocated.Bytes - before) / 1000 + " bytes"
        );
    }

    // ---- 100 calls in slices of any length, against the same calls one after the other

    static string Reply(string question)
    {
        // Questions of Try. Some of them fail, see Give.
        if (question.Contains("?"))
            return question.EndsWith("2") ? null : "good";
        int h = 17;
        foreach (char c in question)
            h = unchecked(h * 31 + c);
        return new string((char)('a' + (h & 15)), (h >> 4 & 127) + 1) + question;
    }

    static int Ends(int id)
    {
        return id % 9 == 4 ? id % 5 : -1;
    }

    // any: the game calls Update in each frame, whatever stands. Otherwise only when nobody stands in the middle.
    static void Calls(Tests tests, bool any, string of)
    {
        const int count = 100,
            steps = 6;
        var alone = new Game
        {
            Answer = t =>
                Reply(t) is string r
                    ? Task.FromResult(r)
                    : Task.FromException<string>(new InvalidOperationException("closed")),
        };
        var want = new string[count];
        Instance one = Start(alone, new GuestHost());
        for (int i = 0; i < count; i++)
            want[i] = Script.Get(() => (uint)one.Call("work", i, steps, Ends(i))) + "";
        int wrong = 0,
            stopped = 0;
        string shown = "";
        string how = any ? ", Update at any time" : ", Update while nobody stands in the middle";
        int rounds = 30;
        for (int seed = 0; seed < rounds; seed++)
        {
            var random = new Random(seed);
            var game = new Game();
            var host = new GuestHost();
            Instance p = Start(game, host);
            var calls = new Execution[count];
            var got = new string[count];
            var open = new List<int>();
            int next = 0,
                asked = 0;
            for (int turn = 0; turn < 400000 && (next < count || open.Count > 0); turn++)
            {
                if (next < count && open.Count < 12 && random.Next(4) == 0)
                {
                    calls[next] = p.Begin("work", next, steps, Ends(next));
                    open.Add(next++);
                }
                if (open.Count == 0)
                    continue;
                int at = random.Next(open.Count),
                    id = open[at];
                Execution x = calls[id];
                bool ended = false;
                try
                {
                    ended = x.IsDone ? x.Results != null || got[id] != null : x.Run(random.Next(1, 3000));
                    if (ended && got[id] == null)
                        got[id] = (uint)x.Result + "";
                }
                catch (Exception e)
                {
                    got[id] = e.GetType().Name + ": " + e.Message.Split('\n')[0];
                    ended = true;
                }
                if (!ended && random.Next(2000) == 0 && x.IsWaiting)
                {
                    x.Stop();
                    got[id] = null;
                    stopped++;
                    ended = true;
                }
                if (ended)
                    open.RemoveAt(at);
                while (asked < game.Asked.Count && random.Next(3) > 0)
                {
                    string reply = Reply(game.Questions[asked]);
                    if (reply == null)
                        game.Asked[asked].SetException(new InvalidOperationException("closed"));
                    else
                        game.Asked[asked].SetResult(reply);
                    asked++;
                }
                bool middle = calls.Any(c => c != null && !c.IsDone && !c.IsWaiting && c.Steps > 0);
                if (any || !middle)
                    try
                    {
                        host.Update();
                    }
                    catch (Exception e)
                    {
                        wrong++;
                        shown = shown == "" ? "Update: " + e.GetType().Name + ": " + e.Message : shown;
                    }
            }
            if (next < count || open.Count > 0)
            {
                wrong++;
                shown = shown == "" ? "round " + seed + " never ends, " + open.Count + " calls are open" : shown;
            }
            for (int i = 0; i < count; i++)
                if (got[i] != null && got[i] != want[i])
                {
                    wrong++;
                    shown =
                        shown == ""
                            ? "round " + seed + ", call " + i + ": " + got[i] + " in place of " + want[i]
                            : shown;
                }
        }
        tests.Check("100 calls in slices" + how + of, wrong == 0, wrong + " differ: " + shown);
        tests.Note("calls that were stopped: " + stopped);
    }
}
