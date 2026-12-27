// A phone that follows signed orders: UnityGame.Follow, DemoGame and the script LiveEvent as programmer.md shows it. orders FOLDER KNOWN. Works in the current folder.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using EventSample;
using UnityEngine;
using UnityEngine.Networking;

static class Orders
{
    /// <summary>LiveEvent asks its object for the game.</summary>
    public static DemoGame Demo;
    static LiveEvent Live;
    static string folder,
        key;
    static readonly Dictionary<string, byte[]> server = new Dictionary<string, byte[]>();
    static int phones;

    static byte[] File_(string name)
    {
        return File.ReadAllBytes(Path.Combine(folder, name));
    }

    static object Private(object of, string method)
    {
        return of.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(of, null);
    }

    static T Field<T>(object of, string name)
    {
        return (T)of.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(of);
    }

    // The sample keeps its folder and its texts in static fields, as one run of the app does.
    static void Restart()
    {
        FieldInfo files = typeof(UnityGame).GetField("files", BindingFlags.Static | BindingFlags.NonPublic);
        ((WasmCore.Services)files.GetValue(null))?.Close();
        files.SetValue(null, null);
        (
            (Dictionary<string, string>)
                typeof(UnityGame).GetField("texts", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null)
        ).Clear();
    }

    static void NewPhone()
    {
        Application.persistentDataPath = Path.GetFullPath("phone" + phones++);
        Directory.CreateDirectory(Application.persistentDataPath);
        UnityWebRequest.Headers.Clear();
        Restart();
    }

    static int Gems
    {
        get { return Field<Owned>(Demo, "owned").bag.Sum(one => int.Parse(one.Split(' ')[0])); }
    }

    // The app begins, and the event of the server with it. What came of it: gone, none, or runs.
    static string Begin(string order, string module = "gift.wasm")
    {
        Restart();
        server["https://example.com/events/gift.json"] = File_("order." + order + ".json");
        server["https://example.com/events/gift.1.wasm"] = File_(module);
        Demo = new DemoGame { publicKey = key, gameId = "game" };
        Private(Demo, "Start");
        Live = new LiveEvent { eventName = "gift" };
        var live = (IEnumerator)Private(Live, "Start");
        try
        {
            while (live.MoveNext())
            while (Demo.Running.Count > 0)
                Demo.Step();
        }
        catch (Exception e)
        {
            return e.GetType().Name + " comes out of the script";
        }
        return Field<EventHost>(Demo, "host") == null ? "no event" : "runs";
    }

    // The player touches the button of the window. How many gems they have then.
    static string Take()
    {
        Field<Action<int>>(Demo, "answer")?.Invoke(0);
        Private(Demo, "Update");
        return Gems + " gems";
    }

    static string Follow(byte[] file)
    {
        try
        {
            About about = Demo.Follow("gift", file);
            return about == null ? "refused" : "number " + about.serial;
        }
        catch (Exception e)
        {
            return e.GetType().Name + " comes out";
        }
    }

    static void Numbers(Tests t)
    {
        NewPhone();
        t.Same("an order", Begin("1") + ", " + Take(), "runs, 5 gems");
        t.Same("the order of another event under this name", Begin("other-event"), "no event");
        // A month without the app: the orders between are not needed.
        t.Same("the newest order after a month", Begin("5"), "runs");
        t.Same("an old one after it", Begin("2"), "no event");
        // Two that the team signed with one number, such as a version of the panel that was saved twice.
        Begin("5b");
        t.Same("of two orders with one number the first one stays", Begin("5") + ", " + Begin("5b"), "runs, no event");
        NewPhone();
        t.Same("the last number", Begin("2147483647"), "runs");

        // A player changes the number that the phone remembers.
        NewPhone();
        Begin("2");
        foreach (
            (string says, string want) in new[]
            {
                ("99", "no event"),
                ("1", "runs"),
                ("-5", "runs"),
                ("", "runs"),
                ("many", "runs"),
                ("99999999999999999999", "runs"),
                (new string('9', 1000000), "runs"),
            }
        )
        {
            // With the means of the game: the file has a sum, and a player can compute it.
            Demo.Save("gift/serial", says);
            t.Same(
                "a number that the player wrote: " + (says.Length > 30 ? "a million letters" : says),
                Begin("2"),
                want
            );
        }
        // Out of a backup that is older than the last order. What the player had then comes back too.
        NewPhone();
        Begin("1");
        Take();
        string phone = Application.persistentDataPath,
            backup = phone + "-backup";
        Restart();
        Copy(phone, backup);
        Begin("5");
        Application.persistentDataPath = backup;
        t.Same("a phone out of an old backup", Begin("5") + ", " + Begin("2") + ", " + Gems, "runs, no event, 5");
        // Deleted and installed again, it knows nothing. The page says so.
        NewPhone();
        t.Note("an old order without an end on a phone that was installed again: " + Begin("2"));
    }

    static void Copy(string from, string to)
    {
        foreach (string one in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            string at = to + one.Substring(from.Length);
            Directory.CreateDirectory(Path.GetDirectoryName(at));
            File.Copy(one, at);
        }
    }

    static void Files(Tests t)
    {
        NewPhone();
        Begin("1");
        byte[] good = File_("order.1.json");
        t.Same("the file", Follow(good), "number 1");
        t.Same(
            "a byte order mark in front",
            Follow(
                new byte[] { 0xEF, 0xBB, 0xBF }
                    .Concat(good)
                    .ToArray()
            ),
            "refused"
        );
        t.Same(
            "ends of lines of Windows",
            Follow(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(good).Replace("\n", "\r\n"))),
            "refused"
        );
        t.Same("a blank behind", Follow(good.Concat(new byte[] { 32 }).ToArray()), "refused");
        t.Same("two of them", Follow(good.Concat(good).ToArray()), "refused");
        // Nothing of a file is read before its signature is right.
        var watch = System.Diagnostics.Stopwatch.StartNew();
        foreach (string one in new[] { "{", "[", "{\"a\":", "\"", "9" })
        {
            string deep =
                "{"
                + string.Concat(Enumerable.Repeat(one, 90000 / one.Length))
                + Encoding.UTF8.GetString(good).Substring(good.Length - 110);
            t.Same("90,000 letters of " + one, Follow(Encoding.UTF8.GetBytes(deep)), "refused");
        }
        t.Check("soon", watch.ElapsedMilliseconds < 3000, watch.ElapsedMilliseconds + " ms");
        foreach (string wrong in new[] { " ", "AAAA", "no base64!", key.Substring(4) })
        {
            Demo.publicKey = wrong;
            t.Same("a public key that is none: " + (wrong.Length > 12 ? "too short" : wrong), Follow(good), "refused");
        }
    }

    static void Clocks(Tests t)
    {
        const string date = "Date",
            within = "Fri, 04 Dec 2026 12:00:00 GMT",
            after = "Sat, 26 Dec 2026 12:00:00 GMT";
        NewPhone();
        UnityWebRequest.Headers[date] = after;
        t.Same("an event that is over", Begin("over"), "no event");
        // The page says that a server can lie so. An end does not help against it.
        UnityWebRequest.Headers[date] = within;
        t.Note("an event that is over, on a new phone, when the server says a time before its end: " + Begin("over"));
        foreach (string age in new[] { "Infinity", "-Infinity", "NaN", "1e300", "-1e300", "1e15", "-1", "x" })
        {
            NewPhone();
            UnityWebRequest.Headers[date] = after;
            UnityWebRequest.Headers["Age"] = age;
            string end = Begin("1");
            t.Check("a CDN that has a file since " + age + " seconds", end == "runs" || end == "no event", end);
        }
        foreach (string time in new[] { "Fri, 31 Dec 9999 23:59:59 GMT", "Mon, 01 Jan 0001 00:00:00 GMT", "now", "" })
        {
            NewPhone();
            UnityWebRequest.Headers[date] = time;
            string end = Begin("1");
            t.Check("a server that says the time is " + time, end == "runs" || end == "no event", end);
        }

        // Once a day, says the order. The app begins ten times on one day, and the server names another day each time.
        NewPhone();
        for (int day = 1; day <= 10; day++)
        {
            UnityWebRequest.Headers[date] = new DateTime(2026, 12, day, 12, 0, 0, DateTimeKind.Utc).ToString("r");
            Begin("daily", "daily.wasm");
        }
        // The page says so: who holds the server says what day it is.
        t.Note(
            "gifts of ten starts on one day, when the server names another day each time: "
                + Gems
                + " gems, and 5 for a day"
        );

        // The team takes the event back while the player has it open.
        NewPhone();
        UnityWebRequest.Headers[date] = after;
        t.Same("before it is taken back", Begin("2"), "runs");
        IEnumerator watch = Live.Running.Single();
        void Look()
        {
            // Until it waits again: a download ends in some steps.
            for (int i = 0; i < 9; i++)
            {
                watch.MoveNext();
                while (Demo.Running.Count > 0)
                    Demo.Step();
            }
            Private(Demo, "Update");
        }
        bool Runs() => Field<EventHost>(Demo, "host") != null;
        Look();
        t.Same("the same order again ends nothing", Runs(), true);
        server["https://example.com/events/gift.json"] = File_("order.1.json");
        Look();
        t.Same("nor does an old one", Runs(), true);
        server.Remove("https://example.com/events/gift.json");
        Look();
        t.Same("nor a server that is away", Runs(), true);
        server["https://example.com/events/gift.json"] = File_("order.stop.json");
        Look();
        t.Same("taken back", Runs() + ", " + Take(), "False, 0 gems");
        t.Same("also at the next start, when the server has the old order again", Begin("2"), "no event");

        // The game stays open, or sleeps in the pocket, until the event is long over.
        NewPhone();
        UnityWebRequest.Headers[date] = "Mon, 07 Dec 2026 23:00:00 GMT";
        t.Same("an hour before the end", Begin("over"), "runs");
        UnityEngine.Time.realtimeSinceStartup += 30 * 86400;
        Private(Demo, "Update");
        t.Same("the player takes the gift 30 days after the end", Take(), "0 gems");
        UnityEngine.Time.realtimeSinceStartup = 0;
    }

    static int Main(string[] a)
    {
        folder = Path.GetFullPath(a[0]);
        key = File.ReadAllText(Path.Combine(folder, "key.txt"));
        var t = new Tests(a[1], "orders");
        UnityWebRequest.Server = url => server.TryGetValue(url, out byte[] file) ? file : null;
        foreach (string[] one in File.ReadAllLines(Path.Combine(folder, "node.txt")).Select(l => l.Split('\t')))
            t.Check(one[0], one[1] == "good", one[2]);
        Numbers(t);
        Files(t);
        Clocks(t);
        return t.Done();
    }
}
