// The game of a studio on UnityGame, with a bag as that of DemoGame, and what a player remembers of it. Nothing here helps the host: it breaks when a promise does.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EventSample;

/// <summary>A promise that did not hold. Rule: its words, the same for each case, so that a smaller case is one of the same kind.</summary>
sealed class Broken : Exception
{
    public readonly string Rule;

    /// <summary>The first one of this run: the host has places that take every exception.</summary>
    public static Broken First;

    public Broken(string rule, string how)
        : base(how)
    {
        Rule = rule;
        First = First ?? this;
    }
}

/// <summary>As in DemoGame.cs.</summary>
[Serializable]
public sealed class Owned
{
    public int coins;
    public string[] bag = new string[0],
        bought = new string[0],
        given = new string[0];
}

/// <summary>What is true of a player whatever happens to the phone: what was saved, given and paid.</summary>
sealed class Truth
{
    /// <summary>What the last save that ended well wrote for each key, and what one was writing when the app was killed.</summary>
    public readonly Dictionary<string, string> Saved = new Dictionary<string, string>(),
        Writing = new Dictionary<string, string>();

    /// <summary>Everything that was ever written for a key.</summary>
    public readonly Dictionary<string, HashSet<string>> Ever = new Dictionary<string, HashSet<string>>();

    /// <summary>Keys whose files somebody damaged: what comes next is taken as it is.</summary>
    public readonly HashSet<string> Damaged = new HashSet<string>();

    /// <summary>What Give said that the player has. Gold: what each giving is worth, also one that did not end.</summary>
    public readonly HashSet<string> Seen = new HashSet<string>();

    /// <summary>Went with a bag that somebody damaged. The events have noted that they gave it, and give it no more.</summary>
    public readonly HashSet<string> Lost = new HashSet<string>();
    public readonly Dictionary<string, int> Gold = new Dictionary<string, int>(),
        Paid = new Dictionary<string, int>();
    public int Begun = 1000;

    /// <summary>The order that this phone followed last, for each event.</summary>
    public readonly Dictionary<string, int> Followed = new Dictionary<string, int>();
}

class Phone : UnityGame
{
    const string Bag = "demo.player";
    public Truth Truth;
    public Action<string> Say;
    public Func<string, bool> IsOpen;

    /// <summary>What a title on the screen says of the order it came from has to be true.</summary>
    public Action<string, string> Shows;
    Owned owned;
    bool changed;
    int price = -1;

    // What is on the screen, and whose it is.
    public string WindowOf,
        OfferOf,
        ViewOf;
    public WindowContent Window;
    public Action<int> Answer;
    public Part View;
    public Action<string, string> Used;
    public readonly Dictionary<string, string> Badges = new Dictionary<string, string>();

    public Owned Owned
    {
        get { return owned; }
    }

    protected override double OwnClock
    {
        get { return Outside.Clock; }
    }

    /// <summary>False: another program has the file of the player, and this game does not begin without it.</summary>
    public bool Begin()
    {
        string kept;
        try
        {
            kept = Load(Bag);
        }
        catch (IOException)
        {
            return false;
        }
        bool isDamaged = Truth.Damaged.Remove(Bag);
        owned = kept == null ? new Owned { coins = 1000 } : Read<Owned>(kept);
        var names = new HashSet<string>(owned.given);
        if (names.Count != owned.given.Length)
            throw new Broken("no reward twice", "the bag has a giving two times: " + string.Join(", ", owned.given));
        if (isDamaged)
        {
            Truth.Lost.UnionWith(Truth.Gold.Keys);
            Truth.Lost.ExceptWith(names);
            Truth.Seen.Clear();
            Truth.Seen.UnionWith(names);
        }
        foreach (string one in Truth.Seen)
            if (!names.Contains(one))
                throw new Broken(
                    "no reward is lost that the player saw",
                    one + " was there, and is not after the start"
                );
        int has = Truth.Begun;
        foreach (string one in owned.given)
            has += Truth.Gold.TryGetValue(one, out int gold)
                ? gold
                : throw new Broken("no reward twice", "nobody gave " + one);
        foreach (string one in owned.bought)
            has -= Truth.Paid.TryGetValue(one, out int paid)
                ? paid
                : throw new Broken("what is paid is bought", "nobody paid for " + one);
        if (has != owned.coins)
            throw new Broken(
                "coins are what was given and paid",
                "the player has " + owned.coins + ", and it should be " + has
            );
        Say("has " + owned.coins + " coins, " + owned.given.Length + " givings, " + owned.bought.Length + " offers");
        return true;
    }

    // ---- what events and the game save

    public override string Load(string key)
    {
        string got = base.Load(key);
        if (Truth.Damaged.Contains(key))
        {
            if (got != null && !(Truth.Ever.TryGetValue(key, out HashSet<string> ever) && ever.Contains(got)))
                throw new Broken("a damaged file is never taken for a good one", key + " is " + got);
            // The file before, or nothing. Who holds the bag looks at it alone.
            if (key != Bag)
                Truth.Damaged.Remove(key);
            return Known(key, got);
        }
        Truth.Saved.TryGetValue(key, out string saved);
        if (got != saved && !(Truth.Writing.TryGetValue(key, out string writing) && got == writing))
            throw new Broken(
                "what was saved is there after the start",
                key + " is " + (got ?? "nothing") + ", and it was " + (saved ?? "nothing")
            );
        return Known(key, got);
    }

    // This is what counts from now on.
    string Known(string key, string got)
    {
        Truth.Saved[key] = got;
        Truth.Writing.Remove(key);
        if (key.EndsWith("/serial", StringComparison.Ordinal))
            if (got == null)
                Truth.Followed.Remove(key.Substring(0, key.IndexOf('/')));
            else
                Truth.Followed[key.Substring(0, key.IndexOf('/'))] = int.Parse(got.Split(' ')[0]);
        return got;
    }

    public override void Save(string key, string text)
    {
        // UnityGame reads a key before it writes it for the first time. So what a save of before left is known by then.
        Load(key);
        int point = key.IndexOf('/');
        if (
            point > 0
            && key[0] != '_'
            && !key.EndsWith("/serial", StringComparison.Ordinal)
            && !IsOpen(key.Substring(0, point))
        )
            throw new Broken("an event that did not begin changes nothing", key);
        Truth.Writing[key] = text;
        if (!Truth.Ever.TryGetValue(key, out HashSet<string> ever))
            Truth.Ever[key] = ever = new HashSet<string>();
        ever.Add(text);
        try
        {
            base.Save(key, text);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            // Either the one before stays, or this one is there and what failed came after it.
            Say("cannot save " + key + ": " + e.Message);
            throw;
        }
        Truth.Writing.Remove(key);
        Truth.Saved[key] = text;
        if (key.EndsWith("/serial", StringComparison.Ordinal))
        {
            string name = key.Substring(0, point);
            int serial = int.Parse(text.Split(' ')[0]);
            if (Truth.Followed.TryGetValue(name, out int last) && serial < last)
                throw new Broken(
                    "a phone never goes back to an older order",
                    name + " went from " + last + " to " + serial
                );
            Truth.Followed[name] = serial;
        }
    }

    // ---- the bag, as DemoGame has it

    void Keep()
    {
        Save(Bag, Write(owned));
        changed = false;
    }

    public void Frame()
    {
        if (changed)
            try
            {
                Keep();
            }
            // The phone is full. The next frame tries again.
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
    }

    public override string PlayerName
    {
        get { return "Deniz"; }
    }
    public override int Level
    {
        get { return 7; }
    }
    public override int Coins
    {
        get { return owned.coins; }
    }
    public override string[] Bought
    {
        get { return owned.bought; }
    }

    public override void Pay(int price)
    {
        owned.coins -= price;
        changed = true;
        this.price = price;
        Say("pays " + price);
        if (owned.coins < 0)
            throw new Broken("coins are never below zero", owned.coins + " after a payment of " + price);
    }

    public override void AskToPay(int price, Action<bool> answer)
    {
        Say("is asked to pay " + price);
        answer(false);
    }

    public override void Give(string giving, Item[] items)
    {
        if (Outside.Disk.IsDead)
            throw new Killed();
        if (Array.IndexOf(owned.given, giving) >= 0)
            return;
        int gold = 0;
        foreach (Item item in items)
            if (item.kind == "gold")
                gold += item.count;
            else
                owned.bag = More(owned.bag, item.count + " " + item.kind);
        // The same name is the same thing, or the first one never came to the player.
        Truth.Gold[giving] = gold;
        owned.given = More(owned.given, giving);
        owned.coins += gold;
        Keep();
        if (!Truth.Seen.Add(giving))
            throw new Broken("no reward twice", giving);
        World.Gifts++;
        Say("gets " + giving + ": " + NameOf(items));
    }

    public override void Sold(string offer)
    {
        owned.bought = More(owned.bought, offer);
        changed = true;
        Truth.Paid[offer] = price;
        World.Sales++;
        Say("has bought " + offer);
    }

    static string[] More(string[] all, string one)
    {
        Array.Resize(ref all, all.Length + 1);
        all[all.Length - 1] = one;
        return all;
    }

    // ---- the screen

    public override void ShowOffer(string eventName, Offer offer, double secondsLeft)
    {
        Shows(eventName, offer.title);
        OfferOf = eventName;
    }

    public override void HideOffer(string eventName, string id)
    {
        if (OfferOf == eventName)
            OfferOf = null;
    }

    public override void ShowBadge(string eventName, string text, double secondsLeft)
    {
        if (text.IndexOf('|') > 0)
            Shows(eventName, text);
        Badges[eventName] = text;
    }

    public override void HideBadge(string eventName)
    {
        Badges.Remove(eventName);
    }

    public override void ShowWindow(string eventName, WindowContent content, Action<int> answer)
    {
        if (content == null)
        {
            if (WindowOf == eventName)
                Window = null;
            return;
        }
        Shows(eventName, content.title);
        if (Window != null || ViewOf != null && ViewOf != eventName)
            throw new Broken("one window at a time", eventName + " over " + (WindowOf ?? ViewOf));
        Window = content;
        WindowOf = eventName;
        Answer = answer;
        Say(eventName + " shows " + content.title + ": " + content.text.Replace('\n', ' '));
    }
}

/// <summary>The app of today: with views, happenings, screens, statistics and the rest that a race needs.</summary>
sealed class NewPhone : Phone, IEventViews, IEventHappenings, IEventScreens, IEventStatistics
{
    public void ShowView(string eventName, Part view, Action<string, string> used)
    {
        if (view == null)
        {
            if (ViewOf == eventName)
                ViewOf = null;
            return;
        }
        if (Window != null && WindowOf != eventName || ViewOf != null && ViewOf != eventName)
            throw new Broken("one window at a time", eventName + " over " + (ViewOf ?? WindowOf));
        if (ViewOf == null)
            Say(eventName + " shows its view");
        ViewOf = eventName;
        View = view;
        Used = used;
    }

    public string[] Happenings
    {
        get { return new[] { "levelWon" }; }
    }

    public bool OpenScreen(string name, string data)
    {
        return true;
    }

    public void Track(string eventName, int version, string name, Fact[] facts) { }
}
