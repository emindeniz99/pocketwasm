// events.dll FOLDER: what a game that copies UnityGame.cs and UnityEvents.cs can tell and set. FOLDER has chance.wasm of samples/scripts/host.
using System;
using System.Collections.Generic;
using System.IO;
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
        Prepared(File.ReadAllBytes(Path.Combine(a[0], "chance.wasm")));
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

    // An event of a server. Prepare gives the game the start of its random numbers, and the prizes.
    static void Prepared(byte[] module)
    {
        string sum;
        using (var sha = SHA256.Create())
            sum = BitConverter.ToString(sha.ComputeHash(module)).Replace("-", "").ToLowerInvariant();
        string order =
            "{\"name\":\"chance\",\"version\":3,\"module\":{\"file\":\"chance.3.wasm\",\"sha256\":\""
            + sum
            + "\"},\"functions\":[\"giveDrawn\",\"showBadge\"]}";
        byte[] all = Encoding.UTF8.GetBytes(
            JsonUtility.ToJson(
                new Orders
                {
                    list = new[]
                    {
                        new Order { name = "chance", order = order },
                    },
                }
            )
        );
        UnityWebRequest.Server = url => url.EndsWith("all.json") ? all : module;
        var heard = new List<string>();
        string play(int? seed, bool hears = true)
        {
            string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            var game = new Game();
            var events = new UnityEvents(game, "https://example.com/events/", folder);
            if (hears)
                events.Prepare = (name, host, script) =>
                {
                    heard.Add(name + " " + host.Version + ", steps " + script.Steps);
                    script.Seed = seed;
                    host.Draw = below => below - 1;
                };
            events.Look();
            for (int i = 0; i < 5; i++)
            {
                game.Step();
                events.Advance(16);
            }
            events.End();
            Directory.Delete(folder, true);
            return game.Badge;
        }
        string first = play(7);
        Same("the event began", first != null && first.Contains(", place 2"), true);
        Same("what Prepare gets, before the first step", string.Join("; ", heard), "chance 3, steps 0");
        Same("the same start", play(7), first);
        Same("another one", play(8) != first, true);
        Same("none", play(null) != play(null), true);
        Same("a game without Prepare", play(null, false) != null, true);
    }
}

sealed class Game : UnityGame
{
    public DateTime At = new DateTime(2026, 7, 2, 0, 0, 0, DateTimeKind.Utc);
    public string Badge;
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

    public override void Give(string giving, Item[] items) { }

    public override void Sold(string offer) { }

    public override void ShowOffer(string eventName, Offer offer, double secondsLeft) { }

    public override void HideOffer(string eventName, string id) { }

    public override void ShowBadge(string eventName, string text, double secondsLeft)
    {
        Badge = text;
    }

    public override void HideBadge(string eventName) { }

    public override void ShowWindow(string eventName, WindowContent content, Action<int> answer) { }
}
