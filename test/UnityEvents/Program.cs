// events.dll FOLDER: what a game that copies UnityGame.cs and UnityEvents.cs can tell and set. FOLDER has wants.wasm of samples/scripts/host.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using EventSample;
using UnityEngine;
using UnityEngine.Networking;

static class Program
{
    static int right,
        wrong;

    static void Same(string what, object got, object wanted)
    {
        if (Equals(got, wanted))
            right++;
        else
        {
            wrong++;
            Console.WriteLine("WRONG " + what + ": " + got + ", should be " + wanted);
        }
    }

    static int Main(string[] a)
    {
        Zones();
        Prepared(File.ReadAllBytes(Path.Combine(a[0], "wants.wasm")));
        Console.WriteLine("events in Unity: " + right + " right, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }

    // The clock of the player is that of a day, and not of the day of this test.
    static void Zones()
    {
        var game = new Game();
        foreach (
            (string zone, int july, int december) in new[]
            {
                ("America/New_York", -240, -300),
                ("Asia/Kolkata", 330, 330),
                ("UTC", 0, 0),
            }
        )
        {
            Environment.SetEnvironmentVariable("TZ", zone);
            TimeZoneInfo.ClearCachedData();
            game.At = new DateTime(2026, 7, 2, 0, 0, 0, DateTimeKind.Utc);
            Same(zone + " in July", game.Facts.minutesFromUtc, july);
            game.At = new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);
            Same(zone + " in December", game.Facts.minutesFromUtc, december);
        }
    }

    static void Prepared(byte[] module) { }
}

sealed class Game : UnityGame
{
    public DateTime At = new DateTime(2026, 7, 2, 0, 0, 0, DateTimeKind.Utc);
    public string Got = "";
    readonly Dictionary<string, string> kept = new Dictionary<string, string>();

    protected override double OwnClock
    {
        get { return (At.Ticks - 621355968000000000) / 10000.0; }
    }

    public override string Load(string key)
    {
        return kept.TryGetValue(key, out string text) ? text : null;
    }

    public override void Save(string key, string text)
    {
        kept[key] = text;
    }

    public override string PlayerName => "Ada";
    public override int Level => 12;
    public override int Coins => 100;
    public override string[] Bought => new string[0];

    public override void Pay(int price) { }

    public override void AskToPay(int price, Action<bool> answer) { }

    public override void Give(string giving, Item[] items)
    {
        Got += NameOf(items);
    }

    public override void Sold(string offer) { }

    public override void ShowOffer(string eventName, Offer offer, double secondsLeft) { }

    public override void HideOffer(string eventName, string id) { }

    public override void ShowBadge(string eventName, string text, double secondsLeft) { }

    public override void HideBadge(string eventName) { }

    public override void ShowWindow(string eventName, WindowContent content, Action<int> answer) { }
}
