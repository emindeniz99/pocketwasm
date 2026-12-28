// A game with marked methods, one for each way that a value can go.
using System;
using System.Collections.Generic;
using LiveGame;
using WasmCore;

public enum Rarity
{
    Common,
    VeryRare,
}

[Guest]
public partial struct Offer
{
    public string Name;
    public int Price;
    public Rarity Rarity;
}

[Guest]
public sealed partial class Item
{
    public string Name { get; set; } = "sword";
    public int Worth { get; set; } = 30;
}

[Guest("shop")]
public sealed partial class Shop
{
    public int Gold { get; set; } = 100;

    [GuestHidden]
    public readonly List<string> Said = new List<string>();

    [GuestHidden]
    public Action<string> Hears;

    public void Say(string text)
    {
        Said.Add(text);
        Hears?.Invoke(text);
    }

    public Item First()
    {
        return new Item();
    }

    [CanRepair]
    public partial int Price(Item item, int level);

    int OldPrice(Item item, int level)
    {
        Said.Add("old price");
        if (level < 0)
            throw new ArgumentException("no level " + level);
        return item.Worth - level * 10;
    }

    // The game pays, and says so.
    [CanRepair]
    public partial void Pay(int price);

    void OldPay(int price)
    {
        Gold -= price;
    }

    [CanRepair]
    public partial Item Best(Item[] all, string by);

    Item OldBest(Item[] all, string by)
    {
        return all[0];
    }
}

// No guest knows this class.
public partial class Rules
{
    [CanRepair]
    public static partial double Difficulty(int level, double before);

    static double OldDifficulty(int level, double before)
    {
        return before * level;
    }

    [CanRepair("rules.offers")]
    protected internal virtual partial Offer[] Offers(int? most, List<string> names, Rarity rarity, bool isOpen);

    Offer[] OldOffers(int? most, List<string> names, Rarity rarity, bool isOpen)
    {
        var all = new Offer[Math.Min(most ?? 9, names.Count)];
        for (int i = 0; i < all.Length; i++)
            all[i] = new Offer
            {
                Name = names[i],
                Rarity = rarity,
                Price = isOpen ? 1 : 0,
            };
        return all;
    }

    // A word of C# as a name, and more arguments than there are registers for.
    [CanRepair]
    public static partial long Sum(long @event, Offer a, Offer b, Offer c, float f, byte[] bytes, string r);

    static long OldSum(long @event, Offer a, Offer b, Offer c, float f, byte[] bytes, string r)
    {
        return @event + a.Price + b.Price + c.Price + (long)f + bytes.Length + r.Length;
    }

    [CanRepair]
    private partial void Start();

    public int Starts;

    void OldStart()
    {
        Starts++;
    }

    public void Begin()
    {
        Start();
    }
}
