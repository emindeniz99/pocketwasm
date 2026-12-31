// The limits of EventHost, each with something that wants more, and the templates as whole events. run.sh starts it: the folder with the modules.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using EventSample;
using PocketWasm;
using PocketWasm.Scripts;

static class Tests
{
    static int right,
        wrong;
    static string folder;

    static void Same(string what, object got, object want)
    {
        if (Equals(got, want))
        {
            right++;
            return;
        }
        wrong++;
        Console.WriteLine("WRONG " + what + ": " + (got ?? "null") + " and not " + (want ?? "null"));
    }

    // One event with its game. The clock stands at the noon of a day and goes on with Advance.
    sealed class Event
    {
        public readonly TestGame Game;
        public readonly EventHost Host;
        public readonly JzScript Script;

        public Event(
            string module,
            TestGame game = null,
            EventRules rules = null,
            int day = 20000,
            string name = "test",
            int? seed = null
        )
        {
            Game = game ?? new TestGame();
            Host = new EventHost(name, Game, rules ?? new EventRules { ServerClock = 1 });
            Script = new JzScript(
                new Module(File.ReadAllBytes(Path.Combine(folder, module + ".wasm"))),
                Host.Functions,
                new Limits { Fuel = 20000000, Bytes = 16 << 20 }
            );
            Script.Clock = () => (day + 0.5) * 86400000 + Script.Time;
            Script.Seed = seed;
            Host.Begin(Script);
        }

        /// <summary>What the script says of a call: what it gives, or the text of the error that it caught.</summary>
        public string Try(string what)
        {
            var r = (string)Script.Call("tries", what);
            var bad = (string)Script.Call("mistake");
            return bad != "" ? bad : r;
        }

        public string Start(string template)
        {
            Script.Call("start", Defaults(template));
            Host.Advance(0);
            return Game.Look();
        }

        /// <summary>Starts a template and brings its picture: the first window.</summary>
        public string Open(string template)
        {
            Start(template);
            return Go(() => Game.Picture(true));
        }

        public string Go(Action act)
        {
            act();
            Host.Advance(0);
            Host.Advance(0);
            return Game.Look();
        }
    }

    static string Defaults(string template)
    {
        using var schema = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, template + ".schema.json")));
        return "{"
            + string.Join(
                ",",
                schema
                    .RootElement.GetProperty("properties")
                    .EnumerateObject()
                    .Select(p => "\"" + p.Name + "\":" + p.Value.GetProperty("default").GetRawText())
            )
            + "}";
    }

    static void Limits()
    {
        // With the seed and the clock of the player a server gets the same event again, step for step.
        string[] said = new int?[] { 7, 7, 8, null, null }
            .Select(seed =>
            {
                var one = new Event("wants", seed: seed);
                return one.Script.Call("chances") + " after " + one.Script.Steps;
            })
            .ToArray();
        Same("an event with the same seed", said[1], said[0]);
        Same("others with another seed or none", said.Distinct().Count(), 4);

        var e = new Event("wants");
        foreach (
            var (what, says) in new[]
            {
                ("pay -1", "no price: -1"),
                ("pay 0.5", "no price: 0.5"),
                ("pay NaN", "no price: NaN"),
                ("pay 1001", "not enough coins"),
                ("pay 0", "ok"),
                ("give 0 gem", "an event cannot give 0 gem"),
                ("give 101 gem", "an event cannot give 101 gem"),
                ("give -5 gold", "an event cannot give -5 gold"),
                ("give 1 house", "an event cannot give 1 house"),
                ("give 100 gem", "ok"),
                ("give 60 gem 41 gem", "an event cannot give 101 gem"),
                ("give 60 gem 1000 gold", "ok"),
                ("reward a", "true"),
                ("reward a", "false"),
                ("reward b", "true"),
                ("reward ../x", "a name has small letters, digits, - and _, and 60 at most"),
                ("save 4000", "ok"),
                ("save 4001", "an event keeps 4000 letters at most"),
                ("remote ../key", "a name has small letters, digits, - and _, and 60 at most"),
                ("remote none", "null"),
                ("request /events/../admin", "an event can ask for /events/ only"),
                ("request //evil.example/events/", "an event can ask for /events/ only"),
                ("request https://evil.example", "an event can ask for /events/ only"),
                ("request /events/a b", "an event can ask for /events/ only"),
                ("request /admin", "an event can ask for /events/ only"),
                ("window none", "load the picture first: none"),
                ("window long", "a text has 1000 letters at most"),
                ("window buttons", "a window has 1 to 4 buttons"),
                ("offer -5", "no price: -5"),
                ("buy a b", "a name has small letters, digits, - and _, and 60 at most"),
            }
        )
            Same(what, e.Try(what), says);
        Same(
            "only what was right reached the game",
            e.Game.Look(),
            "pays 0; gets 100 gem; gets 60 gem; gets 1000 gold; gets 1 gem; gets 1 gem"
        );

        e = new Event("wants");
        for (int i = 0; i < 20; i++)
        {
            e.Try("sound x");
            e.Try("effect y");
        }
        Same("sounds and effects in a second", e.Game.Look().Split("; ").Length, 10);
        e.Host.Advance(1000);
        e.Try("sound x");
        Same("the next second", e.Game.Look(), "sound x");
        Same("two requests", e.Try("request /events/a") + e.Try("request /events/b"), "okok");
        Same("a third", e.Try("request /events/c"), "too many requests: wait for the answers, and a minute");
        Action<int, string> first = e.Game.Reply;
        first(200, "x");
        first(500, "again");
        e.Host.Advance(0);
        Same("an answer counts once", e.Script.Call("said"), "200 x");
        Same(
            "then another one, with each letter that an address may have at the ends",
            e.Try("request /events/azAZ09-_.?=&"),
            "ok"
        );
        Same("but one", e.Try("request /events/e").StartsWith("too many"), true);
        e = new Event("wants");
        for (int i = 0; i < 10; i++)
        {
            e.Try("request /events/a");
            e.Game.Reply(200, "");
        }
        Same("ten in a minute", e.Try("request /events/a").StartsWith("too many"), true);
        e.Host.Advance(60000);
        Same("the next minute", e.Try("request /events/a"), "ok");
        e = new Event("wants");
        for (int i = 0; i < 8; i++)
            e.Try("picture p" + i);
        Same("nine pictures", e.Try("picture q"), "an event loads 8 pictures at most");
        e = new Event("wants");
        Same("a window", e.Try("window"), "ok");
        Same("a second one", e.Try("window"), "a window of this event is open already");
        Same("and not in the middle", e.Try("now"), "a window of this event is open already");
        Action<int> touch = e.Game.Window;
        touch(0);
        Same("after it", e.Try("window"), "ok");
        touch(0);
        Same("a second touch frees nothing", e.Try("window"), "a window of this event is open already");
        e = new Event("wants");
        Same("the store", e.Try("buy gems.small"), "ok");
        Same("twice", e.Try("buy gems.small"), "the store is open already");
        e.Game.Store("bought");
        e.Host.Advance(0);
        Same("the store's answer", e.Script.Call("said"), "bought");
        Same("the script gave nothing for it", string.Join(",", e.Game.Bag), "");
        Same("products", e.Try("products a.b"), "ok");
        e.Host.Advance(0);
        Same("their price", e.Script.Call("said"), "Product a.b ₺49,99");
        // The game draws: once for a name, by the shares, and only what may be given.
        e = new Event("wants");
        Same("a draw", new[] { "0", "1" }.Contains(e.Try("draw a 1 5 1 5")), true);
        Same("once", e.Try("draw a 1 5") + e.Game.Bag.Count, "null1");
        Same("and no reward with its name", e.Try("reward a"), "false");
        foreach (
            string bad in new[]
            {
                "draw b",
                "draw b 0 5",
                "draw b 1.5 5",
                "draw b -1 5",
                "draw b 1 5 1 101",
                "draw ../b 1 5",
                "draw b" + string.Concat(Enumerable.Repeat(" 1 5", 13)),
            }
        )
            Same(bad, e.Try(bad).Length > 6, true);
        Same("nothing came of these", e.Game.Bag.Count, 1);
        int asked = 0;
        foreach (var (drawn, place) in new[] { (0, "0"), (2, "0"), (3, "1"), (9, "1"), (10, "2") })
        {
            e = new Event("wants");
            e.Host.Draw = below =>
            {
                asked = below;
                return drawn;
            };
            Same("number " + drawn + " of 11", e.Try("draw a 3 1 7 2 1 3") + " of " + asked, place + " of 11");
        }
        var often = new int[3];
        for (int i = 0; i < 30000; i++)
        {
            int n = new EventHost("a", e.Game).Draw(10);
            often[
                n < 5 ? 0
                : n < 8 ? 1
                : 2
            ]++;
        }
        Same(
            "5, 3 and 2 of 10",
            Math.Abs(often[0] - 15000) < 500 && Math.Abs(often[1] - 9000) < 500 && Math.Abs(often[2] - 6000) < 500,
            true
        );
        Same("a name", e.Try("name 5 gem 1 skin"), "5 gem, 1 skin");
        // A failure goes to the server once a day for each version, with the line and nothing of the player.
        foreach (
            var (how, says) in new[]
            {
                ("own", "error: an error of its own\nline: 44"),
                ("refused", "error: Error\nline: 45\ncall: pay"),
                ("later", "error: RangeError\nline: 46"),
                ("endless", "error: Limit, out of fuel: the script took too many steps\nline: 47"),
            }
        )
        {
            var other = new TestGame();
            for (int i = 0; i < 4; i++)
            {
                e = new Event("wants", other, null, 20000 + i / 3);
                e.Host.Version = i == 2 ? 8 : 7;
                var host = e.Host;
                e.Script.Unhandled = x => host.Failed(x);
                try
                {
                    e.Script.Call("fails", how);
                    other.Picture(true);
                    e.Host.Advance(0);
                }
                catch (Exception x) when (x is ScriptException || x is WasmTrap)
                {
                    e.Host.Failed(x);
                    e.Host.Failed(x);
                }
                string sent = other.Look().Replace("loads there; ", "").Replace("loads there", "");
                Same(how + " goes home, day and version " + i, sent.StartsWith("asks /events/failed"), i != 1);
                if (sent == "")
                    continue;
                using var read = JsonDocument.Parse(sent.Substring("asks /events/failed ".Length));
                string report = read.RootElement.GetProperty("report").GetString();
                Same(
                    how + " with its version",
                    read.RootElement.GetProperty("name") + " " + read.RootElement.GetProperty("version"),
                    "test " + e.Host.Version
                );
                Same(how, report.StartsWith(says + "\nsteps: ") ? "" : report, "");
                Same(how + " says nothing of the player", sent.Contains("Ay") || sent.Contains("Hello"), false);
            }
        }

        e = new Event("wants");
        // A store that answers twice, never, or something of its own.
        e.Try("buy gems.small");
        Action<string> before = e.Game.Store;
        before("bought");
        e.Host.Advance(0);
        e.Try("buy gems.large");
        before("cancelled");
        e.Host.Advance(0);
        Same(
            "a second answer is none for the next purchase",
            e.Script.Call("said") + ", " + e.Try("buy a"),
            "bought, the store is open already"
        );
        e.Host.Advance(600000);
        Same("a store that never answers", e.Script.Call("said") + ", " + e.Try("buy a"), "failed, ok");
        e.Game.Store("bought");
        e.Host.Advance(0);
        e.Try("buy a");
        e.Game.Store("a word of its own");
        e.Host.Advance(0);
        Same("another word", e.Script.Call("said"), "failed");
        e.Game.IsSilent = true;
        e.Try("products a.b");
        e.Host.Advance(29000);
        Same("no products yet", e.Script.Call("said"), "failed");
        e.Host.Advance(1000);
        Same("none after half a minute", e.Script.Call("said"), "");

        e = new Event("wants", rules: new EventRules { ServerClock = 1, CoinsWithoutAsking = 1000 });
        e.Try("offer 400 chest");
        e.Try("pay 0");
        Same("another price buys no offer", e.Game.Bought.Length, 0);
        e.Try("hide other");
        Same("another name hides nothing", e.Game.Shown?.id, "chest");
        e.Try("pay 400");
        e.Try("pay 400");
        Same("its price does, once", string.Join(",", e.Game.Bought), "chest");
        e.Try("hide chest");
        Same("hidden", e.Game.Shown, null);
        e.Try("offer 100 bag");
        e.Try("hide bag");
        e.Try("pay 100");
        Same("one that is hidden is not sold", e.Game.Bought.Length, 1);
        // The price fell while the player looked at the window with the one before. Paid and not sold, the offer would come again for money.
        e.Try("offer 50 late");
        e.Try("offer 40 late");
        e.Try("pay 50");
        Same("the price of before buys it too", string.Join(",", e.Game.Bought), "chest,late");

        e = new Event("wants");
        foreach (string left in new[] { "NaN", "-5", "1e300", "Infinity" })
            e.Try("offer 1 a " + left);
        Same(
            "seconds that a clock can show",
            e.Game.Look(),
            "offer a for 1, 0 s; offer a for 1, 0 s; offer a for 1, 31622400 s; offer a for 1, 31622400 s"
        );

        e = new Event("wants");
        Same(
            "saves in a frame",
            e.Try("many 20 save 1") + e.Try("save 1"),
            "okan event saves 20 times and 20000 letters in a frame at most"
        );
        e.Host.Advance(16);
        Same(
            "letters in a frame",
            e.Try("many 5 save 4000") + e.Try("save 1"),
            "okan event saves 20 times and 20000 letters in a frame at most"
        );
        e.Host.Advance(16);
        Same("the next frame", e.Try("save 1"), "ok");
        e = new Event("wants");
        Same(
            "products in a minute",
            e.Try("many 10 products a") + e.Try("products a"),
            "okan event asks the store 10 times a minute at most"
        );
        e.Host.Advance(60000);
        Same("and the next minute", e.Try("products a"), "ok");
        e = new Event("wants");
        e.Try("picture there");
        e.Game.Picture(true);
        e.Host.Advance(0);
        e.Try("works 60");
        long steps = e.Script.Steps;
        int frames = 0;
        while ((string)e.Script.Call("said") != "60" && frames++ < 100)
            e.Host.Advance(0);
        Same(
            "the answers of a frame share the steps of a call",
            (e.Script.Steps - steps) / frames < 40000000 && frames > 5,
            true
        );
        e.Host.Advance(0);
        Same("too many that wait", e.Try("many 2000 picture there"), "too many answers wait: go on in the next frame");

        e = new Event("wants");
        e.Try("picture p");
        e.Try("picture p");
        Same("a picture on its way comes once", e.Game.Look(), "loads p");
        e.Game.Picture(true);
        e.Try("picture q");
        Action<bool> late = e.Game.Picture;
        e.Host.End();
        late(true);
        Same("pictures go with the event, also one that comes later", e.Game.Look(), "loads q; drops p; drops q");

        var game = new TestGame();
        int given = 0;
        for (int i = 0; i < 30; i++)
            if (
                new Event("wants", game).Try(i % 2 == 0 ? "reward r" + i : "give 1 gem")
                != "an event gives 10 times a day at most"
            )
                given++;
        Same("ten times a day, whatever starts anew", given, 10);
        Same("the next day", new Event("wants", game, null, 20001).Try("give 1 gem"), "ok");
        Same("another event has its own", new Event("wants", game, null, 20000, "other").Try("reward r0"), "true");
        Same(
            "what it saved is its own",
            new Event("wants", game, null, 20000, "other").Try("saved")
                + new Event("wants", game).Try("save 5")
                + new Event("wants", game, null, 20000, "other").Try("saved"),
            "nullok" + "null"
        );

        // The game ended after the reward was noted, and before the player had it.
        game = new TestGame { Ends = true };
        Same("the end while it gives", new Event("wants", game).Try("reward a"), "the game ended");
        game.Ends = false;
        Same("nothing yet", game.Look(), "");
        string open = game.Kept["test/given"];
        e = new Event("wants", game);
        Same("the next start gives it", game.Look(), "gets 1 gem");
        Same("once", e.Try("reward a") + new Event("wants", game).Try("reward a") + game.Look(), "falsefalse");
        // And after the player had it, before the note was closed.
        game.Kept["test/given"] = open;
        new Event("wants", game);
        Same("the game knows a giving again", game.Look(), "");

        // The name of a giving is the same on each phone, and what a file says is held against the rules.
        game = new TestGame();
        new Event("wants", game).Try("reward a");
        Same("the name of a giving", string.Join(",", game.Known), "test/reward/a");
        foreach (
            string then in new[]
            {
                "test/reward/b\",\"open\":[{\"kind\":\"gem\",\"count\":101}]}",
                "other/reward/b\",\"open\":[{\"kind\":\"gem\",\"count\":1}]}",
            }
        )
        {
            game.Look();
            game.Kept["test/given"] = "{\"day\":0,\"inDay\":0,\"ids\":[],\"giving\":\"" + then;
            new Event("wants", game);
            Same("what was on its way and may not be: " + then, game.Look(), "");
        }

        string end = "";
        try
        {
            new Event("wants", null, new EventRules { May = new[] { "pay", "coins" } });
        }
        catch (WasmTrap x)
        {
            end = x.Kind + "";
        }
        Same("a function that it may not use", end, "Unlinkable");
        e = new Event("wants");
        e.Try("request /events/a");
        e.Try("window");
        e.Host.End();
        e.Game.Reply(200, "late");
        e.Game.Window(0);
        e.Host.Advance(16);
        Same("answers after the end", e.Script.Call("said"), "");
    }

    static void Templates()
    {
        var e = new Event("treasure");
        Same("treasure", e.Start("treasure"), "loads chest");
        Same(
            "the window",
            e.Go(() => e.Game.Picture(true)),
            "window A treasure!|You found an old chest. Open it?|chest|Open"
        );
        Same(
            "opened",
            e.Go(() => e.Game.Window(0)),
            "gets 100 gold; gets 10 gem; sound coins; effect sparkle; asks /events/taken {\"id\":\"treasure-1\",\"double\":false}"
        );
        var again = new Event("treasure", e.Game);
        again.Start("treasure");
        again.Go(() => again.Game.Picture(false));
        Same("not twice", again.Go(() => again.Game.Window(0)), "");
        var two = new Event("treasure");
        two.Game.Settings["double-weekend"] = "on";
        two.Start("treasure");
        two.Go(() => two.Game.Picture(false));
        Same(
            "double",
            two.Go(() => two.Game.Window(0)).StartsWith("gets 100 gold; gets 10 gem; gets 100 gold; gets 10 gem"),
            true
        );

        e = new Event("offer");
        Same("offer", e.Start("offer"), "offer weekend-chest for 400, 3600 s; loads chest");
        e.Go(() => e.Game.Picture(true));
        Same(
            "asks",
            e.Go(() => e.Script.Call("touched")),
            "window Weekend chest|Buy Weekend chest for 400 coins?|chest|Buy,Later for 400"
        );
        Same("bought", e.Go(() => e.Game.Window(0)), "pays 400; gets 50 gem; gets 1 skin; no offer");
        Same("the game knows it", new Event("offer", e.Game).Start("offer"), "");
        e = new Event("offer");
        e.Start("offer");
        for (int i = 0; i < 3600; i++)
            e.Host.Advance(1000);
        Same("over", e.Game.Look(), "offer weekend-chest for 300, 1800 s; no offer");
        Same("and not bought", e.Game.Bought.Length, 0);

        var game = new TestGame();
        foreach (
            var (day, gets) in new[]
            {
                (1, "gets 50 gold"),
                (2, "gets 100 gold"),
                (3, "gets 5 gem"),
                (4, "gets 150 gold"),
                // One day of UTC is missing, and then two.
                (6, "gets 10 gem"),
                (9, "gets 50 gold"),
            }
        )
        {
            e = new Event("daily", game, null, day);
            e.Open("daily");
            Same("day " + day, e.Go(() => game.Window(0)), gets + "; sound coins");
            Same("the same day", new Event("daily", game, null, day).Start("daily"), "");
        }
        var few = new EventRules { RewardsInDay = 0, ServerClock = 1 };
        game = new TestGame();
        foreach (string one in new[] { "daily", "message", "offer" })
        {
            e = new Event(one, game, few, 9, one);
            e.Script.Unhandled = x => { };
            e.Start(one);
            if (one == "offer")
                e.Script.Call("touched");
            if (one == "daily")
                e.Go(() => game.Picture(true));
            e.Go(() => game.Window(0));
            Same(one + " while the game refuses", game.Bag.Count, 0);
            e = new Event(one, game, null, 10, one);
            e.Start(one);
            if (one == "daily")
                e.Go(() => game.Picture(true));
            if (one != "offer")
                e.Go(() => game.Window(0));
            Same(one + " comes the next day", game.Bag.Count > 0, true);
            game.Bag.Clear();
            e = new Event(one, game, null, 10, one);
            e.Start(one);
            Same(one + " and then no more", game.Bag.Count, 0);
        }

        // One turn a day, also when the game ends between the draw and the note, and the player sees the chances.
        game = new TestGame();
        e = new Event("wheel", game, null, 1);
        e.Host.Draw = below => below - 1;
        Same(
            "the wheel",
            e.Open("wheel"),
            "window Wheel of fortune|One turn a day is free. The chances:\n50 gold: 40 %\n100 gold: 30 %\n5 gem: 20 %\n25 gem: 9 %\n1 skin: 1 %|wheel|Turn"
        );
        Same(
            "the last of 100 shares",
            e.Go(() => game.Window(0)),
            "gets 1 skin; sound coins; effect sparkle; window Wheel of fortune|You get 1 skin!|wheel|Great"
        );
        Same("no second turn", new Event("wheel", game, null, 1).Start("wheel"), "");
        game.Kept.Remove("test/saved");
        e = new Event("wheel", game, null, 1);
        e.Open("wheel");
        Same("nor after a note that was lost", e.Go(() => game.Window(0)), "");
        Same("tomorrow", new Event("wheel", game, null, 2).Start("wheel"), "loads wheel");

        game = new TestGame();
        e = new Event("questions", game);
        Same("questions", e.Open("questions").StartsWith("window Your opinion|Three short questions."), true);
        Same(
            "the first",
            e.Go(() => game.Window(0)),
            "window 1 / 3|How do you like the new levels?||Very much,They are fine,Not much"
        );
        e.Go(() => game.Window(2));
        e = new Event("questions", game);
        Same("goes on", e.Open("questions"), "window 2 / 3|How hard are they?||Too easy,Just right,Too hard");
        e.Go(() => game.Window(1));
        Same(
            "thanks",
            e.Go(() => game.Window(0)),
            "gets 10 gem; window Your opinion|Thank you! This is for you.|questions|Great"
        );
        Same(
            "sends",
            e.Go(() => game.Window(0)),
            "asks /events/answers {\"id\":\"spring-questions\",\"answers\":[2,1,0]}"
        );
        e.Go(() => game.Reply(0, ""));
        e = new Event("questions", game);
        Same(
            "again without a second gift",
            e.Start("questions"),
            "asks /events/answers {\"id\":\"spring-questions\",\"answers\":[2,1,0]}"
        );
        e.Go(() => game.Reply(200, ""));
        Same("and then no more", new Event("questions", game).Start("questions"), "");

        // Three days in one game that stays open: the clock at noon, so the next day comes after 12 hours.
        game = new TestGame();
        e = new Event("hunt", game);
        Same(
            "a clue",
            e.Open("hunt"),
            "window Treasure hunt 1 / 3|I am where the ships sleep.|map|The harbour,The mill,The tower"
        );
        Same(
            "a wrong place",
            e.Go(() => game.Window(2)),
            "window Treasure hunt 1 / 3|Nothing here. Read the clue again.||Again"
        );
        e.Go(() => game.Window(0));
        Same(
            "a find",
            e.Go(() => game.Window(0)),
            "gets 100 gold; sound coins; window Treasure hunt 1 / 3|You found 100 gold! The next clue comes tomorrow.||Great"
        );
        Same("the clock", e.Go(() => game.Window(0)), "badge Next clue in 43200");
        for (int i = 0; i < 43200; i++)
            e.Host.Advance(1000);
        Same(
            "the next day",
            e.Go(() => { }),
            "no badge; window Treasure hunt 2 / 3|My arms turn, and I never get tired.|map|The bridge,The mill,The well"
        );
        e.Go(() => game.Window(1));
        Same("another start", new Event("hunt", game, null, 20001).Start("hunt"), "badge Next clue in 43200");
        e = new Event("hunt", game, null, 20002);
        e.Open("hunt");
        Same(
            "the treasure",
            e.Go(() => game.Window(2)),
            "gets 50 gem; gets 1 skin; sound coins; effect sparkle; loads chest"
        );
        e.Go(() => game.Picture(true));
        Same("over", new Event("hunt", game, null, 20003).Start("hunt"), "");
        e = new Event("message");
        e.Start("message");
        Same("message", e.Go(() => e.Game.Window(0)), "gets 5 gem");
        Same("once", new Event("message", e.Game).Start("message"), "");
        e = new Event("countdown", null, null, 20819);
        Same("countdown", e.Start("countdown"), "badge Tournament begins in 21600");
        for (int i = 0; i < 21600; i++)
            e.Host.Advance(1000);
        Same("begins", e.Game.Look(), "badge Tournament is on! -1");
    }

    // The forms, the preview and the check read the table of limits as text: rules.mjs. They have to read what C# has.
    static void Table()
    {
        using var read = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "rules.json")));
        var own = new EventRules();
        int count = 0;
        foreach (var field in typeof(EventRules).GetFields())
            if (field.FieldType == typeof(int))
            {
                count++;
                Same(
                    "the table has " + field.Name,
                    read.RootElement.GetProperty(field.Name).GetInt32(),
                    field.GetValue(own)
                );
            }
            else if (field.GetValue(own) is System.Collections.IDictionary)
            {
                count++;
                Same(
                    "the table has " + field.Name,
                    read.RootElement.GetProperty(field.Name).GetRawText(),
                    JsonSerializer.Serialize(field.GetValue(own))
                );
            }
            else if (field.FieldType == typeof(string))
            {
                count++;
                Same(
                    "the table has " + field.Name,
                    read.RootElement.GetProperty(field.Name).GetString(),
                    field.GetValue(own)
                );
            }
        Same("and nothing else", read.RootElement.EnumerateObject().Count(), count);
    }

    // A game of version 1: only what IEventGame has.
    public class Older : System.Reflection.DispatchProxy
    {
        public TestGame Game;

        protected override object Invoke(System.Reflection.MethodInfo method, object[] a)
        {
            return method.IsGenericMethod
                ? typeof(TestGame)
                    .GetMethod(method.Name)
                    .MakeGenericMethod(method.GetGenericArguments())
                    .Invoke(Game, a)
                : method.Invoke(Game, a);
        }
    }

    static string Part(string more)
    {
        return "{\"kind\":\"text\"," + more + "}";
    }

    static void Blocks()
    {
        var e = new Event("blocks");
        string Do(string what)
        {
            string r = (string)e.Script.Call("tries", what);
            e.Host.Advance(0);
            return r;
        }
        Same("the version", Do("version"), "3");
        foreach (string one in new[] { "showView", "showView.tabs", "happened.levelWon", "pay" })
            Same("has " + one, Do("has " + one), "true");
        foreach (string one in new[] { "fly", "showView.video", "happened.rain", "pay.tabs", "" })
            Same("has not " + one, Do("has " + one), "false");
        Same("facts", Do("facts"), "tr 3 180");
        Same("a place", Do("open levels") + Do("open moon"), "truefalse");
        e.Game.Look();
        Same(
            "facts for the statistics",
            Do("track [{\"name\":\"a\",\"number\":2},{\"name\":\"b\",\"text\":\"c\"}]"),
            "ok"
        );
        string said = e.Game.Look();
        Same("30 a minute", said.Split(';').Length + said.Split(';')[0], "30tracks test 0 t a=2,b=c0");
        Same("a fact without a name", Do("track [{\"number\":2}]").StartsWith("a name has"), true);
        Same(
            "a long fact",
            Do("track [{\"name\":\"a\",\"text\":\"" + new string('x', 61) + "\"}]"),
            "a name has small letters, digits, - and _, and 60 at most"
        );

        // The groups: the same for one player, and even over many.
        string first = Do("group a");
        Same("a group stays", Do("group a"), first);
        Same("also after the game ended", (string)new Event("blocks", e.Game).Script.Call("tries", "group a"), first);
        var count = new int[4];
        int same = 0;
        for (int i = 0; i < 2000; i++)
        {
            e.Game.Kept.Remove("host.player");
            e.Game.Player = "player" + i;
            int one = int.Parse(Do("group a"));
            count[one]++;
            same += Do("group b") == one + "" ? 1 : 0;
        }
        Same("even groups: " + string.Join(" ", count), count.Min() > 430 && count.Max() < 570, true);
        Same("another test mixes anew: " + same, same > 430 && same < 570, true);

        // A view, its changes, and what the player does with it.
        const string whole =
            "show [{\"kind\":\"text\",\"text\":\"Hello\",\"style\":\"title\"},{\"kind\":\"tabs\",\"id\":\"t\",\"value\":0},{\"kind\":\"column\",\"id\":\"one\",\"in\":\"t\",\"text\":\"One\"},{\"kind\":\"column\",\"id\":\"two\",\"in\":\"t\",\"text\":\"Two\"},{\"kind\":\"bar\",\"id\":\"bar\",\"in\":\"one\",\"value\":0.25},{\"kind\":\"field\",\"id\":\"f\",\"in\":\"two\"},{\"kind\":\"clock\",\"id\":\"c\",\"value\":60},{\"kind\":\"button\",\"id\":\"again\",\"text\":\"Go\"}]";
        const string drawn =
            "column(text Hello title, tabs t 0(column one One(bar bar 0.25), column two Two(field f)), clock c 60, button again Go)";
        Same("a view", Do(whole), "ok");
        Same("drawn", e.Game.View, drawn);
        Same("once", e.Game.Look(), "view");
        e.Host.Advance(10000);
        Same("a clock is no change", e.Game.Look(), "");
        Do("often 20");
        Same("many changes are drawn once", e.Game.Look(), "view");
        Same(
            "the clock went on, the bar is the last one",
            e.Game.View,
            drawn.Replace("0.25", "0.19").Replace("c 60", "c 50")
        );
        Same("too many changes", Do("often 21"), "an event changes its view 20 times in a frame at most");
        e.Game.Used("t", "1");
        e.Game.Used("f", new string('y', 300));
        e.Game.Used("nobody", "");
        e.Game.Used("again", null);
        e.Host.Advance(0);
        Same("what the player did", (string)e.Script.Call("what"), "t=1; f=" + new string('y', 200) + "; again=");
        Same(
            "the tab is open, the field has it, and the script added a line",
            e.Game.View.Contains("tabs t 1(")
                && e.Game.View.Contains("field f yyy")
                && e.Game.View.EndsWith(", text said again)"),
            true
        );
        for (int i = 0; i < 50; i++)
            e.Game.Used("again", "");
        e.Host.Advance(0);
        Same("a fast finger touches once", (string)e.Script.Call("what"), "again=");
        for (int i = 0; i < 50; i++)
            e.Game.Used("f", "z" + i);
        e.Host.Advance(0);
        Same("a fast hand", ((string)e.Script.Call("what")).Split(';').Length, 20);
        // Those changes were of the frame before.
        e.Host.Advance(0);
        Do("change [{\"kind\":\"gone\",\"id\":\"t\"}]");
        Same(
            "gone, with all in it",
            e.Game.View,
            "column(text Hello title, clock c 50, button again Go, text said again)"
        );
        string before = e.Game.View;
        Same(
            "all or none",
            Do("change [{\"kind\":\"gone\",\"id\":\"c\"},{\"kind\":\"video\"}]"),
            "this game has no part of the kind video"
        );
        e.Host.Advance(0);
        Same("nothing changed", e.Game.View, before);
        var old = e.Game.Used;
        old("close", "");
        e.Host.Advance(0);
        Same("closed", (string)e.Script.Call("what") + e.Game.View, "close=");
        old("again", "");
        e.Host.Advance(0);
        Same("a touch that is too late", (string)e.Script.Call("what"), "");
        Same("nothing to change", Do("change []"), "there is no view to change");
        Peace();
        Payments();
        Players();
        Outside();
        Stage();

        foreach (
            var (what, says) in new[]
            {
                (
                    "[" + string.Join(",", Enumerable.Repeat(Part("\"text\":\"\""), 61)) + "]",
                    "a view has 60 parts at most"
                ),
                (
                    "["
                        + string.Join(",", Enumerable.Repeat(Part("\"text\":\"" + new string('x', 1000) + "\""), 11))
                        + "]",
                    "a view has 10000 letters at most"
                ),
                ("[" + Part("\"text\":\"" + new string('x', 1001) + "\"") + "]", "a text has 1000 letters at most"),
                (
                    "[{\"kind\":\"field\",\"id\":\"a\",\"text\":\"" + new string('x', 201) + "\"}]",
                    "a field has 200 letters at most"
                ),
                ("[" + Part("\"in\":\"a\"") + "]", "no part before this one has the id a"),
                ("[{\"kind\":\"row\",\"id\":\"a\",\"in\":\"a\"}]", "no part before this one has the id a"),
                ("[" + Part("\"id\":\"a\"") + "," + Part("\"in\":\"a\"") + "]", "nothing can stand in a text"),
                ("[{\"kind\":\"button\",\"text\":\"a\"}]", "a button needs an id"),
                ("[{\"kind\":\"button\",\"id\":\"close\"}]", "another id than close, please: it is taken"),
                ("[{\"kind\":\"picture\",\"picture\":\"moon\"}]", "load the picture first: moon"),
                (
                    "["
                        + string.Join(
                            ",",
                            Enumerable
                                .Range(0, 9)
                                .Select(i =>
                                    "{\"kind\":\"row\",\"id\":\"r"
                                    + i
                                    + "\""
                                    + (i > 0 ? ",\"in\":\"r" + (i - 1) + "\"" : "")
                                    + "}"
                                )
                        )
                        + "]",
                    "the parts stand more than 8 deep"
                ),
                ("[null]", "a part is null"),
            }
        )
            Same(says, Do("show " + what), says);
        Same("no view came of these", e.Game.View, null);

        // What happens in the game.
        e.Host.Tell("levelWon", 7, "b");
        Same("not in the middle of the game", (string)e.Script.Call("what"), "");
        for (int i = 0; i < 200; i++)
            e.Host.Tell("coinsSpent", i);
        e.Host.Advance(0);
        string[] told = ((string)e.Script.Call("what")).Split("; ");
        Same("told", told[0] + told.Length, "levelWon 7 b100");
        string refused = "";
        try
        {
            e.Host.Tell("rain");
        }
        catch (ArgumentException x)
        {
            refused = x.Message;
        }
        Same("a name that no event can ask for", refused, "Happenings has no rain, so no event can ask for it");
        new Event("wants").Host.Tell("levelWon");
        Do(whole);
        // The player closed the one before.
        e.Host.Advance(5000);
        e.Game.Look();
        e.Host.End();
        Same("the end takes the view away", e.Game.Look(), "no view");

        // An older game: the script that asks begins, the one that does not cannot.
        var proxy = System.Reflection.DispatchProxy.Create<IEventGame, Older>();
        ((Older)(object)proxy).Game = new TestGame();
        var need = new[]
        {
            "changeView",
            "facts",
            "group",
            "has",
            "askForRating",
            "hideView",
            "hostVersion",
            "move",
            "openScreen",
            "pay",
            "play",
            "put",
            "remind",
            "share",
            "showAd",
            "takeAway",
            "vibrate",
            "showView",
            "track",
        };
        JzScript On(string[] optional)
        {
            var host = new EventHost("test", proxy, new EventRules { May = need, Optional = optional });
            var script = new JzScript(
                new Module(File.ReadAllBytes(Path.Combine(folder, "blocks.wasm"))),
                host.Functions,
                new Limits { Fuel = 20000000, Bytes = 16 << 20 }
            );
            host.Begin(script);
            return script;
        }
        JzScript older = On(need);
        Same(
            "an older game has no view",
            older.Call("tries", "has showView") + "" + older.Call("tries", "has pay"),
            "falsetrue"
        );
        Same("and says it", older.Call("tries", whole), "this game has no showView: ask has() first");
        string end = "";
        try
        {
            On(new[] { "facts" });
        }
        catch (InvalidOperationException x)
        {
            end = x.Message;
        }
        Same(
            "a script that does not ask: " + end,
            end.Contains("openScreen") || end.Contains("showView") || end.Contains("changeView"),
            true
        );

        // The template as a whole.
        e = new Event("race", day: 20820);
        e.Script.Call("start", Defaults("race"));
        e.Game.Picture(true);
        e.Host.Advance(0);
        Same(
            "the race",
            e.Game.View,
            "column(text "
                + (e.Game.View.Contains("Level race") ? "Level race" : "Win five, get a chest")
                + " title, picture, text Win 5 levels and get "
                + "50 gem, 1 skin., bar bar 0, text count 0 / 5 small, row low(clock quiet 194400, button play Play main))"
        );
        for (int i = 0; i < 5; i++)
        {
            e.Host.Tell("levelWon", i);
            e.Host.Advance(16);
        }
        said = e.Game.Look();
        Same(
            "its reward",
            said.Contains("gets 50 gem; gets 1 skin") && said.EndsWith("no view") && e.Game.View == null,
            true
        );
    }

    const string shop =
        "[{\"kind\":\"button\",\"id\":\"buy\",\"text\":\"Buy\",\"price\":100},{\"kind\":\"button\",\"id\":\"other\",\"text\":\"Other\"}]";

    // Whoever closes a window can play on.
    static void Peace()
    {
        var e = new Event("blocks");
        string Do(string what, double ms = 0)
        {
            var r = (string)e.Script.Call("tries", what);
            e.Host.Advance(ms);
            return r;
        }
        Do("show " + shop);
        e.Game.Used("close", "");
        e.Host.Advance(0);
        e.Game.Look();
        Same("no screen after a close", Do("open levels"), "false");
        Do("show " + shop);
        e.Host.Advance(4999);
        Same("nor a window", e.Game.Look(), "");
        e.Host.Advance(1);
        Same("five seconds later it comes", e.Game.Look(), "view");
        Same("and a screen can come too", Do("open levels"), "true");
        e.Game.Used("close", "");
        e.Host.Advance(0);
        Do("show " + shop);
        e.Game.Look();
        e.Host.Touched();
        e.Host.Advance(0);
        Same("a touch on the badge brings it at once", e.Game.Look(), "view");
        Same(
            "ten screens a minute",
            string.Concat(Enumerable.Range(0, 12).Select(i => Do("open levels") == "true" ? "1" : "0")),
            "111111111000"
        );
        e.Host.Advance(60000);
        Same("and the next minute", Do("open levels"), "true");

        // A window of version 1 waits too, and the script still gets its answer.
        e = new Event("wants");
        e.Try("window");
        e.Game.Window(-1);
        e.Host.Advance(0);
        e.Game.Look();
        e.Try("window");
        Same("not at once", e.Game.Look(), "");
        e.Host.Advance(5000);
        Same("later", e.Game.Look(), "window |a||OK");
        e.Game.Window(0);
        e.Host.Advance(0);
        Same("its answer", e.Script.Call("said"), "window 0");

        // The store.
        e.Try("buy a");
        e.Game.Store("cancelled");
        e.Host.Advance(60000);
        e.Game.Look();
        e.Try("buy a");
        e.Host.Advance(0);
        Same("no store after a no", e.Game.Look() + e.Script.Call("said"), "cancelled");
        e.Try("window");
        e.Game.Window(0);
        e.Host.Advance(0);
        e.Game.Look();
        e.Try("buy a");
        Same("the store after a touch", e.Game.Look(), "store a");
        e.Game.Store("bought");
        Same(
            "the rules decide how long",
            Again(new Event("blocks", rules: new EventRules { SecondsAfterClose = 0 })),
            "view"
        );
    }

    static string Again(Event e)
    {
        e.Script.Call("tries", "show " + shop);
        e.Host.Advance(0);
        e.Game.Used("close", "");
        e.Host.Advance(0);
        e.Game.Look();
        e.Script.Call("tries", "show " + shop);
        e.Host.Advance(0);
        return e.Game.Look();
    }

    // A price belongs to the button that says it.
    static void Payments()
    {
        var e = new Event("blocks");
        string Do(string what, double ms = 0)
        {
            var r = (string)e.Script.Call("tries", what);
            e.Host.Advance(ms);
            return r;
        }
        void Touch(string id)
        {
            e.Game.Used(id, "");
            e.Host.Advance(0);
        }
        Do("show " + shop);
        Same("the price is drawn", e.Game.View, "column(button buy Buy for 100, button other Other)");
        e.Game.Look();
        Touch("buy");
        Same("a touch on it pays", Do("pay 100") + e.Game.Look(), "okpays 100");
        Same("once", Do("pay 100") + e.Game.Look(), "asks to pay 100");
        Same("the script stands still", e.Script.IsWaiting, true);
        Same("nothing is paid yet", e.Game.Coins, 900);
        e.Game.Pays(true);
        Same("not in the middle of the game", e.Game.Coins, 900);
        e.Host.Advance(0);
        Same("yes pays", e.Game.Look() + e.Script.Call("paid") + e.Script.IsWaiting, "pays 100okFalse");
        e.Game.Pays(true);
        e.Host.Advance(0);
        Same("a second yes is none", e.Game.Look(), "");
        Do("pay 50");
        e.Game.Look();
        e.Game.Pays(false);
        e.Host.Advance(0);
        Same("a no is an error in that line", e.Game.Look() + e.Script.Call("paid"), "the player does not want to pay");
        Same("and it does not ask again", Do("pay 50") + e.Game.Look(), "the player does not want to pay");
        Touch("other");
        Do("pay 50");
        Same("until a touch", e.Game.Look(), "asks to pay 50");
        e.Game.Coins = 20;
        e.Game.Pays(true);
        e.Host.Advance(0);
        Same("spent meanwhile", e.Game.Look() + e.Script.Call("paid"), "not enough coins");
        e.Game.Coins = 1000;
        Touch("buy");
        Do("pay 99");
        Same("another price asks", e.Game.Look(), "asks to pay 99");
        e.Game.Pays(true);
        e.Host.Advance(0);
        Touch("buy");
        Touch("other");
        e.Game.Look();
        Do("pay 100");
        Same("the last touch counts", e.Game.Look(), "asks to pay 100");
        e.Game.Pays(true);
        e.Host.Advance(0);
        Touch("buy");
        e.Host.Advance(30001);
        e.Game.Look();
        Do("pay 100");
        Same("for half a minute", e.Game.Look(), "asks to pay 100");
        e.Host.End();
        e.Game.Pays(true);
        e.Host.Advance(0);
        Same("a yes after the end pays nothing", e.Game.Look(), "no window; no view");

        e = new Event("blocks", rules: new EventRules { CoinsWithoutAsking = 150 });
        Same(
            "what the rules leave",
            Do("pay 100") + e.Game.Look() + Do("pay 50") + e.Game.Look(),
            "okpays 100okpays 50"
        );
        Do("pay 1");
        Same("and no more", e.Game.Look(), "asks to pay 1");

        foreach (
            var (part, says) in new[]
            {
                ("{\"kind\":\"text\",\"price\":5}", "only a button has a price"),
                ("{\"kind\":\"button\",\"id\":\"a\",\"price\":-5}", "no price: -5"),
                ("{\"kind\":\"button\",\"id\":\"a\",\"price\":0.5}", "no price: 0.5"),
                ("{\"kind\":\"gone\",\"id\":\"a\"}", "this game has no part of the kind gone"),
                (
                    "{\"kind\":\"row\",\"id\":\"a\"},{\"kind\":\"row\",\"id\":\"a\"}",
                    "another id than a, please: it is taken"
                ),
            }
        )
            Same(says, new Event("blocks").Script.Call("tries", "show [" + part + "]"), says);

        // A player who says no is no failure for the server.
        var other = new TestGame();
        e = new Event("wants", other);
        e.Script.Unhandled = x => e.Host.Failed(x);
        e.Script.Call("fails", "asks");
        other.Look();
        other.Pays(false);
        e.Host.Advance(0);
        Same("no report of a no", other.Look(), "");
    }

    // Groups, gifts, and events that are over.
    static void Players()
    {
        // Vectors of the paper of SipHash: the key 00 01 .. 0f, and 0, 8 and 14 bytes from 00 on.
        string Bytes(int n)
        {
            return string.Concat(Enumerable.Range(0, n / 2).Select(i => (char)(2 * i | 2 * i + 1 << 8)));
        }
        foreach (
            var (n, want) in new[] { (0, 0x726fdb47dd0e0e31UL), (8, 0x93f5f5799a932462UL), (14, 0xf723ca908e7af2eeUL) }
        )
            Same("SipHash of " + n, EventHost.Mix(0x0706050403020100, 0x0f0e0d0c0b0a0908, Bytes(n)), want);
        var game = new TestGame();
        string Group()
        {
            return (string)new Event("blocks", game).Script.Call("tries", "group a");
        }
        string first = Group();
        for (int i = 0; i < 20; i++)
        {
            game.Player = "account" + i;
            Same("the group stays when the account comes", Group(), first);
        }
        // Two phones of one account that was there from the start.
        for (int i = 0; i < 20; i++)
        {
            game = new TestGame { Player = "account" + i };
            first = Group();
            game = new TestGame { Player = "account" + i };
            Same("and is the same on a second phone", Group(), first);
            Same("a server can know it", EventHost.GroupOf(game.Secret, "a", "account" + i, 4) + "", first);
        }
        string end = "";
        try
        {
            new EventHost("a", new TestGame { Player = "1", Secret = "short" });
        }
        catch (ArgumentException x)
        {
            end = x.Message;
        }
        Same("no account without a secret", end.Contains("Secret"), true);

        // Without the clock of a server there is no gift without a name.
        var phone = new EventHost("a", new TestGame());
        Same(
            "no giveItems",
            phone.Functions.ContainsKey("giveItems") + "" + phone.Functions["has"](new object[] { "giveItems" }),
            "FalseFalse"
        );
        end = "";
        try
        {
            var server = new EventHost("a", new TestGame(), new EventRules { ServerClock = 1 });
            server.Begin(
                new JzScript(new Module(File.ReadAllBytes(Path.Combine(folder, "wants.wasm"))), server.Functions)
            );
        }
        catch (InvalidOperationException x)
        {
            end = x.Message;
        }
        Same("a clock that was promised", end.Contains("script.Clock"), true);

        // 300 countings a day, also when the game starts anew.
        game = new TestGame();
        int all = 0;
        for (int start = 0; start < 4; start++)
        {
            var e = new Event("blocks", game);
            for (int minute = 0; minute < 6; minute++)
            {
                e.Script.Call("tries", "track []");
                e.Host.Advance(60000);
            }
            all += game.Look().Split(';').Count(x => x.Contains("tracks"));
        }
        Same("300 countings a day", all, 300);
        new Event("blocks", game, day: 20001).Script.Call("tries", "track []");
        Same("the next day", game.Look().Split(';').Length, 30);
    }

    // What leaves the game: reminders, ads, sharing, a rating, vibration.
    static void Outside()
    {
        var e = new Event("blocks");
        string Do(string what)
        {
            var r = (string)e.Script.Call("tries", what);
            e.Host.Advance(0);
            return r;
        }
        string Heard()
        {
            e.Host.Advance(0);
            return (string)e.Script.Call("what");
        }
        Same("a reminder", Do("remind a 3600 Come back") + e.Game.Look(), "truereminds test/a Come back in 3600");
        Same("two more", Do("remind b 60 B") + Do("remind c 2592000 C"), "truetrue");
        Same("a fourth", Do("remind d 60 D"), "an event has 3 reminders at most");
        Same("the same id takes its place", Do("remind a 60 A"), "true");
        Same(
            "also after a new start",
            (string)new Event("blocks", e.Game).Script.Call("tries", "remind d 60 D"),
            "an event has 3 reminders at most"
        );
        e.Game.Look();
        Same("taken back", Do("remind b 60 ") + e.Game.Look(), "falseforgets test/b");
        Same("makes room", Do("remind d 60 D"), "true");
        e.Host.Advance(61000);
        Same("those that came make room too", Do("remind e 60 E") + Do("remind f 60 F"), "truetrue");
        foreach (string bad in new[] { "59", "2592001", "NaN", "-1" })
            Same("a reminder in " + bad, Do("remind a " + bad + " A").StartsWith("a reminder comes after 60"), true);
        Same("a long one", Do("remind a 60 " + new string('x', 121)), "a reminder has 120 letters at most");
        e = new Event("blocks", new TestGame { Allows = false });
        for (int i = 0; i < 5; i++)
            Same("a player who allows none", Do("remind r" + i + " 60 A"), "false");

        // An ad and a window of the phone open for a touch.
        e = new Event("blocks");
        void Touch()
        {
            Do("show " + shop);
            e.Game.Used("other", "");
            e.Host.Advance(0);
            e.Script.Call("what");
            e.Game.Look();
        }
        Do("ad gift");
        Same("no ad by itself", e.Game.Look() + Heard(), "none");
        Do("share Hello");
        Same("nor a window of the phone", e.Game.Look() + Heard(), "false");
        Touch();
        Do("ad gift");
        Same("an ad after a touch", e.Game.Look() + Heard(), "ad gift");
        Do("ad gift");
        Same("one at a time", e.Game.Look() + Heard(), "none");
        Action<string> ad = e.Game.Ad;
        ad("watched");
        ad("watched");
        Same("watched, once", Heard(), "watched");
        Do("ad gift");
        Same("one for one touch", e.Game.Look() + Heard(), "none");
        Touch();
        Do("ad gift");
        e.Game.Ad("a word of its own");
        Same("another word", Heard(), "none");
        Touch();
        Do("ad gift");
        e.Host.Advance(600000);
        Same("an ad service that never answers", Heard(), "none");
        int all = 3;
        for (int i = 0; i < 20; i++)
        {
            if (i == 5)
                e = new Event("blocks", e.Game);
            Touch();
            Do("ad gift");
            if (e.Game.Look() != "ad gift")
                continue;
            all++;
            e.Game.Ad("closed");
            e.Host.Advance(0);
        }
        Same("ten ads a day, whatever starts anew", all, 10);
        // Counted for the player, and not for each event.
        Same(
            "and for all events together",
            e.Game.Load("_/ads").EndsWith(" 10") && e.Game.Load("test/ads") == null,
            true
        );
        Touch();
        Do("share Hello");
        string shared = e.Game.Look();
        e.Game.Shares(true);
        Same("shares after a touch", shared + Heard(), "shares Hello|true");
        Touch();
        e.Host.Advance(30001);
        Do("share Hello");
        Same("not half a minute later", Heard(), "false");
        Touch();
        Do("shows gem");
        Same("a picture that is not there", e.Game.Look() + Heard(), "load the picture first: gem");

        e = new Event("blocks");
        Do("rate");
        e.Host.Advance(179000);
        Do("rate");
        Same("no rating in the first minutes", e.Game.Look(), "");
        e.Host.Advance(2000);
        Do("rate");
        Do("rate");
        Same("one after them", e.Game.Look(), "rating");
        // The game starts anew, with another event, and 59 days later.
        void Later(int day, string want)
        {
            var game = new TestGame();
            foreach (KeyValuePair<string, string> one in e.Game.Kept)
                game.Kept[one.Key] = one.Value;
            var other = new Event("blocks", game, null, day);
            other.Host.Advance(181000);
            other.Script.Call("tries", "rate");
            Same("a rating on day " + day, game.Look(), want);
            e.Game.Kept["_/rated"] = game.Kept["_/rated"];
        }
        Later(20000 + 59, "");
        Later(20000 + 60, "rating");
        Later(20000 + 61, "");

        // Two seconds of vibration in ten, for all events together.
        e = new Event("blocks");
        var two = new Event("blocks", e.Game);
        for (int i = 0; i < 9; i++)
        {
            Do("vibrate strong");
            two.Script.Call("tries", "vibrate strong");
        }
        Same("four strong ones", e.Game.Look().Split(';').Length, 4);
        e.Host.Advance(9999);
        Do("vibrate light");
        Same("not before ten seconds are over", e.Game.Look(), "");
        e.Host.Advance(1);
        for (int i = 0; i < 90; i++)
            Do("vibrate light");
        Same("then twenty light ones", e.Game.Look().Split(';').Length, 20);

        // Reminders of all events together, and screens.
        e = new Event("blocks");
        Same("three of one event", Do("remind a 60 A") + Do("remind b 60 B") + Do("remind c 60 C"), "truetruetrue");
        two = new Event("blocks", e.Game, name: "two");
        string Two(string what) => (string)two.Script.Call("tries", what);
        Same("three of another", Two("remind a 60 A") + Two("remind b 60 B") + Two("remind c 60 C"), "truetruetrue");
        var three = new Event("blocks", e.Game, name: "three");
        Same("then no more, without an error", three.Script.Call("tries", "remind a 60 A"), "false");
        Same("one is taken back", Two("remind a 60 "), "false");
        Same("and makes room", three.Script.Call("tries", "remind a 60 A"), "true");
        e.Game.Look();
        // The player closed a window of one event: no other one takes its place at once.
        e = new Event("blocks");
        two = new Event("blocks", e.Game, name: "two");
        Do("show " + shop);
        e.Game.Look();
        e.Game.Used("close", "");
        e.Host.Advance(0);
        e.Game.Look();
        two.Script.Call("tries", "show " + shop);
        two.Host.Advance(0);
        Same("some peace from all events", e.Game.Look(), "");
        e.Host.Advance(5000);
        two.Host.Advance(5000);
        Same("and then it opens", e.Game.Look().Length > 0, true);

        // One window for the player, whatever events there are, and it goes with its event.
        var game2 = new TestGame();
        e = new Event("wheel", game2, name: "one");
        two = new Event("message", game2, name: "two");
        e.Open("wheel");
        two.Start("message");
        Same("the window of another event waits", game2.Look(), "");
        two.Go(() => game2.Window(-1));
        two.Host.Advance(1000);
        Same("a while after the first one", game2.Look(), "");
        two.Host.Advance(5000);
        Same("then it comes", game2.Look().StartsWith("window |Thank you for playing!"), true);
        Action<int> late = game2.Window;
        two.Host.End();
        Same("and goes with its event", game2.Look(), "no window");
        e.Host.Advance(0);
        late(0);
        Same("a late touch on it brings nothing", game2.Look() + game2.Bag.Count, "0");
        e = new Event("countdown", game2, null, 20453, "clock");
        e.Script.Call(
            "start",
            "{\"text\":\"soon\",\"until\":\"2026-01-01T00:00:00Z\",\"now\":\"now\",\"minutesAfter\":9}"
        );
        game2.Look();
        e.Host.End();
        e.Host.End();
        Same("a badge goes with its event, once", game2.Look(), "no badge");
        e = new Event("blocks");
        Same("another strength", Do("vibrate long"), "light or strong, and not long");
    }

    // Things in the scene.
    static void Stage()
    {
        var e = new Event("blocks");
        string Do(string what)
        {
            var r = (string)e.Script.Call("tries", what);
            e.Host.Advance(0);
            return r;
        }
        string Heard()
        {
            e.Host.Advance(0);
            return (string)e.Script.Call("what");
        }
        string There()
        {
            return string.Join(",", e.Game.Stage.Values.Select(one => one.Asset));
        }
        Do("put a balloon sky");
        Same("on its way", e.Game.Look() + Heard(), "puts balloon sky");
        Same("not yet there", Do("move a sea 5"), "there is no thing a: wait for put");
        e.Game.Brings(true);
        e.Game.Brings(true);
        Same("there, once", Heard() + There(), "trueballoon");
        Do("move a sea 500");
        Do("play a wave");
        Same("a minute at most", e.Game.Look(), "moves balloon sea in 60; plays balloon wave");
        Action touch = e.Game.Stage.Values.First().Touched;
        touch();
        touch();
        Same("touched, once in a frame", Heard(), "a=");
        touch();
        Same("and again in the next one", Heard(), "a=");
        e.Game.Look();
        Do("ad gift");
        Same("an ad after a touch in the scene", e.Game.Look() + Heard(), "ad gift");
        e.Game.Ad("closed");
        Heard();
        touch();
        Do("away a");
        Same("a touch that is too late", Heard() + There(), "");
        touch();
        Same("and one after it", Heard(), "");
        Do("put a moon sky");
        e.Game.Brings(false);
        Same("no such thing", Heard() + Do("play a wave"), "falsethere is no thing a: wait for put");

        // It is taken away, or another one comes, while it loads.
        Do("put a slow sky");
        Action<bool> slow = e.Game.Brings;
        Do("away a");
        slow(true);
        Same("taken away while it loads", Heard() + There(), "false");
        Do("put a slow sky");
        slow = e.Game.Brings;
        Do("put a fast sky");
        e.Game.Brings(true);
        slow(true);
        Same("the later one stays", Heard() + There(), "true; falsefast");
        Do("play a wave");
        Same("and is the one that moves", e.Game.Look().EndsWith("plays fast wave"), true);
        for (int i = 0; i < 9; i++)
        {
            Do("put t" + i + " t" + i + " sky");
            e.Game.Brings(true);
        }
        Heard();
        Do("put more more sky");
        Same("ten things", Heard(), "an event has 10 things in the scene at most");
        Do("put t1 again sky");
        slow = e.Game.Brings;
        e.Host.End();
        slow(true);
        Same("all go with the event, also one that comes later", There(), "");
        e = new Event("blocks");
        Do("put close a b");
        Same("a name of the host", Heard(), "another id than close, please: it is taken");
        for (int i = 0; i < 20; i++)
            e.Script.Call("tries", "put a a b");
        e.Script.Call("tries", "put a a b");
        Same("twenty in a frame", Heard().Contains("20 times in a frame at most"), true);

        // The template: a balloon, an ad, and once a day.
        e = new Event("balloon");
        Same("the balloon", e.Start("balloon"), "puts balloon sky-left");
        Same("flies", e.Go(() => e.Game.Brings(true)), "moves balloon sky-right in 40");
        Same(
            "caught",
            e.Go(() => e.Game.Stage.Values.First().Touched()),
            "gets 50 gold; takes away balloon; vibrates light; sound coins; reminds test/tomorrow A balloon is over your town again. in 86400; window You caught it!|The balloon had 50 gold on board.||Great,Again, for an ad"
        );
        Same("an ad", e.Go(() => e.Game.Window(1)), "ad balloon");
        Same(
            "again",
            e.Go(() => e.Game.Ad("watched")),
            "gets 50 gold; window You caught it!|50 gold more for you!||Great"
        );
        Same("not twice a day", new Event("balloon", e.Game).Start("balloon"), "");
        Same("tomorrow", new Event("balloon", e.Game, null, 20001).Start("balloon"), "puts balloon sky-left");
    }

    static int Main(string[] a)
    {
        folder = a[0];
        Table();
        Limits();
        Templates();
        Blocks();
        Console.WriteLine("host: " + right + " right, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
