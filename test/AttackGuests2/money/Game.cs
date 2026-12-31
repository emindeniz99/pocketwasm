// The class of a game for all guests, with the check that a good programmer writes for a price.
using System;
using PocketWasm;

public enum Chest
{
    Wood,
    Gold,
}

[Guest("game")]
public sealed partial class Game
{
    [GuestHidden]
    public string Got = "";

    [GuestHidden]
    public int Rewards;

    public void Pay(int price)
    {
        Got = "pay " + price;
    }

    public void PayLong(long price)
    {
        Got = "long " + price;
    }

    public void PayDouble(double price)
    {
        Got = "double " + price.ToString("R");
        if (price < 0 || price > 100)
            throw new InvalidOperationException("no price");
        Got += " passes";
    }

    public void PaySmall(byte price)
    {
        Got = "small " + price;
    }

    public void Open(Chest chest)
    {
        Got = "chest " + chest;
    }

    public void Reward()
    {
        Rewards++;
    }
}
