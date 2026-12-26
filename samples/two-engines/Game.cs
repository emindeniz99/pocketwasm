// What the game offers to scripts. This list exists once, for each engine.
using System;
using System.Collections.Generic;
using WasmCore.Samples;

sealed class Game
{
    public readonly List<string> Log = new List<string>();
    double gold = 100;
    uint seed = 12345;

    public void GiveTo(IScripts scripts)
    {
        scripts.Give("log", a =>
        {
            Log.Add((string)a[0]);
            return null;
        });
        scripts.Give("gold", a => gold);
        scripts.Give("pay", a =>
        {
            var price = (double)a[0];
            if (!(price >= 0 && price <= gold))
                throw new InvalidOperationException("not enough gold: " + gold);
            return gold -= price;
        });
        scripts.Give("random", a =>
        {
            seed = seed * 1664525 + 1013904223;
            return Math.Floor((seed >> 8) / 16777216.0 * (double)a[0]);
        });
    }
}
