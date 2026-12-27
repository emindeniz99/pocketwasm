// FOLDER KNOWN one|five: five partners in one store or in one each. files FOLDER: the .wit files.
// hour FOLDER one|five [frames]: the memory after an hour. cost FOLDER: what a frame takes. ring FOLDER one|five KB [partners]: all call each other without end on a thread with so much stack.
using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using WasmCore;

static class Program
{
    const long Fuel = 20000000,
        Bytes = 32 << 20;
    static Tests tests;
    static bool one;
    static string how;

    static string End(Action act)
    {
        try
        {
            act();
            return "";
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message.Split('\n')[0];
        }
    }

    static Crew New(long fuel = Fuel)
    {
        return new Crew(one, 5, fuel, Bytes);
    }

    // What each partner gives in 60 frames when nobody disturbs.
    static long[] want;

    static void Others(Crew crew, int but, string what)
    {
        string bad = "";
        for (int i = 0; i < 5; i++)
        {
            if (i == but)
                continue;
            object got = null;
            string end = End(() => got = crew.All[i].Frames(0, 60));
            if (end != "" || (long)got != want[i])
                bad += Partner.Names[i] + ": " + (end == "" ? "another result" : end) + "; ";
        }
        tests.Check(what + how, bad == "", bad);
    }

    static void Frames()
    {
        want = new long[5];
        for (int i = 0; i < 5; i++)
            want[i] = new Partner(i, new Game(), new Store(new Limits { Bytes = Bytes })).Frames(0, 60);
        Others(New(), -1, "all five play as each alone");
        // Each asks each other one through the game.
        Crew crew = New();
        string bad = "";
        for (int i = 0; i < 5; i++)
        for (int k = 0; k < 5; k++)
        {
            if (i == k)
                continue;
            long got = 0;
            string end = End(() => got = crew.All[i].Call(i == 4 ? "call" : "partner", k, 7));
            if (end != "" || got != 7 * new[] { 2, 3, 5, 6, 4 }[k])
                bad += Partner.Names[i] + " asks " + Partner.Names[k] + ": " + got + end + "; ";
        }
        tests.Check("each partner asks each other one" + how, bad == "", bad);
    }

    static void Objects()
    {
        Crew crew = New();
        int hero = (int)crew.All[1].Plugin.Call("hire");
        tests.Check("a number of another partner" + how, End(() => crew.All[0].Call("heal", hero)).Contains("no Hero"));
        int own = (int)crew.All[4].Plugin.Call("hire");
        tests.Same("the same number means another hero for each" + how, own, hero);
        crew.All[0].Plugin.Call("hire");
        tests.Same("a partner's own hero" + how, crew.All[0].Call("heal", hero), 11L);
        tests.Same("each holds its own" + how, string.Join(" ", crew.All.Select(p => p.Host.Objects)), "1 1 2 2 1");
    }

    static void Burns()
    {
        for (int k = 0; k < 5; k++)
        {
            Crew crew = New(2000000);
            string end = "";
            for (int i = 0; i < 10; i++)
                end = End(() => crew.All[k].Call("burn", 0));
            tests.Check(Partner.Names[k] + " takes all its fuel" + how, end.Contains("fuel"), end);
            Others(crew, k, "the others beside " + Partner.Names[k] + " without fuel");
            tests.Same(Partner.Names[k] + " itself after that" + how, End(() => crew.All[k].Call("answer", 1)), "");
        }
    }

    static void Fills()
    {
        for (int k = 0; k < 5; k++)
        {
            Crew crew = New(2000000000);
            End(() => crew.All[k].Call("fill", 0));
            Others(crew, k, "the others beside " + Partner.Names[k] + " with all memory");
            // One that needs 2 MB more than it has.
            int needs = k == 2 ? 3 : 2;
            object got = null;
            string end = End(() => got = crew.All[needs].Call("need", 2000000));
            tests.Check(
                Partner.Names[needs] + " needs 2 MB beside " + Partner.Names[k] + " with all memory" + how,
                end == "" && (long)got == 2000000,
                end
            );
        }
    }

    static void Traps()
    {
        // The one that is asked ends in a trap, or never ends. The one that asks can catch it.
        foreach (string what in new[] { "trap", "burn" })
            for (int i = 0; i < 4; i++)
            {
                string bad = "";
                for (int k = 0; k < 5; k++)
                {
                    if (i == k)
                        continue;
                    Crew crew = New();
                    crew.Game.Partner = (who, x) => (int)crew.All[who].Call(what, x);
                    long got = 0;
                    string end = End(() => got = crew.All[i].Call("partner", k, 7));
                    if (end != "" || got != -1)
                        bad += Partner.Names[k] + ": " + end + got + "; ";
                    else if (End(() => crew.All[i].Frames(0, 3)) is string after && after != "")
                        bad += "after " + Partner.Names[k] + ": " + after + "; ";
                }
                tests.Check(Partner.Names[i] + " asks one that ends in a " + what + how, bad == "", bad);
            }
        // One that asks again and again costs the time of all that it asks.
        {
            Crew crew = New(2000000);
            crew.Game.Partner = (who, x) => (int)crew.All[who].Call("burn", x);
            var watch = Stopwatch.StartNew();
            End(() => crew.All[1].Call("burn", 0));
            double alone = watch.Elapsed.TotalMilliseconds;
            watch.Restart();
            string end = End(() => crew.All[0].Call("many", 1, 100));
            double all = watch.Elapsed.TotalMilliseconds;
            tests.Check(
                "one call that asks an endless partner 100 times" + how,
                all < alone * 10 + 20,
                all.ToString("0") + " ms, where a call without end has " + alone.ToString("0") + " ms of fuel. " + end
            );
        }
    }

    // What a game can do itself: the one that is asked lives on the steps of the one that asks, and nobody asks more than three deep.
    static void Purse()
    {
        if (one)
            return;
        Crew crew = New(2000000);
        int asks = 0,
            deep = 0;
        string what = "burn";
        crew.Game.Partner = (who, x) =>
        {
            Partner from = crew.All[asks],
                to = crew.All[who];
            if (deep == 3)
                throw new InvalidOperationException("partners ask each other too deep");
            long usual = to.Limits.Fuel,
                gives = Math.Min(usual, from.Store.Fuel / 2);
            int was = asks;
            to.Limits.Fuel = gives;
            asks = who;
            deep++;
            try
            {
                return what == "call" ? (int)to.Call("call", (who + 1) % 5, x + 1) : (int)to.Call(what, x);
            }
            finally
            {
                deep--;
                asks = was;
                to.Limits.Fuel = usual;
                from.Store.Fuel -= Math.Min(gives, gives - to.Store.Fuel);
            }
        };
        var watch = Stopwatch.StartNew();
        End(() => crew.All[1].Call("burn", 0));
        double alone = watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        End(() => crew.All[0].Call("many", 1, 100));
        double all = watch.Elapsed.TotalMilliseconds;
        tests.Check(
            "the same when the game shares the steps",
            all < alone * 10 + 20,
            all.ToString("0") + " ms, " + alone.ToString("0")
        );
        what = "answer";
        tests.Same("a partner answers on shared steps", crew.All[0].Call("partner", 1, 7), 21L);
        what = "call";
        string end = End(() => crew.All[0].Call("call", 1, 0));
        tests.Check("a ring of partners when the game counts", end.Contains("too deep"), end);
        Others(crew, -1, "all five after that");
    }

#if !MONO
    // In a process of its own, for the end of a stack ends the process.
    static void RingOnce()
    {
        var info = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (
            string x in new[]
            {
                typeof(Program).Assembly.Location,
                "ring",
                Partner.Folder,
                one ? "one" : "five",
                "1024",
            }
        )
            info.ArgumentList.Add(x);
        using (Process p = Process.Start(info))
        {
            Task<string> error = p.StandardError.ReadToEndAsync();
            string said = p.StandardOutput.ReadToEnd() + error.Result;
            tests.Check(
                "five that call each other without end on 1 MB of stack" + how,
                said.StartsWith("HELD"),
                said.Split('\n')[0]
            );
        }
    }
#endif

    static void Waits()
    {
        // The shop asks the player, then the race does. The player answers the shop.
        {
            Crew crew = New();
            Execution shop = crew.All[0].Plugin.Begin("event", 1);
            shop.Run(100000);
            Execution race = crew.All[1].Plugin.Begin("event", 1);
            race.Run(100000);
            crew.Game.Asked[0].SetResult("yes");
            bool done = false;
            for (int i = 0; i < 100 && !done; i++)
            {
                foreach (Partner p in crew.All)
                    p.Host.Update();
                done = shop.Run(100000);
                race.Run(100000);
            }
            tests.Check(
                "an answer for one partner while a later one still waits" + how,
                done,
                "the shop goes on only when the race has its answer"
            );
        }
        // One is out of time in the middle of a frame, and it is the turn of the others.
        {
            Crew crew = New();
            crew.All[0].Plugin.Begin("burn", 0).Run(1000);
            Others(crew, 0, "the others while one partner stands in the middle of its work");
        }
        // A script runs for ever while a partner waits for the player.
        {
            string bad = "";
            for (int k = 2; k < 4; k++)
            {
                Crew crew = New();
                Execution shop = crew.All[0].Plugin.Begin("event", 1);
                shop.Run(100000);
                string end = End(() => crew.All[k].Call("burn", 0)),
                    // In one store the engine can go back only when the call of the shop has ended, and runs nothing until then.
                    next = End(() => crew.All[k].Call("result"));
                bool waits = next.Contains("goes back to what it remembered");
                crew.Game.Asked[0].SetResult("yes");
                crew.All[0].Host.Update();
                bool done = shop.Run(100000);
                // A frame is enough, without a call.
                crew.All[k].Host.Update();
                string after = End(() =>
                {
                    if (crew.All[k].Call("result") != 0)
                        throw new InvalidOperationException("it is not back");
                });
                if (!end.StartsWith("ScriptError") || !(waits || next == "") || waits != one || !done || after != "")
                    bad += Partner.Names[k] + ": " + end + ", " + next + ", and then " + after + "; ";
            }
            tests.Check("a script goes back to its state while a partner waits for the player" + how, bad == "", bad);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference Let(Crew crew, int k)
    {
        var r = new WeakReference(crew.All[k].Plugin);
        crew.All[k] = null;
        return r;
    }

    static void Leaves()
    {
        Crew crew = New();
        var answer = new TaskCompletionSource<string>();
        crew.Game.Later = (who, text) => answer.Task;
        Execution shop = crew.All[0].Plugin.Begin("later", 1);
        shop.Run(100000);
        WeakReference race = Let(crew, 1);
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        tests.Check("a partner that the game let go of is gone" + how, !race.IsAlive, "it stays as long as the store");
        // The game has to say it to who waits.
        answer.SetException(new InvalidOperationException("the race is over"));
        bool done = false;
        for (int i = 0; i < 100 && !done; i++)
        {
            crew.All[0].Host.Update();
            done = shop.Run(100000);
        }
        tests.Same(
            "who waits for it hears that it is gone" + how,
            done + " " + (int)shop.Result + " " + crew.Game.Said.LastOrDefault(),
            "True -1 the race is over"
        );
        // Another one in its place, again and again.
        int times = 0;
        string end = "";
        for (; times < 200 && end == ""; times++)
            end = End(() =>
                crew.All[1] = new Partner(
                    2,
                    crew.Game,
                    one ? crew.All[0].Store : new Store(new Limits { Bytes = Bytes })
                )
            );
        tests.Check(
            "200 times a new partner in the place of one" + how,
            end == "",
            "after " + (times - 1) + ": " + end
        );
    }

    // ---- numbers

    static int Hour(string mode, int frames)
    {
        one = mode == "one";
        Crew crew = New();
        long living() => GC.GetTotalMemory(true) >> 10;
        string used() =>
            one
                ? (crew.All[0].Store.BytesUsed >> 10) + " KB in the store"
                : string.Join(" ", crew.All.Select(p => p.Store.BytesUsed >> 10)) + " KB in the stores";
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < frames; i++)
        {
            if (i == frames / 60)
                Console.WriteLine("  after a minute: " + used() + ", " + living() + " KB in C#");
            foreach (Partner p in crew.All)
            {
                p.Call("frame", i);
                p.Host.Update();
            }
        }
        Console.WriteLine(
            "  after "
                + frames
                + " frames: "
                + used()
                + ", "
                + living()
                + " KB in C#, objects "
                + string.Join(" ", crew.All.Select(p => p.Host.Objects))
                + ", "
                + (watch.Elapsed.TotalMilliseconds / frames).ToString("0.000")
                + " ms each"
        );
        return 0;
    }

    static int Cost()
    {
        foreach (int count in new[] { 5, 20 })
        foreach (string kind in new[] { "a store each", "a store with 128 KB of registers each", "one store" })
        {
            bool shared = kind == "one store";
            long before = GC.GetTotalMemory(true);
            var watch = Stopwatch.StartNew();
            var crew = new Crew(shared, count, Fuel, Bytes, kind.Contains("128") ? 1 << 14 : 1 << 17);
            double start = watch.Elapsed.TotalMilliseconds;
            for (int i = 0; i < 300; i++)
                foreach (Partner p in crew.All)
                    p.Call("frame", i);
            long memory = GC.GetTotalMemory(true) - before;
            var each = new double[5];
            double best = double.MaxValue;
            for (int round = 0; round < 10; round++)
            {
                watch.Restart();
                for (int i = 0; i < 100; i++)
                    foreach (Partner p in crew.All)
                        p.Call("frame", i);
                best = Math.Min(best, watch.Elapsed.TotalMilliseconds / 100);
            }
            for (int k = 0; k < 5; k++)
            {
                watch.Restart();
                for (int i = 0; i < 500; i++)
                    crew.All[k].Call("frame", i);
                each[k] = watch.Elapsed.TotalMilliseconds / 500;
            }
            Console.WriteLine(
                "  "
                    + count
                    + " partners in "
                    + kind
                    + ": "
                    + best.ToString("0.000")
                    + " ms a frame ("
                    + string.Join(
                        ", ",
                        each.Select((x, i) => Partner.Names[i].Split(' ')[1] + " " + x.ToString("0.000"))
                    )
                    + "), start "
                    + start.ToString("0")
                    + " ms, "
                    + (memory >> 10)
                    + " KB of C#"
            );
            GC.KeepAlive(crew);
        }
        return 0;
    }

    static int Ring(string mode, int kb, int count)
    {
        one = mode == "one";
        var crew = new Crew(one, count, 2000000000, Bytes);
        crew.Game.Partner = (who, x) => (int)crew.All[who].Call("call", (who + 1) % count, x + 1);
        string end = "";
        var thread = new Thread(() => end = End(() => crew.All[0].Call("call", 1, 0)), kb << 10);
        thread.Start();
        thread.Join();
        Console.WriteLine("HELD " + end);
        return 0;
    }

    static int Main(string[] a)
    {
        if (a[0] == "files")
        {
#if GUEST_FILES
            WasmCore.Generated.GuestFiles.Write(a[1]);
#endif
            return 0;
        }
        if (a[0] == "hour" || a[0] == "cost" || a[0] == "ring")
        {
            Partner.Folder = a[1];
            return a[0] == "hour" ? Hour(a[2], a.Length > 3 ? int.Parse(a[3]) : 216000)
                : a[0] == "cost" ? Cost()
                : Ring(a[2], int.Parse(a[3]), a.Length > 4 ? int.Parse(a[4]) : 5);
        }
        Partner.Folder = a[0];
        one = a[2] == "one";
        how = one ? ", one store" : ", five stores";
        tests = new Tests(a[1], "partners-" + a[2]);
        Frames();
        Objects();
        Burns();
        Fills();
        Traps();
        Purse();
#if !MONO
        RingOnce();
#endif
        Waits();
        Leaves();
        return tests.Done();
    }
}
