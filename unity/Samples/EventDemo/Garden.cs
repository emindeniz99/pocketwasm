#if WASM_GUESTS && !WASM_NO_GUEST_SCRIPTS
using System;
using System.Collections.Generic;

namespace PocketWasm.Samples.Events
{
    /// <summary>
    /// What this game gives to the scripts of its events, as "garden". It is in the app for good, so it offers a little more than the first events need.
    /// The coins stay in C#: a script asks for them, pays and gives, and cannot write a number. Only data, and nothing of Unity: HomeScreen shows it.
    /// </summary>
    [Guest("garden")]
    public sealed partial class Garden
    {
        const int MostAtOnce = 100000,
            MostLetters = 10000, // of what a script keeps
            MostButtons = 6;

        internal const int DaySeconds = 24 * 60 * 60;

        // What a player can have beside coins, in the order of the beds in the garden.
        internal static readonly string[] Kinds =
        {
            "seed",
            "sprout",
            "tulip",
            "sunflower",
            "grapes",
            "pumpkin",
            "tree",
        };

        // What the home screen shows of it.
        internal sealed class EventButton
        {
            public string Name,
                Picture,
                Text;
            public bool Waits;
        }

        internal sealed class Gift
        {
            public string What;
            public int Count;
        }

        internal readonly int[] Has = new int[Kinds.Length];
        internal readonly List<EventButton> Buttons = new List<EventButton>();
        internal readonly List<Gift> Gifts = new List<Gift>(); // given, and not shown yet
        internal string Player { get; private set; }

        // Where this device keeps texts, by their names.
        internal Func<string, string> Loads = key => "";
        internal Action<string, string> Saves = (key, text) => { };

        // In your game the time of your server: a player can set the clock of the phone.
        internal Func<DateTime> Clock = () => DateTime.UtcNow;
        internal long Skipped; // seconds that the demo went ahead

        /// <summary>How many coins the player has.</summary>
        public int Coins { get; private set; }

        /// <summary>How many coins the player has spent since the first day.</summary>
        public int Spent { get; private set; }

        /// <summary>How far the player is.</summary>
        public int Level { get; private set; }

        /// <summary>The time, in seconds since 1970.</summary>
        public double Now
        {
            get { return (Clock() - new DateTime(1970, 1, 1)).TotalSeconds + Skipped; }
        }

        /// <summary>The number of the day. It grows by one at midnight UTC, for all players at once.</summary>
        public int Day
        {
            get { return (int)(Now / DaySeconds); }
        }

        /// <summary>Takes so many coins. False: the player has too few, and keeps them.</summary>
        public bool Pay(int price)
        {
            if (price < 0)
                throw new ArgumentException("a price is 0 or more: " + price);
            if (price > Coins)
                return false;
            Coins -= price;
            Spent += price;
            Keep();
            return true;
        }

        /// <summary>Gives the player something, and it flies there: "coin", "seed", "sprout", "tulip", "sunflower", "grapes", "pumpkin" or "tree".</summary>
        public void Give(string what, int count = 1)
        {
            int kind = Array.IndexOf(Kinds, what);
            if (kind < 0 && what != "coin")
                throw new ArgumentException("nothing to give: " + what + ", but coin, " + string.Join(", ", Kinds));
            if (count < 1 || count > MostAtOnce)
                throw new ArgumentException("1 to " + MostAtOnce + " at once: " + count);
            if (kind < 0)
                Coins = Math.Min(Coins + count, int.MaxValue / 2);
            else
                Has[kind] = Math.Min(Has[kind] + count, int.MaxValue / 2);
            // Many of a kind in one frame are one, however often a script gives.
            Gift gift = Gifts.Find(x => x.What == what);
            if (gift == null)
                Gifts.Add(gift = new Gift { What = what });
            gift.Count = Math.Min(gift.Count + count, int.MaxValue / 2);
            Keep();
        }

        /// <summary>A button of an event on the home screen, with a picture and a text below it. A press calls onButton(name). The same name again changes it. waits: with a red point, for something is there to take.</summary>
        public void Button(string name, string picture, string text, bool waits = false)
        {
            EventButton b = Buttons.Find(x => x.Name == name);
            if (b == null && Buttons.Count >= MostButtons)
                throw new InvalidOperationException(MostButtons + " buttons are the most");
            if (b == null)
                Buttons.Add(b = new EventButton { Name = name });
            b.Picture = picture;
            b.Text = text;
            b.Waits = waits;
        }

        /// <summary>Takes a button away. One that is not there is no error.</summary>
        public void RemoveButton(string name)
        {
            Buttons.RemoveAll(x => x.Name == name);
        }

        /// <summary>What the events of this player kept, or "".</summary>
        public string Load()
        {
            return Loads(Player + "/events");
        }

        /// <summary>Keeps a text for this player on the device, such as JSON, for a later start or a later script. The one before goes.</summary>
        public void Save(string text)
        {
            if (text.Length > MostLetters)
                throw new ArgumentException(MostLetters + " letters are the most: " + text.Length);
            Saves(Player + "/events", text);
        }

        // ---- the two players of the demo. A game has one, and knows this of him.

        internal static readonly string[] Players = { "new", "big" };

        internal void Enter(string player)
        {
            if (Array.IndexOf(Players, player) < 0)
                throw new ArgumentException("no player " + player);
            Player = player;
            bool isNew = player == "new";
            Level = isNew ? 2 : 48;
            string kept = Loads(player + "/has");
            string[] n = (
                kept.Length > 0 ? kept
                : isNew ? "500 0 3 1 0 0 0 0 0"
                : "25000 90000 80 41 36 24 17 9 5"
            ).Split(' ');
            Coins = int.Parse(n[0]);
            Spent = int.Parse(n[1]);
            for (int i = 0; i < Has.Length; i++)
                Has[i] = int.Parse(n[i + 2]);
            Buttons.Clear();
            Gifts.Clear();
        }

        void Keep()
        {
            Saves(Player + "/has", Coins + " " + Spent + " " + string.Join(" ", Has));
        }

        // As if nobody had played.
        internal void Forget()
        {
            foreach (string one in Players)
            {
                Saves(one + "/has", "");
                Saves(one + "/events", "");
            }
            Skipped = 0;
        }
    }
}
#endif
