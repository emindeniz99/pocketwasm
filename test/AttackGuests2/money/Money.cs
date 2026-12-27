// Money and cheating. money FOLDER KNOWN PART: numbers, phone, clock, files or week. With another word, such as tr-TR, the phone speaks that language. Works in the current folder.
// "Same" says what is so today. A line in known.txt says that it should be otherwise.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using EventSample;
using UnityEngine;
using WasmCore;
using WasmCore.Scripts;
using Module = WasmCore.Module;

static class Money
{
    static string folder;
    static Tests t;

    static Module Read(string name)
    {
        return new Module(File.ReadAllBytes(Path.Combine(folder, name + ".wasm")));
    }

    static string End(Action act)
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

    // ---- an event with its game

    sealed class Event
    {
        public readonly EventHost Host;
        public readonly JzScript Script;
        public double Now;

        public Event(
            IEventGame game,
            double now = 20000,
            EventRules rules = null,
            string module = "money",
            string name = "weekend"
        )
        {
            Now = now;
            Host = new EventHost(name, game, rules ?? new EventRules());
            Script = new JzScript(Read(module), Host.Functions, new Limits { Fuel = 20000000, Bytes = 16 << 20 });
            Script.Clock = () => Now * 86400000;
            Host.Begin(Script);
        }

        public string Try(string what, string id, string text = "")
        {
            string r = (string)Script.Call("tries", what, id, text);
            Host.Advance(1000);
            return r;
        }
    }

    // Ten more rewards in each frame, each with a new name. How many came.
    static int Often(Event e, int frames)
    {
        int n = 0;
        for (int i = 0; i < frames; i++)
            n += int.Parse(e.Try("many", "r" + i + "-", "10").Split(' ')[0]);
        return n;
    }

    static void Numbers()
    {
        // Through EventHost, the host of the sample. All of them in one event: nothing may reach the bag.
        var game = new TestGame();
        var e = new Event(game, rules: new EventRules { ServerClock = 1 });
        int coins = game.Coins;
        foreach (string n in new[] { "-5", "0", "-0", "nan", "inf", "-inf", "1e308", "2^63", "2^32+5", "2.5", "101" })
        {
            t.Check(
                "event: a reward of " + n,
                !e.Try("count", "n" + n.Replace("^", "").Replace(".", "").Replace("+", ""), n).StartsWith("true"),
                "it is given"
            );
            if (n != "0" && n != "-0")
                t.Check(
                    "event: a price of " + n,
                    e.Try("pay", "", n) != "ok" || n == "101" && game.Coins == coins,
                    "it is paid"
                );
            if (n != "0" && n != "-0" && n != "101")
                t.Check("event: an offer for " + n, e.Try("offer", "", n) != "ok", "it is shown");
            if (n != "101")
                t.Check(
                    "event: a draw with shares of " + n,
                    !int.TryParse(e.Try("draw", "d1", n), out _),
                    "it is drawn"
                );
        }
        int place = 0;
        foreach (
            string one in new[]
            {
                "[{\"kind\":\"gem\",\"count\":\"5\"}]",
                "[{\"kind\":\"gem\",\"count\":[5]}]",
                "[{\"kind\":\"gem\",\"count\":true}]",
                "[{\"kind\":\"gem\"}]",
                "[{\"count\":5}]",
                "[null]",
                "null",
                "5",
                "[{\"kind\":\"Gem\",\"count\":5}]",
                "[{\"kind\":\"gem \",\"count\":5}]",
                "[{\"kind\":\"gem\",\"count\":60},{\"kind\":\"gem\",\"count\":60}]",
                "[{\"kind\":\"gem\",\"count\":2147483647},{\"kind\":\"gem\",\"count\":2147483647},{\"kind\":\"gem\",\"count\":7}]",
            }
        )
            t.Check("event: the reward " + one, !e.Try("reward", "j" + place++, one).StartsWith("true"), "it is given");
        t.Same(
            "event: nothing of this reached the player",
            string.Join(", ", game.Bag) + " " + game.Coins,
            " " + coins
        );
        string ended = End(() => new Event(game).Try("many", "m", "10000"));
        t.Same(
            "event: 10,000 rewards in one call",
            game.Bag.Count + ", " + ended,
            "10, WasmTrap: out of fuel: the script took too many steps"
        );
        game = new TestGame();
        t.Same("event: 1,000 rewards in 100 frames", Often(new Event(game), 100) + ", " + game.Bag.Count, "10, 10");

        // Through a class with [Guest]: what the method of the game gets.
        foreach (string engine in new[] { "quickjs", "lua" })
        {
            var mine = new Game();
            var scripts = new ScriptHost().Give(mine);
            Module module = Read(engine);
            Imports imports = scripts.AddTo(new Imports());
            if (engine == "quickjs")
                new Wasi().AddTo(imports, module);
            var limits = new Limits { Fuel = 500000000, Bytes = 64 << 20 };
            var i = new Instance(module, imports, new Store(limits));
            i.Call("_initialize");
            scripts.First(i);
            string dot = engine == "lua" ? ":" : ".";
            string Do(string call)
            {
                mine.Got = "";
                string end = End(() => scripts.Run("game" + dot + call));
                return mine.Got != "" ? mine.Got
                    : end == "" ? "nothing"
                    : "refused";
            }
            string nan = engine == "lua" ? "0/0" : "NaN",
                inf = engine == "lua" ? "math.huge" : "Infinity",
                text = engine + ": ";
            t.Same(text + "int -5 comes, as the page says", Do("pay(-5)"), "pay -5");
            foreach (
                string n in new[]
                {
                    nan,
                    inf,
                    "1e308",
                    "2.5",
                    "9223372036854775808",
                    "4294967301",
                    "\"5\"",
                    "\"many\"",
                    "true",
                    "{}",
                    "",
                }
            )
                t.Same(text + "int " + n, Do("pay(" + n + ")"), "refused");
            foreach (string n in new[] { nan, inf, "1e308", "2.5", "9223372036854775808", "\"5\"" })
                t.Same(text + "long " + n, Do((engine == "lua" ? "payLong(" : "payLong(") + n + ")"), "refused");
            foreach (string n in new[] { "-1", "256", "\"5\"" })
                t.Same(text + "byte " + n, Do("paySmall(" + n + ")"), "refused");
            foreach (string n in new[] { "\"Gold\"", "\"iron\"", "1", "99" })
                t.Same(text + "an enum as " + n, Do("open(" + n + ")"), "refused");
            t.Same(text + "a double as a text", Do("payDouble(\"5\")"), "refused");
            t.Same(text + "a double of 1e308", Do("payDouble(1e308)"), "double 1E+308");
            // NaN is neither below nor above, so the check of the method lets it through. No page says so.
            t.Same(text + "NaN and `price < 0 || price > 100`", Do("payDouble(" + nan + ")"), "double NaN passes");
            var watch = Stopwatch.StartNew();
            scripts.Run(
                engine == "lua"
                    ? "for i = 1, 10000 do game:reward() end"
                    : "for (let i = 0; i < 10000; i++) game.reward()"
            );
            t.Same(text + "10,000 rewards in one call all come: the count is the game's", mine.Rewards, 10000);
            t.Note(
                text
                    + "in "
                    + watch.ElapsedMilliseconds
                    + " ms and "
                    + (limits.Fuel - i.Store.Fuel) / 1000000
                    + " million steps"
            );
        }

        // A plugin that nobody's tool made: the same class, and plain Imports.
        var direct = new Game();
        int rewards = 0;
        double price = 0;
        int reward = 0;
        Imports plain = direct.AddTo(new Imports(), new GuestHost());
        plain.Add("game", "reward", "i:", c =>
        {
            reward = c.Int(0);
            rewards++;
            return 0;
        });
        plain.Add("game", "price", "d:", c =>
        {
            price = c.Double(0);
            return 0;
        });
        var raw = new Instance(Read("raw"), plain, new Store(new Limits { Fuel = 500000000 }));
        string Gets(string function, long n)
        {
            direct.Got = "";
            string end = End(() => raw.Call(function, n));
            return direct.Got != "" ? direct.Got
                : end == "" ? "nothing"
                : "refused";
        }
        t.Same("plugin: int -5 comes", Gets("pay", -5), "pay -5");
        t.Same("plugin: long 2^63 comes as the smallest", Gets("long", long.MinValue), "long -9223372036854775808");
        t.Same("plugin: NaN and `price < 0 || price > 100`", Gets("double", Bits.Of(double.NaN)), "double NaN passes");
        // As the Component Model says it: the lowest eight bits.
        t.Same("plugin: a byte of 300", Gets("small", 300), "small 44");
        t.Same("plugin: an enum of 99", Gets("open", 99), "refused");
        raw.Call("mine", 10000);
        t.Same("plugin: 10,000 rewards in one call all come", direct.Rewards, 10000);
        raw.Call("reward", -5);
        raw.Call("price", Bits.Of(double.NaN));
        t.Same("imports: -5 and NaN come as they are", reward + " " + double.IsNaN(price), "-5 True");
        rewards = 0;
        raw.Call("many", 10000);
        t.Same("imports: 10,000 rewards in one call all come", rewards, 10000);
    }

    // ---- a phone with the sample's own classes

    static int phones;
    static DemoGame demo;

    // The app ends, and lets its folder go: nobody else gets into it before.
    static void Ends()
    {
        FieldInfo files = typeof(UnityGame).GetField("files", BindingFlags.Static | BindingFlags.NonPublic);
        ((WasmCore.Services)files.GetValue(null))?.Close();
        files.SetValue(null, null);
    }

    static void Restart()
    {
        Ends();
        (
            (Dictionary<string, string>)
                typeof(UnityGame).GetField("texts", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null)
        ).Clear();
        demo = new DemoGame();
        typeof(DemoGame).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(demo, null);
    }

    static string NewPhone()
    {
        Application.persistentDataPath = Path.GetFullPath("phone" + phones++);
        Directory.CreateDirectory(Application.persistentDataPath);
        Restart();
        return Application.persistentDataPath;
    }

    static int Gems
    {
        get
        {
            var owned = (Owned)
                typeof(DemoGame).GetField("owned", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(demo);
            return owned.bag.Where(one => one.EndsWith("gem")).Sum(one => int.Parse(one.Split(' ')[0]));
        }
    }

    static string Reward(IEventGame game, string id, int count = 5)
    {
        return new Event(game).Try("count", id, count + "");
    }

    static void Copy(string from, string to)
    {
        foreach (string one in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            string at = to + one.Substring(from.Length);
            Directory.CreateDirectory(Path.GetDirectoryName(at));
            File.Copy(one, at, true);
        }
    }

    // A game whose server has the player, and whose phone has what the event keeps, as UnityGame does it.
    sealed class Account
    {
        public readonly TestGame Server = new TestGame();

        // Two phones of the player: one bag, one list of givings, and files of their own.
        public TestGame Phone()
        {
            var phone = new TestGame();
            typeof(TestGame).GetField("Known").SetValue(phone, Server.Known);
            typeof(TestGame).GetField("Bag").SetValue(phone, Server.Bag);
            return phone;
        }
    }

    static void Phone()
    {
        // With the means of the game: a file has a sum and no secret, so a player can write one.
        NewPhone();
        Reward(demo, "a");
        t.Same("a reward comes once", Reward(demo, "a") + " " + Gems, "false 5");
        string given = demo.Load("weekend/given");
        t.Note("a file of the event: " + given);

        demo.Save(
            "weekend/given",
            "{\"day\":20000,\"inDay\":1,\"giving\":\"weekend/reward/x\",\"ids\":[],\"open\":[{\"kind\":\"gem\",\"count\":1000000}]}"
        );
        Restart();
        // To refuse the file is as good as to give no more than the rules allow.
        End(() => new Event(demo));
        t.Check(
            "a file that says that a million gems are on their way",
            Gems <= 105,
            Gems + " gems: Begin gives what stands there and looks at no rule"
        );

        NewPhone();
        Reward(demo, "a");
        demo.Save(
            "weekend/given",
            "{\"day\":20000,\"inDay\":-1000000,\"giving\":\"weekend/reward/x\",\"ids\":[],\"open\":[]}"
        );
        Restart();
        int day = Often(new Event(demo), 20);
        t.Check(
            "a file that counts from minus a million",
            day <= 10,
            day + " rewards in one day, and the rule says 10"
        );

        // Yesterday's file of the event, again and again, with the bag of today.
        NewPhone();
        Reward(demo, "a");
        string yesterday = demo.Load("weekend/given");
        for (int i = 0; i < 20; i++)
        {
            Reward(demo, "b");
            Reward(demo, "c");
            demo.Save("weekend/given", yesterday);
            Restart();
        }
        t.Check(
            "yesterday's file of the event 20 times, with today's bag",
            Gems <= 15,
            Gems + " gems and not 15: DemoGame remembers only the last giving of an event"
        );

        // The bag itself.
        demo.Save("demo.player", "{\"coins\":2000000000,\"bag\":[],\"bought\":[],\"given\":[]}");
        Restart();
        t.Same("a bag that the player wrote is taken: the page of the class says so", demo.Coins, 2000000000);

        // Another player's folder, and another game's.
        string rich = NewPhone();
        demo.gameId = "game-a";
        Reward(demo, "a", 100);
        string other = NewPhone();
        Ends();
        Copy(rich, other);
        Restart();
        demo.gameId = "game-b";
        t.Same("the files of another player and game are taken", Gems, 100);

        // Cut and damaged: the sum notices, and then there is no file.
        foreach (string how in new[] { "cut", "damaged" })
        {
            string phone = NewPhone();
            Reward(demo, "a");
            Ends();
            int files = 0;
            foreach (string f in Directory.GetFiles(phone, "*", SearchOption.AllDirectories))
            {
                byte[] b = File.ReadAllBytes(f);
                if (b.Length == 0)
                    continue;
                files++;
                if (how == "cut")
                    File.WriteAllBytes(f, b.Take(b.Length / 2).ToArray());
                else
                {
                    b[b.Length / 2] ^= 1;
                    File.WriteAllBytes(f, b);
                }
            }
            string end = End(() =>
            {
                Restart();
                Reward(demo, "a");
            });
            t.Check("all files " + how, end == "", end);
            t.Note(
                files
                    + " files "
                    + how
                    + ": the player has "
                    + Gems
                    + " gems after the same reward, and "
                    + demo.Coins
                    + " coins"
            );
        }

        // Two players on one phone, as brother and sister.
        NewPhone();
        var ada = new Known("ada");
        string first = Reward(ada, "welcome");
        var bob = new Known("bob");
        string second = Reward(bob, "welcome");
        t.Check(
            "the second player on one phone gets a reward too",
            first == "true" && second == "true",
            first + " and " + second + ": the files of UnityGame do not carry the player"
        );
        t.Same("and the first one has theirs still", Reward(new Known("ada"), "welcome"), "false");

        // Two phones of one player, and a server that has the bag and knows each giving.
        var account = new Account();
        TestGame p1 = account.Phone(),
            p2 = account.Phone();
        string says = Reward(p1, "a") + " " + Reward(p2, "b", 7);
        t.Check(
            "two phones of an honest player, each with another reward",
            account.Server.Bag.Count == 2,
            says + " for the script, and the player has: " + string.Join(", ", account.Server.Bag) + ""
        );
        account = new Account();
        p1 = account.Phone();
        p2 = account.Phone();
        Reward(p1, "a");
        Reward(p1, "b");
        Reward(p2, "b");
        Reward(p2, "a");
        t.Same("two phones and the same two rewards: each comes once in the end", account.Server.Bag.Count, 2);
        // A new phone: nothing in its files, all on the server.
        account = new Account();
        Reward(account.Phone(), "a");
        string again = Reward(account.Phone(), "c", 9);
        t.Check(
            "a new phone with a new reward",
            account.Server.Bag.Contains("9 gem"),
            again + " for the script, and nothing comes"
        );

        // A gift without a name is another one on each phone.
        account = new Account();
        var server = new EventRules { ServerClock = 1 };
        foreach (int i in new[] { 1, 2 })
            new Event(account.Phone(), 20000, server, "items").Try(
                "items",
                "",
                "[{\"kind\":\"gem\",\"count\":" + i + "}]"
            );
        t.Same("two phones and a gift without a name", string.Join(", ", account.Server.Bag), "1 gem, 2 gem");

        // What the event keeps is on the server too.
        account = new Account();
        p1 = account.Phone();
        p2 = account.Phone();
        typeof(TestGame).GetField("Kept").SetValue(p2, p1.Kept);
        Reward(p1, "a");
        Reward(p2, "a");
        Reward(p2, "b", 7);
        t.Same(
            "two phones whose Load and Save go to the server",
            string.Join(", ", account.Server.Bag),
            "5 gem, 7 gem"
        );

        // Answers of the server.
        var game = new TestGame();
        var e = new Event(game);
        e.Try("server", "won");
        Action<int, string> reply = game.Reply;
        reply(200, "[{\"kind\":\"gem\",\"count\":50}]");
        reply(200, "[{\"kind\":\"gem\",\"count\":50}]");
        e.Host.Advance(1);
        e.Try("server", "won");
        game.Reply(200, "[{\"kind\":\"gem\",\"count\":50}]");
        e.Host.Advance(1);
        t.Same("an answer that comes twice, and the same question again", string.Join(", ", game.Bag), "50 gem");
        e.Try("server", "won2");
        game.Reply(200, "[{\"kind\":\"gem\",\"count\":1000000}]");
        e.Host.Advance(1);
        t.Same(
            "an answer of a proxy with a million gems",
            game.Bag.Count + ", " + (string)e.Script.Call("said"),
            "1, an event cannot give 1000000 gem"
        );
        e.Try("server", "won3");
        game.Reply(200, "[{\"kind\":\"gem\",\"count\":100}]");
        e.Host.Advance(1);
        t.Same("an answer of a proxy with what the rules allow comes", game.Bag.Count, 2);
        e.Try("server", "won4");
        e.Host.Advance(3600000);
        game.Reply(200, "[{\"kind\":\"gem\",\"count\":1}]");
        e.Host.Advance(1);
        t.Same("an answer after an hour comes", game.Bag.Count, 3);
        e.Try("server", "won5");
        e.Host.End();
        string late = End(() => game.Reply(200, "[{\"kind\":\"gem\",\"count\":1}]"));
        t.Same("an answer after the end of the event goes nowhere", late + game.Bag.Count, "3");
        // Each line of a request that a game could add to: none.
        ada = new Known("ada") { server = "https://example.com" };
        ada.Request("/events/taken", "{}", 100, (status, text) => { });
        t.Same("a game can say who asks, without a change in UnityGame", ada.Asked, 1);
    }

    sealed class Known : Bare
    {
        readonly string who;
        public int Asked;

        protected override void Before(UnityEngine.Networking.UnityWebRequest request)
        {
            request.SetRequestHeader("Authorization", "Bearer " + who);
            Asked++;
        }

        public Known(string who)
        {
            this.who = who;
        }

        public override string Player
        {
            get { return who; }
        }
        public override string Secret
        {
            get { return "sixteen-letters-or-more"; }
        }
    }

    // UnityGame with what a game has to write, and no more.
    class Bare : UnityGame
    {
        public readonly List<string> Bag = new List<string>();
        public override string PlayerName
        {
            get { return "x"; }
        }
        public override int Level
        {
            get { return 12; }
        }
        public override int Coins
        {
            get { return 1000; }
        }
        public override string[] Bought
        {
            get { return new string[0]; }
        }

        public override void Pay(int price) { }

        public override void AskToPay(int price, Action<bool> answer) { }

        public override void Give(string giving, EventSample.Item[] items)
        {
            Bag.Add(giving);
        }

        public override void Sold(string offer) { }

        public override void ShowOffer(string eventName, Offer offer, double secondsLeft) { }

        public override void HideOffer(string eventName, string id) { }

        public override void ShowBadge(string eventName, string text, double secondsLeft) { }

        public override void HideBadge(string eventName) { }

        public override void ShowWindow(string eventName, WindowContent content, Action<int> answer) { }
    }

    // ---- clocks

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

    // One start of the game with a template: takes what there is. Whether something came.
    static bool Visit(TestGame game, string template, double day)
    {
        int before = game.Bag.Count;
        game.Window = null;
        int place = 0;
        var e = new Event(game, day, module: template, name: template);
        e.Script.Call("start", Defaults(template));
        for (int i = 0; i < 12; i++)
        {
            e.Host.Advance(1);
            game.Picture?.Invoke(true);
            game.Picture = null;
            e.Host.Advance(1);
            Action<int> window = game.Window;
            game.Window = null;
            string[] buttons = game.Happened.FindLast(one => one.StartsWith("window "))?.Split('|')[3].Split(',')
                ?? new string[0];
            // The hunt wants the right place: one after the other, with "again" between them.
            window?.Invoke(buttons.Length > 1 ? place++ % buttons.Length : 0);
        }
        e.Host.End();
        return game.Bag.Count > before;
    }

    static void Clock()
    {
        foreach (string template in new[] { "daily", "wheel", "hunt" })
        {
            var game = new TestGame();
            t.Check(template + ": a reward on the first day", Visit(game, template, 20000));
            t.Same(template + ": the same day again", Visit(game, template, 20000), false);
            t.Same(template + ": the clock an hour before", Visit(game, template, 19999.9), false);
            // The honest one: the clock of the phone, or of the server, was a year ahead for one start.
            Visit(game, template, 20365);
            bool next = Visit(game, template, 20001),
                week = Visit(game, template, 20007);
            t.Check(
                template + ": the days after a clock that was a year ahead for one start",
                next || week,
                "nothing for a year, and no word of it"
            );
            // The one who turns it: a day more at each start.
            game = new TestGame();
            int got = 0;
            for (int i = 0; i < 30; i++)
                got += Visit(game, template, 20000 + i) ? 1 : 0;
            t.Note(template + ": " + got + " rewards for 30 days that a player turned in a minute");
        }

        // Gifts without a name need the clock of a server.
        var rules = new EventRules { ServerClock = 1 };
        var g = new TestGame();
        string gift = "[{\"kind\":\"gem\",\"count\":1}]";
        int Gifts(double day)
        {
            var e = new Event(g, day, rules, "items");
            int n = 0;
            while (e.Try("items", "", gift) == "ok")
                n++;
            return n;
        }
        t.Same(
            "gifts of a day, the day before, and the day again",
            Gifts(20000) + " " + Gifts(19999) + " " + Gifts(20000),
            "10 0 0"
        );
        t.Same("and the next day", Gifts(20001), 10);
        Gifts(20365);
        t.Check(
            "gifts after the server said a wrong year once",
            Gifts(20002) > 0,
            "none for a year: the day only grows"
        );

        // Whose time it is.
        NewPhone();
        var phone = new Clocked { Own = 20000 * 86400000.0 };
        var about = new About { begins = "2024-10-05T00:00:00Z", ends = "2024-10-06T00:00:00Z" };
        t.Same("an event of 5 October 2024 on 4 October, by the phone", about.IsOn(phone.Now), false);
        phone.Own += 86400000;
        t.Same(
            "the player turns the clock, and no server has spoken: it is on",
            about.IsOn(phone.Now) + " " + phone.HasServerTime,
            "True False"
        );
        foreach (string n in new[] { "NaN", "Infinity" })
        {
            var bad = new TestGame();
            var e = new Event(bad, double.Parse(n, CultureInfo.InvariantCulture));
            string end = End(() => Often(e, 20));
            t.Check("a clock that says " + n, bad.Bag.Count <= 10, bad.Bag.Count + " gifts in a day " + end);
        }
    }

    sealed class Clocked : Bare
    {
        public double Own;
        protected override double OwnClock
        {
            get { return Own; }
        }
    }

    // ---- modules, saved starts and saved states

    static byte[] Fixed(byte[] file, Action<byte[]> change)
    {
        // As a player does it: change, and compute the sum anew. The sum is in the source, which is open.
        var b = (byte[])file.Clone();
        change(b);
        MethodInfo sum = typeof(Module)
            .Assembly.GetType("WasmCore.Reader")
            .GetMethod("Sum", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        BitConverter.GetBytes((int)sum.Invoke(null, new object[] { b, b.Length - 4 })).CopyTo(b, b.Length - 4);
        return b;
    }

    static string Place(string at)
    {
        return File.Exists(at + ".0") ? at + ".0" : at + ".1";
    }

    static Imports Plain()
    {
        return new Game()
            .AddTo(new Imports(), new GuestHost())
            .Add("game", "reward", "i:", c => 0)
            .Add("game", "price", "d:", c => 0);
    }

    static void Files()
    {
        byte[] key = Convert.FromBase64String(File.ReadAllText(Path.Combine(folder, "key.txt")).Trim()),
            one = File.ReadAllBytes(Path.Combine(folder, "shop1.wasm")),
            two = File.ReadAllBytes(Path.Combine(folder, "shop2.wasm")),
            quiz = File.ReadAllBytes(Path.Combine(folder, "quiz1.wasm"));
        string at = Path.GetFullPath("kept");
        Directory.CreateDirectory(at);
        Loader New()
        {
            return new Loader(at, Signature.Of(key));
        }
        string Found(int lowest)
        {
            try
            {
                return New().Find("shop", lowest) == null ? "none" : "taken";
            }
            catch (Exception e)
            {
                return e.GetType().Name;
            }
        }
        New().Keep("shop", 1, one);
        byte[] old = File.ReadAllBytes(Place(at + "/shop"));
        New().Keep("shop", 2, two);
        // The version before stays beside it. Here only the new one counts.
        File.Delete(Place(at + "/shop"));
        string path = Place(at + "/shop");
        byte[] good = File.ReadAllBytes(path);
        t.Same("module: as it was kept", Found(1), "taken");
        File.WriteAllBytes(path, good.Take(good.Length - 9).ToArray());
        t.Same("module: cut", Found(1), "none");
        int taken = 0,
            other = 0;
        for (int i = 0; i < good.Length - 4; i++)
        {
            File.WriteAllBytes(path, Fixed(good, b => b[i] ^= 4));
            string found = Found(1);
            // The mark that the validator saw it is the one field that the signature does not cover.
            if (found == "taken" && (i < good.Length - 8 || i >= good.Length - 4))
                taken++;
            else if (found != "none" && found != "taken")
                other++;
        }
        t.Same(
            "module: each byte changed, and the sum made right",
            taken + " taken, " + other + " exceptions",
            "0 taken, 0 exceptions"
        );
        File.WriteAllBytes(
            path,
            Fixed(good.Take(8).Concat(quiz).Concat(good.Skip(good.Length - 12)).ToArray(), b =>
                BitConverter.GetBytes(b.Length).CopyTo(b, 4)
            )
        );
        t.Same("module: another one of the same key under this name", Found(1), "none");
        File.WriteAllBytes(path, old);
        t.Same("module: yesterday's, when the game asks for version 2 or later", Found(2), "none");
        t.Same("module: yesterday's, when the game asks for version 1 or later, comes back", Found(1), "taken");
        // Two games of one team with one key.
        t.Same("module: that of another game with the same key and name is taken", Found(1), "taken");

        // Without a check: a file that says that the validator has seen it.
        var random = new Random(1);
        byte[] plain = File.ReadAllBytes(Path.Combine(folder, "raw.wasm"));
        new Loader(at, null).Keep("free", 1, plain);
        path = Place(at + "/free");
        good = File.ReadAllBytes(path);
        var ends = new Dictionary<string, int>();
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 6000; i++)
        {
            File.WriteAllBytes(path, Fixed(good, b =>
                {
                    for (int k = random.Next(1, 4); k > 0; k--)
                        b[8 + random.Next(plain.Length)] = (byte)random.Next(256);
                }));
            string end = "runs";
            try
            {
                Module m = new Loader(at, null).Find("free");
                if (m == null)
                    end = "none";
                else
                {
                    var i2 = new Instance(m, Plain(), new Store(new Limits { Fuel = 100000, Bytes = 1 << 20 }));
                    foreach (string f in new[] { "earn", "gold", "pay", "double", "many" })
                        if (i2.Export(f) is Function g)
                            g.Call(g.Signature[0] == ':' ? new long[0] : new long[] { 3 });
                }
            }
            catch (WasmTrap)
            {
                end = "a trap";
            }
            catch (Exception e)
            {
                end = e.GetType().Name + " " + e.Message.Split('\n')[0];
            }
            ends[end] = ends.TryGetValue(end, out int n) ? n + 1 : 1;
        }
        t.Check(
            "module: 6,000 changed files with the mark of the validator end in a trap or run",
            ends.Keys.All(x => x == "runs" || x == "none" || x == "a trap" || x.StartsWith("ArgumentException")),
            string.Join(", ", ends.Select(x => x.Value + " " + x.Key))
        );
        t.Note(string.Join(", ", ends.Select(x => x.Value + " " + x.Key)) + ", " + watch.ElapsedMilliseconds + " ms");

        // A saved state with more gold.
        Module raw = Read("raw");
        var a = new Instance(raw, Plain());
        a.Call("earn", 1234567);
        byte[] state = a.Save();
        int gold = -1;
        for (int i = 0; i + 4 <= state.Length; i++)
            if (BitConverter.ToInt32(state, i) == 1234567)
                gold = i;
        BitConverter.GetBytes(2000000000).CopyTo(state, gold);
        long has = -1;
        string says = End(() => has = Instance.Continue(state, raw, Plain()).Call("gold"));
        t.Same("state: one with more gold is taken", has + says, "2000000000");
        a.Call("earn", 1);
        byte[] today = a.Save(),
            yesterday = new Instance(raw, Plain()).Save();
        a.Restore(yesterday);
        t.Same("state: yesterday's is taken", a.Call("gold"), 0);
        t.Check(
            "state: of another module",
            End(() => Instance.Continue(today, Read("lua"), new ScriptHost().Give(new Game()).AddTo(new Imports())))
                .StartsWith("WasmTrap")
        );

        // A saved start: that of another player or game with the same module and number.
        string Starts(string name, int version, int first)
        {
            var saved = new SavedStart(at + "/" + name, version);
            long n = saved.Start(raw, Plain(), () => new Store(new Limits()), x => x.Call("earn", first)).Call("gold");
            return n + (saved.WasSaved ? " from the file" : "");
        }
        Starts("mine", 1, 5);
        Starts("theirs", 1, 700);
        File.WriteAllBytes(Place(at + "/mine"), File.ReadAllBytes(Place(at + "/theirs")));
        t.Same("saved start: that of another player or game is taken", Starts("mine", 1, 5), "700 from the file");
        t.Same("saved start: of another version is not", Starts("mine", 2, 5), "5");
        good = File.ReadAllBytes(Place(at + "/mine"));
        path = Place(at + "/mine");
        ends.Clear();
        for (int i = 0; i < 3000; i++)
        {
            File.WriteAllBytes(
                path,
                Fixed(good, b => b[8 + random.Next(Math.Min(b.Length - 20, 400))] = (byte)random.Next(256))
            );
            string end = End(() => Starts("mine", 2, 5));
            ends[end] = ends.TryGetValue(end, out int n) ? n + 1 : 1;
        }
        t.Check(
            "saved start: 3,000 changed files with a right sum start all the same",
            ends.Keys.All(x => x == ""),
            string.Join(", ", ends.Select(x => x.Value + " " + x.Key))
        );
    }

    // ---- the first week of a team with the events: ordinary things in another order

    // A game that is started again in the editor without a new domain: the static fields stay.
    static DemoGame Play()
    {
        // Nobody may count on the collector to let the files go: it comes when it likes.
        object before = typeof(UnityGame)
            .GetField("files", BindingFlags.Static | BindingFlags.NonPublic)
            .GetValue(null);
        // What Unity calls all the same.
        foreach (MethodInfo m in typeof(UnityGame).GetMethods(BindingFlags.Static | BindingFlags.NonPublic))
            if (m.IsDefined(typeof(RuntimeInitializeOnLoadMethodAttribute)))
                m.Invoke(null, null);
        demo = new DemoGame();
        typeof(DemoGame).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(demo, null);
        GC.KeepAlive(before);
        return demo;
    }

    static void Serve(string name, bool isSlow)
    {
        byte[] wasm = File.ReadAllBytes(Path.Combine(folder, "daily.wasm"));
        string sum;
        using (var sha = System.Security.Cryptography.SHA256.Create())
            sum = BitConverter.ToString(sha.ComputeHash(wasm)).Replace("-", "").ToLowerInvariant();
        string order = JsonSerializer.Serialize(
            new
            {
                name,
                version = 1,
                serial = 1,
                startIs = "json",
                start = Defaults("daily"),
                module = new { file = "daily.1.wasm", sha256 = sum },
                functions = (string[])null,
            }
        );
        byte[] all = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { list = new[] { new { name, order } } }));
        UnityEngine.Networking.UnityWebRequest.Server = url => url.EndsWith(".json") ? all : wasm;
    }

    static void Week()
    {
        // Who tries an event deletes its saves and presses Play again.
        NewPhone();
        Reward(demo, "welcome");
        t.Same("Play again: the reward is not given twice", Reward(Play(), "welcome") + " " + Gems, "false 5");
        Directory.Delete(Path.Combine(Application.persistentDataPath, "events"), true);
        string again = "";
        string end = End(() => again = Reward(Play(), "welcome"));
        t.Check(
            "the saves deleted, and Play without a new domain",
            end == "" && again == "true" && Gems == 5,
            end + again + ", " + Gems + " gems: the static fields of UnityGame still have what was deleted"
        );
        Restart();
        t.Same("with a new domain", Reward(demo, "welcome"), "false");

        // The object of the game is switched off for a moment, such as by a menu, while the events are asked for.
        Serve("weekend", false);
        foreach (string when in new[] { "nothing", "all.json", "the module" })
        {
            NewPhone();
            Time.realtimeSinceStartup = 0;
            var events = new UnityEvents(demo, "https://example.com/events/", Application.persistentDataPath);
            events.Look();
            if (when == "the module")
                demo.Step();
            t.Same("something is on its way: " + when, demo.Running.Count, 1);
            // Unity ends each coroutine of an object that is switched off.
            if (when != "nothing")
                demo.Running.Clear();
            for (int i = 1; i <= 5; i++)
            {
                Time.realtimeSinceStartup = 300 * i;
                events.Look();
                for (int k = 0; k < 10; k++)
                    demo.Step();
                events.Advance(16);
            }
            t.Check(
                "the events after the game's object was off while " + when + " came",
                events.Open.Length == 1,
                "25 minutes and five looks later there is none, and no line says so"
            );
        }

        // Two events after each other with DemoGame, as somebody tries them.
        NewPhone();
        string order = JsonSerializer.Serialize(
            new
            {
                name = "daily",
                version = 1,
                functions = (string[])null,
                startIs = "json",
                start = Defaults("daily"),
            }
        );
        demo.anyTime = true;
        demo.Begin(Read("daily"), order);
        var first = (EventHost)
            typeof(DemoGame).GetField("host", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(demo);
        demo.Begin(Read("daily"), order);
        t.Check(
            "Begin while an event is open ends that one",
            (bool)typeof(EventHost).GetField("isOver", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(first),
            "both live, and the first one gets no frame any more"
        );

        // Numbers of files and messages in the language of the phone.
        NewPhone();
        string half = new Event(demo).Try("pay", "", "2.5");
        t.Same("a price of a half, for the script", half, "no price: 2.5");
        t.Same("days since the first start", demo.Facts.days, 0);
        Restart();
        t.Same("and after a new start", demo.Facts.days, 0);
    }

    static int Main(string[] a)
    {
        folder = a[0];
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture =
            a.Length > 3 ? CultureInfo.GetCultureInfo(a[3]) : CultureInfo.InvariantCulture;
        t = new Tests(a[1], "money-" + a[2]);
        if (a[2] == "numbers")
            Numbers();
        else if (a[2] == "phone")
            Phone();
        else if (a[2] == "clock")
            Clock();
        else if (a[2] == "week")
            Week();
        else
            Files();
        return t.Done();
    }
}
