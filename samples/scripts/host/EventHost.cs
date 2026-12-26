// What a script can call, with a limit for each thing. Copy this folder into your game and change the rules, not the checks. game.d.ts tells the authors of events the same list.
using System;
using System.Collections.Generic;
using WasmCore.Scripts;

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

    /// <summary>The game behind the script. An answer may come at once, later, or never, and from the main thread. UnityGame.cs is one, TestGame.cs another.</summary>
    public interface IEventGame
    {
        string PlayerName { get; }
        int Level { get; }
        int Coins { get; }
        string[] Bought { get; }

        /// <summary>The price is checked: a whole number from 0 to what the player has.</summary>
        void Pay(int price);
        void Give(Item item);
        void Sold(string offer);

        void ShowOffer(Offer offer, double secondsLeft);
        void HideOffer(string id);

        /// <param name="secondsLeft">Below 0: no clock.</param>
        void ShowBadge(string text, double secondsLeft);
        void HideBadge();

        /// <summary>One at a time. The answer is the place of the button, or -1 when the player closes the window.</summary>
        void ShowWindow(WindowContent content, Action<int> answer);

        /// <summary>What the game keeps for this player, or null. A game with a server keeps it there: a player can change what is on the device.</summary>
        string Load(string key);
        void Save(string key, string text);

        string Setting(string name);

        /// <summary>The path is checked. An answer that is longer than most is a failure. Status 0: no answer.</summary>
        void Request(string path, string body, int most, Action<int, string> answer);
        void LoadPicture(string name, Action<bool> answer);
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

        /// <summary>What can be given, and how much of it at a time. A kind that is not here is never given.</summary>
        public Dictionary<string, int> MostOfKind = new Dictionary<string, int>
        {
            ["gem"] = 100,
            ["gold"] = 1000,
            ["skin"] = 1,
        };
        public int RewardsInDay = 10;
        public int LettersSaved = 4000;
        public int LettersInText = 1000,
            Buttons = 4;

        /// <summary>How a path has to begin.</summary>
        public string Paths = "/events/";
        public int RequestsAtOnce = 2,
            RequestsInMinute = 10,
            LettersSent = 4000,
            BytesReceived = 100000;
        public int Pictures = 8;

        /// <summary>More of them are dropped without an error: a script that plays too much is no reason to end an event.</summary>
        public int SoundsInSecond = 5,
            EffectsInSecond = 5;
    }

    /// <summary>One event: the functions that its script gets, and the limits. Make one, make the script with <see cref="Functions"/>, and give it to <see cref="Begin"/>. Call <see cref="Advance"/> in each frame.</summary>
    public sealed class EventHost
    {
        sealed class Answer
        {
            public object Id,
                Value;
        }

        readonly string name;
        readonly IEventGame game;
        readonly EventRules rules;
        readonly Queue<Answer> answers = new Queue<Answer>();
        readonly List<string> pictures = new List<string>();
        JzScript script;

        // The offer that is there: what is paid now is for it.
        string shown;
        bool window,
            buying;
        int requests,
            asked,
            sounds,
            effects,
            picturesWanted;
        double minute,
            second;

        public readonly Dictionary<string, Func<object[], object>> Functions;

        /// <param name="name">The name of the event: small letters, digits and -. What it saves belongs to this name.</param>
        public EventHost(string name, IEventGame game, EventRules rules = null)
        {
            this.name = Name(name);
            this.game = game;
            this.rules = rules = rules ?? new EventRules();
            var all = new Dictionary<string, Func<object[], object>>
            {
                ["playerName"] = a => game.PlayerName,
                ["level"] = a => game.Level,
                ["coins"] = a => game.Coins,
                ["bought"] = a => List(new Texts { list = game.Bought }),
                ["pay"] = a =>
                {
                    game.Pay(Price((double)a[0]));
                    if (shown != null)
                        game.Sold(shown);
                    return null;
                },
                ["giveItems"] = a =>
                {
                    Give(Read<Items>(a[0]).list);
                    return null;
                },
                ["giveReward"] = a => Reward(Name((string)a[0]), Read<Items>(a[1]).list),
                ["showOffer"] = a =>
                {
                    ShowOffer(game.Read<Offer>((string)a[0]), (double)a[1]);
                    return null;
                },
                ["hideOffer"] = a =>
                {
                    shown = null;
                    game.HideOffer(Name((string)a[0]));
                    return null;
                },
                ["showBadge"] = a =>
                {
                    game.ShowBadge(Text(a[0]), a[1] == null ? -1 : Math.Max(0, (double)a[1]));
                    return null;
                },
                ["hideBadge"] = a =>
                {
                    game.HideBadge();
                    return null;
                },
                ["ask"] = Ask,
                ["askThen"] = Ask,
                ["askNow"] = a =>
                {
                    Free();
                    object one = script.Wait();
                    Window(new WindowContent { text = Text(a[0]), buttons = Buttons(a[1]) }, one);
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
                    game.Save(this.name + "/saved", (string)a[0]);
                    return null;
                },
                ["remote"] = a => game.Setting(Name((string)a[0])),
                ["request"] = Request,
                ["loadPicture"] = LoadPicture,
                ["playSound"] = a =>
                {
                    string sound = Name((string)a[0]);
                    if (sounds++ < rules.SoundsInSecond)
                        game.PlaySound(sound);
                    return null;
                },
                ["playEffect"] = a =>
                {
                    string effect = Name((string)a[0]);
                    if (effects++ < rules.EffectsInSecond)
                        game.PlayEffect(effect);
                    return null;
                },
                ["products"] = a =>
                {
                    string[] ids = Few(a[0]);
                    game.FindProducts(ids, found => Later(a[1], List(new Products { list = found ?? new Product[0] })));
                    return null;
                },
                ["buy"] = a =>
                {
                    if (buying)
                        throw new InvalidOperationException("the store is open already");
                    buying = true;
                    try
                    {
                        game.Buy(Id((string)a[0]), r =>
                        {
                            buying = false;
                            Later(a[1], r);
                        });
                    }
                    catch
                    {
                        buying = false;
                        throw;
                    }
                    return null;
                },
            };
            if (rules.May == null)
            {
                Functions = all;
                return;
            }
            Functions = new Dictionary<string, Func<object[], object>>();
            foreach (string one in rules.May)
                if (all.TryGetValue(one, out var f))
                    Functions[one] = f;
        }

        /// <summary>The script that got <see cref="Functions"/>. It may stand still for an answer from now on.</summary>
        public void Begin(JzScript script)
        {
            this.script = script;
            script.MayWait = true;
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
                asked = 0;
            }
            // Those that come meanwhile wait for the next frame.
            for (int n = answers.Count; n > 0 && script != null; n--)
            {
                Answer one = answers.Dequeue();
                script.Answer(one.Id, one.Value);
            }
            script?.Advance(milliseconds);
        }

        /// <summary>The event is over. Answers that still come go nowhere.</summary>
        public void End()
        {
            script = null;
            answers.Clear();
        }

        // An answer never goes into a script that is running: it waits for the next frame.
        void Later(object id, object value)
        {
            if (script != null)
                answers.Enqueue(new Answer { Id = id, Value = value });
        }

        object Ask(object[] a)
        {
            Window(new WindowContent { text = Text(a[0]), buttons = Buttons(a[1]) }, a[2]);
            return null;
        }

        void Free()
        {
            if (window)
                throw new InvalidOperationException("a window of this event is open already");
        }

        void Window(WindowContent content, object id)
        {
            Free();
            window = true;
            try
            {
                game.ShowWindow(content, place =>
                {
                    window = false;
                    Later(id, place < 0 ? null : (object)place);
                });
            }
            catch
            {
                window = false;
                throw;
            }
        }

        WindowContent Content(WindowContent w)
        {
            Text(w.title);
            Text(w.text);
            Buttons(w.buttons);
            if (!string.IsNullOrEmpty(w.picture) && !pictures.Contains(w.picture))
                throw new ArgumentException("load the picture first: " + w.picture);
            return w;
        }

        void ShowOffer(Offer offer, double secondsLeft)
        {
            Name(offer.id);
            Text(offer.title);
            Price(offer.price, false);
            Check(offer.items);
            game.ShowOffer(offer, Math.Max(0, secondsLeft));
            shown = offer.id;
        }

        // First kept, then given: when the game ends between, a player misses a reward and does not get two.
        object Reward(string id, Item[] items)
        {
            Check(items);
            string key = name + "/rewards",
                kept = game.Load(key) ?? "\n";
            if (kept.Contains("\n" + id + "\n"))
                return false;
            Count();
            game.Save(key, kept + id + "\n");
            foreach (Item one in items)
                game.Give(one);
            return true;
        }

        void Give(Item[] items)
        {
            Check(items);
            Count();
            foreach (Item one in items)
                game.Give(one);
        }

        void Check(Item[] items)
        {
            if (items == null || items.Length > 10)
                throw new ArgumentException("ten things at most");
            foreach (Item one in items)
                if (
                    one == null
                    || one.kind == null
                    || !rules.MostOfKind.TryGetValue(one.kind, out int most)
                    || one.count < 1
                    || one.count > most
                )
                    throw new ArgumentException(
                        "an event cannot give " + (one == null ? "nothing" : one.count + " " + one.kind)
                    );
        }

        void Count()
        {
            string day =
                    Math.Floor(
                        script == null
                            ? 0
                            : (
                                script.Clock != null
                                    ? script.Clock()
                                    : (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds
                            ) / 86400000
                    ) + " ",
                key = name + "/today",
                kept = game.Load(key);
            int count =
                kept != null && kept.StartsWith(day, StringComparison.Ordinal)
                    ? int.Parse(kept.Substring(day.Length))
                    : 0;
            if (count >= rules.RewardsInDay)
                throw new InvalidOperationException("an event gives " + rules.RewardsInDay + " times a day at most");
            game.Save(key, day + (count + 1));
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
            string picture = Name((string)a[0]);
            if (pictures.Contains(picture))
            {
                Later(a[1], true);
                return null;
            }
            if (picturesWanted++ >= rules.Pictures)
                throw new InvalidOperationException("an event loads " + rules.Pictures + " pictures at most");
            game.LoadPicture(picture, good =>
            {
                if (good)
                    pictures.Add(picture);
                Later(a[1], good);
            });
            return null;
        }

        int Price(double price, bool coins = true)
        {
            // Also no price below zero, which would give coins, and none that is no number.
            if (!(price >= 0 && price <= 1000000000 && price == Math.Floor(price)))
                throw new ArgumentException("no price: " + price);
            if (coins && price > game.Coins)
                throw new InvalidOperationException("not enough coins");
            return (int)price;
        }

        string Text(object text)
        {
            return ((string)text)?.Length <= rules.LettersInText
                ? (string)text
                : throw new ArgumentException("a text has " + rules.LettersInText + " letters at most");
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
