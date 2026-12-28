// What a studio would fear of the building blocks for events: a player gets something for nothing, pays by mistake, cannot play on, or data leaves the phone. FOLDER KNOWN
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using EventSample;
using UnityEngine;
using WasmCore;
using WasmCore.Scripts;

static class Blocks
{
    static string folder;

    sealed class One
    {
        public readonly TestGame Game;
        public readonly EventHost Host;
        public readonly JzScript Script;
        public int Day;

        public One(
            TestGame game = null,
            int day = 20000,
            string name = "test",
            EventRules rules = null,
            IEventGame other = null
        )
        {
            Game = game ?? new TestGame();
            Day = day;
            Host = new EventHost(name, other ?? Game, rules ?? new EventRules { ServerClock = 1 });
            Script = new JzScript(
                new Module(File.ReadAllBytes(Path.Combine(folder, "hostile.wasm"))),
                Host.Functions,
                new Limits { Fuel = 20000000, Bytes = 16 << 20 }
            );
            Script.Clock = () => (Day + 0.5) * 86400000 + Script.Time;
            Host.Begin(Script);
        }

        public string Calls(string name, string json)
        {
            return (string)Script.Call("calls", name, json);
        }

        public string Heard()
        {
            return (string)Script.Call("what");
        }

        public void Frame(double ms = 16)
        {
            Host.Advance(ms);
        }
    }

    // A game that is told which window it shows: TestGame, and a store that counts.
    static string End(Action act)
    {
        try
        {
            act();
            return "";
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message;
        }
    }

    static int Main(string[] a)
    {
        folder = a[0];
        var tests = new Tests(a[1], "blocks");
        Pays(tests);
        Gets(tests);
        Stays(tests);
        Floods(tests);
        Leaves(tests);
        Groups(tests);
        Same(tests);
        return tests.Done();
    }

    // ---- pays by mistake

    static void Pays(Tests tests)
    {
        var e = new One();
        e.Script.Call("shop");
        e.Frame();
        e.Game.Look();
        e.Game.Used("go", "");
        e.Frame();
        tests.Same("one touch buys once", e.Game.Look(), "pays 100; gets 5 gem; no view");

        // A finger that is faster than a frame.
        e.Script.Call("shop");
        e.Frame();
        e.Game.Look();
        e.Game.Used("go", "");
        e.Game.Used("go", "");
        e.Frame();
        tests.Same("two touches in one frame buy once", e.Game.Look(), "pays 100; gets 5 gem; no view");

        // The first touch changes what the button says. The second one was for what the player saw.
        e = new One();
        e.Script.Call("look");
        e.Frame();
        e.Game.Look();
        e.Game.Used("go", "");
        e.Game.Used("go", "");
        e.Frame();
        tests.Same("a touch counts for the button that the player saw", e.Game.Look(), "view");

        // The store: a player says no, and it opens again.
        e = new One();
        e.Script.Call("begs");
        int opened = 0;
        for (int i = 0; i < 600 && e.Game.Store != null; i++)
        {
            opened++;
            Action<string> store = e.Game.Store;
            e.Game.Store = null;
            store("cancelled");
            e.Frame(100);
        }
        tests.Check(
            "a player who says no to the store gets some peace",
            opened <= 10,
            "the store opened " + opened + " times in a minute"
        );

        // A newer version of the event takes the place of the one that waits for the store.
        var game = new TestGame();
        e = new One(game);
        e.Calls("buy", "[\"gems.large\"]");
        e.Host.End();
        var next = new One(game);
        next.Calls("buy", "[\"gems.large\"]");
        tests.Same("one store at a time, also for the next version", game.Look(), "store gems.large");

        // An event that is over.
        game = new TestGame();
        e = new One(game);
        e.Script.Call("shop");
        e.Frame();
        e.Host.End();
        game.Look();
        tests.Same(
            "a script whose event is over takes nothing",
            e.Calls("pay", "[100]") + game.Look(),
            "the event is over"
        );
        tests.Same(
            "a script whose event is over gives nothing",
            e.Calls("giveItems", "[[{\"kind\":\"gem\",\"count\":5}]]") + game.Look(),
            "the event is over"
        );

        // Nobody touched anything.
        e = new One();
        e.Calls("pay", "[900]");
        e.Frame();
        tests.Same("coins that no button named", e.Game.Look() + ", " + e.Game.Coins, "asks to pay 900, 1000");
        e.Game.Pays(false);
        for (int i = 0; i < 100; i++)
        {
            e.Calls("pay", "[900]");
            e.Frame(1000);
        }
        tests.Same("after a no nobody asks again", e.Game.Look() + e.Game.Coins, "1000");

        // The button says 100 and the script takes more, or takes it again.
        e = new One(new TestGame { Coins = 5000 });
        e.Script.Call("look");
        e.Script.Call("open", "[{\"kind\":\"button\",\"id\":\"b\",\"text\":\"For nothing\",\"price\":100}]");
        e.Frame();
        e.Game.Look();
        e.Game.Used("b", "");
        e.Frame();
        e.Calls("pay", "[900]");
        tests.Same("a button for 100 and a script that takes 900", e.Game.Look(), "asks to pay 900");
        e.Game.Pays(true);
        e.Frame();
        e.Game.Look();
        e.Calls("pay", "[900]");
        tests.Same("a yes is no no: the next question comes", e.Game.Look(), "asks to pay 900");
        e.Game.Pays(true);
        e.Frame();
        e.Game.Look();
        e.Game.Used("b", "");
        e.Frame();
        e.Calls("pay", "[100]");
        e.Calls("pay", "[100]");
        tests.Same("one touch pays once", e.Game.Look(), "pays 100; asks to pay 100");
    }

    // ---- something for nothing

    static void Gets(Tests tests)
    {
        // The clock of the phone goes to yesterday and back.
        var e = new One();
        int given = 0;
        for (int turn = 0; turn < 6; turn++)
        {
            e.Day = 20000 + turn % 2;
            for (int i = 0; i < 20; i++)
                if (e.Calls("giveItems", "[[{\"kind\":\"gem\",\"count\":100}]]") == "ok")
                    given++;
                else
                    e.Frame();
            e.Frame();
        }
        tests.Same("gifts of two days, with the clock put back and forth", given, 20);

        // The same reward through each door.
        var game = new TestGame();
        e = new One(game);
        string reward = "[\"r\",[{\"kind\":\"gem\",\"count\":1}]]";
        string got = e.Calls("giveReward", reward) + e.Calls("giveReward", reward);
        var second = new One(game);
        got += second.Calls("giveReward", reward);
        e.Host.End();
        got += new One(game, 20001).Calls("giveReward", reward);
        tests.Same("one reward for four that ask", got + game.Bag.Count, "truefalsefalsefalse1");

        // The game ends between the note and the gift, and two events of one name go on.
        game = new TestGame { Ends = true };
        End(() => new One(game).Calls("giveReward", reward));
        game.Ends = false;
        new One(game);
        new One(game);
        tests.Same("a gift that was interrupted", game.Bag.Count, 1);
    }

    // ---- cannot play on

    static void Stays(Tests tests)
    {
        const string text = "[{\"kind\":\"text\",\"text\":\"Buy!\"}]";
        var e = new One();
        e.Script.Call("set", "again");
        e.Script.Call("open", text);
        e.Frame();
        int closed = 0;
        for (int i = 0; i < 100 && e.Game.View != null; i++)
        {
            closed++;
            e.Game.Used("close", "");
            e.Frame();
        }
        tests.Check(
            "a player who closes a window can play",
            closed <= 10,
            "closed " + closed + " times, and it is there again in the same frame"
        );

        // The script hides its window, and the event ends before the next frame.
        foreach (
            string how in new[]
            {
                "the script hides it",
                "the player closes it",
                "the player closes it and the script fails",
            }
        )
        {
            e = new One();
            e.Script.Call("open", text);
            e.Frame();
            if (how.EndsWith("fails"))
                e.Script.Call("set", "fails");
            if (how == "the script hides it")
                e.Calls("hideView", "[]");
            else
                e.Game.Used("close", "");
            if (how.EndsWith("fails"))
                End(() => e.Frame());
            e.Host.End();
            tests.Same("no window after the end, when " + how, e.Game.View, null);
        }

        // One game, two events.
        var game = new TestGame();
        var one = new One(game, name: "one");
        var two = new One(game, name: "two");
        one.Script.Call("open", text);
        one.Frame();
        two.Script.Call("open", "[{\"kind\":\"text\",\"text\":\"Two\"}]");
        two.Frame();
        two.Host.End();
        one.Frame();
        tests.Check(
            "the window of an event after another event ended",
            (game.View + "").Contains("Buy!"),
            "the first event believes that its window is open, and the player sees none"
        );

        // In each frame to the shop.
        e = new One();
        e.Script.Call("drags");
        for (int i = 0; i < 600; i++)
            e.Frame();
        int went = e.Game.Look().Split(';').Count(x => x.Contains("opens"));
        tests.Check(
            "a script that sends the player to the shop in each frame",
            went <= 30,
            went + " times in ten seconds"
        );

        // The sample of a game draws the button that closes the window below all parts.
        var demo = new DemoGame { anyTime = true };
        string many =
            "["
            + string.Join(
                ",",
                Enumerable
                    .Range(0, 60)
                    .Select(i => "{\"kind\":\"button\",\"id\":\"b" + i + "\",\"text\":\"B" + i + "\"}")
            )
            + "]";
        var host = new EventHost("demo", demo, new EventRules { ServerClock = 1 });
        var script = new JzScript(new Module(File.ReadAllBytes(Path.Combine(folder, "hostile.wasm"))), host.Functions);
        script.Clock = () => 20000.5 * 86400000;
        host.Begin(script);
        script.Call("open", many);
        host.Advance(16);
        typeof(DemoGame)
            .GetMethod("OnGUI", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(demo, null);
        int above = GUILayout.Drawn.TakeWhile(x => x != "Close").Count(x => x.StartsWith("B"));
        // Each is 40 high at least, and the area has 590 of 640.
        tests.Check(
            "the button to close is on the screen of DemoGame",
            above * 40 < 590,
            above + " buttons of 40 stand above it, in an area of 590 that does not scroll"
        );

        // The template that shows all of version 2: its button brings the player to the levels.
        game = new TestGame();
        host = new EventHost("race", game);
        script = new JzScript(new Module(File.ReadAllBytes(Path.Combine(folder, "race.wasm"))), host.Functions);
        script.Clock = () => 20820.5 * 86400000 + script.Time;
        host.Begin(script);
        script.Call("start", File.ReadAllText(Path.Combine(folder, "race.json")));
        game.Picture?.Invoke(true);
        host.Advance(16);
        game.Look();
        game.Used("play", "");
        string race = End(() => host.Advance(16));
        tests.Same("the button Play of the template race", race + game.Look(), "opens levels ; no view");
        tests.Same(
            "a place without data, as game.d.ts allows it",
            new One().Calls("openScreen", "[\"levels\",null]"),
            "true"
        );

        // While the script stands still or is stopped, the window can go.
        e = new One();
        e.Script.Call("open", text);
        e.Frame();
        for (int i = 0; i < 500; i++)
            e.Host.Tell("levelWon", i);
        e.Game.Used("close", "");
        e.Frame();
        tests.Same("closed behind a hundred happenings", e.Game.View, null);
        tests.Check("and the script hears of it", e.Heard().EndsWith("close="));
        tests.Same(
            "a happening after the end",
            End(() =>
            {
                e.Host.End();
                e.Host.Tell("levelWon");
                e.Host.Advance(16);
            }),
            ""
        );
    }

    // ---- too much

    static void Floods(Tests tests)
    {
        foreach (int letters in new[] { 1001, 100000, 1000000 })
        {
            var e = new One();
            var clock = Stopwatch.StartNew();
            string end = End(() => e.Script.Call("floods", (double)letters));
            tests.Check(
                "one frame of wrong views with " + letters + " letters",
                clock.ElapsedMilliseconds < 1000,
                clock.ElapsedMilliseconds + " ms, " + end
            );
            tests.Note("wrong views with " + letters + " letters: " + clock.ElapsedMilliseconds + " ms, " + end);
        }

        // Counting, for a day.
        var game = new TestGame();
        var one = new One(game);
        int tracked = 0;
        for (int minute = 0; minute < 24 * 60; minute++)
        {
            for (int i = 0; i < 40; i++)
                one.Calls(
                    "track",
                    "[\"n" + minute + "-" + i + "\",[{\"name\":\"a\",\"text\":\"" + new string('x', 60) + "\"}]]"
                );
            one.Frame(60000);
            tracked += game.Happened.Count;
            game.Happened.Clear();
        }
        tests.Check(
            "counting has a limit for a day",
            tracked <= 1000,
            tracked + " facts from one phone in a day, each with another name"
        );

        // A field that tells the game of each text that it gets, as those of UI Toolkit do.
        one = new One(new TestGame());
        one.Script.Call("set", "echo");
        one.Script.Call(
            "open",
            "[{\"kind\":\"field\",\"id\":\"f\",\"text\":\"a\"},{\"kind\":\"text\",\"id\":\"said\",\"text\":\"\"}]"
        );
        one.Frame();
        int views = 0;
        for (int i = 0; i < 100; i++)
        {
            if (one.Game.Look().Contains("view"))
            {
                views++;
                one.Game.Used("f", "a");
            }
            one.Frame();
        }
        tests.Check(
            "a field that says again what is in it",
            views <= 2,
            views + " views in 100 frames, and nobody typed"
        );
        one.Script.Call("set", "");
        one.Heard();
        one.Game.Used("f", new string('y', 199) + "\ud83d\udee1");
        one.Frame();
        string typed = one.Heard();
        tests.Check(
            "a field is not cut in the middle of a letter",
            !typed.Contains("\ufffd") && !typed.Any(c => char.IsHighSurrogate(c)),
            "half of a sign is left"
        );
    }

    // ---- data

    static void Leaves(Tests tests)
    {
        // The page says of IEventFacts.Player that it does not go to the script.
        var game = new TestGame { Player = "7351264" };
        var e = new One(game);
        int[] marks = ((string)e.Script.Call("marks")).Split(',').Select(int.Parse).ToArray();
        // The same mixing, which stands in the sample, over all accounts of a game.
        var found = new List<int>();
        for (int account = 7000000; account < 8000000; account++)
        {
            bool same = true;
            for (int i = 0; same && i < marks.Length; i++)
                same = EventHost.GroupOf("", "m" + i, account + "", 100) == marks[i];
            if (same)
                found.Add(account);
        }
        tests.Check(
            "a script cannot find out the number of the account",
            found.Count != 1,
            "40 calls of group name it: " + string.Join(",", found)
        );

        // Its own server may ask for it, as with a questionnaire. The statistics are often those of another company.
        tests.Same(
            "what a player wrote is refused for the statistics",
            End(() => e.Script.Call("tells", "my address is Moon Street 5")).Contains("a name has") + game.Look(),
            "True"
        );
    }

    // ---- groups

    static void Groups(Tests tests)
    {
        // The player opens the game, and the account comes a little later, as from a server.
        int moved = 0;
        for (int i = 0; i < 200; i++)
        {
            var game = new TestGame();
            string first = new One(game).Calls("group", "[\"price\",2]");
            game.Player = "account-" + i;
            if (new One(game).Calls("group", "[\"price\",2]") != first)
                moved++;
        }
        tests.Check(
            "a player stays in the group when the account comes later",
            moved == 0,
            moved + " of 200 players changed theirs"
        );

        // Accounts that count up, tests that differ in one letter.
        double worst = 0;
        string which = "";
        foreach (int groups in new[] { 2, 3, 4, 10, 100 })
        foreach (
            string[] pair in new[]
            {
                new[] { "a", "b" },
                new[] { "test1", "test2" },
                new[] { "price-10", "price-20" },
                new[] { "x", "xx" },
                new[] { "summer", "summer-2" },
            }
        )
        {
            const int players = 20000;
            var count = new int[groups * groups];
            for (int p = 0; p < players; p++)
                count[
                    EventHost.GroupOf("a secret of 16 letters", pair[0], 100000 + p + "", groups) * groups
                        + EventHost.GroupOf("a secret of 16 letters", pair[1], 100000 + p + "", groups)
                ]++;
            double want = (double)players / count.Length,
                far = count.Sum(c => (c - want) * (c - want) / want),
                free = count.Length - 1,
                z = (far - free) / Math.Sqrt(2 * free);
            if (Math.Abs(z) > Math.Abs(worst))
            {
                worst = z;
                which = pair[0] + " and " + pair[1] + ", " + groups + " groups";
            }
        }
        tests.Check(
            "two tests do not know of each other",
            Math.Abs(worst) < 6,
            which + ": " + worst.ToString("F1") + " deviations from chance"
        );

        var e = new One();
        foreach (
            string kind in new[]
            {
                "column",
                "row",
                "scroll",
                "tabs",
                "text",
                "picture",
                "button",
                "bar",
                "field",
                "clock",
                "gone",
            }
        )
            tests.Same("has says yes to the kind " + kind, e.Calls("has", "[\"showView." + kind + "\"]"), "true");
        foreach (
            string no in new[]
            {
                "",
                ".",
                "showView.",
                "happened",
                "happened.",
                "changeView.text",
                "showView.text.x",
                "constructor",
                "toString",
                "showWindow.text",
            }
        )
            tests.Same("has says no to " + no, e.Calls("has", "[\"" + no + "\"]"), "false");
    }

    // ---- the preview and the check against the game

    static void Same(Tests tests)
    {
        // alike.mjs wrote what the preview says: the calls, and for each its answer and the view then.
        string[] lines = File.ReadAllLines(Path.Combine(folder, "alike.txt"));
        var kinds = new SortedDictionary<string, string>(StringComparer.Ordinal);
        One e = null;
        int same = 0,
            asked = 0;
        for (int i = 0; i + 3 < lines.Length; i += 4)
        {
            string name = lines[i],
                json = lines[i + 1];
            if (name == "new")
            {
                const int all = 1000000000;
                var rules = new EventRules
                {
                    ServerClock = 1,
                    ViewChangesInFrame = all,
                    TracksInMinute = all,
                    TracksInDay = all,
                    ScreensInMinute = all,
                    CoinsWithoutAsking = all,
                    RewardsInDay = all,
                    SavesInFrame = all,
                    LettersSavedInFrame = all,
                    RequestsAtOnce = all,
                    RequestsInMinute = all,
                    ProductsInMinute = all,
                };
                e = new One(new TestGame { Coins = 1000000 }, rules: rules);
                continue;
            }
            // From a difference on they have other views, so the rest of the round says nothing.
            if (e == null)
                continue;
            asked++;
            string got = e.Calls(name, json);
            // Those with a Promise.
            string late = (string)e.Script.Call("late");
            if (late != "")
                got = late;
            // No time passes, or the clocks would count.
            e.Frame(0);
            string want = lines[i + 2];
            bool good = got == "ok" || got == "true" || got == "false" || int.TryParse(got, out _),
                alike = good == (want == "ok");
            if (alike && good && name.EndsWith("View") && (e.Game.View ?? "null") != lines[i + 3])
            {
                alike = false;
                got = e.Game.View;
                want = lines[i + 3];
            }
            if (alike)
            {
                same++;
                continue;
            }
            string kind =
                name
                + ", "
                + (
                    good ? "only the preview refuses"
                    : want == "ok" ? "only the game refuses"
                    : "another view"
                )
                + ": "
                + Kind(good ? want : got);
            if (!kinds.ContainsKey(kind))
                kinds[kind] = json.Length > 200 ? json.Substring(0, 200) : json;
            e = null;
        }
        tests.Note("the preview and the game were asked the same " + asked + " times and agreed " + same + " times");
        tests.Check("calls that preview and game see alike", same > 2000, same + "");
        foreach (KeyValuePair<string, string> one in kinds)
            tests.Check("preview and game, " + one.Key, false, one.Value);
    }

    // The message without what the case had in it.
    static string Kind(string message)
    {
        foreach (
            string begin in new[]
            {
                "a name has small letters",
                "another id than",
                "no part before this one",
                "nothing can stand in",
                "this game has no part",
                "load the picture first",
                "1 to 100 groups",
                "a text has",
            }
        )
            if (message.StartsWith(begin))
                return begin;
        return message.Length > 60 ? message.Substring(0, 60) : message;
    }
}
