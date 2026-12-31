// samples/scripts/host, which a game copies: host KNOWN MODULES FOLDER. The game is one of this file, or UnityGame and DemoGame on HostStub.cs. "reward FOLDER ID" gives one reward and ends, for kills.sh.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using EventSample;
using PocketWasm;
using PocketWasm.Scripts;
using UnityEngine;
using UnityEngine.Networking;
using Item = EventSample.Item;
using Module = PocketWasm.Module;
#if !MONO && !IL2CPP
using System.Text.Json;
#endif

static class HostPart
{
    static Tests t;
    static string modules;

    // Answers at once where a game may, and counts.
    sealed class Game : IEventGame
    {
        public readonly Dictionary<string, string> Kept = new Dictionary<string, string>();
        public readonly List<string> Bag = new List<string>(),
            Sales = new List<string>(),
            Paths = new List<string>();
        public readonly List<Action<int>> Windows = new List<Action<int>>();
        public Offer Shown;
        public double Left;
        public int Writes,
            Reads,
            Finds,
            Offers;
        public string PlayerName
        {
            get { return "A"; }
        }

        public string NameOf(Item[] items)
        {
            return string.Join(", ", Array.ConvertAll(items, one => one.count + " " + one.kind));
        }

        public int Level
        {
            get { return 12; }
        }
        public int Coins { get; set; } = 1000;
        public string[] Bought
        {
            get { return Sales.ToArray(); }
        }

        public void Pay(int price)
        {
            Coins -= price;
        }

        public void AskToPay(int price, Action<bool> answer)
        {
            answer(true);
        }

        public void Give(string giving, Item[] items)
        {
            foreach (Item item in items)
                Bag.Add(item.count + " " + item.kind);
        }

        public void Sold(string offer)
        {
            Sales.Add(offer);
        }

        public void ShowOffer(string eventName, Offer offer, double secondsLeft)
        {
            Shown = offer;
            Left = secondsLeft;
            Offers++;
        }

        public void HideOffer(string eventName, string id)
        {
            Shown = null;
        }

        public void ShowBadge(string eventName, string text, double secondsLeft) { }

        public void HideBadge(string eventName) { }

        public void ShowWindow(string eventName, WindowContent content, Action<int> answer)
        {
            if (content != null)
                Windows.Add(answer);
        }

        public string Load(string key)
        {
            Reads++;
            return Kept.TryGetValue(key, out string text) ? text : null;
        }

        public void Save(string key, string text)
        {
            Writes++;
            Kept[key] = text;
        }

        public string Setting(string name)
        {
            return null;
        }

        public void Request(string path, string body, int most, Action<int, string> answer)
        {
            Paths.Add(path);
            answer(200, "");
        }

        public void LoadPicture(string name, Action<bool> answer)
        {
            answer(true);
        }

        public void DropPicture(string name) { }

        public void PlaySound(string name) { }

        public void PlayEffect(string name) { }

        public void FindProducts(string[] ids, Action<Product[]> answer)
        {
            Finds++;
            answer(Array.ConvertAll(ids, id => new Product
                {
                    id = id,
                    title = "A product with the name " + id,
                    price = "₺49,99",
                }));
        }

        public void Buy(string id, Action<string> answer)
        {
            answer("cancelled");
        }

        public T Read<T>(string json)
        {
            return JsonUtility.FromJson<T>(json);
        }

        public string Write<T>(T value)
        {
            return JsonUtility.ToJson(value);
        }
    }

    // The game of UnityGame.cs with windows that nobody sees.
    sealed class Phone : UnityGame
    {
        public readonly List<string> Bag = new List<string>();
        public override string PlayerName
        {
            get { return "A"; }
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

        /// <summary>For cut.sh: what the player has, on the disk, with the name of each giving, as a careful game does.</summary>
        public string Saved;

        public override void Give(string giving, Item[] items)
        {
            if (Saved != null)
            {
                if (File.Exists(Saved) && Array.IndexOf(File.ReadAllLines(Saved), giving) >= 0)
                    return;
                File.AppendAllText(Saved, giving + "\n");
            }
            foreach (Item item in items)
                Bag.Add(item.count + " " + item.kind);
        }

        public override void Sold(string offer) { }

        public override void ShowOffer(string eventName, Offer offer, double secondsLeft) { }

        public override void HideOffer(string eventName, string id) { }

        public override void ShowBadge(string eventName, string text, double secondsLeft) { }

        public override void HideBadge(string eventName) { }

        public override void ShowWindow(string eventName, WindowContent content, Action<int> answer) { }
    }

    sealed class Event
    {
        public readonly EventHost Host;
        public readonly JzScript Script;

        public Event(string module, IEventGame game, string name = "weekend", int day = 20000)
        {
            Host = new EventHost(name, game, new EventRules { ServerClock = 1 });
            // As DemoGame makes it.
            Script = new JzScript(
                new Module(File.ReadAllBytes(Path.Combine(modules, module + ".wasm"))),
                Host.Functions,
                new Limits { Fuel = 20000000, Bytes = 16 << 20 }
            );
            Script.Clock = () => day * 86400000.0;
            Script.Unhandled = e => Host.Failed(e);
            Host.Begin(Script);
        }

        public object Call(string name, params object[] a)
        {
            return Script.Call(name, a);
        }

        public void Frame(double ms = 16)
        {
            Host.Advance(ms);
        }
    }

    // What UnityGame promises about its files, whatever keeps them.
    static void Kept()
    {
        var phone = new Phone();
        string folder = Path.Combine(Application.persistentDataPath, "events");
        void Again()
        {
            typeof(UnityGame).GetMethod("Forget", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        }
        string[] keys = { "a/b", "a-2fb", "a_b", "A/b", "ab", "con", "nul/saved", "Ay\u015fe", "..", "../up", "", " " };
        foreach (string key in keys)
            phone.Save(key, "of " + key);
        Again();
        t.Same("every key has a file of its own", string.Join("|", keys.Where(k => phone.Load(k) != "of " + k)), "");
        t.Check(
            "and none is outside of the folder",
            !File.Exists(Path.Combine(Application.persistentDataPath, "up.0"))
                && Directory.GetFiles(folder).All(one => one.All(c => c < 127)),
            ""
        );
        foreach (string text in new[] { "", "\0", "\ud83d\ude00 \u015f", new string('x', 3000000) })
        {
            phone.Save("text", text);
            Again();
            t.Check("a text of " + text.Length + " letters comes back", phone.Load("text") == text);
        }

        // One save after the other, and then the newest is damaged.
        for (int i = 1; i <= 5; i++)
            phone.Save("five", i + "");
        Again();
        t.Same("the last of five saves", phone.Load("five"), "5");
        string[] both = Directory.GetFiles(folder, "key-five.*");
        t.Same("two files for a key", both.Length, 2);
        string newest = both.First(one => System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(one)).Contains("t5"));
        byte[] whole = File.ReadAllBytes(newest);
        File.WriteAllBytes(newest, whole.Take(whole.Length - 3).ToArray());
        Again();
        t.Same("the newest file is damaged: the one before", phone.Load("five"), "4");
        phone.Save("five", "6");
        Again();
        t.Same("and the next save counts", phone.Load("five"), "6");

        // Another program has the file open: that is no player who has nothing yet.
        Again();
        foreach (string one in Directory.GetFiles(folder, "key-five.*"))
            using (new FileStream(one, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Again();
                t.Check(
                    "a file that cannot be read now is an IOException",
                    Tests.End(() => phone.Load("five")).StartsWith("IOException")
                        && Tests.End(() => phone.Save("five", "7")).StartsWith("IOException"),
                    Tests.End(() => phone.Load("five"))
                );
            }
        t.Same("and is there after that", phone.Load("five"), "6");

        // A second game on a computer.
        Again();
        using (new FileStream(Path.Combine(folder, "in-use"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            t.Check(
                "a second game in one folder",
                Tests.End(() => phone.Save("five", "8")).StartsWith("IOException"),
                Tests.End(() => phone.Save("five", "8"))
            );
        t.Same("wrote nothing", phone.Load("five"), "6");

        // A player writes the highest version there is into a file, with a right sum, and a module that is no text.
        byte[] note(string text)
        {
            return (byte[])
                typeof(UnityGame)
                    .GetMethod("Dressed", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { text });
        }
        new Loader(folder, null) { Validate = false }.Keep("key-five", int.MaxValue, note("rich"));
        Again();
        phone.Load("five");
        phone.Save("five", "poor");
        Again();
        t.Same("a save after the highest version counts", phone.Load("five"), "poor");
        new Loader(folder, null) { Validate = false }.Keep(
            "key-none",
            1,
            new byte[] { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0 }
        );
        t.Same("a module that is no text is no save", phone.Load("none") ?? "nothing", "nothing");
        Again();
    }

    static void Rewards()
    {
        // The first reward: the game ended while it was noted, half of it. cut.sh ends real programs at each call.
        string folder = Path.Combine(Application.persistentDataPath, "events");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "key-weekend-2fgiven.0"), new byte[7]);
        var phone = new Phone();
        new Event("greedy", phone).Call("reward", "chest");
        new Event("greedy", phone).Call("reward", "chest");
        t.Same("a reward once, after the game ended while it saved the first one", phone.Bag.Count, 1);

        var game = new Game();
        var one = new Event("greedy", game);
        var two = new Event("greedy", game);
        t.Same("two events with one name", one.Call("reward", "x") + "" + two.Call("reward", "x"), "truefalse");
        foreach (
            string id in new[]
            {
                "X",
                " x",
                "x ",
                "x\n",
                "x\0",
                "ⅹ",
                "х",
                "x\u0301",
                "x\u200b",
                "ｘ",
                "",
                "\nx",
                "x\ny",
            }
        )
            one.Call("reward", id);
        t.Same("other forms of a name give nothing", game.Bag.Count, 1);

        // README: 10 times a day, at most 100 gems at a time.
        game = new Game();
        t.Check(
            "100 gems at a time, and not ten times 100 in one list",
            (string)new Event("greedy", game).Call("give", 100.0, 10.0) != "ok",
            string.Join(", ", game.Bag)
        );
        game = new Game();
        for (int i = 0; i < 5; i++)
            new Event("early", game).Call("gives");
        t.Same("ten times a day, also for a script that gives at its top", game.Bag.Count, 10);
        var early = new Event("early", new Game());
        early.Frame();
        early.Frame();
        t.Same("an answer for what a script asked at its top", early.Call("picture"), true);
        t.Check(
            "askNow at the top says why it cannot",
            !((string)early.Call("question")).Contains("Object reference"),
            (string)early.Call("question")
        );

        // What DemoGame gives start, as the panel writes it.
        t.Same(
            "a text for start",
            early.Call("hello", new About { start = "Ada", startIs = "string" }.Start()),
            "Hello Ada"
        );
        t.Same("a number for start", early.Call("half", new About { start = "5.5", startIs = "number" }.Start()), 2.75);
        t.Same("nothing for start", new About().Start().Length, 0);
        game = new Game();
        var e = new Event("greedy", game);
        e.Call("offer", 400.0, 60.0);
        e.Call("buys", 0.0);
        t.Check(
            "an offer of 400 is not sold for 0",
            game.Sales.Count == 0,
            "sold " + string.Join(", ", game.Sales) + ", and the player has " + game.Coins + " coins of 1000"
        );
        game = new Game();
        e = new Event("greedy", game);
        e.Call("offer", 400.0, 60.0);
        e.Call("hide", "another");
        t.Check(
            "hiding another offer hides not this one",
            game.Shown != null || (string)e.Call("buys", 400.0) == "chest",
            "the game was told to hide it, and pay sells nothing"
        );

        game = new Game();
        e = new Event("greedy", game);
        e.Call("window", "a");
        game.Windows[0](0);
        e.Frame();
        e.Call("window", "b");
        game.Windows[0](0);
        e.Call("window", "c");
        t.Same("a button that is touched twice does not open the way for a second window", game.Windows.Count, 2);
    }

    static void Frames()
    {
        var clock = Stopwatch.StartNew();
        long Time(Action act)
        {
            clock.Restart();
            try
            {
                act();
            }
            catch (Exception e) when (e is WasmTrap) { }
            return clock.ElapsedMilliseconds;
        }
        foreach (string what in new[] { "save", "saved", "badge", "offer", "products", "sell" })
        {
            var game = new Game();
            var e = new Event("greedy", game);
            if (what == "sell")
                e.Call("offer", 1.0, 60.0);
            long ms = Time(() => e.Call("many", what, 1e9));
            t.Note(
                what
                    + " in one call: "
                    + (
                        what == "save" ? game.Writes
                        : what == "saved" ? game.Reads
                        : what == "offer" ? game.Offers
                        : what == "products" ? game.Finds
                        : what == "sell" ? game.Sales.Count
                        : 0
                    )
                    + " times, "
                    + ms
                    + " ms"
            );
            if (what == "save")
                t.Check(
                    "a call writes the file a few times and not thousands",
                    game.Writes <= 100,
                    game.Writes + " times"
                );
            if (what == "sell")
                t.Check("a call sells an offer once", game.Sales.Count <= 1, game.Sales.Count + " times");
            if (what == "products")
                t.Check(
                    "a call asks the store a few times and not thousands",
                    game.Finds <= 100,
                    game.Finds + " times"
                );
        }
        // With the real files of UnityGame, which wait for the disk.
        {
            var e = new Event("greedy", new Phone(), "disk");
            long ms = Time(() => e.Call("many", "save", 200.0));
            t.Note("200 times with UnityGame: " + ms + " ms on this disk");
        }
        {
            var e = new Event("greedy", new Game());
            long one = Time(() =>
                {
                    e.Call("works", 1.0, 500000.0);
                    e.Frame(0);
                }),
                before = e.Script.Steps;
            e.Call("works", 200.0, 500000.0);
            before = e.Script.Steps;
            long ms = Time(() => e.Frame(0));
            long steps = e.Script.Steps - before;
            t.Note("a frame with one answer " + one + " ms, with 200 " + ms + " ms and " + steps + " steps");
            t.Check(
                "the answers of a frame together take about the steps of one call",
                steps <= 2 * 20000000,
                steps + " steps, " + ms + " ms, and a call may take 20000000"
            );
        }
        {
            var e = new Event("greedy", new Game());
            long before = GC.GetTotalMemory(true);
            Time(() => e.Call("many", "products", 1e9));
            long all = GC.GetTotalMemory(true) - before;
            GC.KeepAlive(e);
            t.Check(
                "answers that wait stay within the memory of the script",
                all < 32 << 20,
                (all >> 20) + " MB after one call of a script with 16 MB"
            );
        }
    }

    static void Pictures()
    {
        var png = new byte[64];
        png[0] = 0x89;
        png[19] = 100;
        png[23] = 100;
        UnityWebRequest.Server = url => png;
        var phone = new Phone { server = "https://example.com" };
        UnityEngine.Object.Alive = 0;
        var e = new Event("greedy", phone);
        e.Call("picture", "chest");
        e.Call("picture", "chest");
        phone.Step();
        e.Frame();
        t.Same("one picture that is asked for twice", UnityEngine.Object.Alive, 1);
        UnityEngine.Object.Alive = 0;
        phone = new Phone { server = "https://example.com" };
        for (int i = 0; i < 10; i++)
        {
            e = new Event("greedy", phone);
            e.Call("many", "picture", 100.0);
            phone.Step();
            e.Frame();
            e.Host.End();
        }
        t.Check(
            "the pictures of an event that is over go",
            UnityEngine.Object.Alive <= 8,
            UnityEngine.Object.Alive + " pictures after ten starts of one event with 8, up to 16 MB each"
        );
        UnityEngine.Object.Alive = 0;
        phone = new Phone { server = "https://example.com" };
        e = new Event("greedy", phone);
        var other = new Event("greedy", phone, "other");
        e.Call("picture", "chest");
        other.Call("picture", "chest");
        phone.Step();
        e.Host.End();
        int shared = UnityEngine.Object.Alive;
        other.Host.End();
        t.Same(
            "a picture of two events stays until the second is over",
            shared + " " + UnityEngine.Object.Alive,
            "1 0"
        );

        UnityWebRequest.Server = url => new byte[3000000];
        phone = new Phone { server = "https://example.com" };
        int status = -1;
        string got = null;
        phone.Request("/events/a", null, 100000, (s, x) =>
        {
            status = s;
            got = x;
        });
        phone.Step();
        t.Same("an answer that is too long", status + got, "0");
        // Every path that EventHost lets through stays on the server and below /events/, as .NET reads addresses.
        var random = new System.Random(1);
        const string signs = "/-_.?=&aZ0@:%\\#;~+ \t\n\0é／．";
        var game = new Game();
        var host = new EventHost("a", game);
        int through = 0;
        string bad = "";
        for (int i = 0; i < 300000; i++)
        {
            var c = new char[random.Next(12)];
            for (int k = 0; k < c.Length; k++)
                c[k] = signs[random.Next(signs.Length)];
            string path = (i % 3 == 0 ? "" : "/events/") + new string(c);
            game.Paths.Clear();
            try
            {
                host.Functions["request"](new object[] { path, null, 1.0 });
            }
            catch (ArgumentException)
            {
                continue;
            }
            catch (InvalidOperationException)
            {
                host = new EventHost("a", game);
                continue;
            }
            through++;
            var uri = new Uri("https://example.com" + path);
            if (
                uri.Host != "example.com"
                || !uri.AbsolutePath.StartsWith("/events/")
                || uri.UserInfo != ""
                || uri.Port != 443
            )
                bad = path;
        }
        t.Note(through + " paths went through");
        t.Same("a path leaves the server or its folder", bad, "");
    }

    // The things of events in a scene: a prefab, its places, and what goes while it moves.
    static void Stage()
    {
        Transform At(string name, float x)
        {
            return new Transform { name = name, position = new Vector3(x, 0, 0) };
        }
        Transform sky = At("sky", 0),
            sea = At("sea", 10);
        var stage = new UnityStage { places = new[] { sky, null, sea } };
        Resources.Things["events/balloon"] = new GameObject { name = "balloon", Animator = new Animator() };
        string said = "";
        object one = new object(),
            two = new object();
        void Put(object thing, string asset, string place)
        {
            stage.Put(thing, asset, place, () => said += "touched ", good => said += good + " ");
        }
        Put(one, "moon", "sky");
        Put(one, "balloon", "moon");
        stage.Play(one, "wave");
        stage.Move(one, "sea", 1);
        stage.TakeAway(one);
        t.Same("no such asset, no such place, no such thing", said, "False False ");
        Put(one, "balloon", "sky");
        var things = (System.Collections.IDictionary)
            typeof(UnityStage).GetField("things", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stage);
        GameObject Object(object thing)
        {
            object kept = things[thing];
            return (GameObject)kept.GetType().GetField("Object").GetValue(kept);
        }
        GameObject balloon = Object(one);
        typeof(EventThing)
            .GetMethod("OnMouseUpAsButton", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(balloon.Has[0], null);
        t.Same("a touch", said, "False False True touched ");
        stage.Move(one, "sea", 1);
        for (int i = 0; i < 31; i++)
            stage.Step();
        t.Check("half of the way", Math.Abs(balloon.transform.position.x - 5) < 0.3, balloon.transform.position.x + "");
        stage.Move(one, "sky", 0);
        for (int i = 0; i < 5; i++)
            stage.Step();
        t.Same("a second move ends the first", balloon.transform.position.x + " " + stage.Running.Count, "0 0");
        stage.Play(one, "wave");
        t.Same("an animation", balloon.Animator.Plays, "wave");
        stage.Move(one, "sea", 60);
        stage.TakeAway(one);
        stage.Step();
        stage.Step();
        t.Same("gone while it moves", (balloon == null) + " " + stage.Running.Count, "True 0");
        Put(two, "balloon", "sky");
        UnityEngine.Object.Destroy(Object(two));
        stage.Move(two, "sea", 1);
        stage.Play(two, "wave");
        stage.TakeAway(two);
        t.Same("the scene took it first", things.Count, 0);
    }

    static void Demo()
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.NonPublic;
        void Do(DemoGame g, string name)
        {
            try
            {
                typeof(DemoGame).GetMethod(name, all).Invoke(g, null);
            }
            catch (TargetInvocationException e)
            {
                throw e.InnerException;
            }
        }
        var file = new WasmFile();
        typeof(WasmFile).GetField("bytes", all).SetValue(file, File.ReadAllBytes(Path.Combine(modules, "greedy.wasm")));
        foreach (
            var (seconds, name) in new[]
            {
                (60.0, "a minute"),
                (1e300, "1e300 seconds"),
                (double.NaN, "NaN seconds"),
                (double.PositiveInfinity, "endless seconds"),
            }
        )
        {
            var demo = new DemoGame
            {
                module = file,
                about = new TextAsset
                {
                    text =
                        "{\"name\":\"demo\",\"functions\":[\""
                        + string.Join("\",\"", new EventHost("a", new Game()).Functions.Keys)
                        // A game without the clock of a server has no giveItems.
                        + "\",\"giveItems\"],\"optional\":[\"giveItems\"]}",
                },
            };
            Do(demo, "Start");
            var script = (JzScript)typeof(DemoGame).GetField("script", all).GetValue(demo);
            string said = (string)script.Call("offer", 10.0, seconds);
            Do(demo, "Update");
            GUILayout.Drawn.Clear();
            t.Same(
                "the windows of DemoGame stay after an offer of " + name,
                said + Tests.End(() => Do(demo, "OnGUI")) + GUILayout.Drawn.Any(x => x.StartsWith("Chest")),
                "okTrue"
            );
        }
    }

    // Version 2 on DemoGame: each kind of part, with values that no screen has.
    static void Parts()
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.NonPublic;
        void Do(DemoGame g, string name)
        {
            typeof(DemoGame).GetMethod(name, all).Invoke(g, null);
        }
        var file = new WasmFile();
        typeof(WasmFile).GetField("bytes", all).SetValue(file, File.ReadAllBytes(Path.Combine(modules, "parts.wasm")));
        var demo = new DemoGame { module = file };
        demo.about = new TextAsset
        {
            text =
                "{\"name\":\"parts\",\"functions\":[\""
                + string.Join("\",\"", new EventHost("a", demo).Functions.Keys)
                + "\"]}",
        };
        Do(demo, "Start");
        var script = (JzScript)typeof(DemoGame).GetField("script", all).GetValue(demo);
        script.Call("shows");
        string See()
        {
            Do(demo, "Update");
            GUILayout.Drawn.Clear();
            string end = Tests.End(() => Do(demo, "OnGUI"));
            Do(demo, "Update");
            return end + string.Join("|", GUILayout.Drawn.SkipWhile(x => x != "Win a level").Skip(1));
        }
        t.Same(
            "each kind of part",
            See(),
            "Close|Hello|One/Two|field x||box 100|box 100|box 100|box 0|366.00:00:00|More"
        );
        GUILayout.Tab = 0;
        See();
        GUILayout.Tab = -1;
        t.Same("a tab", script.Call("heard") + "", "t=0");
        See();
        GUILayout.Touched = "Win a level";
        See();
        t.Same("a level", script.Call("heard") + "", "levelWon 12");
        GUILayout.Touched = "More";
        See();
        GUILayout.Touched = null;
        t.Same("the script takes a part away", See().Contains("One/Two"), false);
        GUILayout.Touched = "Close";
        See();
        GUILayout.Touched = null;
        t.Same("closed", script.Call("heard") + See(), "close=");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        t.Same(
            "as many views as it can",
            script.Call("greedy") + "",
            "an event changes its view 20 times in a frame at most"
        );
        long greedy = watch.ElapsedMilliseconds;
        watch.Restart();
        string longList = Tests.End(() => t.Note("a view of 200,000 parts: " + script.Call("long")));
        t.Note(
            "  20 views in a frame: "
                + greedy
                + " ms, one of 200,000 parts: "
                + watch.ElapsedMilliseconds
                + " ms "
                + longList
        );
        t.Check("a long list is no long frame", watch.ElapsedMilliseconds < 3000, watch.ElapsedMilliseconds + " ms");
    }

#if !MONO && !IL2CPP
    // What the form of the panel lets a designer write, each number at its largest, on the limits of the game.
    static void Templates()
    {
        foreach (string file in Directory.GetFiles(modules, "*.schema.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            string name = Path.GetFileName(file).Replace(".schema.json", ""),
                refused = "";
            using JsonDocument schema = JsonDocument.Parse(File.ReadAllText(file));
            var game = new Game();
            var host = new EventHost("a", game);
            void Look(string where, JsonElement s, string around = null)
            {
                string type = s.GetProperty("type").GetString();
                if (type == "array")
                {
                    Look(
                        where,
                        s.GetProperty("items"),
                        s.TryGetProperty("limits", out JsonElement all) ? all.GetString() : null
                    );
                    return;
                }
                if (type != "object")
                    return;
                JsonElement of = s.GetProperty("properties");
                if (
                    of.TryGetProperty("kind", out JsonElement kind) && of.TryGetProperty("count", out JsonElement count)
                )
                    foreach (JsonElement k in kind.GetProperty("enum").EnumerateArray())
                    {
                        // The largest number that the form takes: a limit of its own, or the table of the game that the schema names, here or for the whole list.
                        string most = count.TryGetProperty("maximum", out JsonElement own)
                            ? own.GetRawText()
                            : (
                                (Dictionary<string, int>)
                                    typeof(EventRules)
                                        .GetField(
                                            s.TryGetProperty("limits", out JsonElement table)
                                                ? table.GetString()
                                                : around
                                        )
                                        .GetValue(new EventRules())
                            )[k.GetString()] + "";
                        try
                        {
                            new EventHost("a", new Game()).Functions["giveReward"](
                                new object[] { "a", "[{\"kind\":\"" + k.GetString() + "\",\"count\":" + most + "}]" }
                            );
                        }
                        catch (ArgumentException e)
                        {
                            refused += e.Message.Replace("an event cannot give ", "") + ", ";
                        }
                    }
                foreach (JsonProperty p in of.EnumerateObject())
                    Look(where + "." + p.Name, p.Value);
            }
            Look("", schema.RootElement);
            t.Check("what the form of " + name + " allows, the game gives", refused == "", "refused: " + refused);
        }
    }
#endif

    static int Main(string[] a)
    {
        if (a[0] == "reward" || a[0] == "offers")
        {
            modules = a[1];
            Application.persistentDataPath = a[2];
            var phone = new Phone { Saved = Path.Combine(a[2], "bag") };
            var e = new Event("greedy", phone, "kills");
            for (int i = 3; i < a.Length; i++)
                e.Call("reward", a[i]);
            return 0;
        }
        t = new Tests(a[0], "host");
        modules = a[1];
        Application.persistentDataPath = a[2];
        Rewards();
        Kept();
        Frames();
        Pictures();
        Demo();
        Parts();
        Stage();
#if !MONO && !IL2CPP
        Templates();
#endif
        return t.Done();
    }
}
