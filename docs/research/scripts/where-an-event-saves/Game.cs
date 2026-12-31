// A game with the host of events and little else, for size.sh: all events of a server at a time, and a bag. StandIn.cs of the trial app has what it uses of Unity.
using System;
using EventSample;
using UnityEngine;
using PocketWasm;

static class Small
{
    static int Main(string[] a)
    {
        if (a.Length == 0)
            return 0;
        var game = new Bag { publicKey = a[0], gameId = "a", channel = "store" };
        var events = new UnityEvents(game, "https://example.com/events/", Application.persistentDataPath);
        events.Look();
        for (int i = 0; i < 100; i++)
        {
            Scene.Frame();
            events.Advance(16);
        }
        events.Touched("daily");
        events.Tell("levelWon", 1);
        events.End();
        return game.Coins;
    }
}

sealed class Bag : UnityGame
{
    string all = "";
    public override string PlayerName => "A";
    public override int Level => 12;
    public override int Coins => all.Length;
    public override string[] Bought => new string[0];

    public override void Pay(int price) => Save("bag", all = all.Substring(price));

    public override void AskToPay(int price, Action<bool> answer) => answer(false);

    public override void Give(string giving, Item[] items) => Save("bag", all += giving + NameOf(items));

    public override void Sold(string offer) => Save("sold", offer);

    public override void ShowOffer(string eventName, Offer offer, double secondsLeft) => Debug.Log(offer.title);

    public override void HideOffer(string eventName, string id) { }

    public override void ShowBadge(string eventName, string text, double secondsLeft) => Debug.Log(text);

    public override void HideBadge(string eventName) { }

    public override void ShowWindow(string eventName, WindowContent content, Action<int> answer) => answer(0);
}

namespace WasmTrial
{
    static class Trial { }
}
