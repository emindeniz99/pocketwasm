// What a studio fears of groups 7 and 8: a reward of an ad without the ad or twice, messages nobody can stop, sharing or rating without a touch, vibration without an end, things that stay or come back, and many events that share the limits. FOLDER KNOWN.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EventSample;
using WasmCore;
using WasmCore.Scripts;

static class Stage
{
    static string folder;

    sealed class One
    {
        public readonly TestGame Game;
        public readonly EventHost Host;
        public readonly JzScript Script;

        public One(TestGame game = null, string name = "test", EventRules rules = null)
        {
            Game = game ?? new TestGame();
            Host = new EventHost(name, Game, rules ?? new EventRules { ServerClock = 1 });
            Script = new JzScript(
                new Module(File.ReadAllBytes(Path.Combine(folder, "hostile.wasm"))),
                Host.Functions,
                new Limits { Fuel = 20000000, Bytes = 16 << 20 }
            );
            Script.Clock = () => 20000.5 * 86400000 + Script.Time;
            Host.Begin(Script);
        }

        public string Calls(string name, string json) => (string)Script.Call("calls", name, json);

        public void Set(string mode) => Script.Call("set", mode);

        public string Heard() => (string)Script.Call("what");

        public void Frame(double ms = 16) => Host.Advance(ms);

        // A thing the event put: deliver that the game loaded it, then let the player touch it.
        public void Bring(bool good) => Game.Brings?.Invoke(good);

        public void TouchThing()
        {
            Action touched = Game.Stage.Values.First().Touched;
            touched();
        }
    }

    static int Main(string[] a)
    {
        folder = a[0];
        var tests = new Tests(a[1], "stage");
        Ads(tests);
        Reminders(tests);
        ShareRate(tests);
        Vibrate(tests);
        Things(tests);
        Groups(tests);
        return tests.Done();
    }

    // Put a thing and let the player touch it, with the mode that says what the touch does.
    static One OnTouch(string mode)
    {
        var e = new One();
        e.Set(mode);
        e.Calls("put", "[\"t\",\"chest\",\"corner\"]");
        e.Bring(true);
        e.Frame();
        e.Heard();
        e.TouchThing();
        e.Frame();
        return e;
    }

    // ---- ads: one for a touch, none by itself, none twice

    static void Ads(Tests tests)
    {
        // An ad without a touch: the event asks in start, nobody touched.
        var e = new One();
        e.Calls("showAd", "[\"slot\"]");
        e.Frame();
        tests.Same("an ad without a touch", e.Game.Ad == null ? e.Heard() : "the game opened an ad", "ad=none");

        // An ad for a touch: it opens, and the reward comes only when the ad is watched.
        e = OnTouch("ad");
        bool opened = e.Game.Ad != null;
        e.Game.Ad?.Invoke("watched");
        e.Frame();
        tests.Same("an ad for a touch", opened + " " + e.Heard(), "True touched t; ad=watched");

        // Twice for one touch: the second gets no ad.
        e = OnTouch("ad-twice");
        int opens = e.Game.Ad == null ? 0 : 1;
        e.Game.Ad?.Invoke("watched");
        e.Frame();
        tests.Same("two ads for one touch", opens + " " + e.Heard(), "1 touched t; ad2=none; ad1=watched");

        // The answer comes after the event is over.
        e = OnTouch("ad");
        Action<string> late = e.Game.Ad;
        e.Host.End();
        tests.Same("an ad answer after the event is over", Blocks(() => late?.Invoke("watched")), "");
        tests.Same("and the script hears nothing of it", e.Heard(), "touched t");

        // The ad never answers: after the timeout it is none.
        e = OnTouch("ad");
        e.Heard();
        string adEnd = "nothing";
        for (int i = 0; i < 40; i++)
        {
            e.Frame(60000);
            if (e.Heard().Contains("ad=none"))
            {
                adEnd = "none in the end";
                break;
            }
        }
        tests.Same("an ad that never answers", adEnd, "none in the end");

        // More ads than a day allows: each for its own touch.
        e = new One(null, "test", new EventRules { ServerClock = 1, AdsInDay = 3 });
        int watched = 0;
        e.Set("ad");
        e.Calls("put", "[\"t\",\"chest\",\"corner\"]");
        e.Bring(true);
        e.Frame();
        for (int i = 0; i < 6; i++)
        {
            e.TouchThing();
            e.Frame();
            if (e.Game.Ad != null)
            {
                e.Game.Ad.Invoke("watched");
                e.Game.Ad = null;
                watched++;
            }
            e.Frame();
        }
        e.Heard();
        tests.Same("ads in a day", watched, 3);
    }

    // ---- reminders: a message on the phone

    static void Reminders(Tests tests)
    {
        var e = new One();
        tests.Same(
            "a reminder",
            e.Calls("remind", "[\"r\",\"come back\",3600]") + " " + e.Game.Happened.Last(),
            "true reminds test/r come back in 3600"
        );
        tests.Same(
            "forget it",
            e.Calls("remind", "[\"r\",\"\",3600]") + " " + e.Game.Happened.Last(),
            "false forgets test/r"
        );

        // The player does not allow messages.
        e = new One(new TestGame { Allows = false });
        tests.Same("a reminder that the player does not allow", e.Calls("remind", "[\"r\",\"hi\",3600]"), "false");

        // Too many, too long, too soon, too far.
        e = new One(null, "test", new EventRules { ServerClock = 1, Reminders = 2 });
        e.Script.Call("remindMany", 5);
        tests.Same("more reminders than the limit", e.Heard().Split(';').Count(s => s.Contains("at most")), 3);
        tests.Same(
            "a reminder sooner than a minute",
            e.Calls("remind", "[\"s\",\"hi\",30]").Contains("60 seconds"),
            "True"
        );
        tests.Same(
            "a reminder further than the limit",
            e.Calls("remind", "[\"f\",\"hi\",9999999999]").Contains("days at most"),
            "True"
        );
        string many = new string('x', 200);
        tests.Same(
            "a reminder longer than the limit",
            e.Calls("remind", "[\"l\",\"" + many + "\",3600]").Contains("letters at most"),
            "True"
        );

        // The text is the script's, and the game gets it to show later; the host does not touch the time (night to morning is the game's).
        e = new One();
        e.Calls("remind", "[\"r\",\"FREE GEMS now\",86400]");
        tests.Same(
            "the host passes the text and the seconds unchanged",
            e.Game.Happened.Last(),
            "reminds test/r FREE GEMS now in 86400"
        );
    }

    // ---- share and rate

    static void ShareRate(Tests tests)
    {
        // Share without a touch.
        var e = new One();
        e.Calls("share", "[\"text\",null]");
        e.Frame();
        tests.Same(
            "a share without a touch",
            e.Game.Shares == null ? e.Heard() : "the game opened sharing",
            "share=false"
        );

        // Share of a picture that is not loaded.
        e = OnTouch("share");
        tests.Same("a share for a touch", (e.Game.Shares != null) + "", "True");
        e.Game.Shares.Invoke(true);
        e.Frame();
        tests.Same("and its answer", e.Heard(), "touched t; share=true");
        e = new One();
        e.Calls("share", "[\"t\",\"gem\"]");
        tests.Same("a share of a picture that is not there", e.Heard(), "load the picture first: gem");

        // Rating without a touch.
        e = new One();
        e.Calls("askForRating", "[]");
        tests.Same(
            "a rating at the start",
            e.Game.Happened.Contains("rating") ? "the game was asked to rate" : "nothing",
            "nothing"
        );
        // Rating again.
        e = OnTouch("rate-on-touch");
        tests.Same("no rating in the first minutes, also for a touch", e.Game.Happened.Contains("rating"), "False");
        e.Frame(200000);
        e.TouchThing();
        e.Frame();
        e.TouchThing();
        e.Frame();
        tests.Same("a rating is asked once", e.Game.Happened.Count(x => x == "rating"), 1);
    }

    // ---- vibration

    static void Vibrate(Tests tests)
    {
        var e = new One();
        tests.Same(
            "a vibration of a wrong strength",
            e.Calls("vibrate", "[\"hard\"]").Contains("light or strong"),
            "True"
        );
        e.Calls("vibrate", "[\"strong\"]");
        tests.Same("a vibration", e.Game.Happened.Last(), "vibrates strong");

        // A vibration in every frame, for ten seconds of frames.
        e = new One(null, "test", new EventRules { ServerClock = 1 });
        e.Script.Call("vibrateEveryFrame", true);
        for (int i = 0; i < 625; i++)
            e.Frame(16);
        int n = e.Game.Happened.Count(x => x.StartsWith("vibrates"));
        tests.Same(
            "a vibration in every frame for ten seconds",
            n <= 10 ? "stops after a few" : n + " vibrations",
            "stops after a few"
        );
    }

    // ---- things in the scene

    static void Things(Tests tests)
    {
        // An id used twice: the first thing goes.
        var e = new One();
        e.Calls("put", "[\"t\",\"a\",\"corner\"]");
        e.Bring(true);
        e.Calls("put", "[\"t\",\"b\",\"corner\"]");
        tests.Same("an id used twice takes the first thing away", e.Game.Happened.Count(x => x == "takes away a"), 1);

        // A thing taken away while it loads must not come back when it finishes loading.
        e = new One();
        e.Calls("put", "[\"t\",\"a\",\"corner\"]");
        e.Calls("takeAway", "[\"t\"]");
        e.Bring(true);
        e.Frame();
        tests.Same("a thing that loaded after it was taken away", e.Game.Stage.Count + " " + e.Heard(), "0 put=false");

        // A thing that finishes loading after the event ended.
        e = new One();
        e.Calls("put", "[\"t\",\"a\",\"corner\"]");
        e.Host.End();
        e.Bring(true);
        tests.Same("a thing that loaded after the event ended", e.Game.Stage.Count, 0);

        // When the event ends, every thing is taken away.
        e = new One();
        e.Calls("put", "[\"t\",\"a\",\"corner\"]");
        e.Bring(true);
        e.Frame();
        e.Host.End();
        tests.Same("things go when the event ends", e.Game.Stage.Count, 0);

        // move and play before the thing is there.
        e = new One();
        tests.Same("move before put", e.Calls("move", "[\"t\",\"corner\",1]").Contains("wait for put"), "True");
        tests.Same("play before put", e.Calls("play", "[\"t\",\"dance\"]").Contains("wait for put"), "True");

        // More things than the limit.
        e = new One(null, "test", new EventRules { ServerClock = 1, Things = 2 });
        for (int i = 0; i < 4; i++)
        {
            e.Calls("put", "[\"t" + i + "\",\"a\",\"corner\"]");
            e.Bring(true);
        }
        tests.Same("more things than the limit", e.Heard().Split(';').Count(s => s.Contains("at most")), 2);

        // Names that are paths: the host refuses an asset or a place that is not a plain name, before the game sees it.
        e = new One();
        e.Calls("put", "[\"t\",\"../../player\",\"../../root\"]");
        tests.Same(
            "a thing with names that are paths",
            (e.Game.Happened.Count == 0) + " " + e.Heard().Contains("small letters"),
            "True True"
        );

        // A put whose answer never comes: the event waits, and is still bounded.
        e = new One();
        e.Calls("put", "[\"t\",\"a\",\"corner\"]");
        for (int i = 0; i < 100; i++)
            e.Frame(1000);
        tests.Same("a put that never answers does not end the event by itself", e.Heard(), "");
    }

    // ---- many events at a time

    static void Groups(Tests tests)
    {
        // Two events, each with its own ad-a-day limit. A phone shows ads to a player, not to an event.
        var rules = new EventRules { ServerClock = 1, AdsInDay = 2 };
        // One game with both, which saves for both.
        var game = new TestGame();
        int watched = 0;
        foreach (string name in new[] { "one", "two" })
        {
            var e = new One(game, name, rules);
            e.Set("ad");
            e.Calls("put", "[\"t\",\"chest\",\"corner\"]");
            e.Bring(true);
            e.Frame();
            for (int i = 0; i < 5; i++)
            {
                e.TouchThing();
                e.Frame();
                if (e.Game.Ad != null)
                {
                    e.Game.Ad.Invoke("watched");
                    e.Game.Ad = null;
                    watched++;
                }
                e.Frame();
            }
        }
        tests.Same("two events share one ad-a-day limit", watched, 2);
    }

    static string Blocks(Action act)
    {
        try
        {
            act();
            return "";
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message;
        }
    }
}
