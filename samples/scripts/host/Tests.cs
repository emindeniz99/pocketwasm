// The limits of EventHost, each with something that wants more, and the templates as whole events. run.sh starts it: the folder with the modules.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using EventSample;
using WasmCore;
using WasmCore.Scripts;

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
            string name = "test"
        )
        {
            Game = game ?? new TestGame();
            Host = new EventHost(name, Game, rules);
            Script = new JzScript(
                new Module(File.ReadAllBytes(Path.Combine(folder, module + ".wasm"))),
                Host.Functions,
                new Limits { Fuel = 20000000, Bytes = 16 << 20 }
            );
            Script.Clock = () => (day + 0.5) * 86400000 + Script.Time;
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
        var e = new Event("wants");
        foreach (
            var (what, says) in new[]
            {
                ("pay -1", "no price: -1"),
                ("pay 0.5", "no price: 0.5"),
                ("pay NaN", "no price: NaN"),
                ("pay 1001", "not enough coins"),
                ("pay 10", "ok"),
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
            "pays 10; gets 100 gem; gets 60 gem; gets 1000 gold; gets 1 gem; gets 1 gem"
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
        Same("then another one", e.Try("request /events/d"), "ok");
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

        e = new Event("wants");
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
        Same("offer", e.Start("offer"), "offer weekend-chest for 400, 3600 s");
        Same("asks", e.Go(() => e.Script.Call("touched")), "window |Buy Weekend chest for 400 coins?||Buy,Later");
        Same("stands still", e.Script.IsWaiting, true);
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
                (3, "gets 10 gem"),
                (4, "gets 50 gold"),
                (6, "gets 50 gold"),
            }
        )
        {
            e = new Event("daily", game, null, day);
            e.Start("daily");
            Same("day " + day, e.Go(() => game.Window(0)), gets);
            Same("the same day", new Event("daily", game, null, day).Start("daily"), "");
        }
        var few = new EventRules { RewardsInDay = 0 };
        game = new TestGame();
        foreach (string one in new[] { "daily", "message", "offer" })
        {
            e = new Event(one, game, few, 9, one);
            e.Script.Unhandled = x => { };
            e.Start(one);
            if (one == "offer")
                e.Script.Call("touched");
            e.Go(() => game.Window(0));
            Same(one + " while the game refuses", game.Bag.Count, 0);
            e = new Event(one, game, null, 10, one);
            e.Start(one);
            if (one != "offer")
                e.Go(() => game.Window(0));
            Same(one + " comes the next day", game.Bag.Count > 0, true);
            game.Bag.Clear();
            e = new Event(one, game, null, 10, one);
            e.Start(one);
            Same(one + " and then no more", game.Bag.Count, 0);
        }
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
            else if (field.FieldType == typeof(Dictionary<string, int>))
            {
                count++;
                Same(
                    "the table has " + field.Name,
                    read.RootElement.GetProperty(field.Name).GetRawText(),
                    JsonSerializer.Serialize(field.GetValue(own))
                );
            }
        Same("and nothing else", read.RootElement.EnumerateObject().Count(), count);
    }

    static int Main(string[] a)
    {
        folder = a[0];
        Table();
        Limits();
        Templates();
        Console.WriteLine("host: " + right + " right, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
