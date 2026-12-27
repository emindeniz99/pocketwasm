// What happens in a world, as data: it follows from a seed, can be written down, and stays the same when a part of it is taken out. So a case can be made smaller.
using System;
using System.Collections.Generic;

/// <summary>What can go wrong in one start of the game.</summary>
[Flags]
enum Wrong
{
    None = 0,

    // The network.
    Offline = 1,
    Lost = 2,
    Slow = 4,
    Cut = 8,
    Stale = 16,
    Odd = 32,
    NoDate = 64,

    // The disk.
    Full = 128,
    Busy = 256,
    Damage = 512,

    // The clock of the phone changes while the game runs.
    Clock = 1024,

    // Nothing is wrong with these: the player puts the game away for a while, or touches twice.
    Away = 2048,
    Twice = 4096,
}

/// <summary>One step of the studio, or of what lies on its server.</summary>
sealed class Act
{
    /// <summary>Milliseconds since the world began.</summary>
    public double At;

    /// <summary>order: all.json has this order now. stop: it is {"stop":true}. half: an upload that is on its way. whole: it is there.</summary>
    public string Kind = "order",
        // Of an order.
        Name = "",
        Module = "",
        Id = "",
        Begins,
        Ends;
    public int No,
        Version,
        Serial,
        Gold = 50;

    /// <summary>What is wrong with the order: unsigned, game, channel, sum, missing, date, json, name, later.</summary>
    public string Wrong = "";
}

/// <summary>One start of the game, until it ends.</summary>
sealed class Start
{
    public double At,
        ClockIsWrongBy; // milliseconds
    public ulong Seed;
    public int Steps = 12;
    public Wrong Wrong;

    /// <summary>0: it ends well. Else the system kills it while it does this thing to its disk, or at the end when it does fewer.</summary>
    public int KillAt;
    public bool LosesPower;

    /// <summary>An app of a year ago, without building blocks.</summary>
    public bool IsOld;
}

sealed class Plan
{
    public ulong Seed;
    public int Player;
    public List<Act> Acts = new List<Act>();
    public List<Start> Starts = new List<Start>();

    const double Hour = 3600000,
        Day = 24 * Hour;

    public static readonly System.DateTime First = new System.DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static string Moment(double at)
    {
        return First.AddMilliseconds(at).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
    }

    /// <summary>A studio with its server, for so many days.</summary>
    public static List<Act> Studio(ulong seed, int days)
    {
        var dice = new Dice(seed);
        var acts = new List<Act>();
        // The orders of each name, newest last.
        var had = new Dictionary<string, List<Act>>();
        var ids = 0;
        Act Order(double at, string name, string module, bool sameVersion = false)
        {
            if (!had.TryGetValue(name, out List<Act> before))
                had[name] = before = new List<Act>();
            int version = 0,
                serial = 0;
            foreach (Act one in before)
            {
                version = Math.Max(version, one.Version);
                serial = Math.Max(serial, one.Serial);
            }
            Act last = before.Count == 0 ? null : before[before.Count - 1];
            var made = new Act
            {
                At = at,
                Name = name,
                Module = module,
                Version = sameVersion && last != null ? last.Version : version + 1,
                Serial = serial + 1,
                // A repair has the id of before, and an event that comes again has a new one.
                Id = last == null || dice.Is(40) ? name + "-" + ++ids : last.Id,
                Gold = 10 + dice.Below(200),
                No = acts.Count,
            };
            acts.Add(made);
            before.Add(made);
            return made;
        }
        Order(0, "day", "daily").Id = "day";
        Order(0, "notes", "notes-1").Id = "notes";
        string[] names = { "chest", "chest", "shop", "shop", "fortune", "race", "gift", "notes", "day" };
        int more = days / 2 + dice.Below(days / 2 + 1);
        for (int i = 0; i < more; i++)
        {
            double at = dice.From(0, days * Day);
            acts.Add(new Act { At = at, Kind = "" });
        }
        // In the order of time, for the numbers count up.
        List<double> times = new List<double>();
        foreach (Act one in acts)
            if (one.Kind == "")
                times.Add(one.At);
        acts.RemoveAll(one => one.Kind == "");
        times.Sort();
        foreach (double at in times)
        {
            int what = dice.Below(100);
            string name = dice.Of(names);
            had.TryGetValue(name, out List<Act> before);
            Act last = before?[before.Count - 1];
            if (what < 4)
            {
                acts.Add(
                    new Act
                    {
                        At = at,
                        Kind = "stop",
                        No = acts.Count,
                    }
                );
                acts.Add(
                    new Act
                    {
                        At = at + dice.From(1, 30) * Hour,
                        Kind = "whole",
                        No = acts.Count,
                    }
                );
                continue;
            }
            if (what < 9)
            {
                acts.Add(
                    new Act
                    {
                        At = at,
                        Kind = "half",
                        No = acts.Count,
                    }
                );
                acts.Add(
                    new Act
                    {
                        At = at + dice.From(0.01, 2) * Hour,
                        Kind = "whole",
                        No = acts.Count,
                    }
                );
                continue;
            }
            Act made;
            if (last != null && what < 22)
            {
                // Taken back: the same order with an end that is now.
                made = Order(at, name, last.Module, true);
                made.Id = last.Id;
                made.Gold = last.Gold;
                made.Ends = Moment(at);
                continue;
            }
            if (last != null && what < 32)
            {
                // Back to an older version.
                Act old = before[dice.Below(before.Count)];
                made = Order(at, name, old.Module);
                made.Version = old.Version;
                made.Id = old.Id;
                made.Gold = old.Gold;
            }
            else
            {
                string module =
                    name == "chest" ? "treasure"
                    : name == "shop" ? "offer"
                    : name == "fortune" ? "wheel"
                    : name == "race" ? "race"
                    : name == "day" ? "daily"
                    : name == "notes" ? dice.Of("notes-1", "notes-2", "notes-2")
                    // The first ones are bad, and it is repaired.
                    : last == null || dice.Is(20) ? dice.Of("short", "greedy")
                    : "treasure";
                made = Order(at, name, module);
                if (name == "day" || name == "notes")
                    made.Id = name;
            }
            if (dice.Is(30))
                made.Begins = Moment(at + dice.From(0, 2) * Day);
            if (name == "race" || dice.Is(80))
                made.Ends = Moment(at + dice.From(0.2, 9) * Day);
            if (dice.Is(12))
                made.Wrong = dice.Of("unsigned", "game", "channel", "sum", "missing", "date", "json", "name", "later");
            // Two people gave their orders the same number.
            if (dice.Is(3) && made.Wrong == "")
            {
                Act twin = Order(at + dice.From(0, 5) * Hour, name, made.Module, true);
                twin.Serial = made.Serial;
                twin.Ends = made.Ends;
            }
        }
        // A small sort that keeps those of one time in their order.
        var sorted = new List<Act>(acts);
        sorted.Sort((a, b) => a.At != b.At ? a.At.CompareTo(b.At) : a.No.CompareTo(b.No));
        return sorted;
    }

    /// <summary>One player with a phone.</summary>
    public static Plan Of(ulong seed, int player, List<Act> acts, int days)
    {
        var dice = new Dice(seed, (ulong)player + 1);
        var plan = new Plan
        {
            Seed = seed,
            Player = player,
            Acts = acts,
        };
        // How bad the life of this phone is, in a hundred: many have a good one, and there everything has to be right.
        int bad = dice.Of(0, 5, 15, 40),
            old = dice.Of(0, 0, days * 100, dice.Below(days * 100));
        // Another zone, with the clock set by hand; or a player who wants tomorrow's reward.
        double clock = dice.Of(0, 0, 0, dice.From(-14, 14) * Hour, dice.From(-400, 400) * Day);
        double at = dice.From(0, 1) * Day;
        while (at < days * Day)
        {
            var one = new Start
            {
                At = at,
                Seed = dice.Next(),
                Steps = 6 + dice.Below(12),
                IsOld = at < old / 100.0 * Day,
                ClockIsWrongBy = clock,
            };
            // Somebody puts the app of before on the phone again.
            if (dice.Is(1))
                one.IsOld = !one.IsOld;
            for (int bit = 1; bit < (int)Wrong.Away; bit <<= 1)
                if (dice.Is(bad / 3))
                    one.Wrong |= (Wrong)bit;
            if (dice.Is(20))
                one.Wrong |= Wrong.Away;
            if (dice.Is(10))
                one.Wrong |= Wrong.Twice;
            if (dice.Is(bad))
                one.KillAt = 1 + dice.Below(dice.Of(20, 60));
            one.LosesPower = dice.Is(bad);
            if (dice.Is(bad / 3))
                clock = dice.Of(0, dice.From(-14, 14) * Hour, dice.From(-400, 400) * Day);
            plan.Starts.Add(one);
            at += dice.Is(5) ? dice.From(2, 6) * Day : dice.From(0.1, 1.9) * Day;
        }
        return plan;
    }
}
