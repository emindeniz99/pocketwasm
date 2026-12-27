// A month in some minutes: nine phones play what a studio publishes, and at the end each of them is held against the calendar of the team. FOLDER of studio.mjs, KNOWN. SEED: other players.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using EventSample;
using UnityEngine;
using UnityEngine.Networking;

static class Month
{
    public static readonly DateTime Start = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    const string address = "https://example.com/events/";
    static string folder,
        key;
    static uint seed;

    // ---- the server: a folder for each step of the studio

    sealed class State
    {
        public double t { get; set; }
        public string channel { get; set; }
        public string file { get; set; }
    }

    static List<State> states;
    static readonly Dictionary<string, byte[]> read = new Dictionary<string, byte[]>();

    static byte[] File_(string name)
    {
        string at = Path.Combine(folder, name);
        if (!read.TryGetValue(name, out byte[] file))
            read[name] = file = File.Exists(at) ? File.ReadAllBytes(at) : null;
        return file;
    }

    // old: how many hours the place of the CDN near this phone is behind.
    static byte[] Server(string url, string channel, double old)
    {
        double t = Phone.True - old;
        string name = url.Substring(address.Length);
        UnityWebRequest.Headers["Date"] = Start.AddHours(t).ToString("r", CultureInfo.InvariantCulture);
        UnityWebRequest.Headers["Age"] = (old * 3600).ToString(CultureInfo.InvariantCulture);
        if (name == "all.json")
        {
            State now = states.LastOrDefault(s => s.channel == channel && s.t <= t);
            return now == null ? null : File_("server/" + now.file);
        }
        // Somebody sent the order first, and the module ten minutes later.
        if (name == "race-one.1.wasm" && t < 4 * 24 + 1 / 6.0)
            return null;
        return File_("files/" + channel + "." + name);
    }

    // ---- a phone

    static void Restart(string at)
    {
        const BindingFlags hidden = BindingFlags.Static | BindingFlags.NonPublic;
        Application.persistentDataPath = at;
        // The phone lets the folder go when the app ends.
        FieldInfo files = typeof(UnityGame).GetField("files", hidden);
        ((WasmCore.Services)files.GetValue(null))?.Close();
        files.SetValue(null, null);
        ((Dictionary<string, string>)typeof(UnityGame).GetField("texts", hidden).GetValue(null)).Clear();
        UnityEngine.Time.realtimeSinceStartup = 0;
    }

    static void Play(Life life, double from, double hours, double behind, Func<double, bool> isOffline)
    {
        Phone.True = from;
        string own = life.Folder;
        if (life.OnServer != "" && life.Dice(2) == 0)
            Directory.CreateDirectory(own += "-2");
        Restart(own);
        Phone phone = life.IsOld ? new Phone() : new NewPhone();
        phone.Life = life;
        phone.publicKey = key;
        phone.gameId = "com.example.sample";
        phone.channel = life.Channel;
        phone.server = "https://example.com";
        phone.Begin();
        if (life.Name == "unlucky")
            phone.SavesToLive = life.Dice(14);
        UnityWebRequest.Server = url => isOffline(Phone.True) ? null : Server(url, life.Channel, behind);
        UnityWebRequest.Posted = (url, body) =>
        {
            if (url.EndsWith("/events/failed") && !isOffline(Phone.True) && !phone.IsDead)
                life.Reports.Add(Encoding.UTF8.GetString(body));
        };
        if (life.Cheats)
        {
            // With the means of the game: a file has a sum, and a player can compute it.
            string[] all = { "daily/given", "wheel/given", "_/ads", "hello/serial", "wheel/serial", "daily/given" };
            string[] says = { "{}", "[", "99999 -5", "-3 x", "1", new string('9', 5000) };
            phone.Save(all[life.Dice(6)], says[life.Dice(6)]);
        }
        var events = new UnityEvents(phone, address, own);
        phone.Say("starts", "", "");
        var habits = new Habits(life, phone, events);
        bool wasOff = true;
        try
        {
            for (double s = 0; s < hours * 3600 && Phone.True < 720; )
            {
                // A long time is looked at more coarsely.
                double step = s < 1800 ? 1 : 15;
                s += step;
                Phone.True = from + s / 3600;
                UnityEngine.Time.realtimeSinceStartup = (float)s;
                life.IsFull = life.Name == "full" && Phone.True > 250 && Phone.True < 290;
                if (s <= 1 || (int)(s / 300) != (int)((s - step) / 300))
                    events.Look();
                phone.Step();
                events.Advance(step * 1000);
                // Also an event that does nothing any more must not stay open.
                if ((int)(s / 420) != (int)((s - step) / 420))
                    foreach (string one in events.Open)
                        phone.Say("open", one, "");
                habits.Do(step);
                phone.EndOfFrame();
                bool isOff = isOffline(Phone.True);
                if (wasOff && !isOff)
                    phone.Say("online", "", "");
                wasOff = isOff;
                // Inside of a script the end of the game is an exception like others.
                if (phone.IsDead)
                    throw new Killed();
            }
            phone.IsDead = false;
            life.Log.Add(
                new Entry
                {
                    T = Phone.True,
                    Kind = "ends",
                    Of = "",
                    What = "",
                }
            );
            // Half of the times the system ends the game, which hears nothing of it.
            if (life.Dice(2) == 0)
                events.End();
        }
        catch (Killed)
        {
            life.Log.Add(
                new Entry
                {
                    T = Phone.True,
                    Kind = "killed",
                    Of = "",
                    What = "",
                }
            );
        }
    }

    sealed class Habits
    {
        readonly Life life;
        readonly Phone phone;
        readonly NewPhone more;
        readonly UnityEvents events;
        double window,
            view,
            thing,
            ad,
            minute,
            level;

        public Habits(Life life, Phone phone, UnityEvents events)
        {
            this.life = life;
            this.phone = phone;
            this.events = events;
            more = phone as NewPhone;
        }

        void Touch(string of)
        {
            phone.Say("touches", of, "");
            events.Touched(of);
        }

        public void Do(double step)
        {
            window = phone.Window == null ? 0 : window + step;
            if (window > 3)
            {
                WindowContent on = phone.Window;
                string of = phone.WindowOf;
                int button =
                    life.Dice(12) == 0 ? -1
                    : on.price > 0
                        ? phone.Coins >= on.price && life.Dice(3) > 0 ? 0
                            : 1
                    : of == "hunt" || of == "questions" ? life.Dice(on.buttons.Length)
                    : of == "balloon" ? life.Dice(on.buttons.Length)
                    : 0;
                phone.Window = null;
                phone.Say("answers", of, button + " " + on.title + "|" + on.text);
                window = 0;
                phone.Answer(button);
            }
            if ((minute += step) > 60)
            {
                minute = 0;
                if (phone.Offer != null && phone.Window == null && life.Dice(2) == 0)
                    Touch(phone.OfferOf);
                else if (phone.Badges.Count > 0 && life.Dice(3) == 0)
                    Touch(phone.Badges.Keys.ElementAt(life.Dice(phone.Badges.Count)));
            }
            if (more == null)
                return;
            view = more.ViewOf == null ? 0 : view + step;
            if (view > 8)
            {
                view = 0;
                string what = life.Dice(2) == 0 ? "play" : "close";
                phone.Say("uses", more.ViewOf, what);
                more.Used(what, "");
            }
            thing = more.Stage.Count == 0 ? 0 : thing + step;
            if (thing > 6)
            {
                thing = 0;
                phone.Say("touches", "balloon", "");
                more.Stage.Values.First()();
            }
            ad = more.Ad == null ? 0 : ad + step;
            if (ad > 5)
            {
                Action<string> answer = more.Ad;
                more.Ad = null;
                bool isWatched = life.Dice(5) > 0;
                phone.Say(isWatched ? "watched" : "closed", "", "");
                answer(isWatched ? "watched" : "closed");
            }
            if ((level += step) > 100)
            {
                level = 0;
                phone.Say("wins", "", "");
                events.Tell("levelWon", life.Level);
            }
        }
    }

    // ---- the calendar

    public sealed class Plan
    {
        public string act { get; set; }
        public string name { get; set; }
        public string kind { get; set; }
        public string channel { get; set; }
        public string settings { get; set; }
        public double t { get; set; }
        public double begins { get; set; }
        public double ends { get; set; }
        public int version { get; set; }
        public int times { get; set; }
    }

    public static List<Plan> plans;

    static int Main(string[] a)
    {
        folder = Path.GetFullPath(a[0]);
        key = File.ReadAllText(Path.Combine(folder, "key.txt"));
        seed = uint.Parse(Environment.GetEnvironmentVariable("SEED") ?? "1");
        states = JsonSerializer.Deserialize<List<State>>(File.ReadAllText(Path.Combine(folder, "timeline.json")));
        plans = JsonSerializer.Deserialize<List<Plan>>(File.ReadAllText(Path.Combine(folder, "calendar.json")));
        // A picture that the game has, and one that comes from the server.
        foreach (string one in new[] { "chest", "calendar", "wheel" })
            Resources.Things["events/" + one] = new Texture2D(1, 1);
        var t = new Tests(a[1], "month");
        foreach (string line in File.ReadAllLines(Path.Combine(folder, "studio.txt")))
            t.Check("the studio: " + line, false, line);

        Func<double, bool> online = h => false;
        var lives = new List<(Life Of, double Behind, Func<double, bool> Offline)>
        {
            (new Life("istanbul", seed) { Zone = 3, Level = 12 }, 0, online),
            (new Life("los-angeles", seed + 1) { Zone = -8, Level = 20 }, 0, online),
            // Its clock is two days ahead.
            (
                new Life("auckland", seed + 2)
                {
                    Zone = 13,
                    Level = 1,
                    ClockIsWrongBy = 49,
                },
                0,
                online
            ),
            (
                new Life("sao-paulo", seed + 3)
                {
                    Zone = -3,
                    Level = 8,
                    IsOld = true,
                },
                0,
                online
            ),
            // It is off for a week.
            (
                new Life("delhi", seed + 4)
                {
                    Zone = 5.5,
                    Level = 15,
                    Away = d => d >= 9 && d < 16,
                },
                0,
                online
            ),
            (new Life("full", seed + 5) { Zone = 1, Level = 12 }, 0.01, online),
            // The place of the CDN beside it is up to two hours behind.
            (new Life("behind", seed + 6) { Zone = 0, Level = 12 }, 2, online),
            // It loses the network now and then, and the game ends in the middle of a save.
            (new Life("unlucky", seed + 7) { Zone = 2, Level = 12 }, 0, h => (int)(h * 7) % 5 == 0),
            (
                new Life("cheater", seed + 8)
                {
                    Zone = 1,
                    Level = 12,
                    Cheats = true,
                },
                0,
                online
            ),
            (
                new Life("tester", seed + 9)
                {
                    Zone = 3,
                    Level = 12,
                    Channel = "test",
                },
                0,
                online
            ),
        };
        var watch = System.Diagnostics.Stopwatch.StartNew();
        foreach (var (life, behind, offline) in lives)
        {
            life.OnServer = Environment.GetEnvironmentVariable("SERVER") ?? "";
            life.Folder = Path.GetFullPath(life.Name);
            Directory.CreateDirectory(life.Folder);
            string end = Tests.End(() =>
            {
                double free = 0;
                for (int day = 0; day < 31; day++)
                {
                    if (life.Away(day))
                        continue;
                    foreach (double hour in new[] { 8.0, 15.0, 21.0 })
                    {
                        // Each day in the afternoon, and at other times as it comes.
                        if (hour != 15 && life.Dice(3) == 0)
                            continue;
                        double from = day * 24 + hour + life.Dice(100) / 50.0 - life.Zone;
                        double hours =
                            life.Name == "istanbul" && day == 12 && hour == 21 ? 50 : 0.1 + life.Dice(30) / 100.0;
                        if (from < free || from >= 720)
                            continue;
                        Play(life, from, hours, behind, offline);
                        free = Phone.True;
                    }
                }
            });
            t.Same(life.Name + ": the month passes without an exception", end, "");
            File.WriteAllLines(
                life.Name + ".txt",
                life.Log.Select(e =>
                    $"{(int)(e.T / 24) + 1:00} {e.T % 24:00.000} {e.Kind} {e.Of} {e.What.Replace("\n", " / ")}"
                )
            );
        }
        t.Note(
            lives.Sum(l => l.Of.Log.Count(e => e.Kind == "starts"))
                + " starts of the game, "
                + watch.ElapsedMilliseconds / 1000
                + " s"
        );
        foreach (var (life, behind, _) in lives)
        {
            life.Behind = behind;
            // What the player has at the end, as the game reads it.
            Restart(life.Folder);
            var last = new Phone { Life = life };
            last.Begin();
            life.Coins = last.Owned.coins;
            life.Bag = last.Owned.bag;
            new Judge(t, life).Look();
        }
        // So that nobody reads a good end of a month in which nothing happened.
        var all = lives.SelectMany(l => l.Of.Log).ToList();
        int Count(string kind, string of = "") => all.Count(e => e.Kind == kind && e.Of.StartsWith(of));
        t.Note(
            Count("window")
                + " windows, "
                + Count("gets")
                + " gifts, "
                + Count("pays")
                + " purchases, "
                + Count("gets", "race")
                + " races won, "
                + Count("ad")
                + " ads, "
                + Count("killed")
                + " times the game was killed, "
                + Count("gets", "mistake")
                + " gifts of an event that was a mistake"
        );
        t.Check(
            "something happened",
            Count("pays") > 5
                && Count("gets", "race") > 3
                && Count("ad") > 9
                && Count("killed") > 9
                && Count("gets", "hunt") > 9
                && lives.All(l => l.Of.Log.Any(e => e.Kind == "gets")),
            "see above"
        );
        File.WriteAllLines("reports.txt", lives.SelectMany(l => l.Of.Reports));
        return t.Done();
    }
}
