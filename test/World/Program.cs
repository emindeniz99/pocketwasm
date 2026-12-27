// world.dll EVENTS run FIRST COUNT [PLAYERS] [DAYS]: worlds from these seeds. play SEED/PLAYER or FILE: one phone, with its diary. smaller SEED/PLAYER FILE: the smallest plan that still breaks the same promise.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;

static class Program
{
    static readonly JsonSerializerOptions json = new JsonSerializerOptions
    {
        IncludeFields = true,
        WriteIndented = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };
    static int players = 30,
        days = 30;

    static int Main(string[] a)
    {
        Server.Load(a[0]);
        if (a[1] == "run")
        {
            if (a.Length > 4)
                players = int.Parse(a[4]);
            if (a.Length > 5)
                days = int.Parse(a[5]);
            return Run(ulong.Parse(a[2]), int.Parse(a[3]));
        }
        Plan plan = Get(a[2]);
        if (a[1] == "smaller")
        {
            plan = Smaller(plan);
            System.IO.File.WriteAllText(a[3], JsonSerializer.Serialize(plan, json));
        }
        Broken broken = Play(plan, Console.WriteLine);
        Console.WriteLine(broken == null ? "every promise held" : "WRONG: " + broken.Rule);
        return broken == null ? 0 : 1;
    }

    static Plan Get(string of)
    {
        if (of.EndsWith(".json", StringComparison.Ordinal))
            return JsonSerializer.Deserialize<Plan>(System.IO.File.ReadAllText(of), json);
        string[] parts = of.Split('/');
        ulong seed = ulong.Parse(parts[0]);
        return Plan.Of(seed, int.Parse(parts[1]), Plan.Studio(seed, days), days);
    }

    // A clock that somebody changes stays so for the rest of a start, so each run gets starts of its own.
    static Broken Play(Plan plan, Action<string> say, Server server = null)
    {
        var copy = new Plan { Seed = plan.Seed, Acts = plan.Acts };
        foreach (Start one in plan.Starts)
            copy.Starts.Add(Copy(one));
        return new World(copy, server ?? new Server(plan.Acts), say).Run();
    }

    static T Copy<T>(T one)
    {
        return JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(one, json), json);
    }

    static int Run(ulong first, int count)
    {
        var watch = Stopwatch.StartNew();
        int wrong = 0;
        for (int i = 0; i < count; i++)
        {
            ulong seed = first + (ulong)i;
            List<Act> acts = Plan.Studio(seed, days);
            var server = new Server(acts);
            for (int player = 0; player < players; player++)
            {
                Broken broken = Play(Plan.Of(seed, player, acts, days), null, server);
                if (broken == null)
                    continue;
                wrong++;
                string how = broken.Message.Split('\n')[0];
                Console.WriteLine(
                    "WRONG "
                        + seed
                        + "/"
                        + player
                        + " "
                        + broken.Rule
                        + ": "
                        + (how.Length > 300 ? how.Substring(0, 300) : how)
                );
            }
        }
        Console.WriteLine(
            "worlds "
                + count
                + " days "
                + (long)count * players * days
                + " starts "
                + World.Starts
                + " steps "
                + World.Steps
                + " kills "
                + World.Kills
                + " power "
                + World.PowerCuts
                + " damages "
                + World.Damages
                + " gifts "
                + World.Gifts
                + " sales "
                + World.Sales
                + " wrong "
                + wrong
                + " seconds "
                + (int)watch.Elapsed.TotalSeconds
        );
        return wrong == 0 ? 0 : 1;
    }

    // ---- a smaller case

    static Plan Smaller(Plan plan)
    {
        string rule = Play(plan, null)?.Rule;
        if (rule == null)
            return plan;
        int tried = 0;
        bool Breaks(Plan one)
        {
            tried++;
            return Play(one, null)?.Rule == rule;
        }
        bool isSmaller = true;
        while (isSmaller)
        {
            isSmaller = false;
            // Without some of the starts, then without some of the acts: halves first, one at a time last.
            isSmaller |= Fewer(
                plan.Starts,
                all => new Plan
                {
                    Seed = plan.Seed,
                    Player = plan.Player,
                    Acts = plan.Acts,
                    Starts = all,
                },
                Breaks,
                all => plan.Starts = all
            );
            isSmaller |= Fewer(
                plan.Acts,
                all => new Plan
                {
                    Seed = plan.Seed,
                    Player = plan.Player,
                    Acts = all,
                    Starts = plan.Starts,
                },
                Breaks,
                all => plan.Acts = all
            );
            // Each thing that goes wrong, one after another.
            for (int i = 0; i < plan.Starts.Count; i++)
            {
                void Without(Action<Start> change)
                {
                    Plan one = Copy(plan);
                    string before = JsonSerializer.Serialize(one.Starts[i], json);
                    change(one.Starts[i]);
                    if (before != JsonSerializer.Serialize(one.Starts[i], json) && Breaks(one))
                    {
                        plan = one;
                        isSmaller = true;
                    }
                }
                foreach (Wrong bit in Enum.GetValues(typeof(Wrong)))
                    Without(one => one.Wrong &= ~bit);
                Without(one => one.KillAt = 0);
                Without(one => one.LosesPower = false);
                Without(one => one.IsOld = false);
                Without(one => one.ClockIsWrongBy = 0);
                Without(one => one.Steps /= 2);
                Without(one => one.Steps = Math.Max(0, one.Steps - 1));
            }
            for (int i = 0; i < plan.Acts.Count; i++)
                if (plan.Acts[i].Wrong != "")
                {
                    Plan one = Copy(plan);
                    one.Acts[i].Wrong = "";
                    if (Breaks(one))
                    {
                        plan = one;
                        isSmaller = true;
                    }
                }
        }
        Console.WriteLine(
            "after "
                + tried
                + " tries: "
                + plan.Starts.Count
                + " starts and "
                + plan.Acts.Count
                + " acts of the studio are left"
        );
        return plan;
    }

    static bool Fewer<T>(List<T> all, Func<List<T>, Plan> with, Func<Plan, bool> breaks, Action<List<T>> keep)
    {
        bool isSmaller = false;
        for (int size = Math.Max(1, all.Count / 2); size > 0; size /= 2)
        for (int at = 0; at < all.Count; )
        {
            var fewer = new List<T>(all);
            fewer.RemoveRange(at, Math.Min(size, all.Count - at));
            if (breaks(with(fewer)))
            {
                keep(all = fewer);
                isSmaller = true;
            }
            else
                at += size;
        }
        return isSmaller;
    }
}
