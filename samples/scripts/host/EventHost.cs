// What a script can call, with a limit for each thing. Copy this folder into your game and change the rules, not the checks. game.d.ts tells the authors of events the same list.
using System;
using System.Collections.Generic;
using WasmCore;
using WasmCore.Scripts;

#if UNITY_5_3_OR_NEWER
// Without these lines a WebGL build does not check arrays. The attribute is in Runtime/Checks.cs of the package, src/WasmCore/Checks.cs here: copy that file too, once.
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, true)]
[assembly: Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, true)]
#endif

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

    /// <summary>What an event gave so far. giving: how many times; open: what the game was to get when this was saved.</summary>
    [Serializable]
    public sealed class Given
    {
        public double day;
        public int inDay,
            giving;
        public string[] ids = new string[0];
        public Item[] open = new Item[0];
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

        /// <summary>The price is checked: a whole number from 0 to what the player has.</summary>
        void Pay(int price);

        /// <summary>Gives things that are checked, and saves the player before it returns. giving: a name that no other one has.
        /// When the game ends in the middle, the same giving comes again at the next start. Save the name with the player, and give nothing for one that you know: then each reward comes once.</summary>
        void Give(string giving, Item[] items);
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

        /// <summary>For the statistics. More in a minute is dropped without an error.</summary>
        public int TracksInMinute = 30,
            FactsAtOnce = 10,
            LettersInFact = 100;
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
        }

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
            window,
            buying;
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
            var all = new Dictionary<string, Func<object[], object>>
            {
                ["playerName"] = a => game.PlayerName,
                ["level"] = a => game.Level,
                ["coins"] = a => game.Coins,
                ["bought"] = a => List(new Texts { list = game.Bought }),
                ["pay"] = a =>
                {
                    Pay(Price((double)a[0]));
                    return null;
                },
                ["giveItems"] = a =>
                {
                    Item[] items = Read<Items>(a[0]).list;
                    Check(items);
                    Give(Kept(), items);
                    return null;
                },
                ["nameOf"] = a =>
                {
                    Item[] items = Read<Items>(a[0]).list;
                    Check(items);
                    return game.NameOf(items);
                },
                ["giveDrawn"] = a => Drawn(Name((string)a[0]), Read<Choices>(a[1]).list),
                ["giveReward"] = a => Reward(Name((string)a[0]), Read<Items>(a[1]).list),
                ["showOffer"] = a =>
                {
                    ShowOffer(game.Read<Offer>((string)a[0]), (double)a[1]);
                    return null;
                },
                ["hideOffer"] = a =>
                {
                    string id = Name((string)a[0]);
                    if (offer?.id == id)
                    {
                        offer = null;
                        game.HideOffer(id);
                    }
                    return null;
                },
                ["showBadge"] = a =>
                {
                    game.ShowBadge(Text(a[0]), a[1] == null ? -1 : Seconds((double)a[1]));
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
                    Save("/saved", (string)a[0]);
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
                ["buy"] = a =>
                {
                    if (buying)
                        throw new InvalidOperationException("the store is open already");
                    buying = true;
                    try
                    {
                        Action<string> got = Once<string>(rules.SecondsForBuy, r =>
                            Later(a[1], r == "bought" || r == "cancelled" ? r : "failed", () => buying = false)
                        );
                        game.Buy(Id((string)a[0]), got);
                    }
                    catch
                    {
                        buying = false;
                        throw;
                    }
                    return null;
                },
            };
            AddBlocks(all);
            if (rules.May == null)
            {
                Functions = all;
                return;
            }
            Functions = new Dictionary<string, Func<object[], object>>();
            foreach (string one in rules.May)
                if (all.TryGetValue(one, out var f))
                    Functions[one] = f;
                else if (rules.Optional != null && Array.IndexOf(rules.Optional, one) >= 0)
                    Functions[one] = a =>
                        throw new NotSupportedException("this game has no " + one + ": ask has() first");
        }

        /// <summary>The script that got <see cref="Functions"/>. It may stand still for an answer from now on.</summary>
        public void Begin(JzScript script)
        {
            this.script = script;
            script.MayWait = true;
            // What was on its way when the game ended.
            Given kept = Kept();
            if (kept.open.Length > 0)
                Finish(kept);
        }

        /// <summary>Tells the game's server that the event failed, where, and with what: at most once a day for each version. Call it with what a call of the script threw, and from <see cref="Script.Unhandled"/>, before <see cref="End"/>.
        /// It sends the class of the error, the line, and which function of the game refused. It does not send the message, for a script can write the name of a player into it, and nothing of the player or the device.</summary>
        public void Failed(Exception e)
        {
            if (script == null || !(e is ScriptException || e is WasmTrap))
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
            double now =
                script?.Clock != null ? script.Clock() : (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
            return Math.Floor(now / 86400000);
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
            saves = letters = changes = 0;
            passed += milliseconds;
            long begin = script.Steps;
            // All answers together get the steps of one call, and the timers what is left. Those that come meanwhile, and those for which no steps are left, wait for the next frame.
            for (int n = answers.Count; n > 0 && script != null && script.Steps - begin < script.MostSteps; n--)
            {
                Answer one = answers.Dequeue();
                one.Then?.Invoke();
                if (one.Function == null)
                    script.Answer(one.Id, one.Value);
                else
                    script.Call(one.Function, (object[])one.Value);
            }
            script?.Advance(milliseconds, script.Steps - begin);
            Redraw();
        }

        /// <summary>The event is over. Answers that still come go nowhere.</summary>
        public void End()
        {
            script = null;
            if (view != null)
                ((IEventViews)game).ShowView(null, null);
            view = null;
            isNew = false;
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
        void Later(object id, object value, Action then = null)
        {
            if (script != null)
                answers.Enqueue(
                    new Answer
                    {
                        Id = id,
                        Value = value,
                        Then = then,
                    }
                );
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
            bool open = true;
            // Once, however often somebody touches the button: another window can be open by then.
            try
            {
                game.ShowWindow(content, place =>
                {
                    if (!open)
                        return;
                    open = window = false;
                    Later(id, place < 0 ? null : (object)place);
                });
            }
            catch
            {
                if (open)
                    open = window = false;
                throw;
            }
        }

        WindowContent Content(WindowContent w)
        {
            Text(w.title);
            Text(w.text);
            Buttons(w.buttons);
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
            game.ShowOffer(offer, Seconds(secondsLeft));
            this.offer = offer;
            sold = false;
        }

        // Who pays the price of the offer that is there has bought it, once.
        void Pay(int price)
        {
            game.Pay(price);
            if (offer == null || sold || price != offer.price || Array.IndexOf(game.Bought, offer.id) >= 0)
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
            Give(kept, items);
            return true;
        }

        static bool IsNew(Given kept, string id)
        {
            if (Array.IndexOf(kept.ids, id) >= 0)
                return false;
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
            Give(kept, all[place].items);
            return place;
        }

        // That it is given and what it is stand in one file, which is saved in one step. When the game ends before the player has it, Begin goes on here.
        void Give(Given kept, Item[] items)
        {
            if (kept.open.Length > 0)
                Finish(kept);
            double day = Today();
            if (kept.day != day)
            {
                kept.day = day;
                kept.inDay = 0;
            }
            if (kept.inDay >= rules.RewardsInDay)
                throw new InvalidOperationException("an event gives " + rules.RewardsInDay + " times a day at most");
            Room(2, 0);
            kept.inDay++;
            kept.giving++;
            kept.open = items;
            Save("/given", game.Write(kept), false);
            Finish(kept);
        }

        void Finish(Given kept)
        {
            game.Give(name + "/" + kept.giving, kept.open);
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
            if (check)
                Room(1, text.Length);
            saves++;
            letters += text.Length;
            game.Save(name + key, text);
        }

        Given Kept()
        {
            string text = game.Load(name + "/given");
            return text == null ? new Given() : game.Read<Given>(text);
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
            string picture = Name((string)a[0]);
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
