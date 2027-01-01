// The two C# classes with a module of each compiler: values, errors, answers, timers, limits, memory, and modules that lie. C# 9, because il2cpp.sh runs it as a program of Unity too.
//   values jz.wasm evil.wasm waits.wasm [scriptc.wasm]
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PocketWasm;
using PocketWasm.Scripts;

static class Program
{
    static int right,
        wrong;
    static string part;

    static string Show(object v)
    {
        return v == null ? "null"
            : v is byte[] b ? "bytes " + BitConverter.ToString(b)
            : v is string s ? "\"" + Halves(s) + "\""
            : v is double d ? d.ToString("R", CultureInfo.InvariantCulture) + (d == 0 && 1 / d < 0 ? " (-0)" : "")
            : v.ToString();
    }

    // .NET writes each half of a character as the same sign.
    static string Halves(string s)
    {
        for (int i = 0; i < s.Length; i++)
            if (char.IsSurrogate(s[i]))
            {
                var r = new System.Text.StringBuilder();
                foreach (char c in s)
                    r.Append(c < 0xD800 || c > 0xDFFF ? c + "" : "<" + (int)c + ">");
                return r.ToString();
            }
        return s;
    }

    static string Few(object v)
    {
        string s = Show(v);
        return s.Length > 100 ? s.Substring(0, 100) + "... " + s.Length + " characters" : s;
    }

    static void Same(string what, object got, object want)
    {
        if (Show(got) == Show(want))
        {
            right++;
            return;
        }
        wrong++;
        Console.WriteLine("WRONG " + part + " " + what + ": " + Few(got) + " and not " + Few(want));
    }

    static void Throws<T>(string what, string text, Action act)
        where T : Exception
    {
        try
        {
            act();
        }
        catch (T e)
        {
            if (e.Message.Contains(text))
                right++;
            else
            {
                wrong++;
                Console.WriteLine("WRONG " + part + " " + what + ": " + e.Message);
            }
            return;
        }
        catch (Exception e)
        {
            wrong++;
            Console.WriteLine("WRONG " + part + " " + what + ": " + e.GetType().Name + " " + e.Message);
            return;
        }
        wrong++;
        Console.WriteLine("WRONG " + part + " " + what + ": no exception");
    }

    static readonly List<object> seen = new List<object>();
    static readonly List<object> ids = new List<object>();
    static bool angry;

    static Dictionary<string, Func<object[], object>> Game()
    {
        Func<object[], object> echo = a =>
        {
            seen.Add(a[0]);
            return a[0];
        };
        var game = new Dictionary<string, Func<object[], object>>();
        foreach (string n in new[] { "number", "text", "truth", "maybe", "maybeNumber", "bytes", "thing", "list" })
            game[n] = echo;
        game["later"] = a =>
        {
            ids.Add(a[1]);
            return null;
        };
        game["nothing"] = a =>
        {
            Same("arguments of nothing", (double)a.Length, 0.0);
            if (angry)
                throw new InvalidOperationException("the game said nö");
            return null;
        };
        return game;
    }

    static void Values(Func<Dictionary<string, Func<object[], object>>, Limits, Script> make)
    {
        Script s = make(Game(), null);
        foreach (
            double d in new[]
            {
                0.0,
                -0.0,
                1,
                -1.5,
                0.1,
                1e300,
                5e-324,
                double.MaxValue,
                123456789012345678,
                double.PositiveInfinity,
                double.NegativeInfinity,
                double.NaN,
            }
        )
        {
            seen.Clear();
            Same("number", s.Call("sendNumber", d), d);
            Same("number seen", seen[0], d);
        }
        Same("int", s.Call("sendNumber", 7), 7.0);
        var long_ = new string('x', 70000);
        foreach (
            string t in new[]
            {
                "",
                "a",
                "sixsix",
                "seven77",
                "ä",
                "größer",
                "日本語テキスト",
                "👍",
                "a👍b👑",
                "\0",
                "a\0b",
                "line\n\t\"\\",
                "a\uD83D",
                "\uDC4Db",
                "ä\uD83D👍\uD83D\uFFFD\uDC4Dß",
                long_,
                long_ + "ß",
            }
        )
        {
            seen.Clear();
            Same("text", s.Call("sendText", t), t);
            Same("text seen", seen[0], t);
            Same("length", s.Call("lengths", t), (double)t.Length);
            Same("maybe", s.Call("sendMaybe", t), t);
        }
        Same(
            "part of a text",
            s.Call("slice", "0123456789äbcdefghijklmnopqrstuvwxyz0123456789"),
            "3456789äbcdefghijklmnopqrstuvwxyz0123"
        );
        seen.Clear();
        Same("true", s.Call("sendTruth", true), true);
        Same("true seen", seen[0], true);
        Same("false", s.Call("sendTruth", false), false);
        Same("null", s.Call("sendMaybe", new object[] { null }), null);
        Same("missing", s.Call("sendMaybeNumber"), null);
        Same("0 is there", s.Call("sendMaybeNumber", 0), 0.0);
        foreach (
            byte[] b in new[] { new byte[0], new byte[] { 1 }, new byte[] { 0, 127, 128, 255, 10 }, new byte[5000] }
        )
        {
            var not = new byte[b.Length];
            for (int i = 0; i < b.Length; i++)
                not[i] = (byte)~b[i];
            Same("bytes", s.Call("sendBytes", b), not);
        }
        Same("part of bytes", s.Call("part", new byte[] { 5, 6, 7, 8 }), new byte[] { 6, 7 });
        Same(
            "object",
            s.Call("sendThing", "{\"name\":\"Ä\",\"list\":[1.5,2],\"inner\":{\"on\":null}}"),
            "{\"name\":\"Ä!\",\"list\":[1.5,2,2],\"inner\":{\"on\":true}}"
        );
        Same("list", s.Call("sendList", "[\"a\",\"ü\"]"), "[\"aa\",\"üü\"]");
        Same("several", s.Call("add", 1, 2.5, -3), "1|2.5|-3");
        Same("void", s.Call("nothingAtAll"), null);

        Throws<ScriptException>("throw", "größer als 3", () => s.Call("fails"));
        try
        {
            s.Call("fails");
        }
        catch (ScriptException e)
        {
            Same("its class", e.Name, "RangeError");
        }
        Same("goes on after an error", s.Call("add", 1, 1, 1), "1|1|1");
        Same("no error", s.Call("catches"), "no error");
        angry = true;
        Same("an exception of C#", s.Call("catches"), "caught the game said nö");
        Throws<ScriptException>("an exception of C# that the script does not catch", "the game said nö", () =>
            s.Call("passes")
        );
        angry = false;
        Throws<ArgumentException>("no such function", "exports no function", () => s.Call("other"));
        Throws<ArgumentException>("too many arguments", "takes 1", () => s.Call("lengths", "a", "b"));
        Throws<ArgumentException>("a type that does not cross", "not a number", () => s.Call("sendText", 'c'));
        Throws<ArgumentException>("a long that no double holds", "as a text", () =>
            s.Call("sendNumber", 9007199254740993L)
        );
        Same("the last long", s.Call("sendNumber", 1L << 53), 9007199254740992.0);
        Same("goes on after a mistake of C#", s.Call("lengths", "abc"), 3.0);

        ids.Clear();
        s.Call("waits");
        Same("nothing yet", s.Call("state"), "");
        s.Answer(ids[1], "{\"name\":\"zwei\",\"list\":[1,2],\"inner\":{\"on\":true}}");
        s.Answer(ids[0]);
        Same("answers", s.Call("state"), "zwei2,null");
        s.Answer(ids[0]);
        s.Answer(12345);
        Same("an answer counts once", s.Call("state"), "zwei2,null");
        s.Call("waits");
        Throws<ScriptException>("an error in an answer", "no answer", () => s.Answer(ids[3]));

        s.Call("timers");
        s.Advance(99);
        Same("too early", s.Call("state"), "");
        s.Advance(1);
        Same("one", s.Call("state"), "i1");
        s.Advance(1000);
        Same("in their order", s.Call("state"), "i1,i2,t,i3");
        Same("time", s.Time, 1100.0);

        s.Call("beats");
        Throws<ScriptException>("an error in a timer", "the second", () => s.Advance(1000));
        Same("the others run all the same", s.Call("state"), "b1,b2,b3,b4");
        Same("and the time is over", s.Time, 2100.0);
        int unseen = 0;
        s.Unhandled = e => unseen++;
        s.Call("beats");
        s.Advance(1000);
        s.Unhandled = null;
        Same("an error in a timer for Unhandled", (double)unseen, 1.0);

        Script before = make(Game(), null),
            busy = make(Game(), new Limits { Fuel = 3000000, Bytes = 64 << 20 });
        ids.Clear();
        before.Call("waits");
        busy.Call("waits");
        busy.Answer(ids[0]);
        Same("an answer for another script", busy.Call("state"), "");
        busy.Call("works", 1000);
        seen.Clear();
        busy.Advance(1000);
        Same("a slow timer takes the steps of a call and not of a thousand", seen.Count > 5 && seen.Count < 900, true);
        Same("its time", busy.Time, 1000.0);
        Same("and the script goes on", busy.Call("add", 1, 1, 1), "1|1|1");

        s.Call("timers");
        s.Advance(1000);
        for (int i = 0; i < 4; i++)
            s.Call("clears", 4000);
        s.Advance(10);
        Same("timers that were cleared", ((string)s.Call("state")).Contains("never"), false);

        var log = new List<string>();
        s.Log = (level, line) => log.Add(level + ": " + line);
        s.Call("prints");
        Same("log", string.Join("; ", log), "log: a 1 true null {\"b\":[2]}; warn: w");
        log.Clear();
        s.Call("counts");
        Same("logs of numbers", log.Count + " " + log[43] + " " + log[99], "100 log: 21.5 log: 49.5");

        // 110 MB of texts go in, one after the other.
        var wide = new string('ß', 70000);
        for (int i = 0; i < 800; i++)
            s.Call("lengths", wide);
        Same("many texts", s.Call("lengths", wide), 70000.0);
        // 40 MB of things that nobody needs any more go through a memory that may have less.
        for (int i = 0; i < 400; i++)
            s.Call("garbage", 1000);
        Same("garbage", s.Call("state"), "1000");

        Throws<WasmTrap>("endless", "fuel", () =>
            make(Game(), new Limits { Fuel = 3000000, Bytes = 64 << 20 }).Call("endless")
        );
        Script small = make(Game(), new Limits { Fuel = 30000000, Bytes = 64 << 20 });
        try
        {
            small.Call("endless");
        }
        catch (WasmTrap e)
        {
            Same("a limit", e.Kind.ToString(), "Limit");
        }
        Throws<InvalidOperationException>("a script that broke", "take a new one", () => small.Call("state"));
        Throws<WasmTrap>("too much memory", "", () =>
        {
            for (int i = 0; i < 50; i++)
                s.Call("garbage", 1000000);
        });

        var less = Game();
        less.Remove("list");
        Throws<WasmTrap>("a function is missing", "not there: list", () => make(less, null));
    }

    // All that a module does counts, and no call gets more than what is left.
    static void Counted(Func<Dictionary<string, Func<object[], object>>, Limits, Script> make, bool canNest)
    {
        // The steps of a call, whether it ends well or not.
        Func<Script, string, object[], long> cost = (s, name, a) =>
        {
            s.Start();
            long before = s.Steps;
            try
            {
                s.Call(name, a);
            }
            catch (WasmTrap) { }
            return s.Steps - before;
        };
        Func<long, long, long, bool> about = (got, least, more) => got >= least && got <= least + more;
        var limits = new Limits { Fuel = 3000000, Bytes = 64 << 20 };
        long steps = cost(make(Game(), limits), "endless", new object[0]);
        Same("a call that ended at its limit counts, " + steps, about(steps, 3000000, 1000), true);
        Same("the limits of the game stay as they were", limits.Fuel + "", "3000000");
        Script some = make(Game(), null);
        some.Start();
        some.MostSteps = some.Steps + 1000000;
        steps = cost(some, "endless", new object[0]);
        Same("a call gets what is left of all steps, " + steps, about(steps, 1000000, 1000), true);
        some = make(Game(), null);
        some.Start();
        some.MostSteps = some.Steps;
        steps = cost(some, "state", new object[0]);
        Same("and nothing when nothing is left, " + steps, about(steps, 0, 1000), true);

        // C# copies a long text four times: from the script to the game and back, and into and out of the call.
        some = make(Game(), null);
        long few = cost(some, "sendText", new object[] { new string('x', 10) }),
            many = cost(some, "sendText", new object[] { new string('x', 100010) });
        Same("letters cost steps, " + (many - few), many - few >= 300000, true);
        few = cost(some, "part", new object[] { new byte[10] });
        var large = Game();
        large["bytes"] = a => new byte[100010];
        many = cost(make(large, null), "part", new object[] { new byte[10] });
        Same("bytes cost steps, from the game and from the call, " + (many - few), many - few >= 200000, true);
        // Two of the four stand in the call itself, and the last one is what C# reads when it is over.
        some = make(Game(), new Limits { Fuel = 250000, Bytes = 64 << 20 });
        Throws<WasmTrap>("what comes after a call has no steps of its own", "fuel", () =>
            some.Call("sendText", new string('x', 100010))
        );
        // An exception of the game is dear for C#, and a script can catch one after the other.
        some = make(Game(), null);
        few = cost(some, "catches", new object[0]);
        angry = true;
        many = cost(some, "catches", new object[0]);
        angry = false;
        Same("an error of the game costs steps, " + (many - few), many - few >= 5000, true);

        if (!canNest)
            return;
        var game = Game();
        game["nothing"] = a => some.Call("garbage", 100);
        some = make(game, null);
        few = cost(some, "garbage", new object[] { 100.0 });
        many = cost(some, "nothingAtAll", new object[0]);
        Same("a call inside of another counts once, " + many + " beside " + few, about(many, few / 2, few), true);
    }

    // Values that no compiler makes: C# has to end in a WasmTrap, not in another exception and not in much work.
    static void Evil(Module module)
    {
        foreach (string name in module.ExportNames)
        {
            if (!name.StartsWith("evil"))
                continue;
            var s = new JzScript(module, new Dictionary<string, Func<object[], object>> { ["take"] = a => null });
            try
            {
                object r = s.Call(name);
                wrong++;
                Console.WriteLine("WRONG " + name + " gives " + Few(r));
            }
            catch (WasmTrap)
            {
                right++;
            }
            catch (Exception e)
            {
                wrong++;
                Console.WriteLine("WRONG " + name + ": " + e.GetType().Name + " " + e.Message);
            }
        }
    }

    // A script that stands still in the middle of a call.
    static void Waits(Module module)
    {
        var asked = new List<string>();
        object id = null;
        JzScript s = null;
        var game = new Dictionary<string, Func<object[], object>>
        {
            ["now"] = a =>
            {
                object one = s.Wait();
                asked.Add((string)a[0]);
                return id = one;
            },
        };
        Func<JzScript> make = () =>
            s = new JzScript(module, game, new Limits { Fuel = 3000000, Bytes = 32 << 20 }) { MayWait = true };
        make();
        Same("it stands still", s.Call("asks"), null);
        Same("waits", s.IsWaiting, true);
        Same("asked", string.Join(",", asked), "first");
        object first = id;
        Throws<InvalidOperationException>("a wait that nobody asked for", "cannot wait here", () => s.Wait());
        // Meanwhile the game goes on: calls, timers, and much memory, which must not move what the call holds.
        s.Call("ticks");
        s.Advance(250);
        for (int i = 0; i < 40; i++)
            Same("works", s.Call("works", 1000), 1000.0);
        Same("a second question meanwhile", s.Call("asksWhile"), "caught the script cannot wait here");
        Same("not asked", asked.Count + "", "1");
        s.Answer(first, "größer");
        Same("the next question", string.Join(",", asked), "first,second");
        Same("state", s.Call("state"), "t,t,größer");
        s.Answer(first, "again");
        Same("an answer counts once", s.IsWaiting, true);
        s.Answer(id, "end");
        Same("it ended", s.IsWaiting, false);
        Same("a call after it", s.Call("works", 3), 3.0);

        s.Call("asksLater");
        Same("in a promise", s.IsWaiting, true);
        Throws<ScriptException>("an error behind it", "after ", () => s.Answer(id, "c"));
        s.Call("fails");
        int unseen = 0;
        s.Unhandled = e => unseen++;
        s.Answer(id, "x");
        Same("an error for Unhandled", unseen + "", "1");
        s.Unhandled = null;
        Same("goes on", s.Call("works", 3), 3.0);
        for (int i = 0; i < 40; i++)
        {
            s.Call("asks");
            s.Answer(id, "a");
            s.Answer(id, "b");
            Same("again and again", s.Call("works", 1000), 1000.0);
        }

        // A function of the game that begins to wait and then does not.
        Func<object[], object> now = game["now"];
        game["now"] = a =>
        {
            s.Wait();
            throw new Exception("no window for a dialog");
        };
        Same("a wait that fails", s.Call("asksWhile"), "caught no window for a dialog");
        Same("does not wait", s.IsWaiting, false);
        game["now"] = a =>
        {
            s.Wait();
            return "at once";
        };
        Same("a wait that nobody needs", s.Call("twice"), "at onceat once");
        Same("does not wait either", s.IsWaiting, false);
        game["now"] = a => s.Call("asksWhile");
        int deep = 0;
        Func<object[], object> inside = game["now"];
        game["now"] = a => deep++ == 0 ? inside(a) : now(a);
        Same("inside of another call", s.Call("asksWhile"), "caught the script cannot wait here");
        Same("and not after it", s.IsWaiting, false);
        game["now"] = now;

        s.Call("asks");
        object kept = id;
        make();
        s.Call("asks");
        s.Answer(kept, "other");
        Same("an answer for the script before", s.IsWaiting, true);
        Throws<ArgumentException>("an answer that is no value", "not a number", () => s.Answer(id, 'c'));
        s.Answer(id, "a");
        s.Answer(id, "b");
        Same("and the right one after it", s.IsWaiting, false);
        s.Call("endless");
        long before = s.Steps;
        Throws<WasmTrap>("endless after an answer", "fuel", () => s.Answer(id, "a"));
        Same("and its steps count", s.Steps >= before + 3000000 && s.Steps < before + 3010000, true);
        Same("broken", s.IsBroken, true);
        Throws<InvalidOperationException>("a script that broke", "take a new one", () => s.Call("state"));
        make().Clock = () => -1;
        Throws<WasmTrap>("an endless top", "fuel", () => s.Start());
        Throws<InvalidOperationException>("and then it is broken", "take a new one", () => s.Call("state"));
        make().Start();
        s.Call("endless");
        s.MostSteps = before = s.Steps + 500000;
        Throws<WasmTrap>("endless with few steps left", "fuel", () => s.Answer(id, "a"));
        Same("takes those few", s.Steps >= before && s.Steps < before + 10000, true);
        make().MayWait = false;
        Same("without MayWait", s.Call("asksWhile"), "caught the script cannot wait here");
        Same("runs on", s.Call("works", 3), 3.0);
    }

    static int Main(string[] a)
    {
        part = "JZ";
        var jz = new Module(File.ReadAllBytes(a[0]));
        Values((game, limits) => new JzScript(jz, game, limits));
        Counted((game, limits) => new JzScript(jz, game, limits), true);
        part = "evil";
        Evil(new Module(File.ReadAllBytes(a[1])));
        part = "waits";
        Waits(new Module(File.ReadAllBytes(a[2])));
        if (a.Length > 3)
        {
            part = "scriptc";
            var other = new Module(File.ReadAllBytes(a[3]));
            Values((game, limits) => new ScriptcScript(other, game, limits));
            Counted((game, limits) => new ScriptcScript(other, game, limits), false);
        }
        Console.WriteLine(
            "values: " + right + " right, " + wrong + " wrong" + (a.Length > 3 ? "" : ", scriptc NOT TRIED")
        );
        return wrong == 0 ? 0 : 1;
    }
}
