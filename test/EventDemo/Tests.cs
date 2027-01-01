// The sample Event demo on the stand-in for Unity: a player touches the offer, the rewards of seven days and the wheel, somebody changes the values and the script, and the clock goes on.
//   events ENGINES RESOURCES                   the tests. ENGINES has quickjs.wasm
//   events ENGINES RESOURCES pictures FOLDER   the screens as SVG
//   events ENGINES RESOURCES cost              the steps of the script for what somebody does on the page
//   events ENGINES RESOURCES play FILE         the game for a page without Unity: Play.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketWasm;
using PocketWasm.Samples.Events;
using UnityEngine;
using UnityEngine.UI;

static class Program
{
    static int bad,
        good;
    static WasmFile engine;
    static string script,
        values,
        resources;
    static EventDemo demo;
    static readonly List<string> said = new List<string>();
    static DateTime clock;

    static void Is(string what, object got, object wanted)
    {
        if (Equals(got + "", wanted + ""))
        {
            good++;
            return;
        }
        bad++;
        Console.WriteLine("FAILED " + what + "\n  got:    " + got + "\n  wanted: " + wanted);
    }

    // ---- the game

    // The app starts. What it kept on the device is there, unless isNew.
    public static EventDemo Open(bool isNew = true)
    {
        if (demo != null)
            UnityEngine.Object.Destroy(demo.gameObject);
        if (isNew)
            PlayerPrefs.All.Clear();
        said.Clear();
        demo = new GameObject().AddComponent<EventDemo>(d => d.Engine = engine);
        demo.Said += (kind, text) => said.Add(kind + ": " + text);
        if (clock != default)
            Garden().Clock = () => clock;
        return demo;
    }

    static void New(bool isNew = true)
    {
        Scene.Clear();
        demo = null;
        Time.Step = 0.05f;
        Screen.width = 540;
        Screen.height = 960;
        clock = new DateTime(2027, 3, 1, 12, 0, 0);
        Open(isNew);
        Frames(1);
    }

    static Garden Garden()
    {
        return (Garden)
            typeof(EventDemo)
                .GetField("game", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .GetValue(demo);
    }

    static void Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            clock = clock.AddSeconds(Time.Step);
            Drawing.Fit();
            Scene.Frame();
        }
    }

    static void Seconds(double seconds)
    {
        Frames((int)Math.Round(seconds / Time.Step));
    }

    static string Do(string what, string name = "", string code = "", float x = 0)
    {
        EventDemo.Answer a = demo.Do(
            new EventDemo.Command
            {
                @do = what,
                name = name,
                code = code,
                x = x,
            }
        );
        return (a.ok ? "" : "no: ") + a.text;
    }

    static string Said()
    {
        string all = string.Join("\n", said);
        said.Clear();
        return all;
    }

    // The windows on the screen.
    static string Shown()
    {
        return string.Join(
            " ",
            Scene
                .Made.Where(o => o.transform.parent != null && o.transform.parent.name == "Windows" && o.activeSelf)
                .Select(o => o.name.Replace("(Clone)", ""))
                .Where(n => n != "Dim")
        );
    }

    // An object of a window: "offer/buy", or "days/2/tick" for one in the third card.
    static GameObject At(string path)
    {
        string[] names = path.Split('/');
        GameObject at = Scene.Made.First(o => o.name == names[0] + "(Clone)" && o.activeInHierarchy);
        if (names.Length == 3)
            at = Scene
                .Made.Where(o => o.name.StartsWith("Day(", StringComparison.Ordinal) && o.transform.IsIn(at.transform))
                .ElementAt(int.Parse(names[1]));
        return Scene.Made.First(o => o.name == names.Last() && o.transform.IsIn(at.transform));
    }

    static string Words(string path)
    {
        return At(path).GetComponentInChildren<Text>(true).text;
    }

    static GameObject OnHome(string text)
    {
        return Scene
            .All.OfType<Text>()
            .FirstOrDefault(t =>
                t.gameObject.activeInHierarchy && t.text == text && t.transform.parent.parent.name == "Event"
            )
            ?.transform.parent.parent.gameObject;
    }

    // A finger on the middle of it. What lies above gets it, as on a phone.
    static bool Touch(GameObject o)
    {
        Drawing.Fit();
        Vector3 at = o.transform.position;
        return ReferenceEquals(Touch(at.x, at.y), o);
    }

    public static GameObject Touch(float x, float y)
    {
        Button b = Drawing.At(x, y);
        if (b == null)
            return null;
        // The press can destroy it.
        GameObject touched = b.gameObject;
        if (b.interactable)
            b.onClick.Invoke();
        return touched;
    }

    static string With(string from, string to)
    {
        if (!values.Contains(from, StringComparison.Ordinal))
            throw new ArgumentException("the values do not have " + from);
        return values.Replace(from, to);
    }

    static string Edited(string from, string to)
    {
        if (!script.Contains(from, StringComparison.Ordinal))
            throw new ArgumentException("the script does not have " + from);
        return script.Replace(from, to);
    }

    static int Main(string[] args)
    {
        engine = new WasmFile { bytes = File.ReadAllBytes(Path.Combine(args[0], "quickjs.wasm")) };
        resources = args[1];
        script = File.ReadAllText(Path.Combine(resources, "events.js.txt"));
        values = File.ReadAllText(Path.Combine(resources, "events.json.txt"));
        Resources.Given["events.js"] = new TextAsset { text = script };
        Resources.Given["events.json"] = new TextAsset { text = values };
        if (args.Length > 3 && args[2] == "pictures")
            return Pictures(args[3]);
        if (args.Length > 2 && args[2] == "cost")
            return Cost();
        if (args.Length > 3 && args[2] == "play")
            return Play.Run(args[3]);
        foreach (
            Action test in new Action[]
            {
                Offer,
                RunsOut,
                Days,
                Wheel,
                Chances,
                Players,
                Values,
                Scripts,
                Small,
                Stopped,
                Looks,
                Plants,
                Ends,
                NothingIsLost,
                ManyGifts,
                Names,
                TwoPages,
            }
        )
            try
            {
                New();
                test();
            }
            catch (Exception e)
            {
                Is(test.Method.Name, e, "no exception");
            }
        Console.WriteLine((bad == 0 ? "PASS: " : "FAIL: ") + good + " good, " + bad + " bad");
        return bad == 0 ? 0 : 1;
    }

    static void Offer()
    {
        Is("the garden first", Shown() + Garden().Coins, "500");
        Seconds(1.9);
        Is("nothing for almost two seconds", Shown(), "");
        Seconds(1.2);
        Is("then the offer comes by itself", Shown(), "offer");
        Seconds(0.5);
        Is(
            "it has the values",
            Words("offer/title") + ", " + Words("offer/count") + ", " + Words("offer/text") + ", " + Words("offer/buy"),
            "Spring flowers, ×3, 3 tulips for your garden, 120"
        );
        string time = Words("offer/time");
        Is("its clock runs", time.StartsWith("59:", StringComparison.Ordinal), true);
        // Somebody writes another price: 1, then 15, then 150.
        foreach (string price in new[] { "1", "15", "1500" })
        {
            Is("the values went", Do("values", "offer", With("\"price\": 120", "\"price\": " + price)), "");
            Is(
                "a new price is there at once, and the same window",
                Words("offer/buy") + " " + Shown(),
                price.Replace("1500", "1,500") + " offer"
            );
        }
        Is("and the clock goes on", Words("offer/time").StartsWith("59:5", StringComparison.Ordinal), true);

        Is("a finger finds the button", Touch(At("offer/buy")), true);
        Frames(2);
        Is("too few coins", Words("offer/buy") + " " + Garden().Coins, "Too few coins 500");
        Seconds(2);
        Is("and then the price again", Words("offer/buy") + " " + Shown() + Said(), "1,500 offer");

        Do("values", "offer", With("\"price\": 120", "\"price\": 200"));
        Touch(At("offer/buy"));
        Touch(At("offer/buy"));
        Frames(1);
        Is("two touches pay once", Garden().Coins + " " + Garden().Spent, "300 200");
        Touch(At("offer/buy"));
        Seconds(1);
        Is("bought", Shown() + Said(), "print: Bought: Spring flowers, 200 coins");
        Is("the tulips are there", Garden().Has[2], 3);
        Is("the offer is gone from the home screen", OnHome("59:5") == null && Garden().Buttons.Count == 2, true);
        Do("open", "offer");
        Is("nobody buys twice", Shown(), "");
        Do("values", "wheel", With("\"price\": 120", "\"price\": 200").Replace("\"seed\": 7", "\"seed\": 8"));
        Is("another change does not bring it back", Shown() + " " + Garden().Buttons.Count, "wheel 2");
        Do("values", "offer", With("Spring", "Summer"));
        Is("another offer is a new one", Shown() + " " + Words("offer/title"), "offer Summer flowers");
        Is("with all of its time", Words("offer/time"), "1:00:00");
        Touch(At("offer/close"));
        Frames(2);
        Is("the cross", Shown(), "");
        Is("the home screen has it still", Garden().Buttons[0].Name + Garden().Buttons.Count, "days3");
        Frames(1);
        Touch(OnHome(Garden().Buttons[2].Text));
        Frames(1);
        Is("and opens it", Shown() + " " + Said(), "offer open: offer");
    }

    static void RunsOut()
    {
        Do("values", "offer", With("3600", "10"));
        Seconds(5);
        Is("five seconds are left", Words("offer/time"), "00:05");
        Seconds(5.5);
        Is(
            "too late",
            Words("offer/time") + ": " + At("offer/buy").GetComponent<Button>().interactable,
            "Too late: False"
        );
        Touch(At("offer/buy"));
        Seconds(2);
        Is("the window goes", Shown() + Said(), "print: The offer ran out");
        Is("nothing was paid", Garden().Coins, 500);
        Is("and its button", string.Join(" ", Garden().Buttons.Select(b => b.Name)), "days wheel");

        Do("again");
        Seconds(3.5);
        Is("from the front", Shown(), "offer");
        Do("later", "offer", "", 86400);
        Seconds(0.1);
        Is("a day later it is over", Words("offer/time"), "Too late");
        // The window is on its way out, and somebody gives the offer more time.
        Do("values", "offer", With("3600", "7200"));
        Seconds(3);
        Is("another offer while the old one goes", Shown() + " " + Words("offer/time"), "offer 1:59:57");
        Do("values", "", With("3600", "172800"));
        Seconds(2);
        Is("two days, as hours", Garden().Buttons.Last().Text, "1 d 23 h");
    }

    static void Days()
    {
        Do("open", "days");
        Is(
            "seven cards",
            string.Join(", ", Enumerable.Range(0, 7).Select(i => Words("days/" + i + "/count"))),
            "×50, ×5, ×100, ×3, ×2, ×250, ×1"
        );
        string cards(string part) =>
            string.Concat(Enumerable.Range(0, 7).Select(i => At("days/" + i + "/" + part).activeSelf ? "x" : "."));
        Is(
            "the first one is there",
            cards("today") + " " + cards("tick") + Words("days/take"),
            "x...... .......Take day 1"
        );
        Seconds(1);
        Is("a finger finds the button", Touch(At("days/take")), true);
        Touch(At("days/take"));
        Frames(1);
        Touch(At("days/take"));
        Seconds(2);
        Is("one reward and not three", Garden().Coins + " " + Said(), "550 print: Day 1 taken: 50 coins");
        Is("taken", cards("today") + " " + cards("tick") + Words("days/take"), "....... x......Come back tomorrow");
        Is(
            "the home screen says so",
            Garden().Buttons.Find(b => b.Name == "days").Text + Garden().Buttons.Find(b => b.Name == "days").Waits,
            "TomorrowFalse"
        );
        Is("somebody changes day 2", Do("values", "days", With("[\"seed\", 5]", "[\"pumpkin\", 4]")), "");
        Is("the card has it", Words("days/1/count"), "×4");
        Do("later", "days", "", 86400);
        Is("the next day", cards("today") + " " + cards("tick") + Words("days/take"), ".x..... x......Take day 2");
        Touch(At("days/take"));
        Seconds(1);
        Is("the new reward", Garden().Has[5], 4);

        // The app is closed and starts again.
        Open(false);
        Frames(1);
        Do("open", "days");
        Is("what is taken stays", cards("tick") + Words("days/take") + Garden().Has[5], "xx.....Come back tomorrow4");

        Do("later", "days", "", 2 * 86400);
        Is("who misses a day begins again", cards("today") + Words("days/take"), "x......Take day 1");
        Do("values", "days", With("\"again\"", "\"wait\""));
        Is("or goes on", cards("today") + cards("tick") + Words("days/take"), "..x....xx.....Take day 3");
        for (int day = 3; day <= 7; day++)
        {
            Touch(At("days/take"));
            Seconds(1);
            if (day == 7)
                Is("all seven", cards("tick"), "xxxxxxx");
            Do("later", "days", "", 86400);
        }
        Is("then a new week", cards("today") + cards("tick") + Words("days/take"), "x.............Take day 1");
        // Closed in the middle: the reward comes all the same.
        int coins = Garden().Coins;
        Touch(At("days/take"));
        Frames(1);
        Touch(At("days/close"));
        Seconds(1);
        Is("closed before it was there", Shown() + (Garden().Coins - coins), 50);
    }

    // The piece at the pointer, from what is on the screen: how far the wheel has turned, and where the pieces are.
    static int Pointed()
    {
        float turned = At("wheel/disc").transform.localEulerAngles.z % 360;
        for (int i = 1; i <= 6; i++)
        {
            GameObject slice = At("wheel/slice" + i);
            float from = -(turned + slice.transform.localEulerAngles.z),
                part = slice.GetComponent<Image>().fillAmount * 360;
            // The top is at 0, and a piece goes from its beginning to the right.
            float top = ((-from % 360) + 360) % 360;
            if (top < part)
                return i;
        }
        return 0;
    }

    static string Spin()
    {
        Said();
        if (!Touch(At("wheel/spin")))
            return "no finger finds it";
        Seconds(4.5);
        return Said().Replace("print: ", "");
    }

    static void Wheel()
    {
        Do("values", "wheel", With("\"price\": 50", "\"price\": 1"));
        Is("what it costs", Words("wheel/spin"), "Spin for 1");
        Is("its chances", Words("wheel/chance1") + ", " + Words("wheel/chance6"), "×20 · 35%, ×1 · 2%");
        // In a thin piece a picture is some points wide, and nobody knows what it is. The list below has it.
        Is(
            "a picture in 8 %, and none in 2 %",
            At("wheel/prize5").GetComponent<Image>().enabled + " " + At("wheel/prize6").GetComponent<Image>().enabled,
            "True False"
        );
        Is("the list has both", At("wheel/sign6").GetComponent<Image>().enabled, true);
        var first = new List<string>();
        var prizes = new[] { "20 coins", "3 seeds", "2 sprouts", "200 coins", "1 pumpkin", "1 apple tree" };
        for (int i = 0; i < 8; i++)
        {
            int[] before = Garden().Has.Append(Garden().Coins).ToArray();
            string won = Spin();
            first.Add(won);
            Is(
                "the pointer shows what was won: " + won,
                won.EndsWith(": " + prizes[Pointed() - 1], StringComparison.Ordinal),
                true
            );
            Is("and it is there", Garden().Has.Append(Garden().Coins + 1).SequenceEqual(before), false);
        }
        Is("the spins have numbers", first[7].StartsWith("Seed 7, spin 8: ", StringComparison.Ordinal), true);
        Do("call", "again");
        Is(
            "the same seed, the same spins",
            string.Join("\n", Enumerable.Range(0, 8).Select(i => Spin())),
            string.Join("\n", first)
        );
        Is(
            "a script that starts anew goes on behind them",
            Do("script", "wheel", script) + Spin().Substring(0, 15),
            "Seed 7, spin 9:"
        );
        Do("values", "wheel", With("\"seed\": 7", "\"seed\": 8").Replace("\"price\": 50", "\"price\": 1"));
        var other = Enumerable.Range(0, 8).Select(i => Spin()).ToArray();
        Is("another seed begins with its first spin", other[0].Substring(0, 15), "Seed 8, spin 1:");
        Is(
            "and is another one",
            other.Select(x => x.Substring(15)).SequenceEqual(first.Select(x => x.Substring(15))),
            false
        );

        int spent = Garden().Spent;
        Touch(At("wheel/spin"));
        Touch(At("wheel/spin"));
        Seconds(1);
        Touch(At("wheel/spin"));
        Seconds(4);
        Is("three touches are one spin", Garden().Spent - spent + Said().Substring(7, 15), "1Seed 8, spin 9:");

        // Closed while it spins: the prize comes all the same.
        Do("values", "wheel", With("\"price\": 50", "\"price\": 0").Replace("35]", "0]").Replace("25]", "1000000]"));
        Is(
            "nearly all of it is one prize",
            Words("wheel/chance1") + ", " + Words("wheel/chance2"),
            "×20 · 0%, ×3 · 100%"
        );
        int seeds = Garden().Has[0];
        Touch(At("wheel/spin"));
        Frames(5);
        Touch(At("wheel/close"));
        Seconds(1);
        Is("closed while it spins, and then the offer has its turn", Shown() + (Garden().Has[0] - seeds), "offer3");
        Do("values", "", values);
        Do("again", "wheel");
        Seconds(1);
        for (int i = 0; i < 10 && Garden().Coins >= 50; i++)
        {
            Touch(At("wheel/spin"));
            Seconds(4);
        }
        Is("the coins of the demo pay for the spins", Garden().Spent, 500);
    }

    static void Chances()
    {
        double[] chance = { 0.35, 0.25, 0.2, 0.1, 0.08, 0.02 };
        double worst = 0;
        for (int seed = 0; seed < 40; seed++)
        {
            Do("values", "", With("\"seed\": 7", "\"seed\": " + seed * 7919));
            int[] won = Do("call", "many", "", 1000).Split(',').Select(int.Parse).ToArray();
            Is("a thousand spins", won.Sum(), 1000);
            if (seed == 0)
                Is("the same seed gives the same thousand", Do("call", "many", "", 1000), string.Join(",", won));
            for (int i = 0; i < 6; i++)
                worst = Math.Max(
                    worst,
                    Math.Abs(won[i] - 1000 * chance[i]) / Math.Sqrt(1000 * chance[i] * (1 - chance[i]))
                );
        }
        // Of 240 numbers one is farther away than 4.4 in a few of a thousand such tests.
        Is("each prize comes as often as its chance says, by " + worst.ToString("0.0"), worst < 4.4, true);
        Do("values", "", With("\"tree\", 1, 2", "\"tree\", 1, 0"));
        Is("a chance of 0 never comes", Do("call", "many", "", 1000).EndsWith(",0", StringComparison.Ordinal), true);
        Do("values", "wheel", With("\"seed\": 7", "\"seed\": 2147483647"));
        Is("the largest seed", Do("call", "many", "", 1000).Split(',').Length, 6);
    }

    static void Players()
    {
        Do("open", "offer");
        string one = Words("offer/title") + " " + Words("offer/buy");
        Is("another player with the same values", Do("player", "offer", "big"), "");
        Is(
            "gets another offer",
            one + ", " + Words("offer/title") + " " + Words("offer/buy") + ", " + Garden().Level,
            "Spring flowers 120, A whole orchard 9,000, 48"
        );
        Seconds(0.6);
        Touch(At("offer/buy"));
        Seconds(1);
        Is("and pays with his coins", Garden().Coins + " " + Garden().Has[6], "16000 15");
        Do("player", "days", "new");
        Is("the first one has his own", Garden().Coins + " " + Garden().Has[6] + Words("days/take"), "500 0Take day 1");
        // A new player who spends a lot becomes the other one, by the rule of the script and not of the app.
        Do("script", "offer", Edited("garden.spent >= 5000", "garden.spent >= 100"));
        Is("not yet", Words("offer/title"), "Spring flowers");
        Touch(At("offer/buy"));
        Seconds(1);
        Do("values", "offer", With("9000", "300"));
        Is("another rule from a server", Words("offer/title"), "A whole orchard");
    }

    static void Values()
    {
        Do("open", "offer");
        string answer = Do("values", "offer", "{ \"offers\": ");
        Is(
            "what is no JSON: " + answer,
            answer.StartsWith("no: ", StringComparison.Ordinal) && answer.Contains("SyntaxError"),
            true
        );
        Is("changes nothing", Words("offer/title"), "Spring flowers");
        Is("nor for the next script", Do("player", "offer", "new") + Words("offer/title"), "Spring flowers");
        answer = Do("values", "offer", With("\"tulip\", \"count\"", "\"tulpe\", \"count\""));
        Is(
            "a picture that is not there",
            answer.Substring(answer.IndexOf("Error")) + Said(),
            "Error: no picture tulpe for the window offer"
        );
        Is("and the right one comes back", Do("values", "offer", values) + Said() + Words("offer/buy"), "120");
        Is("no such command", Do("fly"), "no: no command fly");
        Is(
            "no such function",
            Do("call", "nobody").StartsWith("no: ", StringComparison.Ordinal) && Said().Length == 0,
            true
        );
        try
        {
            Do("player", "", "nobody");
            Is("no such player", "no exception", "one");
        }
        catch (ArgumentException e)
        {
            Is("no such player", e.Message, "no player nobody");
        }
    }

    // Somebody writes in the script while the game runs.
    static void Scripts()
    {
        Do("open", "days");
        Is(
            "a change shows in the window that is open",
            Do("script", "days", Edited("'Daily rewards'", "'Each day'")),
            ""
        );
        Is("the new title", Words("days/title") + " " + Shown(), "Each day days");
        string answer = Do("script", "days", Edited("function fillDays() {", "function fillDays() {\n  oops()"));
        Is("a mistake in it", answer.Contains("oops is not defined") && answer.Contains("events.js:"), true);
        Is("the script from before runs on", Words("days/title") + " " + Shown() + Said(), "Each day days");
        Touch(At("days/take"));
        Seconds(1);
        Is("with all it does", Garden().Coins, 550);
        Is("half a line", Do("script", "days", script + "\nconst a = ").Contains("SyntaxError") + Shown(), "Truedays");
        // A script that uses what no event used so far, without a new app.
        Is(
            "a fourth event",
            Do(
                "script",
                "",
                script
                    + "\nconst plain = onButton\nonButton = name => name === 'gift' ? (garden.give('grapes', 6), garden.removeButton('gift')) : plain(name)\ngarden.button('gift', 'gift', 'For you', true)"
            ),
            ""
        );
        Frames(1);
        Is("a finger finds its button", Touch(OnHome("For you")), true);
        Frames(1);
        Is("and it does something", Garden().Has[4] + " " + (OnHome("For you") == null), "6 True");
    }

    // A script with one window and one rule, as on the front page of the website: it has neither onButton nor onSecond.
    static void Small()
    {
        const string small =
            "let price\nfunction onEvent() {\n  price = garden.coins < 1000 ? 60 : 120\n  const offer = windows.open('offer')\n  windows.fill(offer, ['title', 'buy'], ['Spring flowers', String(price)])\n}\nfunction onWindow(window, part) {\n  if (part === 'buy' && garden.pay(price)) garden.give('tulip', 3)\n}";
        Is("a script without onButton and onSecond", Do("script", "", small), "");
        Seconds(2);
        Is("its window, and no mistake", Shown() + Words("offer/buy") + Said(), "offer60");
        Is("it can hear of a button all the same", Do("script", "offer", small) + Do("open", "offer"), "");
        Is("and of the clock", Do("later", "", "", 60) + Said(), "");
        Seconds(1);
        Touch(At("offer/buy"));
        Seconds(1);
        Is("the player buys", Garden().Coins + " " + Garden().Has[2] + Said(), "440 3");

        string wrong = small + "\nfunction onSecond() { oops() }\nfunction onButton() { gone() }";
        Is("a mistake in onButton", Do("script", "offer", wrong).Contains("gone is not defined"), true);
        Is("and in onSecond", Do("script", "", wrong), "");
        Seconds(1.5);
        Is("is said as before", Said().Contains("oops is not defined"), true);
        Is("onEvent has to be there", Do("script", "", "let a = 1").Contains("no function onEvent"), true);
    }

    // An endless loop ends, and so does what takes all memory. The game goes on.
    static void Stopped()
    {
        Do("open", "offer");
        string answer = Do(
            "script",
            "offer",
            Edited("function fillOffer() {", "function fillOffer() {\n  while (true) {}")
        );
        Is("a loop as soon as it starts", answer, "no: stopped after 20 million steps. An endless loop?");
        Is("the script from before runs on", Shown() + Said(), "offer");

        Is(
            "a loop that waits for a touch",
            Do("script", "offer", Edited("async function buy() {", "async function buy() {\n  while (true) {}")),
            ""
        );
        Seconds(0.5);
        Is("the game knows nothing yet", Shown() + Said(), "offer");
        Touch(At("offer/buy"));
        Seconds(0.2);
        Is(
            "it is said",
            Said(),
            "error: stopped after 20 million steps. An endless loop?\nnote: The game goes on with the script from before."
        );
        Is("its window is gone, and no coins", Shown() + Garden().Coins, "500");
        Do("open", "offer");
        Seconds(0.5);
        Is("the offer of the script from before", Words("offer/title") + Said(), "Spring flowers");

        // The engine of the script says no before the limit of the host does.
        Do(
            "script",
            "offer",
            Edited(
                "async function buy() {",
                "async function buy() {\n  const all = []; for (;;) all.push(new Uint8Array(1 << 23))"
            )
        );
        Seconds(0.5);
        Touch(At("offer/buy"));
        Seconds(0.2);
        Is(
            "all the memory is a mistake as others",
            Said().Contains("out of memory") + Shown() + Garden().Coins,
            "Trueoffer500"
        );

        // The first script of all has none before it.
        New();
        Resources.Given["events.js"] = new TextAsset
        {
            text = Edited("function onSecond() {", "function onSecond() {\n  while (true) {}"),
        };
        New();
        Seconds(3);
        Is("without events", Shown() + Garden().Buttons.Count, 0);
        Is("the note", Said().EndsWith("note: The game goes on without events.", StringComparison.Ordinal), true);
        Is(
            "nothing answers",
            Do("open", "offer") + Do("later", "days", "", 86400) + Do("call", "many", "", 5) + Shown(),
            ""
        );
        Resources.Given["events.js"] = new TextAsset { text = script };
        Is("until a script comes that runs", Do("script", "days", script) + Shown(), "days");
    }

    // No text is cut off, and nothing lies over a button: on a phone, and where the page has a wide place for the game.
    static void Looks()
    {
        foreach ((int width, int height) in new[] { (540, 960), (390, 350), (800, 600), (390, 844) })
        foreach (string player in new[] { "new", "big" })
        {
            Screen.width = width;
            Screen.height = height;
            string at = width + " x " + height + ", " + player + ", ";
            Do("again");
            Do("player", "", player);
            Seconds(0.1);
            Is(at + "the home screen", Drawing.Cut(0.7), "");
            foreach (string name in new[] { "offer", "days", "wheel" })
            {
                Do("open", name);
                Seconds(1);
                Is(at + name, Drawing.Cut(0.7), "");
                foreach (
                    string part in new[]
                    {
                        "close",
                        name == "offer" ? "buy"
                        : name == "days" ? "take"
                        : "spin",
                    }
                )
                {
                    Vector3 p = At(name + "/" + part).transform.position;
                    Is(at + name + ": a finger finds " + part, Drawing.At(p.x, p.y)?.name, part);
                    Vector2 size = Drawing.Fit();
                    Is(
                        at + part + " is on the screen",
                        Math.Abs(p.x) < size.x / 2 - 40 && Math.Abs(p.y) < size.y / 2 - 40,
                        true
                    );
                }
                Is(at + "no finger gets through the window", Drawing.At(0, 300)?.name, null);
                Is(at + "nor beside it", Drawing.At(0, Drawing.Fit().y / 2 - 5)?.name, null);
            }
            Do("open", "days");
            Touch(At("days/close"));
            Frames(2);
            Is(
                at + "each button of the home screen",
                string.Join(
                    " ",
                    Scene
                        .All.OfType<Button>()
                        .Where(b => b.gameObject.name == "Event" && b.gameObject.activeSelf)
                        .Select(b =>
                        {
                            Vector3 p = b.transform.position;
                            return Drawing.At(p.x, p.y) == b;
                        })
                ),
                "True True True"
            );
        }
        Is(
            "the longest title gets smaller",
            Do("values", "offer", With("Spring flowers", new string('W', 40))) + Drawing.Cut(0.15),
            ""
        );
        Is("nothing is wrong", string.Join("\n", said.Where(s => s.StartsWith("error", StringComparison.Ordinal))), "");
    }

    // The plants are those of the garden board.
    static void Plants()
    {
        string[] rows(string file) =>
            File.ReadAllLines(file)
                .Select(l => l.Trim())
                .Where(l => l.Split(' ').Length == 7 && l.Length == 7 * 13 - 1 && l.Contains('.'))
                .ToArray();
        string samples = Path.Combine(resources, "../..");
        string[] theirs = rows(Path.Combine(samples, "ScriptGames/Resources/board.lua.txt")),
            ours = rows(Path.Combine(samples, "EventDemo/Pictures.cs"));
        Is("twelve rows", ours.Length, 12);
        Is("the plants of the garden board", string.Join("\n", ours), string.Join("\n", theirs));
        foreach (string name in new[] { "coin", "gift", "wheel", "tick", "close", "pointer", "tree", "seed" })
            Is("a picture " + name, PocketWasm.Samples.Events.Pictures.Of(name)?.texture.width, 12);
        Is("and none that is not there", PocketWasm.Samples.Events.Pictures.Of("oin") == null, true);
    }

    static void Ends()
    {
        Do("open", "wheel");
        Touch(At("wheel/spin"));
        Frames(3);
        UnityEngine.Object.Destroy(demo.gameObject);
        Is("nothing of it stays", Scene.Made.Count(o => o.name != "EventSystem"), 0);
        Frames(3);
        demo = null;
    }

    // What the player has, and how many rewards and spins are used.
    static string Mine()
    {
        string kept = PlayerPrefs.GetString("event-demo/new/events", "");
        string used(string name) =>
            System.Text.RegularExpressions.Regex.Match(kept, "\"" + name + "\":(\\d+)") is { Success: true } m
                ? m.Groups[1].Value
                : "0";
        return Garden().Coins + ", " + string.Join(" ", Garden().Has) + ", " + used("taken") + "-" + used("spins");
    }

    // The player pays or takes, and the app ends in some frame behind it. With the next start he has paid once and has the thing once, whatever the frame.
    static void NothingIsLost()
    {
        foreach (
            (string name, string button, double seconds, string wanted) in new[]
            {
                ("offer", "buy", 0.4, "380, 3 1 3 0 0 0 0, 0-0"),
                ("days", "take", 0.35, "550, 3 1 0 0 0 0 0, 1-0"),
                ("wheel", "spin", 2.9, "450, 6 1 0 0 0 0 0, 0-1"),
            }
        )
        {
            New();
            // The same prize each time, and no coins, for those the price would hide.
            Do("values", name, With("35]", "0]").Replace("25]", "1000000]"));
            Seconds(1);
            Touch(At(name + "/" + button));
            var moments = new List<Dictionary<string, string>>();
            int early = 0,
                saves = PlayerPrefs.Saves;
            for (int i = 0; i * Time.Step < seconds + 0.5; i++)
            {
                if (i * Time.Step < seconds && Mine().Split(", ")[1] != "3 1 0 0 0 0 0")
                    early++;
                // Of the disk, where the price and what is owed have to come together.
                moments.Add(PlayerPrefs.OnDisk);
                Frames(1);
            }
            Is(button + ", and the app goes on", Mine(), wanted);
            Is(button + ": no news before the movement is over", early, 0);
            Is(button + ": to the disk with the price, and with the thing", PlayerPrefs.Saves - saves, 2);
            string lost = "";
            // The touch is heard in the frame behind it. An app that ended before has taken nothing.
            for (int i = 1; i < moments.Count; i++)
            {
                PlayerPrefs.All.Clear();
                foreach (KeyValuePair<string, string> one in moments[i])
                    PlayerPrefs.All.Add(one.Key, one.Value);
                for (int start = 1; start <= 2; start++)
                {
                    Open(false);
                    Frames(2);
                    if (Mine() != wanted && !lost.EndsWith(" " + i))
                        lost += " " + i;
                }
            }
            Is(button + ": wrong when the app ended in frame, of " + (moments.Count - 1), lost, "");
        }

        // Somebody sends another script while the wheel turns. One with a mistake does not stay, and the one from before gives nothing again.
        foreach ((string text, string what) in new[] { (script, "another script"), (script + "\noops()", "a mistake") })
        {
            New();
            Do("values", "wheel", With("35]", "0]").Replace("25]", "1000000]"));
            Seconds(1);
            Touch(At("wheel/spin"));
            Seconds(1);
            Do("script", "wheel", text);
            Seconds(3);
            Is(what + " while the wheel turns", Mine(), "450, 6 1 0 0 0 0 0, 0-1");
        }
    }

    // No limit of the script counts the objects of Unity. A script had room for 20,000 gifts in one call, and a frame later they were 160,000 of them.
    static void ManyGifts()
    {
        int before = Scene.Made.Count,
            most = 0;
        string text =
            "function onEvent() {}\nlet all = 0\nfunction onSecond() { for (let i = 0; i < 1000; i++) { garden.give('coin', 8); garden.give('seed') } }\nfunction few() { garden.give('tree', 3); garden.give('tree', 2) }";
        Do("script", "", text);
        int coins = Garden().Coins,
            seeds = Garden().Has[0];
        for (int i = 0; i < 40; i++)
        {
            Frames(1);
            most = Math.Max(most, Scene.Made.Count - before);
        }
        int calls = (Garden().Has[0] - seeds) / 1000;
        Is("each gift counts, in " + calls + " calls", (Garden().Coins - coins) / calls, 8000);
        Is("a few pictures fly, " + most, most > 8 && most <= 24, true);
        Do("script", "", text.Replace("1000", "0"));
        Seconds(2);
        int flying() => Scene.Made.Count(o => o.name == "Gift");
        Is("and all of them arrive", flying(), 0);
        Do("call", "few");
        Frames(1);
        Is("two gifts of a kind in a frame are one of five", flying() + " " + Garden().Has[6], "5 5");
    }

    // A name that a script wrote stays nowhere when it is no picture: such names had 13 million letters after 30 calls, for the life of the app.
    static void Names()
    {
        var made = (System.Collections.IDictionary)
            typeof(PocketWasm.Samples.Events.Pictures)
                .GetField("made", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                .GetValue(null);
        Do(
            "script",
            "",
            "function onEvent() {}\nfunction onSecond() {}\nlet n = 0\nconst name = () => garden.button('b', n++ + 'x'.repeat(1000), '')"
        );
        int before = made.Count;
        for (int i = 0; i < 20; i++)
        {
            Is("a button with a picture that is none", Do("call", "name"), "");
            Frames(1);
        }
        Is("its names are forgotten", made.Count, before);
        // Each name of a button made six objects of Unity, which stayed when the button went.
        Do(
            "script",
            "",
            "function onEvent() {}\nfunction onSecond() {}\nlet n = 0\nfunction next() { garden.removeButton('b' + n++); garden.button('b' + n, 'gift', 'b' + n) }"
        );
        Do("call", "next");
        Frames(1);
        before = Scene.Made.Count;
        for (int i = 0; i < 20; i++)
        {
            Do("call", "next");
            Frames(1);
        }
        Is("a button that is gone leaves nothing", Scene.Made.Count, before);
        Is("and the one that is there", OnHome("b21") != null && Touch(OnHome("b21")), true);
    }

    // One build for the page of the games and for this one.
    static void TwoPages()
    {
        foreach (
            string address in new[] { "https://example.com/try/game/", "https://example.com/try/events/index.html#x" }
        )
        {
            Application.absoluteURL = address;
            var games = new GameObject();
            var events = new GameObject();
            games.SetActive(false);
            events.SetActive(false);
            new GameObject().AddComponent<DemoPage>(p =>
            {
                p.Games = games;
                p.Events = events;
            });
            Is(
                address,
                games.activeSelf + " " + events.activeSelf,
                address.Contains("events") ? "False True" : "True False"
            );
        }
    }

    // ---- steps

    static object Field(object of, string name)
    {
        return of.GetType()
            .GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .GetValue(of);
    }

    // Of the last call of the script.
    static int Cost()
    {
        New();
        void say(string what)
        {
            var engine = (Instance)Field(Field(Field(demo, "now"), "scripts"), "engine");
            Console.WriteLine(what + ": " + (20000000 - engine.Store.Fuel).ToString("N0") + " steps");
        }
        Do("script", "", script);
        say("the values, the first time");
        Do("open", "offer");
        say("the offer opens");
        Do("values", "", With("\"price\": 120", "\"price\": 95"));
        say("another price, with the window open");
        Do("open", "days");
        say("the seven days open");
        Do("open", "wheel");
        say("the wheel opens");
        Do("call", "many", "", 1000);
        say("1,000 spins");
        return 0;
    }

    // ---- pictures

    static int Pictures(string folder)
    {
        void look(string name)
        {
            File.WriteAllText(Path.Combine(folder, name + ".svg"), Drawing.Svg());
        }
        foreach ((string shape, int width, int height) in new[] { ("upright", 540, 960), ("wide", 780, 700) })
        {
            New();
            Screen.width = width;
            Screen.height = height;
            Frames(2);
            look(shape + "-1-home");
            Seconds(4);
            look(shape + "-2-offer");
            Do("values", "offer", With("3600", "4"));
            Seconds(4.7);
            look(shape + "-3-too-late");
            Do("again", "days");
            Seconds(1);
            for (int i = 0; i < 2; i++)
            {
                Touch(At("days/take"));
                Seconds(2);
                Do("later", "days", "", i == 0 ? 86400 : 0);
            }
            look(shape + "-4-days");
            Do("open", "wheel");
            Seconds(1);
            Touch(At("wheel/spin"));
            Seconds(3.4);
            look(shape + "-5-won");
            Do("player", "offer", "big");
            Seconds(1);
            look(shape + "-6-big");
            Touch(At("offer/buy"));
            Seconds(0.95);
            look(shape + "-7-bought");
        }
        return 0;
    }
}
