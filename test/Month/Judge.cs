// What a phone wrote down, against what the team wanted. It knows calendar.json and nothing of the host.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

sealed class Judge
{
    readonly Tests t;
    readonly Life life;
    readonly List<Entry> log;

    public Judge(Tests t, Life life)
    {
        this.t = t;
        this.life = life;
        log = life.Log;
    }

    static string When(double hours)
    {
        return Month.Start.AddHours(hours).ToString("MM-dd HH:mm:ss");
    }

    // A test names the first that is wrong, and how many there are.
    void None(string name, IEnumerable<string> wrong)
    {
        string[] all = wrong.ToArray();
        t.Check(life.Name + ": " + name, all.Length == 0, all.Length + ": " + string.Join("; ", all.Take(3)));
    }

    // With the bag alone on the server, the second phone does not know what the first one showed: it asks again and brings nothing, and has a row of days, a race and reports of its own. Nothing may be lost or come twice all the same.
    bool KnowsAll
    {
        get { return life.OnServer != "bag"; }
    }

    static readonly string[] daily = { "daily", "wheel", "balloon", "gem-days" };

    List<Month.Plan> Plans(string name)
    {
        return Month.plans.Where(p => p.name == name).OrderBy(p => p.t).ToList();
    }

    // The start of the game to which this moment belongs.
    double StartOf(double at)
    {
        return log.Last(e => e.Kind == "starts" && e.T <= at).T;
    }

    // Whether players may have the event then. An open game hears of an event that was taken back when it looks again, and has a new version at the next start.
    bool MayBe(string name, double at)
    {
        List<Month.Plan> all = Plans(name);
        const double second = 1 / 3600.0,
            look = 0.1;
        for (int i = 0; i < all.Count; i++)
        {
            if (
                all[i].act == "stop"
                || at < Math.Max(all[i].t, all[i].begins) - second
                || at > all[i].ends + 20 * second
            )
                continue;
            if (i + 1 == all.Count || at < all[i + 1].t + life.Behind + look)
                return true;
            if (all[i + 1].act != "stop" && StartOf(at) < all[i + 1].t + life.Behind + look)
                return true;
        }
        return false;
    }

    bool IsOn(string name, double at)
    {
        List<Month.Plan> all = Plans(name);
        Month.Plan now = all.LastOrDefault(p => p.t <= at);
        return now != null && now.act != "stop" && at >= now.begins && at < now.ends;
    }

    static JsonElement Settings(Month.Plan p)
    {
        return JsonDocument.Parse(p.settings).RootElement;
    }

    static string Items(JsonElement items)
    {
        return string.Join(
            ", ",
            items.EnumerateArray().Select(i => i.GetProperty("count") + " " + i.GetProperty("kind").GetString())
        );
    }

    IEnumerable<Entry> All(string kind, string of = null)
    {
        return log.Where(e => e.Kind == kind && (of == null || e.Of == of));
    }

    // Whether the game was killed, or its disk full, between these moments.
    bool Broke(double from, double to)
    {
        return log.Any(e => e.Kind == "killed" && e.T >= from && e.T <= to)
            || life.Name == "full" && to > 249.9 && from < 290.1;
    }

    public void Look()
    {
        string[] shown = { "window", "view", "badge", "offer", "gets", "pays", "track", "open" };
        None(
            "nothing of an event outside of its time",
            log.Where(e => shown.Contains(e.Kind) && e.Of != "" && !MayBe(e.Of, e.T))
                .Select(e => e.Kind + " of " + e.Of + " at " + When(e.T))
        );
        None("one window at a time", All("two windows").Select(e => e.Of + " over " + e.What + " at " + When(e.T)));
        None("some peace after a closed window", Pushy());
        Days();
        Once();
        Paid();
        Races();
        Money();
        Others();
        Reports();
    }

    IEnumerable<string> Pushy()
    {
        for (int i = 0; i < log.Count; i++)
        {
            bool isClosed =
                log[i].Kind == "answers" && log[i].What.StartsWith("-1")
                || log[i].Kind == "uses" && log[i].What == "close";
            for (int j = i + 1; isClosed && j < log.Count && log[j].T - log[i].T < 4.5 / 3600; j++)
                if (log[j].Kind == "touches" || log[j].Kind == "starts")
                    break;
                else if (log[j].Kind == "window" || log[j].Kind == "view" || log[j].Kind == "screen")
                    yield return log[j].Of + " after " + log[i].Of + " at " + When(log[i].T);
        }
    }

    void Days()
    {
        foreach (string name in daily)
            // What a kill kept from the player comes at the next start, which can be on another day: one for each phone.
            None(
                name + " comes once a day",
                All("gets", name)
                    .GroupBy(e => (int)(e.T / 24))
                    .Where(g =>
                        g.Count()
                            > (name == "balloon" ? 2 : 1)
                                + (
                                    Broke(All("gets", name).LastOrDefault(e => e.T < g.First().T)?.T ?? 0, g.First().T)
                                        ? life.OnServer == ""
                                            ? 1
                                            : 2
                                        : 0
                                )
                        && !life.Cheats
                    )
                    .Select(g => g.Count() + " on day " + (g.Key + 1))
            );
        foreach (string name in new[] { "daily", "wheel", "gem-days" })
            None(
                name + " is there on each day",
                Visits()
                    .Where(v =>
                        v.To - v.From > 0.09
                        // Who writes nonsense over what an event gave loses that event.
                        && !life.Cheats
                        && Plans(name).All(p => p.channel == life.Channel)
                        && IsOn(name, v.From - life.Behind - 0.01)
                        && IsOn(name, v.To)
                        && !Broke(v.From, v.To)
                        // Not when the player had it before on this day, or the day changes meanwhile.
                        && (int)(v.From / 24) == (int)(v.To / 24)
                        && !All("gets", name).Any(e => (int)(e.T / 24) == (int)(v.From / 24) && e.T < v.From)
                        && !All("window", name).Any(e => e.T >= v.From - 0.01 && e.T <= v.To)
                        && !(name == "wheel" && life.Level < 3)
                    )
                    .Select(v => "not at " + When(v.From))
            );
        // Each yes brings something, at once.
        foreach (
            string name in new[]
            {
                "daily",
                "gem-days",
                "hello",
                "overlap",
                "last-day",
                "new-year",
                "chest-day",
                "secret",
                "mistake",
            }
        )
            None(
                name + ": a yes brings the gift",
                All("answers", name)
                    .Where(e =>
                        e.What.StartsWith("0")
                        && !Broke(e.T, e.T + 0.01)
                        && !All("gets", name).Any(g => g.T >= e.T - 0.01 && g.T < e.T + 0.01)
                    )
                    // Killed between a gift and the note about it, the event asks once more.
                    .Where(e => !All("gets", name).Any(g => g.T < e.T && Broke(g.T, g.T + 0.01)))
                    .Where(e => !life.Cheats && KnowsAll)
                    .Select(e => "none at " + When(e.T))
            );
        Rows();
    }

    // The times in which the game was open and had its server.
    IEnumerable<(double From, double To)> Visits()
    {
        for (int i = 0; i < log.Count; i++)
            if (log[i].Kind == "online" && life.Name != "unlucky")
            {
                Entry end = log.Skip(i).FirstOrDefault(e => e.Kind == "ends" || e.Kind == "killed");
                if (end != null)
                    yield return (log[i].T, end.T);
            }
    }

    // The reward of a day grows with each day in a row. A row is not over for whoever came on each day of their own calendar, and it is over after two whole days of ours without a visit.
    void Rows()
    {
        if (life.Cheats || life.Channel != "store" || life.Name == "unlucky" || !KnowsAll)
            return;
        string[] rewards = Settings(Plans("daily")[0])
            .GetProperty("rewards")
            .EnumerateArray()
            .Select(r => r.GetProperty("count") + " " + r.GetProperty("kind").GetString())
            .ToArray();
        int Own(double at) => (int)Math.Floor((at + life.Zone) / 24);
        var came = new HashSet<int>(Visits().Where(v => !Broke(v.From, v.To)).Select(v => Own(v.From)));
        var wrong = new List<string>();
        int place = -1;
        double last = -999;
        foreach (Entry e in All("gets", "daily"))
        {
            bool isRow = Enumerable
                    .Range(Own(last), Math.Max(0, Own(e.T) - Own(last)))
                    .All(day => day == Own(last) || came.Contains(day)),
                isOver = (int)(e.T / 24) - (int)(last / 24) > 2;
            string next = rewards[(place + 1) % rewards.Length];
            if (last >= 0 && (isRow && e.What != next || isOver && e.What != rewards[0]))
                wrong.Add(e.What + " at " + When(e.T) + (isRow ? ", and the player came each day" : ", after a break"));
            place = e.What == next ? (place + 1) % rewards.Length : Array.IndexOf(rewards, e.What);
            last = e.T;
        }
        None("days in a row are those of the player", wrong);
    }

    void Once()
    {
        foreach (string name in Month.plans.Select(p => p.name).Distinct().Except(daily))
        {
            if (life.Cheats)
                continue;
            int most = name == "hunt" ? 3 : 1;
            t.Check(
                life.Name + ": " + name + " gives " + (most == 1 ? "once" : most + " times") + " at most",
                All("gets", name).Count() <= most,
                string.Join(", ", All("gets", name).Select(e => e.What + " at " + When(e.T)))
            );
        }
        // The right thing: that of the version that the player had.
        None(
            "each gift is one that the team wrote down",
            All("gets")
                .Where(e => !Expected(e.Of).Contains(e.What))
                .Select(e => e.Of + " gives " + e.What + " at " + When(e.T))
        );
    }

    IEnumerable<string> Expected(string name)
    {
        foreach (Month.Plan p in Plans(name).Where(p => p.act == "publish"))
        {
            JsonElement s = Settings(p);
            foreach (string key in new[] { "items", "gift", "find", "treasure", "rewards", "prizes" })
                if (s.TryGetProperty(key, out JsonElement items) && items.GetArrayLength() > 0)
                    if (items[0].ValueKind == JsonValueKind.String)
                        foreach (JsonElement one in items.EnumerateArray())
                            yield return one.GetString().Length + " gem";
                    else if (key == "rewards" || key == "prizes")
                        foreach (JsonElement one in items.EnumerateArray())
                            yield return one.GetProperty("count") + " " + one.GetProperty("kind").GetString();
                    else
                        yield return Items(items);
        }
    }

    void Paid()
    {
        foreach (string name in new[] { "offer-a", "offer-b", "offer-c" })
        {
            Entry[] pays = All("pays", name).ToArray(),
                gets = All("gets", name).ToArray();
            // Somebody who paid when the event was nearly over has no later start to get it at.
            t.Check(
                life.Name + ": " + name + " is paid once and comes once",
                pays.Length == gets.Length && pays.Length <= 1,
                "paid "
                    + string.Join(", ", pays.Select(e => e.What + " at " + When(e.T)))
                    + "; got "
                    + string.Join(", ", gets.Select(e => e.What + " at " + When(e.T)))
            );
            JsonElement s = Settings(Plans(name)[0]);
            string[] prices = { s.GetProperty("price") + "", s.GetProperty("laterPrice") + "" };
            None(name + " costs what the team said", pays.Where(e => !prices.Contains(e.What)).Select(e => e.What));
        }
        None("no question for coins that no button named", All("asks").Select(e => e.What + " at " + When(e.T)));
    }

    void Races()
    {
        foreach (string name in new[] { "race-one", "race-two" })
        {
            Month.Plan p = Plans(name)[0];
            int levels = Settings(p).GetProperty("levels").GetInt32(),
                won = 0;
            bool isThere = false;
            foreach (Entry e in log)
                if (e.Kind == "starts")
                    isThere = false;
                else if (e.Kind == "badge" && e.Of == name)
                    isThere = true;
                else if (e.Kind == "wins" && isThere && e.T < p.ends && !Broke(e.T - 0.001, e.T + 0.001))
                    won++;
            bool got = All("gets", name).Any();
            if (life.Name == "unlucky" || life.Name == "full" || life.Cheats || !KnowsAll)
                continue;
            t.Check(
                life.Name + ": " + name + " is won by whoever wins enough levels",
                got == won >= levels,
                won + " of " + levels + " levels, " + (got ? "a prize" : "none")
            );
            t.Check(
                life.Name + ": the statistics of " + name,
                All("track", name).Count(e => e.What == "done") == (got ? 1 : 0)
                    && All("track", name).Count(e => e.What == "begin") == (All("badge", name).Any() ? 1 : 0),
                string.Join(", ", All("track", name).Select(e => e.What))
            );
        }
    }

    void Money()
    {
        int gold = 1000;
        var bag = new List<string>();
        foreach (Entry e in log)
            if (e.Kind == "pays")
                gold -= int.Parse(e.What);
            else if (e.Kind == "gets")
                foreach (string one in e.What.Split(", "))
                    if (one.EndsWith(" gold"))
                        gold += int.Parse(one.Split(' ')[0]);
                    else
                        bag.Add(one);
        t.Same(life.Name + ": the coins at the end", life.Coins, gold);
        t.Same(life.Name + ": the bag at the end", string.Join(",", life.Bag), string.Join(",", bag));
    }

    void Others()
    {
        None(
            "events for its own channel",
            log.Where(e => e.Of != "" && Plans(e.Of).Any(p => p.channel != life.Channel))
                .Select(e => e.Of + " at " + When(e.T))
        );
        None(
            "ten ads a day",
            All("ad").GroupBy(e => (int)(e.T / 24)).Where(g => g.Count() > 10).Select(g => g.Count() + "")
        );
        t.Check(life.Name + ": a rating once in 60 days", All("rating").Count() <= 1);
        if (life.IsOld)
            None(
                "an old game has no event that it cannot show",
                log.Where(e => e.Kind != "open" && (e.Of.StartsWith("race") || e.Of == "balloon")).Select(e => e.Of)
            );
        if (life.Channel == "store" && life.Name != "unlucky")
            None(
                "every event was seen",
                Month
                    .plans.Where(p => p.channel == "store")
                    .Select(p => p.name)
                    .Distinct()
                    .Where(name =>
                        !(life.IsOld && (name.StartsWith("race") || name == "balloon"))
                        && !(life.Level < 5 && name.StartsWith("offer"))
                        && !(life.Level < 3 && (name == "wheel" || name == "questions"))
                        && Visits()
                            .Count(v =>
                                IsOn(name, v.From - life.Behind - 0.01) && IsOn(name, v.To) && v.To - v.From > 0.09
                            ) > 1
                        && !log.Any(e => shownKinds.Contains(e.Kind) && e.Of == name)
                    )
            );
    }

    static readonly string[] shownKinds = { "window", "view", "badge", "offer" };

    // The first version of "gift" fails for whoever has a level above 1 and says yes.
    void Reports()
    {
        double repaired = Plans("gift")[1].t;
        int fails = All("answers", "gift")
            .Where(e =>
                e.What.StartsWith("0")
                && StartOf(e.T) < repaired + life.Behind + 0.1
                && life.Level > 1
                && !All("gets", "gift").Any(g => g.T >= e.T - 0.001 && g.T < e.T + 0.01)
            )
            .GroupBy(e => (int)(e.T / 24))
            .Count();
        var own = life.Reports.Select(r => JsonDocument.Parse(r).RootElement).ToList();
        if (life.Name != "unlucky" && KnowsAll)
            t.Same(
                life.Name + ": a report for each day on which the event failed",
                own.Count(r => r.GetProperty("name").GetString() == "gift"),
                fails
            );
        None(
            "no other event failed",
            own.Where(r => r.GetProperty("name").GetString() != "gift" || r.GetProperty("version").GetInt32() != 1)
                .Select(r => r.ToString())
        );
    }
}
