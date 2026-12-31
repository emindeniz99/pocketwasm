// Three hours of play, compressed. Two ways a game runs events over a long time:
//   discard: each event (new instance, run, end) uses a store that is thrown away. Does the managed heap of C# come back after a collection?
//   shared: one store lives on; each event's instance is used and let go, then store.Collect(). Does the store's count come back?
// Also: a kept module changes every minute — do files pile up? run FOLDER MODULE MINUTES [PERMINUTE].
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using PocketWasm;
#if !ENABLE_IL2CPP
using PocketWasm.Scripts;
using EventSample;
#endif

static class Endure
{
    static byte[] bytes;
    static PocketWasm.Module module;
    static Random random = new Random(1);

#if !ENABLE_IL2CPP
    static byte[] eventBytes;
    static PocketWasm.Module eventModule;
    static readonly FieldInfo StoresField = typeof(EventHost).GetField(
        "stores",
        BindingFlags.NonPublic | BindingFlags.Static
    );

    static int StaticStores()
    {
        var list = StoresField?.GetValue(null) as System.Collections.ICollection;
        return list?.Count ?? -1;
    }

    // An event: a fresh game, host and script, start (which opens a window), a few frames, end. All local: the minute's end lets it go.
    static void OneEvent()
    {
        var game = new TestGame();
        var host = new EventHost("ev", game, new EventRules());
        var script = new JzScript(eventModule, host.Functions, new Limits { Fuel = 20000000, Bytes = 16 << 20 });
        host.Begin(script);
        script.Call("start");
        game.Window?.Invoke(0);
        host.Advance(16);
        host.End();
    }
#else
    static int StaticStores() => 0;

    static void OneEvent() { }
#endif

    // One event: a fresh store, an instance, a call, a paused call that is stopped, a second instance, a replaced script. Everything local, so the minute's end lets it all go.
    static void Event(Store store)
    {
        var one = new Instance(module, null, store);
        one.Call("work", random.Next(200, 4000));
        Execution x = one.Begin("spin", 0);
        for (int s = 0; s < 3 && !x.Run(5000); s++) { }
        x.Stop();
        new Instance(module, null, store).Call("work", random.Next(50, 500));
    }

    static int Main(string[] a)
    {
        string folder = a[0];
        bytes = File.ReadAllBytes(a[1]);
        int minutes = a.Length > 2 ? int.Parse(a[2]) : 180,
            perMinute = a.Length > 3 ? int.Parse(a[3]) : 8;
        string mode = a.Length > 4 ? a[4] : "both";
        module = new PocketWasm.Module(bytes);
#if !ENABLE_IL2CPP
        if (mode == "events")
        {
            eventBytes = File.ReadAllBytes(Environment.GetEnvironmentVariable("EVENT"));
            eventModule = new PocketWasm.Module(eventBytes);
        }
#endif
        Directory.CreateDirectory(folder);
        string kept = Path.Combine(folder, "kept");
        Directory.CreateDirectory(kept);
        int version = 0;
        Store shared =
            (mode == "shared" || mode == "both") ? new Store(new Limits { Fuel = 1L << 40, Bytes = 1L << 31 }) : null;
        var rows = new List<(int, long, long, int)>();
        int step = Math.Max(1, minutes / 20);

        for (int minute = 0; minute <= minutes; minute++)
        {
            for (int k = 0; k < perMinute; k++)
            {
                if (mode == "discard" || mode == "both")
                {
                    // discard model: a store of this event's own, gone at the brace.
                    Event(new Store(new Limits { Fuel = 1L << 40, Bytes = 256 << 20 }));
                    // a replaced script: a new module from the bytes, used once, gone.
                    new Instance(
                        new PocketWasm.Module(bytes),
                        null,
                        new Store(new Limits { Fuel = 1 << 30, Bytes = 64 << 20 })
                    ).Call("work", 100);
                }
                if (shared != null)
                    // shared model: an instance in the long-lived store, used, let go; Collect should reclaim it.
                    new Instance(module, null, shared).Call("work", random.Next(100, 1000));
                if (mode == "events")
                    OneEvent();
            }
            shared?.Collect();
            new Loader(kept, null).Keep("plugin", ++version, bytes, version);

            if (minute % step == 0 || minute == minutes)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                rows.Add(
                    (
                        minute,
                        GC.GetTotalMemory(true) >> 10,
                        mode == "events" ? StaticStores() : (shared?.BytesUsed ?? 0),
                        Directory.GetFiles(kept).Length
                    )
                );
            }
        }

        Console.WriteLine("minute\tC# KB after a collection\tshared store counts\tkept files");
        foreach (var r in rows)
            Console.WriteLine(r.Item1 + "\t" + r.Item2 + "\t" + r.Item3 + "\t" + r.Item4);

        int wrong = 0;
        int mid = rows.Count / 3;
        long baseKb = rows[mid].Item2,
            lastKb = rows[rows.Count - 1].Item2;
        if (lastKb > baseKb * 3 / 2 + 2048)
        {
            wrong++;
            Console.WriteLine("WRONG discard: the managed heap grows: " + baseKb + " KB then " + lastKb + " KB");
        }
        long baseStore = rows[mid].Item3,
            lastStore = rows[rows.Count - 1].Item3;
        if (shared != null && lastStore > baseStore * 3 / 2 + (16 << 20))
        {
            wrong++;
            Console.WriteLine(
                "WRONG shared: the store's count grows after Collect: " + baseStore + " then " + lastStore
            );
        }
        if (rows[rows.Count - 1].Item4 > 2)
        {
            wrong++;
            Console.WriteLine(
                "WRONG kept files pile up: " + rows[rows.Count - 1].Item4 + " after " + version + " versions"
            );
        }
        Console.WriteLine(minutes + " minutes x " + perMinute + ", " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
