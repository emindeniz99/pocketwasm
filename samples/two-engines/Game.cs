// What the game offers to scripts: its public members, under the name game. The generator writes the bridge for QuickJS; the engine in C# has its own in OwnEngine.cs.
using System;
using System.Collections.Generic;
using PocketWasm;

[Guest("game")]
public sealed partial class Game
{
    [GuestHidden]
    public readonly List<string> Said = new List<string>();
    uint seed = 12345;

    public double Gold { get; private set; } = 100;

    public void Log(string text)
    {
        Said.Add(text);
    }

    public double Pay(double price)
    {
        if (!(price >= 0 && price <= Gold))
            throw new InvalidOperationException("not enough gold: " + Gold);
        return Gold -= price;
    }

    public double Random(double below)
    {
        seed = seed * 1664525 + 1013904223;
        return Math.Floor((seed >> 8) / 16777216.0 * below);
    }
}
