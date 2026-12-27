// One phone lives through its plan. After each step the promises are asked. README.md has them in words.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using EventSample;
using UnityEngine;
using UnityEngine.Networking;

sealed class World
{
    readonly Plan plan;
    readonly Server server;
    readonly Action<string> say;
    readonly Truth truth = new Truth();
    readonly Disk disk = new Disk();

    // Of the start that runs.
    Start start;
    Phone phone;
    UnityEvents events;
    double now;
    Dice net,
        dice;
    readonly HashSet<string> opened = new HashSet<string>();
    readonly Dictionary<string, int> followedBefore = new Dictionary<string, int>();

    // When an answer is there, and which orders it has, when it is a whole all.json.
    readonly Queue<(double At, Server.State Orders, double Sent, bool SaysTime)> due =
        new Queue<(double, Server.State, double, bool)>();
    readonly Dictionary<IEnumerator, (double At, Server.State Orders, double Sent, bool SaysTime)> waits =
        new Dictionary<IEnumerator, (double, Server.State, double, bool)>();
    Server.State heard;

    public static long Steps,
        Starts,
        Kills,
        Gifts,
        Sales,
        Damages,
        PowerCuts;

    // What a new process has: none of the static fields of the one before.
    static readonly Action forget = (Action)
        typeof(UnityGame)
            .GetMethod("Forget", BindingFlags.NonPublic | BindingFlags.Static)
            .CreateDelegate(typeof(Action));
    static readonly IList stores = (IList)
        typeof(EventHost).GetField("stores", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);

    public World(Plan plan, Server server, Action<string> say)
    {
        this.plan = plan;
        this.server = server;
        this.say = say;
        Application.persistentDataPath = "/data";
    }

    bool Is(Wrong what)
    {
        return (start.Wrong & what) != 0;
    }

    // With these the event has to be there, and all that was promised.
    bool IsWell
    {
        get { return (start.Wrong & ~(Wrong.Away | Wrong.Twice | Wrong.Clock)) == 0 && start.KillAt == 0; }
    }

    void Say(string line)
    {
        say?.Invoke(Plan.Moment(now) + " " + line);
    }

    /// <summary>Null: every promise held.</summary>
    public Broken Run()
    {
        Outside.Disk = disk;
        disk.Start(false, new Dice(plan.Seed));
        double free = 0;
        Broken.First = null;
        foreach (Start one in plan.Starts)
        {
            start = one;
            now = Math.Max(one.At, free);
            try
            {
                Play();
            }
            catch (Broken e)
            {
                Say("WRONG: " + e.Rule + ": " + e.Message);
                return e;
            }
            free = now;
        }
        return null;
    }

    void Clock()
    {
        Outside.Clock = Server.Unix(now) + start.ClockIsWrongBy;
    }

    void Play()
    {
        Starts++;
        net = new Dice(start.Seed, 1);
        var other = new Dice(start.Seed, 2);
        Outside.Dice = new Dice(start.Seed, 3);
        Clock();
        if (Is(Wrong.Damage))
            Damage(disk.Damage(other));
        if (Is(Wrong.Full))
            disk.Room = other.Below(other.Of(500, 5000, 200000));
        if (Is(Wrong.Busy))
        {
            disk.Busy = 10;
            disk.Turn = other.Next();
        }
        disk.KillAt = start.KillAt;
        Say(
            "starts "
                + (start.IsOld ? "the old app" : "")
                + (start.Wrong == Wrong.None ? "" : " with " + start.Wrong)
                + (start.KillAt > 0 ? ", killed at " + start.KillAt : "")
        );
        forget();
        stores.Clear();
        Time.realtimeSinceStartup = 0;
        opened.Clear();
        waits.Clear();
        due.Clear();
        heard = null;
        followedBefore.Clear();
        foreach (KeyValuePair<string, int> one in truth.Followed)
            followedBefore[one.Key] = one.Value;
        phone = start.IsOld ? new Phone() : new NewPhone();
        phone.Truth = truth;
        phone.Say = Say;
        phone.Shows = Shows;
        phone.IsOpen = name => Array.IndexOf(events.Open, name) >= 0;
        phone.server = "https://game";
        phone.publicKey = Convert.ToBase64String(Server.Key);
        phone.gameId = "world";
        Debug.Said = say == null ? null : line => Say("console: " + line.Split('\n')[0]);
        UnityWebRequest.Server = url => new byte[0];
        UnityWebRequest.Sent = Sent;
        bool begins = false;
        Try(() => begins = phone.Begin());
        if (begins)
        {
            Try(() => events = new UnityEvents(phone, "https://cdn/", "/data"));
            Try(events.Look);
            double looked = now;
            for (int i = 0; i < start.Steps && !disk.IsDead; i++)
            {
                dice = new Dice(start.Seed, (ulong)i + 10);
                Step(ref looked);
                Steps++;
            }
            if (!disk.IsDead && IsWell)
            {
                // It looks once more, and all that is on its way comes.
                Try(events.Look);
                for (int i = 0; i < 4; i++)
                    Step(ref looked, true);
                AskAtTheEnd();
            }
            // It ends well, or the system takes it away without a word.
            if (!disk.IsDead && start.KillAt == 0 && !start.LosesPower)
                Try(events.End);
        }
        if (disk.IsDead)
            Kills++;
        if (start.LosesPower)
            PowerCuts++;
        Say(disk.IsDead ? "is killed" : "ends");
        // What an app does after its last breath reaches nothing.
        disk.Start(start.LosesPower, new Dice(start.Seed, 4));
    }

    // Which key the file belongs to, as UnityGame names them.
    void Damage(string path)
    {
        const string of = "/data/events/key-";
        if (path == null)
            return;
        Damages++;
        Say("a file is damaged: " + path);
        if (!path.StartsWith(of, StringComparison.Ordinal))
            return;
        var key = new StringBuilder();
        for (int i = of.Length; i < path.Length && path[i] != '.'; i++)
            if (path[i] != '-')
                key.Append(path[i]);
            else
            {
                key.Append((char)Convert.ToInt32(path.Substring(i + 1, 2), 16));
                i += 2;
            }
        truth.Damaged.Add(key.ToString());
    }

    /// <summary>What the game calls from its own loop. Only the end of the app may come out of it.</summary>
    void Try(Action act)
    {
        try
        {
            act();
        }
        catch (Killed)
        {
            if (!disk.IsDead)
                throw new Broken("no exception reaches the game", "the app was killed, and lives");
        }
        catch (Exception e) when (!(e is Broken))
        {
            throw new Broken("no exception reaches the game", e.GetType().Name + ": " + e.Message + e.StackTrace);
        }
        // One that broke below code that takes every exception.
        if (Broken.First != null)
            throw Broken.First;
    }

    static void Break(string rule, string how)
    {
        throw new Broken(rule, how);
    }

    // ---- the network

    void Sent(UnityWebRequest ask)
    {
        bool isOrders = ask.Url == "https://cdn/all.json";
        double late = net.From(0.02, 0.6),
            old = net.From(0, 60);
        ask.Said = new Dictionary<string, string>();
        ask.responseCode = 0;
        ask.result = UnityWebRequest.Result.ConnectionError;
        if (disk.IsDead)
            return;
        if (Is(Wrong.Slow))
            late = net.From(0.02, net.Of(2, 20, 200));
        if (Is(Wrong.Stale) && net.Is(50))
            old = net.From(0, 3 * 86400);
        bool isGone = Is(Wrong.Offline) || Is(Wrong.Lost) && net.Is(40);
        byte[] file = null;
        Server.State from = null;
        if (isGone)
            late = Math.Min(late + 10, 200);
        else if (isOrders)
        {
            from = server.When(now - old * 1000);
            file = from.All;
        }
        else if (ask.Url.StartsWith("https://cdn/", StringComparison.Ordinal))
            file = server.File(ask.Url.Substring(12));
        else if (ask.Url.Contains("/pictures/"))
        {
            if (net.Is(80))
                file = new byte[]
                {
                    0x89,
                    80,
                    78,
                    71,
                    13,
                    10,
                    26,
                    10,
                    0,
                    0,
                    0,
                    13,
                    73,
                    72,
                    68,
                    82,
                    0,
                    0,
                    0,
                    64,
                    0,
                    0,
                    0,
                    64,
                };
        }
        else
            file = Encoding.ASCII.GetBytes("{}");
        bool isWhole = true;
        if (!isGone)
        {
            ask.responseCode = file == null ? 404 : 200;
            ask.result = file == null ? UnityWebRequest.Result.ProtocolError : UnityWebRequest.Result.Success;
            if (Is(Wrong.Odd) && net.Is(40))
            {
                // A hotel that wants a password, a server that is ill, an answer that is no answer.
                isWhole = false;
                file = net.Of(
                    Encoding.ASCII.GetBytes("<html>Welcome</html>"),
                    new byte[0],
                    new byte[3000],
                    Encoding.ASCII.GetBytes("null")
                );
                if (net.Is(30))
                {
                    ask.responseCode = 500;
                    ask.result = UnityWebRequest.Result.ProtocolError;
                }
            }
            if (file != null && Is(Wrong.Cut) && net.Is(40))
            {
                int n = net.Below(file.Length + 1);
                bool isHeard = net.Is(50);
                isWhole &= n == file.Length && isHeard;
                Array.Resize(ref file, n);
                if (!isHeard)
                    ask.result = UnityWebRequest.Result.ConnectionError;
            }
            if (!Is(Wrong.NoDate) || net.Is(50))
            {
                ask.Said["Date"] = System
                    .DateTime.UnixEpoch.AddMilliseconds(Server.Unix(now - old * 1000))
                    .ToString("r");
                ask.Said["Age"] = Math.Floor(old) + "";
            }
            if (file != null && !ask.downloadHandler.Take(file) && ask.result == UnityWebRequest.Result.Success)
                ask.result = UnityWebRequest.Result.ConnectionError;
        }
        if (say != null)
            Say(
                "asks for "
                    + ask.Url
                    + ": "
                    + ask.responseCode
                    + (isWhole ? "" : ", not as it lies there")
                    + ", after "
                    + (int)(late * 1000)
                    + " ms"
            );
        due.Enqueue((now + late * 1000, isWhole ? from : null, now, ask.Said.ContainsKey("Date")));
    }

    // Unity goes on with a coroutine in the first frame after its answer.
    void Hear()
    {
        foreach (IEnumerator one in phone.Running.ToArray())
        {
            if (!waits.TryGetValue(one, out var its))
                waits[one] = its = due.Dequeue();
            if (its.At > now)
                continue;
            heard = its.Orders ?? heard;
            bool saysTime = its.Orders != null && its.SaysTime;
            Try(() =>
            {
                if (one.MoveNext())
                    waits[one] = due.Dequeue();
                else
                {
                    phone.Running.Remove(one);
                    waits.Remove(one);
                }
            });
            if (disk.IsDead)
                return;
            // It took so long until the app looked, and both headers leave out what is less than a second.
            double most = now - its.Sent + 2000;
            if (saysTime && Math.Abs(phone.Now - Server.Unix(now)) > most)
                Break(
                    "the clock of the server counts, whatever that of the phone says",
                    "it is " + (phone.Now - Server.Unix(now)) / 1000 + " s wrong"
                );
        }
    }

    // ---- a step of the game

    // quiet: a second in which the player touches nothing.
    void Step(ref double looked, bool quiet = false)
    {
        double seconds =
            quiet ? 1
            : Is(Wrong.Away) && dice.Is(15) ? dice.From(60, dice.Of(400, 4000, 40000))
            : dice.From(0.02, dice.Of(1, 8));
        bool isBack = seconds >= 60;
        now += seconds * 1000;
        // The clock of the app stands still while the phone sleeps, on some phones.
        bool sleeps = isBack && dice.Is(50);
        Time.realtimeSinceStartup += sleeps ? 0.02f : (float)seconds;
        disk.Turn++;
        if (!quiet && Is(Wrong.Clock) && dice.Is(20))
            start.ClockIsWrongBy += dice.From(-30, 30) * 3600000;
        Clock();
        if (isBack)
            Say("comes back after " + (int)seconds + " s");
        if (isBack || now - looked >= 300000)
        {
            looked = now;
            Try(events.Look);
        }
        Hear();
        if (disk.IsDead)
            return;
        Try(phone.Frame);
        Try(() => events.Advance(sleeps ? 20 : seconds * 1000));
        if (disk.IsDead)
            return;
        Ask();
        if (!quiet)
            Try(Touch);
        if (!disk.IsDead)
            Ask();
    }

    void Touch()
    {
        if (phone.Window != null)
        {
            if (dice.Is(20))
                return;
            int place = dice.Is(80) ? 0 : dice.Below(phone.Window.buttons.Length + 1) - 1;
            Action<int> answer = phone.Answer;
            phone.Window = null;
            Say("touches " + place + " of " + phone.WindowOf);
            answer(place);
            if (Is(Wrong.Twice))
                answer(0);
        }
        else if (phone.ViewOf != null)
        {
            if (dice.Is(40))
                phone.Used(dice.Of("close", "play", "bar", "nothing"), "");
        }
        else if (phone.OfferOf != null && dice.Is(50))
            events.Touched(phone.OfferOf);
        else if (phone.Badges.Count > 0 && dice.Is(30))
            events.Touched(new List<string>(phone.Badges.Keys)[0]);
        if (dice.Is(30))
            events.Tell("levelWon", 7);
    }

    // ---- the promises

    // A title is NAME|VERSION|SERIAL|NO, so a window says which order it is of.
    void Shows(string name, string title)
    {
        string[] says = title.Split('|');
        Server.Order one = server.Orders[int.Parse(says[3])];
        if (says[0] != name)
            Break("only what the studio said", name + " shows " + title);
        // One whose module is not on the server is good for a phone that has that module already, from an order before.
        if (!one.IsGood && one.Act.Wrong != "missing")
            Break("only what the studio said", title + " is a wrong order: " + one.Act.Wrong);
        if (one.Act.At > now)
            Break("only what the studio said", title + " is not there yet");
        if (phone.Now < one.Begins || phone.Now >= one.Ends)
            Break("an event is on from its begin to its end", title + " shows something at " + phone.Now);
        if (
            truth.Saved.TryGetValue(name + "/serial", out string followed)
            && followed != null
            && followed.Split(' ')[0] == one.Act.Serial + ""
            && !IsFollowed(one)
        )
            Break("of two orders with one number the first stays", title);
        if (followedBefore.TryGetValue(name, out int last) && one.Act.Serial < last)
            Break("a phone never goes back to an older order", title + ", and this phone has followed " + last);
    }

    // After each step.
    void Ask()
    {
        if (phone.Owned.coins < 0)
            Break("coins are never below zero", phone.Owned.coins + "");
        string[] open = events.Open;
        foreach (string one in open)
            opened.Add(one);
        foreach (string one in new[] { phone.Window == null ? null : phone.WindowOf, phone.OfferOf, phone.ViewOf })
            if (one != null && Array.IndexOf(open, one) < 0)
                Break("nothing stays of an event that is over", one + " is on the screen");
        foreach (string one in phone.Badges.Keys)
            if (Array.IndexOf(open, one) < 0)
                Break("nothing stays of an event that is over", one + " has a badge");
        if (heard == null)
        {
            if (open.Length > 0)
                Break("no event begins without the server", string.Join(", ", open));
            return;
        }
        if (heard.IsStopped && open.Length > 0)
            Break("a stop ends all events", string.Join(", ", open) + " still open");
        if (heard.IsHalf || heard.IsStopped)
            return;
        foreach (Server.Order one in heard.Orders)
            if (Follows(one) && phone.Now >= one.Ends && Array.IndexOf(open, one.Act.Name) >= 0)
                Break("an event that is taken back is over", one.Act.Name + " is open after " + one.Act.Ends);
    }

    // Whether this phone has to follow the order: it is a good one, and none that it has passed.
    bool Follows(Server.Order one)
    {
        return one.IsGood && IsFollowed(one);
    }

    bool IsFollowed(Server.Order one)
    {
        return truth.Saved.TryGetValue(one.Act.Name + "/serial", out string text)
            && text == one.Act.Serial + " " + one.Sum;
    }

    bool IsLost(string giving)
    {
        return Array.IndexOf(phone.Owned.given, giving) < 0 && !truth.Lost.Contains(giving);
    }

    // After a start in which nothing went wrong.
    void AskAtTheEnd()
    {
        if (heard == null || heard.IsStopped || heard.IsHalf)
            return;
        foreach (Server.Order one in heard.Orders)
        {
            string name = one.Act.Name;
            // Another order with the same number, or a newer one, that this phone saw before.
            if (
                !one.IsGood
                || truth.Followed.TryGetValue(name, out int last)
                    && (last > one.Act.Serial || last == one.Act.Serial && !Follows(one))
            )
                continue;
            bool isOn = phone.Now >= one.Begins && phone.Now < one.Ends;
            if (isOn && phone.Now - 4000 >= one.Begins && !opened.Contains(name))
                Break("a good event is there for everybody", name + " did not begin, whatever else lies on the server");
        }
        foreach (string name in events.Open)
        {
            Given given =
                truth.Saved.TryGetValue(name + "/given", out string text) && text != null
                    ? phone.Read<Given>(text)
                    : new Given();
            foreach (string id in given.ids)
                if (IsLost(name + "/reward/" + id))
                    Break(
                        "no reward is lost that the player saw",
                        name + " says it gave " + id + ", and the player has not got it"
                    );
        }
        foreach (string offer in phone.Owned.bought)
        {
            string name = offer.Substring(0, offer.IndexOf('-'));
            if (Array.IndexOf(events.Open, name) >= 0 && IsLost(name + "/reward/" + offer))
                foreach (Server.Order one in heard.Orders)
                    if (one.Act.Name == name && one.Act.Id == offer)
                        Break("what is paid is there", offer + " is paid, and the player has not got it");
        }
    }
}
