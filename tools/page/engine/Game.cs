using System;
using System.Collections.Generic;
using PocketWasm;

/// <summary>What the game gives to scripts: these members, and nothing else.</summary>
[Guest("game")]
public sealed partial class Game
{
    readonly List<string> bag = new List<string>();

    public string Player => "Ada";
    public int Level => 7;
    public int Gold { get; private set; } = 120;

    public void Buy(string thing, int price)
    {
        if (price < 0 || price > Gold)
            throw new InvalidOperationException("not enough gold for " + thing);
        Gold -= price;
        bag.Add(thing);
    }

    public string[] Bag() => bag.ToArray();
}
