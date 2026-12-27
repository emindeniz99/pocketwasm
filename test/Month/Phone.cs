// A phone with the game of a studio: the sample's UnityGame and UnityEvents, a player with habits, and a disk that can be full. What the player got, saw and paid stands in Log.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EventSample;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>The game ends in the middle of what it does: no exception that the sample knows.</summary>
sealed class Killed : Exception { }

sealed class Entry
{
    public double T; // hours since the month began, by the true clock
    public string Kind,
        Of,
        What;
}

/// <summary>What stays when the game ends.</summary>
sealed class Life
{
    public string Name,
        Folder,
        Channel = "store";
    public int Level = 1;
    public double Zone, // hours from UTC
        ClockIsWrongBy; // hours
    public bool IsOld,
        IsFull,
        Cheats;
    public double Behind; // hours that its place of the CDN is late

    // Two phones for each player. bag: what they have is on the server of the game; all: also what the events keep.
    public string OnServer = "";
    public readonly Dictionary<string, string> Server = new Dictionary<string, string>();
    public int Coins;
    public string[] Bag;
    public Func<int, bool> Away = day => false;
    public readonly List<Entry> Log = new List<Entry>();
    public readonly List<string> Reports = new List<string>(),
        Counted = new List<string>();
    uint state;

    public Life(string name, uint seed)
    {
        Name = name;
        state = seed * 2654435761 + 12345;
    }

    public int Dice(int below)
    {
        state = state * 1664525 + 1013904223;
        return (int)((state >> 8) % below);
    }
}

class Phone : UnityGame
{
    public static double True; // hours
    public Life Life;
    public int SavesToLive = int.MaxValue;
    public bool IsDead;
    Owned owned;
    bool changed;

    // What is on the screen.
    public string WindowOf,
        OfferOf;
    public WindowContent Window;
    public Action<int> Answer;
    public Offer Offer;
    public readonly Dictionary<string, string> Badges = new Dictionary<string, string>();

    // What was paid counts when it is saved: a game that ends before has given the coins back.
    readonly List<Entry> unsaved = new List<Entry>();

    public void Say(string kind, string of, string what)
    {
        if (!IsDead)
            (kind == "pays" ? unsaved : Life.Log).Add(
                new Entry
                {
                    T = True,
                    Kind = kind,
                    Of = of,
                    What = what,
                }
            );
    }

    public void Begin()
    {
        string kept = Load("demo.player");
        owned = kept == null ? new Owned { coins = 1000 } : Read<Owned>(kept);
    }

    public Owned Owned
    {
        get { return owned; }
    }

    protected override double OwnClock
    {
        get { return (Month.Start.AddHours(True + Life.ClockIsWrongBy).Ticks - 621355968000000000) / 10000.0; }
    }

    public override void Save(string key, string text)
    {
        if (IsDead || SavesToLive-- <= 0)
        {
            IsDead = true;
            throw new Killed();
        }
        if (IsOnServer(key))
        {
            Life.Server[key] = text;
            return;
        }
        if (Life.IsFull)
            throw new IOException("the disk is full");
        base.Save(key, text);
    }

    public override string Load(string key)
    {
        return !IsOnServer(key) ? base.Load(key)
            : Life.Server.TryGetValue(key, out string text) ? text
            : null;
    }

    bool IsOnServer(string key)
    {
        return Life.OnServer == "all" || Life.OnServer == "bag" && key == "demo.player";
    }

    // As DemoGame: what was paid is saved with what came for it, and otherwise at the end of the frame.
    void Keep()
    {
        Save("demo.player", Write(owned));
        changed = false;
        Life.Log.AddRange(unsaved);
        unsaved.Clear();
    }

    public void EndOfFrame()
    {
        if (!changed)
            return;
        try
        {
            Keep();
        }
        catch (IOException) { }
    }

    public override string PlayerName
    {
        get { return Life.Name; }
    }
    public override int Level
    {
        get { return Life.Level; }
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
        Say("pays", WindowOf ?? "", price + "");
    }

    public override void AskToPay(int price, Action<bool> answer)
    {
        Say("asks", "", price + "");
        answer(false);
    }

    public override void Give(string giving, Item[] items)
    {
        if (Array.IndexOf(owned.given, giving) >= 0)
            return;
        Owned was = Read<Owned>(Write(owned));
        string of = giving.Substring(0, giving.IndexOf('/'));
        owned.given = owned.given.Append(giving).ToArray();
        foreach (Item one in items)
            if (one.kind == "gold")
                owned.coins += one.count;
            else
                owned.bag = owned.bag.Append(one.count + " " + one.kind).ToArray();
        try
        {
            Keep();
        }
        catch
        {
            owned = was;
            throw;
        }
        Say("gets", of, NameOf(items));
    }

    public override void Sold(string offer)
    {
        owned.bought = owned.bought.Append(offer).ToArray();
        changed = true;
    }

    public override void ShowOffer(string eventName, Offer offer, double secondsLeft)
    {
        Offer = offer;
        OfferOf = eventName;
        Say("offer", eventName, offer.price + "");
    }

    public override void HideOffer(string eventName, string id)
    {
        if (OfferOf != eventName)
            return;
        Offer = null;
        OfferOf = null;
    }

    public override void ShowBadge(string eventName, string text, double secondsLeft)
    {
        Badges[eventName] = text;
        Say("badge", eventName, text);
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
        if (Window != null)
            Say("two windows", eventName, WindowOf);
        Window = content;
        WindowOf = eventName;
        Answer = answer;
        Say("window", eventName, content.title + "|" + content.text);
    }
}

/// <summary>The game of version 3, with all building blocks.</summary>
sealed class NewPhone
    : Phone,
        IEventViews,
        IEventHappenings,
        IEventFacts,
        IEventScreens,
        IEventStatistics,
        IEventReminders,
        IEventAds,
        IEventRating,
        IEventVibration,
        IEventStage
{
    public string ViewOf;
    public Part View;
    public Action<string, string> Used;

    public void ShowView(string eventName, Part view, Action<string, string> used)
    {
        if (view == null)
        {
            if (ViewOf == eventName)
                ViewOf = null;
            return;
        }
        if (ViewOf != null && ViewOf != eventName || Window != null && ViewOf == null && WindowOf != eventName)
            Say("two windows", eventName, ViewOf ?? WindowOf);
        if (ViewOf == null)
            Say("view", eventName, "");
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
        Say("screen", "", name);
        return true;
    }

    public void Track(string eventName, int version, string name, Fact[] facts)
    {
        Say("track", eventName, name);
        Life.Counted.Add(eventName + " " + name);
    }

    public bool Remind(string eventName, string id, string text, double seconds)
    {
        Say("reminds", eventName, seconds + "");
        return true;
    }

    public void Forget(string eventName, string id) { }

    public Action<string> Ad;

    public void ShowAd(string place, Action<string> answer)
    {
        Say("ad", "", place);
        Ad = answer;
    }

    public void AskForRating()
    {
        Say("rating", "", "");
    }

    public void Vibrate(bool isStrong) { }

    public readonly Dictionary<object, Action> Stage = new Dictionary<object, Action>();

    public void Put(object thing, string asset, string place, Action touched, Action<bool> answer)
    {
        Stage[thing] = touched;
        Say("thing", "", asset);
        answer(true);
    }

    public void Move(object thing, string place, double seconds) { }

    public void Play(object thing, string animation) { }

    public void TakeAway(object thing)
    {
        Stage.Remove(thing);
    }
}
