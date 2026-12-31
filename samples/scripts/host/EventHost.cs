// What a script can call, with a limit for each thing. Copy this folder into your game and change the rules, not the checks. game.d.ts tells the authors of events the same list.
using System;
using System.Collections.Generic;
using PocketWasm;
using PocketWasm.Scripts;

#nullable disable
#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/PocketWasm/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

// Some fields belong to files that a game may leave away.
#pragma warning disable 169, 414, 649

namespace EventSample
{
    // The shapes of game.d.ts, with its names, for JsonUtility.
    [Serializable]
    public sealed class Item
    {
        public string kind = "";
        public int count;
    }

    [Serializable]
    public sealed class Offer
    {
        public string id = "",
            title = "";
        public double price;
        public Item[] items = new Item[0];
    }

    [Serializable]
    public sealed class WindowContent
    {
        public string title = "",
            text = "",
            picture = "";
        public string[] buttons = new string[0];

        /// <summary>The coins that the first button costs, or 0. Draw them on it, with your own coin.</summary>
        public double price;
    }

    [Serializable]
    public sealed class Reply
    {
        public int status;
        public string text = "";
    }

    [Serializable]
    public sealed class Product
    {
        public string id = "",
            title = "",
            price = "";
    }

    // JsonUtility reads and writes no list alone.
    [Serializable]
    public sealed class Items
    {
        public Item[] list = new Item[0];
    }

    [Serializable]
    public sealed class Texts
    {
        public string[] list = new string[0];
    }

    [Serializable]
    public sealed class Products
    {
        public Product[] list = new Product[0];
    }

    /// <summary>What the server gets when an event failed. Nothing in it says who plays.</summary>
    [Serializable]
    public sealed class Failure
    {
        public string name = "",
            report = "";
        public int version;
    }

    /// <summary>What a draw can give. shares: how many of all shares are its own, so 3 of 10 is a chance of 30 %.</summary>
    [Serializable]
    public sealed class Choice
    {
        public Item[] items = new Item[0];
        public int shares;
    }

    [Serializable]
    public sealed class Choices
    {
        public Choice[] list = new Choice[0];
    }

    /// <summary>What an event gave so far. giving: the name of the last one; open: what the game was to get by that name when this was saved.</summary>
    [Serializable]
    public sealed class Given
    {
        public double day;
        public int inDay;
        public string giving = "";
        public string[] ids = new string[0];
        public Item[] open = new Item[0];

        /// <summary>The last 20 givings, for who answers players: when, by the clock of the event, which version, the name and what.</summary>
        public string[] last = new string[0];
    }

    /// <summary>The game behind the script. An answer may come at once, later, or never, and from the main thread. UnityGame.cs is one, TestGame.cs another.</summary>
    public interface IEventGame
    {
        string PlayerName { get; }
        int Level { get; }
        int Coins { get; }
        string[] Bought { get; }

        /// <summary>Things in the language of the player, such as 50 gold, 1 skin.</summary>
        string NameOf(Item[] items);

        /// <summary>The price is checked: a whole number from 0 to what the player has. The player said yes to it.</summary>
        void Pay(int price);

        /// <summary>An event wants coins, and the player touched no button with this price. Ask in a window of your own, with your own words: true for yes. The script has no say in what it shows.</summary>
        void AskToPay(int price, Action<bool> answer);

        /// <summary>Gives things that are checked, and saves the player before it returns. giving: its name. That of a reward with a name is the same on each phone, weekend/reward/chest; any other giving has one that is never made again.
        /// When the game ends in the middle, the same giving comes again at the next start. Save the name with the player, and give nothing for one that you know, however old: then each reward comes once, also when the player has two phones and the bag is on your server.
        /// When it cannot save, forget the name again and throw: a name that only the memory knows is a reward that is lost when the game ends.</summary>
        void Give(string giving, Item[] items);
        void Sold(string offer);

        /// <summary>eventName: whose it is, here and below, for a game with several events at a time. A touch on it goes to <see cref="EventHost.Touched"/> of that one.</summary>
        void ShowOffer(string eventName, Offer offer, double secondsLeft);
        void HideOffer(string eventName, string id);

        /// <param name="secondsLeft">Below 0: no clock.</param>
        void ShowBadge(string eventName, string text, double secondsLeft);
        void HideBadge(string eventName);

        /// <summary>One at a time, also when several events are open: the others wait. The answer is the place of the button, or -1 when the player closes the window. Null as content: the event has ended, and its window goes.</summary>
        void ShowWindow(string eventName, WindowContent content, Action<int> answer);

        /// <summary>What the game keeps for this player, or null. A game with a server keeps it there: a player can change what is on the device.</summary>
        string Load(string key);

        /// <summary>Has to be whole or not there, whenever the game ends.</summary>
        void Save(string key, string text);

        string Setting(string name);

        /// <summary>The path is checked. An answer that is longer than most is a failure. Status 0: no answer.</summary>
        void Request(string path, string body, int most, Action<int, string> answer);
        void LoadPicture(string name, Action<bool> answer);

        /// <summary>The event is over: nobody shows the picture any more.</summary>
        void DropPicture(string name);
        void PlaySound(string name);
        void PlayEffect(string name);
        void FindProducts(string[] ids, Action<Product[]> answer);

        /// <summary>Asks the store, and gives the player what the store confirms. The answer is bought, cancelled or failed.</summary>
        void Buy(string id, Action<string> answer);

        T Read<T>(string json);
        string Write<T>(T value);
    }

    /// <summary>What one event may do. The numbers are for a small event: change them for yours.</summary>
    public sealed class EventRules
    {
        /// <summary>The functions of game.d.ts that this event may use. Null: all. A script that needs another one does not start.</summary>
        public string[] May;

        /// <summary>Those of <see cref="May"/> that the script asks for with has(). When this game lacks one, the event starts all the same.</summary>
        public string[] Optional;

        /// <summary>What can be given, and how much of it at a time, all lines of a list together. A kind that is not here is never given.</summary>
        public Dictionary<string, int> MostOfKind = new Dictionary<string, int>
        {
            ["gem"] = 100,
            ["gold"] = 1000,
            ["skin"] = 1,
        };
        public int RewardsInDay = 10;

        /// <summary>1: Script.Clock is the clock of your server, and giveItems is there. A gift without a name is a new one each day, and whoever turns the clock of the phone has as many days as they like. 0: only gifts with a name, giveReward and giveDrawn, which come once.</summary>
        public int ServerClock = 0;

        /// <summary>The coins that the event may take without a question, from its start to its end. pay asks nobody after a touch on a button with that price, once and within so many seconds. For all else the game asks the player.</summary>
        public int CoinsWithoutAsking = 0,
            SecondsToPay = 30;

        /// <summary>After the player closed a window of any event, no event opens another one, a screen or the store by itself for so long. A touch ends it.</summary>
        public int SecondsAfterClose = 5;
        public int LettersSaved = 4000;

        /// <summary>For all calls, answers and timers of one frame together. Each save waits for the disk, and a reward takes two.</summary>
        public int SavesInFrame = 20,
            LettersSavedInFrame = 20000;

        /// <summary>What the script gets for one call; the answers and timers of a frame share as much.</summary>
        public int Steps = 20000000,
            Megabytes = 16;
        public int LettersInText = 1000,
            Buttons = 4;

        /// <summary>How a path has to begin.</summary>
        public string Paths = "/events/";
        public int RequestsAtOnce = 2,
            RequestsInMinute = 10,
            LettersSent = 4000,
            BytesReceived = 100000,
            ProductsInMinute = 10,
            Choices = 12;

        /// <summary>How long a script waits for the store. Then the purchase failed for it, or there are no products. What the store confirms later, the game still gives.</summary>
        public int SecondsForBuy = 600,
            SecondsForProducts = 30;

        /// <summary>Answers that wait for the next frame.</summary>
        public int AnswersWaiting = 1000;
        public int Pictures = 8;

        /// <summary>More of them are dropped without an error: a script that plays too much is no reason to end an event.</summary>
        public int SoundsInSecond = 5,
            EffectsInSecond = 5;

        /// <summary>A view of an event. The game draws it again after a change, so many small ones cost more than their steps.</summary>
        public int ViewParts = 60,
            ViewDepth = 8,
            LettersInView = 10000,
            LettersInField = 200,
            ViewChangesInFrame = 20;

        /// <summary>What waits for the script. More is dropped.</summary>
        public int TouchesWaiting = 20,
            HappeningsWaiting = 100;

        /// <summary>For the statistics. More is dropped without an error. The day is that of the player, for all events together.</summary>
        public int TracksInMinute = 30,
            TracksInDay = 300,
            FactsAtOnce = 10;

        /// <summary>openScreen gives false when all events together ask more often.</summary>
        public int ScreensInMinute = 10;

        /// <summary>Messages on the phone that wait at a time: those of one event, and those of all together. How late one may come.</summary>
        public int Reminders = 3,
            RemindersTogether = 6,
            DaysToReminder = 30,
            LettersInReminder = 120;

        /// <summary>For all events together. An ad and the window for sharing open only for a touch. How long the script waits for them.</summary>
        public int AdsInDay = 10,
            SharesInDay = 10,
            SecondsForAd = 600;

        /// <summary>For all events together, and whatever starts anew: the days from one question for a rating to the next, and the minutes after the start of the first event in which none comes.</summary>
        public int DaysToRating = 60,
            MinutesToRating = 3;

        /// <summary>So many seconds of vibration in ten, for all events together. A light one counts as a tenth, a strong one as a half.</summary>
        public int SecondsOfVibration = 2;

        /// <summary>Things in the scene, and how often an event puts, moves or plays one in a frame.</summary>
        public int Things = 10,
            StageChangesInFrame = 20;

        /// <summary>The kinds of parts that this game draws: those with others in them, and those without.</summary>
        public string Holds = "column row scroll tabs",
            Shows = "text picture button bar field clock";

        /// <summary>What the arguments of a function have to be, from the first on. name: 1 to 60 small letters, digits, - and _; id: the same and points; text: <see cref="LettersInText"/> at most; ?: or null; 1-100: a whole number between them. The host, the preview and the check all read this one list.</summary>
        public Dictionary<string, string> Takes = new Dictionary<string, string>
        {
            ["giveReward"] = "name",
            ["giveDrawn"] = "name",
            ["hideOffer"] = "name",
            ["showBadge"] = "text",
            ["ask"] = "text",
            ["askThen"] = "text",
            ["askNow"] = "text",
            ["remote"] = "name",
            ["loadPicture"] = "name",
            ["playSound"] = "name",
            ["playEffect"] = "name",
            ["buy"] = "id",
            ["group"] = "name 1-100",
            ["openScreen"] = "name text?",
            ["track"] = "name",
            ["remind"] = "name text",
            ["showAd"] = "name",
            ["share"] = "text name?",
            ["vibrate"] = "name",
            ["put"] = "name name name",
            ["move"] = "name name",
            ["play"] = "name name",
            ["takeAway"] = "name",
        };
    }

    /// <summary>One event: the functions that its script gets, and the limits. Make one, make the script with <see cref="Functions"/>, and give it to <see cref="Begin"/>. Call <see cref="Advance"/> in each frame.</summary>
    public sealed partial class EventHost
    {
        sealed class Answer
        {
            public object Id,
                Value;
            public Action Then;

            // Null: an answer. Else a function of the script, and Value has the arguments.
            public string Function;

            // Whether it still counts when it is its turn, and why the script gets an Error in place of the answer.
            public Func<bool> Still;
            public Func<string> Refusal;

            // 0 or more: the player touched a button that costs so much. Below: this is no touch.
            public int Price = -1;
        }

        // Of all games of this app: a purchase goes on when the event that began it has ended.
        sealed class Store
        {
            public IEventGame Game;
            public DateTime Until;
        }

        static readonly List<Store> stores = new List<Store>();

        readonly string name;
        readonly IEventGame game;
        readonly EventRules rules;
        readonly Queue<Answer> answers = new Queue<Answer>();

        // Who waits for a picture that is on its way. Null: it is there.
        readonly Dictionary<string, List<object>> pictures = new Dictionary<string, List<object>>();
        JzScript script;

        // The offer that is there, and whether it was sold since it was shown.
        Offer offer;
        bool sold,
            hasBadge,
            window,
            isOver,
            saidNo;

        // What the player agreed to pay, until when, and what the event took without a question.
        int agreed = -1,
            taken;
        double agreedUntil,
            priceBefore;

        // A window that waits until the player had some peace.
        Action later;
        int requests,
            asked,
            found,
            saves,
            letters,
            sounds,
            effects,
            picturesWanted;
        double minute,
            second;

        public readonly Dictionary<string, Func<object[], object>> Functions;

        /// <summary>That of NAME.json, for the report of a failure.</summary>
        public int Version;

        /// <summary>Draws a number from 0 to one less than it gets, each as likely as the others. When what is drawn is worth something, let your server draw.</summary>
        public Func<int, int> Draw = below =>
        {
            // The system chooses the first six bytes of a new GUID. Of so many numbers, the few that do not come out even do not count.
            byte[] b = Guid.NewGuid().ToByteArray();
            return (int)((BitConverter.ToUInt32(b, 0) | (long)BitConverter.ToUInt16(b, 4) << 32) % below);
        };

        /// <param name="name">The name of the event: small letters, digits and -. What it saves belongs to this name.</param>
        public EventHost(string name, IEventGame game, EventRules rules = null)
        {
            this.name = Name(name);
            this.game = game;
            this.rules = rules = rules ?? new EventRules();
            player = players.GetValue(game, one => new Player());
            passed = player.Passed;
            var all = new Dictionary<string, Func<object[], object>>
            {
                ["playerName"] = a => game.PlayerName,
                ["level"] = a => game.Level,
                ["coins"] = a => game.Coins,
                ["bought"] = a => List(new Texts { list = game.Bought }),
                ["pay"] = a => Pay(Price((double)a[0])),
                ["nameOf"] = a =>
                {
                    Item[] items = Read<Items>(a[0]).list;
                    Check(items);
                    return game.NameOf(items);
                },
                ["giveDrawn"] = a => Drawn((string)a[0], Read<Choices>(a[1]).list),
                ["giveReward"] = a => Reward((string)a[0], Read<Items>(a[1]).list),
                ["showOffer"] = a =>
                {
                    ShowOffer(game.Read<Offer>((string)a[0]), (double)a[1]);
                    return null;
                },
                ["hideOffer"] = a =>
                {
                    string id = (string)a[0];
                    if (offer?.id == id)
                    {
                        offer = null;
                        game.HideOffer(this.name, id);
                    }
                    return null;
                },
                ["showBadge"] = a =>
                {
                    hasBadge = true;
                    game.ShowBadge(this.name, (string)a[0], a[1] == null ? -1 : Seconds((double)a[1]));
                    return null;
                },
                ["hideBadge"] = a =>
                {
                    hasBadge = false;
                    game.HideBadge(this.name);
                    return null;
                },
                ["ask"] = Ask,
                ["askThen"] = Ask,
                ["askNow"] = a =>
                {
                    Free();
                    object one = script.Wait();
                    Window(new WindowContent { text = (string)a[0], buttons = Buttons(a[1]) }, one);
                    return one;
                },
                ["showWindow"] = a =>
                {
                    Window(Content(game.Read<WindowContent>((string)a[0])), a[1]);
                    return null;
                },
                ["saved"] = a => game.Load(this.name + "/saved"),
                ["save"] = a =>
                {
                    if (((string)a[0]).Length > rules.LettersSaved)
                        throw new ArgumentException("an event keeps " + rules.LettersSaved + " letters at most");
                    Save("/saved", (string)a[0]);
                    return null;
                },
                ["remote"] = a => game.Setting((string)a[0]),
                ["request"] = Request,
                ["loadPicture"] = LoadPicture,
                ["playSound"] = a =>
                {
                    if (sounds++ < rules.SoundsInSecond)
                        game.PlaySound((string)a[0]);
                    return null;
                },
                ["playEffect"] = a =>
                {
                    if (effects++ < rules.EffectsInSecond)
                        game.PlayEffect((string)a[0]);
                    return null;
                },
                ["products"] = a =>
                {
                    string[] ids = Few(a[0]);
                    if (found++ >= rules.ProductsInMinute)
                        throw new InvalidOperationException(
                            "an event asks the store " + rules.ProductsInMinute + " times a minute at most"
                        );
                    Action<Product[]> got = Once<Product[]>(rules.SecondsForProducts, they =>
                        Later(a[1], List(new Products { list = they ?? new Product[0] }))
                    );
                    game.FindProducts(ids, got);
                    return null;
                },
                ["buy"] = Buy,
            };
            if (rules.ServerClock != 0)
                all["giveItems"] = a =>
                {
                    Item[] items = Read<Items>(a[0]).list;
                    Check(items);
                    // Two phones, or two events at a time, never make the same one.
                    Give(Kept(), "once/" + Guid.NewGuid().ToString("N"), items);
                    return null;
                };
            all["has"] = a => Has(all, (string)a[0]);
            all["hostVersion"] = a => Host;
            AddViews(all);
            AddBlocks(all);
            AddOutside(all);
            AddStage(all);
            Functions = new Dictionary<string, Func<object[], object>>();
            if (rules.May == null)
                foreach (KeyValuePair<string, Func<object[], object>> one in all)
                    Functions[one.Key] = Checked(one.Key, one.Value);
            else
                foreach (string one in rules.May)
                    if (all.TryGetValue(one, out var f))
                        Functions[one] = Checked(one, f);
                    else if (rules.Optional != null && Array.IndexOf(rules.Optional, one) >= 0)
                        Functions[one] = a =>
                            throw new NotSupportedException("this game has no " + one + ": ask has() first");
                    else
                        // Also a word that no game has: an order of a later form names one, and a game that would pass over its limits does not begin it.
                        throw new InvalidOperationException("this game has no " + one + ", and the event needs it");
        }

        // What each function has in common: its arguments are looked at, and the game may still hold a script whose event is over.
        Func<object[], object> Checked(string name, Func<object[], object> f)
        {
            string[] takes = rules.Takes.TryGetValue(name, out string words) ? words.Split(' ') : new string[0];
            return a =>
            {
                if (isOver)
                    throw new InvalidOperationException("the event is over");
                Look(takes, a);
                return f(a);
            };
        }

        /// <summary>The script that got <see cref="Functions"/>. It may stand still for an answer from now on.</summary>
        public void Begin(JzScript script)
        {
            if (rules.ServerClock != 0 && script.Clock == null)
                throw new InvalidOperationException(
                    "EventRules.ServerClock is on: set script.Clock to the time of your server before Begin"
                );
            this.script = script;
            passed = Math.Max(passed, player.Passed);
            // An event has one host. An older one that nobody ended keeps no window from this one.
            if (player.Window?.name == name)
                player.Window = null;
            if (player.View?.name == name)
                player.View = null;
            script.MayWait = true;
            // What was on its way when the game ended.
            GoOn(Kept());
        }

        /// <summary>The player touched the badge or the offer of this event: calls touched() of the script, when there is one. After it the event may open a window at once, also when the player has just closed one.</summary>
        public void Touched()
        {
            if (script == null || !script.Has("touched"))
                return;
            Touch();
            script.Call("touched");
        }

        // The player wants something of the event.
        void Touch()
        {
            player.RestUntil = passed;
            touchedUntil = passed + rules.SecondsToPay * 1000.0;
            saidNo = false;
        }

        // The player wants to go on without the event.
        void Rest()
        {
            player.RestUntil = passed + rules.SecondsAfterClose * 1000.0;
        }

        // One window at a time for the player, whatever events there are.
        bool IsBusy
        {
            get { return (player.Window ?? this) != this || (player.View ?? this) != this; }
        }

        bool IsResting
        {
            get { return passed < player.RestUntil; }
        }

        /// <summary>Tells the game's server that the event failed, where, and with what: at most once a day for each version. Call it with what a call of the script threw, and from <see cref="Script.Unhandled"/>, before <see cref="End"/>.
        /// It sends the class of the error, the line, and which function of the game refused. It does not send the message, for a script can write the name of a player into it, and nothing of the player or the device.</summary>
        public void Failed(Exception e)
        {
            // A player who does not pay is no failure.
            if (script == null || !(e is ScriptException || e is WasmTrap) || e.Message == no)
                return;
            string key = name + "/failed",
                now = Today() + " " + Version;
            // What goes wrong here is no second failure of the event.
            try
            {
                if (game.Load(key) == now)
                    return;
                game.Save(key, now);
                var failure = new Failure
                {
                    name = name,
                    version = Version,
                    report = script.Report(e),
                };
                game.Request(rules.Paths + "failed", game.Write(failure), rules.BytesReceived, (status, text) => { });
            }
            catch (Exception) { }
        }

        double Today()
        {
            return Math.Floor(Milliseconds() / 86400000);
        }

        double Milliseconds()
        {
            return script?.Clock != null
                ? script.Clock()
                : (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
        }

        /// <summary>What hostVersion() says: the highest @since of game.d.ts. Count it up when you add functions.</summary>
        public const int Host = 3;

        bool isPressed;

        // What an event did in this frame, this second or this minute.
        int changes,
            staged,
            tellings,
            touches,
            tracked;
        double passed,
            touchedUntil = -1;

        // The other files of this class. A game that leaves one of them away has none of its functions, and has() says so: nothing here has to change.
        partial void AddViews(Dictionary<string, Func<object[], object>> all);

        partial void AddBlocks(Dictionary<string, Func<object[], object>> all);

        partial void AddOutside(Dictionary<string, Func<object[], object>> all);

        partial void AddStage(Dictionary<string, Func<object[], object>> all);

        partial void HasPart(string kind, ref bool isThere);

        partial void HasHappening(string what, ref bool isThere);

        partial void Redraw();

        partial void ClearView();

        partial void ClearStage();

        // What happens a few times in a day, whatever starts anew.
        sealed class Count
        {
            public string Key;
            public double Day = -1;
            public int Of;
        }

        // What a player bears belongs to the player: all events of a game that are open share it. No event has the name _.
        sealed class Player
        {
            /// <summary>Milliseconds since the first event of this run began.</summary>
            public double Passed,
                RestUntil,
                AdUntil,
                Minute;
            public int Screens;

            /// <summary>Whose window and whose view the player sees.</summary>
            public EventHost Window,
                View;

            /// <summary>When each tenth of a second of vibration was, the oldest one next.</summary>
            public double[] Shaken;
            public int Next;
            public readonly Count Tracked = new Count { Key = "_/tracked" },
                Ads = new Count { Key = "_/ads" },
                Shares = new Count { Key = "_/shares" };
        }

        // It goes with its game.
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IEventGame, Player> players =
            new System.Runtime.CompilerServices.ConditionalWeakTable<IEventGame, Player>();
        readonly Player player;

        bool Has(Dictionary<string, Func<object[], object>> all, string what)
        {
            int point = what.IndexOf('.');
            if (point < 0)
                return all.ContainsKey(what);
            string of = what.Substring(0, point),
                one = what.Substring(point + 1);
            bool isThere = false;
            if (of == "showView")
                HasPart(one, ref isThere);
            else if (of == "happened")
                HasHappening(one, ref isThere);
            return isThere;
        }

        // ahead: so many are saved at a time, because each save waits for the disk.
        bool IsCounted(Count one, int most, int ahead)
        {
            double day = Today();
            if (one.Day != day)
            {
                one.Day = day;
                string[] old = (game.Load(one.Key) ?? "").Split(' ');
                one.Of = old[0] == day + "" && old.Length > 1 && int.TryParse(old[1], out int n) ? Math.Max(0, n) : 0;
            }
            if (one.Of >= most)
                return false;
            if (one.Of++ % ahead == 0)
                game.Save(one.Key, day + " " + (one.Of + ahead - 1));
            return true;
        }

        static string Taken(string id)
        {
            return "another id than " + id + ", please: it is taken";
        }

        bool Call(Answer one, ref int count)
        {
            if (!script.Has(one.Function))
                return false;
            count++;
            answers.Enqueue(one);
            return true;
        }

        /// <summary>Gives the answers that came since the last frame, and lets time pass.</summary>
        public void Advance(double milliseconds)
        {
            if (script == null)
                return;
            if ((second += milliseconds) >= 1000)
            {
                second = 0;
                sounds = effects = 0;
            }
            if ((minute += milliseconds) >= 60000)
            {
                minute = 0;
                asked = found = tracked = 0;
            }
            for (int i = waits.Count - 1; i >= 0; i--)
                if ((waits[i].Left -= milliseconds) <= 0)
                    waits[i].End();
            saves = letters = changes = staged = 0;
            passed += milliseconds;
            player.Passed = Math.Max(player.Passed, passed);
            if (later != null && !IsResting && !IsBusy)
            {
                Action open = later;
                later = null;
                open();
            }
            long begin = script.Steps;
            // All answers together get the steps of one call, and the timers what is left. Those that come meanwhile, and those for which no steps are left, wait for the next frame.
            for (int n = answers.Count; n > 0 && script != null && script.Steps - begin < script.MaxSteps; n--)
            {
                Answer one = answers.Dequeue();
                one.Then?.Invoke();
                if (one.Still != null && !one.Still())
                    continue;
                if (one.Price >= 0)
                {
                    agreed = one.Price > 0 ? one.Price : -1;
                    agreedUntil = passed + rules.SecondsToPay * 1000.0;
                }
                string why = one.Refusal?.Invoke();
                if (why != null)
                    script.Refuse(one.Id, why);
                else if (one.Function == null)
                    script.Answer(one.Id, one.Value);
                else
                {
                    // A script leaves out what it does not need, as in used(id).
                    var a = (object[])one.Value;
                    Array.Resize(ref a, Math.Min(a.Length, script.Takes(one.Function)));
                    script.Call(one.Function, a);
                }
            }
            script?.Advance(milliseconds, script.Steps - begin);
            Redraw();
        }

        /// <summary>The event is over. Answers that still come go nowhere.</summary>
        public void End()
        {
            if (isOver)
                return;
            isOver = true;
            script = null;
            if (hasBadge)
                game.HideBadge(name);
            if (offer != null)
                game.HideOffer(name, offer.id);
            offer = null;
            if (player.Window == this)
            {
                player.Window = null;
                game.ShowWindow(name, null, null);
            }
            ClearView();
            later = null;
            ClearStage();
            answers.Clear();
            waits.Clear();
            foreach (KeyValuePair<string, List<object>> one in pictures)
                if (one.Value == null)
                    game.DropPicture(one.Key);
            pictures.Clear();
        }

        sealed class Wait
        {
            public double Left;
            public Action End;
        }

        readonly List<Wait> waits = new List<Wait>();

        // A store can answer twice, or never. The first answer counts, or none when the time is over.
        Action<T> Once<T>(int seconds, Action<T> answer)
            where T : class
        {
            var wait = new Wait { Left = seconds * 1000.0 };
            Action<T> got = value =>
            {
                if (waits.Remove(wait))
                    answer(value);
            };
            wait.End = () => got(null);
            waits.Add(wait);
            return got;
        }

        // An answer never goes into a script that is running: it waits for the next frame.
        void Later(object id, object value, int price = -1)
        {
            if (script != null)
                answers.Enqueue(
                    new Answer
                    {
                        Id = id,
                        Value = value,
                        Price = price,
                    }
                );
        }

        object Ask(object[] a)
        {
            Window(new WindowContent { text = (string)a[0], buttons = Buttons(a[1]) }, a[2]);
            return null;
        }

        void Free()
        {
            if (window)
                throw new InvalidOperationException("a window of this event is open already");
        }

        void Window(WindowContent content, object id)
        {
            Open(
                answer => game.ShowWindow(name, content, answer),
                place => Later(id, place < 0 ? null : (object)place, place == 0 ? (int)content.price : 0)
            );
        }

        void Open(Action<Action<int>> show, Action<int> then)
        {
            Free();
            window = true;
            bool open = true;
            Action now = () =>
            {
                // Once, however often somebody touches the button: another window can be open by then.
                player.Window = this;
                try
                {
                    show(place =>
                    {
                        // After the end the player may see the window of another event.
                        if (!open || isOver)
                            return;
                        open = window = false;
                        player.Window = null;
                        if (place < 0)
                            Rest();
                        else
                            Touch();
                        then(place);
                    });
                }
                catch
                {
                    if (open)
                    {
                        open = window = false;
                        player.Window = null;
                    }
                    throw;
                }
            };
            if (IsResting || IsBusy)
                later = now;
            else
                now();
        }

        const string no = "the player does not want to pay";

        // Without a question for what the player just agreed to, once, and for as much as the rules leave to the script.
        object Pay(int price)
        {
            if (price == agreed && passed <= agreedUntil)
                agreed = -1;
            else if (price > rules.CoinsWithoutAsking - taken)
                return AskToPay(price);
            else
                taken += price;
            Take(price);
            return null;
        }

        // The script stands still in the line with pay until the player has said it.
        object AskToPay(int price)
        {
            if (saidNo)
                throw new InvalidOperationException(no);
            Free();
            object one = script.Wait();
            Open(
                answer => game.AskToPay(price, yes => answer(yes ? 0 : -1)),
                place =>
                {
                    saidNo = place < 0;
                    if (script != null)
                        answers.Enqueue(new Answer { Id = one, Refusal = () => Paid(price, place == 0) });
                }
            );
            return one;
        }

        string Paid(int price, bool yes)
        {
            // The player may have spent them meanwhile.
            if (!yes || price > game.Coins)
                return yes ? few : no;
            Take(price);
            return null;
        }

        object Buy(object[] a)
        {
            DateTime now = DateTime.UtcNow;
            for (int i = stores.Count - 1; i >= 0; i--)
                if (stores[i].Until < now)
                    stores.RemoveAt(i);
                else if (stores[i].Game == game)
                    throw new InvalidOperationException("the store is open already");
            // After a no it opens for a touch, and not for a script that asks again.
            if (saidNo || IsResting)
            {
                Later(a[1], "cancelled");
                return null;
            }
            var store = new Store { Game = game, Until = now.AddSeconds(rules.SecondsForBuy) };
            stores.Add(store);
            try
            {
                Action<string> got = Once<string>(rules.SecondsForBuy, r =>
                {
                    stores.Remove(store);
                    if (r == "cancelled")
                    {
                        saidNo = true;
                        Rest();
                    }
                    Later(a[1], r == "bought" || r == "cancelled" ? r : "failed");
                });
                game.Buy((string)a[0], r =>
                {
                    stores.Remove(store);
                    got(r);
                });
            }
            catch
            {
                stores.Remove(store);
                throw;
            }
            return null;
        }

        WindowContent Content(WindowContent w)
        {
            Text(w.title);
            Text(w.text);
            Buttons(w.buttons);
            Price(w.price, false);
            if (!string.IsNullOrEmpty(w.picture) && !Has(w.picture))
                throw new ArgumentException("load the picture first: " + w.picture);
            return w;
        }

        void ShowOffer(Offer offer, double secondsLeft)
        {
            Name(offer.id);
            Text(offer.title);
            Price(offer.price, false);
            Check(offer.items);
            game.ShowOffer(name, offer, Seconds(secondsLeft));
            // The price can change while the player looks at the window with the one before, and pays that.
            priceBefore = this.offer != null && this.offer.id == offer.id ? this.offer.price : offer.price;
            this.offer = offer;
            sold = false;
        }

        // Who pays the price of the offer that is there has bought it, once.
        void Take(int price)
        {
            game.Pay(price);
            if (
                offer == null
                || sold
                || price != offer.price && price != priceBefore
                || Array.IndexOf(game.Bought, offer.id) >= 0
            )
                return;
            sold = true;
            game.Sold(offer.id);
        }

        object Reward(string id, Item[] items)
        {
            Check(items);
            Given kept = Kept();
            if (!IsNew(kept, id))
                return false;
            Give(kept, "reward/" + id, items);
            return true;
        }

        bool IsNew(Given kept, string id)
        {
            if (Array.IndexOf(kept.ids, id) >= 0)
                return false;
            // First what is still open: that saves this note, and a name in it that has not come yet would never come.
            GoOn(kept);
            Array.Resize(ref kept.ids, kept.ids.Length + 1);
            kept.ids[kept.ids.Length - 1] = id;
            return true;
        }

        // The game draws and gives in one step, so no script can look at what came and draw again.
        object Drawn(string id, Choice[] all)
        {
            if (all == null || all.Length < 1 || all.Length > rules.Choices)
                throw new ArgumentException("a draw has 1 to " + rules.Choices + " choices");
            int sum = 0;
            foreach (Choice one in all)
            {
                if (one == null || one.shares < 1 || one.shares > 1000000)
                    throw new ArgumentException("a choice has 1 to 1000000 shares");
                Check(one.items);
                sum += one.shares;
            }
            Given kept = Kept();
            if (!IsNew(kept, id))
                return null;
            int place = 0;
            for (int drawn = Draw(sum); drawn >= all[place].shares; place++)
                drawn -= all[place].shares;
            Give(kept, "reward/" + id, all[place].items);
            return place;
        }

        // That it is given and what it is stand in one file, which is saved in one step. When the game ends before the player has it, Begin goes on here.
        void Give(Given kept, string giving, Item[] items)
        {
            GoOn(kept);
            double day = Today();
            // The clock of a server never goes back, and an hour or two back is no new day. When more is saved, that clock was wrong once, and nobody waits a year for it.
            if (rules.ServerClock != 0 ? day > kept.day || day < kept.day - 1 : day != kept.day)
            {
                kept.day = day;
                kept.inDay = 0;
            }
            if (kept.inDay >= rules.RewardsInDay)
                throw new InvalidOperationException("an event gives " + rules.RewardsInDay + " times a day at most");
            Room(2, 0);
            kept.inDay++;
            kept.giving = name + "/" + giving;
            kept.open = items;
            double now = Milliseconds();
            var told = new List<string>(kept.last ?? new string[0])
            {
                new DateTime(1970, 1, 1).AddMilliseconds(now > 0 && now < 2.5e14 ? now : 0).ToString("s")
                    + "Z v"
                    + Version
                    + " "
                    + giving,
            };
            foreach (Item one in items)
                told[told.Count - 1] += " " + one.count + " " + one.kind;
            told.RemoveRange(0, Math.Max(0, told.Count - 20));
            kept.last = told.ToArray();
            Save("/given", game.Write(kept), false);
            Finish(kept);
        }

        void GoOn(Given kept)
        {
            if (kept.open.Length == 0)
                return;
            // Whoever can write this file could put a million there.
            try
            {
                Check(kept.open);
            }
            catch (ArgumentException)
            {
                kept.open = new Item[0];
                return;
            }
            if (kept.giving.StartsWith(name + "/", StringComparison.Ordinal))
                Finish(kept);
        }

        void Finish(Given kept)
        {
            game.Give(kept.giving, kept.open);
            kept.open = new Item[0];
            // The player has it. A note that stays open is closed the next time, and the game knows this giving by then.
            try
            {
                Save("/given", game.Write(kept), false);
            }
            catch (Exception) { }
        }

        void Room(int times, int size)
        {
            if (saves + times > rules.SavesInFrame || letters + size > rules.LettersSavedInFrame)
                throw new InvalidOperationException(
                    "an event saves "
                        + rules.SavesInFrame
                        + " times and "
                        + rules.LettersSavedInFrame
                        + " letters in a frame at most"
                );
        }

        void Save(string key, string text, bool check = true)
        {
            SaveAs(name + key, text, check);
        }

        void SaveAs(string key, string text, bool check = true)
        {
            if (check)
                Room(1, text.Length);
            saves++;
            letters += text.Length;
            game.Save(key, text);
        }

        Given Kept()
        {
            string text = game.Load(name + "/given");
            Given kept = null;
            // From a file, which can say anything. One that ends in the middle is as good as none: else the event would never start again.
            if (text != null)
                try
                {
                    kept = game.Read<Given>(text);
                }
                catch (Exception) { }
            kept = kept ?? new Given();
            kept.inDay = Math.Max(0, kept.inDay);
            kept.giving = kept.giving ?? "";
            kept.ids = kept.ids ?? new string[0];
            if (kept.open == null || Array.IndexOf(kept.open, null) >= 0)
                kept.open = new Item[0];
            return kept;
        }

        void Check(Item[] items)
        {
            if (items == null || items.Length > 10)
                throw new ArgumentException("ten things at most");
            var all = new Dictionary<string, long>();
            foreach (Item one in items)
            {
                long count = one?.count ?? 0;
                if (count > 0 && one.kind != null)
                {
                    all.TryGetValue(one.kind, out long before);
                    all[one.kind] = count += before;
                }
                if (
                    count < 1
                    || one.kind == null
                    || !rules.MostOfKind.TryGetValue(one.kind, out int most)
                    || count > most
                )
                    throw new ArgumentException(
                        "an event cannot give " + (one == null ? "nothing" : count + " " + one.kind)
                    );
            }
        }

        object Request(object[] a)
        {
            string path = (string)a[0],
                body = (string)a[1];
            bool good =
                path.StartsWith(rules.Paths, StringComparison.Ordinal)
                && path.Length <= 200
                && !path.Contains("..")
                && !path.Contains("//");
            foreach (char c in path)
                good &=
                    c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || "/-_.?=&".IndexOf(c) >= 0;
            if (!good)
                throw new ArgumentException("an event can ask for " + rules.Paths + " only");
            if (body != null && body.Length > rules.LettersSent)
                throw new ArgumentException("an event sends " + rules.LettersSent + " letters at most");
            if (requests >= rules.RequestsAtOnce || asked >= rules.RequestsInMinute)
                throw new InvalidOperationException("too many requests: wait for the answers, and a minute");
            requests++;
            asked++;
            bool open = true;
            // Once, whatever the network says.
            void Got(int status, string text)
            {
                if (!open)
                    return;
                open = false;
                requests--;
                Later(a[2], game.Write(new Reply { status = status, text = text ?? "" }));
            }
            try
            {
                game.Request(path, body, rules.BytesReceived, Got);
            }
            catch
            {
                if (open)
                {
                    open = false;
                    requests--;
                }
                throw;
            }
            return null;
        }

        object LoadPicture(object[] a)
        {
            string picture = (string)a[0];
            if (answers.Count >= rules.AnswersWaiting)
                throw new InvalidOperationException("too many answers wait: go on in the next frame");
            if (pictures.TryGetValue(picture, out List<object> waiting))
            {
                if (waiting == null)
                    Later(a[1], true);
                else if (waiting.Count < rules.AnswersWaiting)
                    waiting.Add(a[1]);
                else
                    throw new InvalidOperationException("too many answers wait: go on in the next frame");
                return null;
            }
            if (picturesWanted++ >= rules.Pictures)
                throw new InvalidOperationException("an event loads " + rules.Pictures + " pictures at most");
            pictures[picture] = waiting = new List<object> { a[1] };
            game.LoadPicture(picture, good =>
            {
                // Once, and one that comes after the end goes at once.
                if (waiting == null)
                    return;
                List<object> all = waiting;
                waiting = null;
                if (script == null)
                {
                    if (good)
                        game.DropPicture(picture);
                    return;
                }
                if (good)
                    pictures[picture] = null;
                else
                    pictures.Remove(picture);
                foreach (object id in all)
                    Later(id, good);
            });
            return null;
        }

        bool Has(string picture)
        {
            return pictures.TryGetValue(picture, out List<object> waiting) && waiting == null;
        }

        // A clock that no window can show would break the game: no number is 0, and no end is a year.
        static double Seconds(double left)
        {
            return left > 0 ? Math.Min(left, 366 * 86400) : 0;
        }

        const string few = "not enough coins";

        int Price(double price, bool coins = true)
        {
            // Also no price below zero, which would give coins, and none that is no number.
            if (!(price >= 0 && price <= 1000000000 && price == Math.Floor(price)))
                throw new ArgumentException(
                    "no price: " + price.ToString(System.Globalization.CultureInfo.InvariantCulture)
                );
            if (coins && price > game.Coins)
                throw new InvalidOperationException(few);
            return (int)price;
        }

        void Text(string text)
        {
            if (text?.Length > rules.LettersInText)
                throw new ArgumentException("a text has " + rules.LettersInText + " letters at most");
        }

        // The arguments, as EventRules.Takes says.
        void Look(string[] takes, object[] a)
        {
            for (int i = 0; i < takes.Length; i++)
            {
                object one = i < a.Length ? a[i] : null;
                string what = takes[i];
                bool may = what.EndsWith("?", StringComparison.Ordinal);
                if (may)
                    what = what.Substring(0, what.Length - 1);
                if (one == null && may)
                    continue;
                if (what == "name")
                    Name((string)one);
                else if (what == "id")
                    Id((string)one);
                else if (what == "text")
                {
                    Text((string)one ?? throw new ArgumentException("a text is missing"));
                }
                else
                {
                    string[] ends = what.Split('-');
                    if (!(one is double n && n >= int.Parse(ends[0]) && n <= int.Parse(ends[1]) && n == Math.Floor(n)))
                        throw new ArgumentException("a whole number from " + ends[0] + " to " + ends[1] + ", please");
                }
            }
        }

        string[] Buttons(object json)
        {
            return Buttons(Read<Texts>(json).list);
        }

        string[] Buttons(string[] all)
        {
            if (all == null || all.Length < 1 || all.Length > rules.Buttons)
                throw new ArgumentException("a window has 1 to " + rules.Buttons + " buttons");
            foreach (string one in all)
                Text(one);
            return all;
        }

        string[] Few(object json)
        {
            string[] all = Read<Texts>(json).list;
            if (all == null || all.Length > 20)
                throw new ArgumentException("20 products at most");
            foreach (string one in all)
                Id(one);
            return all;
        }

        // Names go into paths of files and servers.
        static string Name(string s)
        {
            return Only(s, "-_");
        }

        static string Id(string s)
        {
            return Only(s, "-_.");
        }

        static string Only(string s, string more)
        {
            bool good = !string.IsNullOrEmpty(s) && s.Length <= 60;
            if (good)
                foreach (char c in s)
                    good &= c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || more.IndexOf(c) >= 0;
            return good ? s : throw new ArgumentException("a name has small letters, digits, - and _, and 60 at most");
        }

        T Read<T>(object list)
        {
            return game.Read<T>("{\"list\":" + (string)list + "}");
        }

        string List<T>(T value)
        {
            string json = game.Write(value);
            return json.Substring(8, json.Length - 9);
        }
    }
}
