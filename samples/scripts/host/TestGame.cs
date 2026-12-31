// The game without a screen: it writes down what a player would see and lets a test answer. For tests of events and of EventHost.
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace EventSample
{
    public sealed class TestGame
        : IEventGame,
            IEventViews,
            IEventHappenings,
            IEventFacts,
            IEventScreens,
            IEventStatistics,
            IEventReminders,
            IEventAds,
            IEventSharing,
            IEventRating,
            IEventVibration,
            IEventStage
    {
        static readonly JsonSerializerOptions fields = new JsonSerializerOptions { IncludeFields = true };

        public readonly List<string> Happened = new List<string>(),
            Bag = new List<string>(),
            Sales = new List<string>();
        public readonly Dictionary<string, string> Kept = new Dictionary<string, string>(),
            Settings = new Dictionary<string, string>();
        public Action<int> Window;
        public Action<bool> Picture;
        public Action<int, string> Reply;
        public Action<string> Store;
        public Offer Shown;

        public string PlayerName
        {
            get { return "Ayşe"; }
        }

        public string NameOf(Item[] items)
        {
            return string.Join(", ", Array.ConvertAll(items, one => one.count + " " + one.kind));
        }

        public int Level { get; set; } = 12;
        public int Coins { get; set; } = 1000;
        public string[] Bought
        {
            get { return Sales.ToArray(); }
        }

        /// <summary>What happened since the last look, in one line.</summary>
        public string Look()
        {
            string r = string.Join("; ", Happened);
            Happened.Clear();
            return r;
        }

        public void Pay(int price)
        {
            Coins -= price;
            Happened.Add("pays " + price);
        }

        /// <summary>The game's own question for coins that no button named.</summary>
        public Action<bool> Pays;

        public void AskToPay(int price, Action<bool> answer)
        {
            Pays = answer;
            Happened.Add("asks to pay " + price);
        }

        /// <summary>The game ends now, before the player has it.</summary>
        public bool Ends;
        public readonly HashSet<string> Known = new HashSet<string>();

        public void Give(string giving, Item[] items)
        {
            if (Ends)
                throw new System.IO.IOException("the game ended");
            if (!Known.Add(giving))
                return;
            foreach (Item item in items)
            {
                Bag.Add(item.count + " " + item.kind);
                Happened.Add("gets " + item.count + " " + item.kind);
            }
        }

        public void Sold(string offer)
        {
            Sales.Add(offer);
        }

        public void ShowOffer(string eventName, Offer offer, double secondsLeft)
        {
            Shown = offer;
            Happened.Add("offer " + offer.id + " for " + offer.price + ", " + secondsLeft + " s");
        }

        public void HideOffer(string eventName, string id)
        {
            Shown = null;
            Happened.Add("no offer");
        }

        public void ShowBadge(string eventName, string text, double secondsLeft)
        {
            Happened.Add("badge " + text + " " + secondsLeft);
        }

        public void HideBadge(string eventName)
        {
            Happened.Add("no badge");
        }

        public void ShowWindow(string eventName, WindowContent w, Action<int> answer)
        {
            if (w == null)
            {
                Happened.Add("no window");
                return;
            }
            Window = answer;
            Happened.Add(
                "window "
                    + w.title
                    + "|"
                    + w.text
                    + "|"
                    + w.picture
                    + "|"
                    + string.Join(",", w.buttons)
                    + (w.price > 0 ? " for " + w.price : "")
            );
        }

        /// <summary>The view as one line: column(text Hello, button go Play), and what calls the script. With several events, that of the one that came last and is still there.</summary>
        public string View
        {
            get { return views.Count == 0 ? null : views[views.Count - 1].Line; }
        }
        public Action<string, string> Used
        {
            get { return views.Count == 0 ? null : views[views.Count - 1].Used; }
        }
        readonly List<(string Of, string Line, Action<string, string> Used)> views =
            new List<(string, string, Action<string, string>)>();

        public void ShowView(string eventName, Part view, Action<string, string> used)
        {
            views.RemoveAll(one => one.Of == eventName);
            if (view != null)
                views.Add((eventName, Line(view), used));
            Happened.Add(view == null ? "no view" : "view");
        }

        static string Line(Part p)
        {
            string r = p.kind;
            foreach (string one in new[] { p.id, p.text, p.style })
                r += string.IsNullOrEmpty(one) ? "" : " " + one;
            if (p.kind == "bar" || p.kind == "clock" || p.kind == "tabs")
                r += " " + p.value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (p.price > 0)
                r += " for " + p.price;
            return p.Parts.Count == 0 ? r : r + "(" + string.Join(", ", p.Parts.ConvertAll(Line)) + ")";
        }

        public string[] Happenings
        {
            get { return new[] { "levelWon", "levelLost", "coinsSpent" }; }
        }

        public Facts Facts { get; set; } =
            new Facts
            {
                language = "tr",
                country = "TR",
                platform = "android",
                app = "2.1.0",
                days = 3,
                minutesFromUtc = 180,
            };
        public string Player { get; set; }
        public string Secret { get; set; } = "only-the-team-knows-this";

        public bool OpenScreen(string name, string data)
        {
            Happened.Add("opens " + name + " " + data);
            return name == "levels";
        }

        public void Track(string eventName, int version, string name, Fact[] facts)
        {
            Happened.Add(
                "tracks "
                    + eventName
                    + " "
                    + version
                    + " "
                    + name
                    + " "
                    + string.Join(",", Array.ConvertAll(facts, f => f.name + "=" + f.text + f.number))
            );
        }

        /// <summary>Whether the player allows messages.</summary>
        public bool Allows = true;

        public bool Remind(string eventName, string id, string text, double seconds)
        {
            if (Allows)
                Happened.Add("reminds " + eventName + "/" + id + " " + text + " in " + seconds);
            return Allows;
        }

        public void Forget(string eventName, string id)
        {
            Happened.Add("forgets " + eventName + "/" + id);
        }

        public Action<string> Ad;
        public Action<bool> Shares;

        public void ShowAd(string place, Action<string> answer)
        {
            Ad = answer;
            Happened.Add("ad " + place);
        }

        public void Share(string text, string picture, Action<bool> answer)
        {
            Shares = answer;
            Happened.Add("shares " + text + "|" + picture);
        }

        public void AskForRating()
        {
            Happened.Add("rating");
        }

        public void Vibrate(bool isStrong)
        {
            Happened.Add("vibrates " + (isStrong ? "strong" : "light"));
        }

        /// <summary>The things in the scene, by their asset, and what is on its way.</summary>
        public readonly Dictionary<object, (string Asset, string Place, Action Touched)> Stage =
            new Dictionary<object, (string, string, Action)>();
        public Action<bool> Brings;

        public void Put(object thing, string asset, string place, Action touched, Action<bool> answer)
        {
            Happened.Add("puts " + asset + " " + place);
            Brings = good =>
            {
                if (good)
                    Stage[thing] = (asset, place, touched);
                answer(good);
            };
        }

        public void Move(object thing, string place, double seconds)
        {
            Happened.Add("moves " + Stage[thing].Asset + " " + place + " in " + seconds);
        }

        public void Play(object thing, string animation)
        {
            Happened.Add("plays " + Stage[thing].Asset + " " + animation);
        }

        public void TakeAway(object thing)
        {
            if (Stage.Remove(thing, out var one))
                Happened.Add("takes away " + one.Asset);
        }

        public string Load(string key)
        {
            return Kept.TryGetValue(key, out string text) ? text : null;
        }

        public void Save(string key, string text)
        {
            Kept[key] = text;
        }

        public string Setting(string name)
        {
            return Settings.TryGetValue(name, out string value) ? value : null;
        }

        public void Request(string path, string body, int most, Action<int, string> answer)
        {
            Reply = answer;
            Happened.Add("asks " + path + " " + body);
        }

        public void LoadPicture(string name, Action<bool> answer)
        {
            Picture = answer;
            Happened.Add("loads " + name);
        }

        public void DropPicture(string name)
        {
            Happened.Add("drops " + name);
        }

        public void PlaySound(string name)
        {
            Happened.Add("sound " + name);
        }

        public void PlayEffect(string name)
        {
            Happened.Add("effect " + name);
        }

        /// <summary>The store never says what it has.</summary>
        public bool IsSilent;

        public void FindProducts(string[] ids, Action<Product[]> answer)
        {
            if (IsSilent)
                return;
            answer(Array.ConvertAll(ids, id => new Product
                {
                    id = id,
                    title = "Product " + id,
                    price = "₺49,99",
                }));
        }

        public void Buy(string id, Action<string> answer)
        {
            Store = answer;
            Happened.Add("store " + id);
        }

        public T Read<T>(string json)
        {
            return JsonSerializer.Deserialize<T>(json, fields);
        }

        public string Write<T>(T value)
        {
            return JsonSerializer.Serialize(value, fields);
        }
    }
}
