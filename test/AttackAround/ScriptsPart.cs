// The classes between scripts and C#: JzScript with a script of JZ, both classes with modules that no compiler makes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using PocketWasm;
using PocketWasm.Scripts;

static class ScriptsPart
{
    static Module values;

    static Module Read(string modules, string name)
    {
        return new Module(File.ReadAllBytes(Path.Combine(modules, name + ".wasm")));
    }

    // The game. Its functions reach the script through a box, for they are there before it.
    sealed class Game
    {
        public Script Script;
        public readonly List<object> Ids = new List<object>();
        public readonly Dictionary<string, Func<object[], object>> Functions;

        public Game(Limits limits = null)
        {
            Functions = new Dictionary<string, Func<object[], object>>
            {
                ["number"] = a => a[0],
                ["text"] = a => a[0],
                ["list"] = a => a[0],
                ["again"] = a => Script.Call("down", a[0]),
                ["later"] = a =>
                {
                    Ids.Add(a[1]);
                    return null;
                },
                ["answer"] = a =>
                {
                    Ids.Add(a[0]);
                    return null;
                },
                ["askThen"] = a =>
                {
                    Ids.Add(a[0]);
                    return null;
                },
            };
            Script = new JzScript(values, Functions, limits);
        }
    }

    static string Show(object x)
    {
        return x is string s
                ? "\""
                    + string.Concat(s.Select(c => c < 32 || c > 126 ? "\\u" + ((int)c).ToString("x4") : c + ""))
                    + "\""
            : x is double d ? d.ToString("R")
            : x == null ? "null"
            : x + "";
    }

    static string Gives(Func<object> f)
    {
        string r = null;
        string end = Tests.End(() => r = Show(f()));
        return end == "" ? r : end;
    }

    public static void All(Tests t, string modules)
    {
        values = Read(modules, "values");
        Evil(t, modules);
        Broken(t, modules);
        Texts(t);
        Deep(t);
        Numbers(t);
        Answers(t, modules);
        Time(t, modules);
        Inside(t, modules);
        Scriptc(t, modules);
        Wasi(t, modules);
    }

    public static int Nest(string modules, int kilobytes)
    {
        values = Read(modules, "values");
        string end = null;
        var thread = new System.Threading.Thread(
            () =>
            {
                var g = new Game();
                end = Gives(() => g.Script.Call("down", 100000));
            },
            kilobytes << 10
        );
        thread.Start();
        thread.Join();
        Console.WriteLine(end);
        return end == "WasmTrap Limit" ? 0 : 1;
    }

    static void Evil(Tests t, string modules)
    {
        foreach (string file in Directory.GetFiles(modules, "evil-*.wasm").OrderBy(f => f))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            Module m = Read(modules, name);
            string end = Tests.End(() =>
            {
                var s = new JzScript(m, new Dictionary<string, Func<object[], object>> { ["take"] = a => null })
                {
                    Log = (a, b) => { },
                };
                s.Call(
                    "run",
                    name.Contains("allocation") ? new object[] { "seven letters" }
                        : name.Contains("vector") ? new object[] { 1 }
                        : new object[0]
                );
            });
            t.Check(
                name,
                end.StartsWith("WasmTrap ") || end.Contains("exports no function"),
                end == "" ? "nothing" : end
            );
        }
    }

    // The module of a script with a few bytes changed. An ArgumentException says that a function is gone or takes something else, an InvalidOperationException that the script broke before.
    static void Broken(Tests t, string modules)
    {
        byte[] good = File.ReadAllBytes(Path.Combine(modules, "values.wasm"));
        var random = new Random(1);
        string bad = "";
        int ran = 0;
        double slow = 0;
        for (int k = 0; k < 1500; k++)
        {
            var b = (byte[])good.Clone();
            for (int i = random.Next(1, 6); i > 0; i--)
                b[random.Next(b.Length)] = (byte)random.Next(256);
            Game g = null;
            var clock = Stopwatch.StartNew();
            string end = Tests.End(() =>
            {
                values = new Module(b, (k & 1) == 0);
                g = new Game(new Limits { Fuel = 2000000, Bytes = 16 << 20 });
            });
            // A damaged name of an import is evil-import-with-letters.
            if (!Tests.IsTrap(end) && !end.StartsWith("FormatException"))
                bad = end;
            if (g != null)
                ran++;
            if (g != null)
                foreach (
                    string name in new[]
                    {
                        "cycle",
                        "halfList",
                        "wait",
                        "waitThen",
                        "beat",
                        "echoText",
                        "echoList",
                        "down",
                    }
                )
                {
                    end = Tests.End(() =>
                        g.Script.Call(
                            name,
                            name == "echoText" ? new object[] { "some text ß" }
                                : name == "echoList" ? new object[] { "[\"a\"]" }
                                : name == "down" ? new object[] { 20 }
                                : new object[0]
                        )
                    );
                    if (
                        !Tests.IsTrap(end)
                        && !end.StartsWith("ScriptException")
                        && !end.StartsWith("InvalidOperationException: the script reached")
                        && !end.StartsWith("ArgumentException")
                    )
                        bad = name + ": " + end;
                }
            slow = Math.Max(slow, clock.Elapsed.TotalMilliseconds);
        }
        values = new Module(good);
        t.Same("a damaged module of a script", bad, "");
        t.Check("damaged modules take no time", slow < 5000, slow + " ms");
        t.Note("1500 damaged scripts: " + ran + " began");
    }

    static void Texts(Tests t)
    {
        Script s = new Game().Script;
        t.Same("half a character", Gives(() => s.Call("half")), "\"a\\ud83d\"");
        foreach (
            string x in new[]
            {
                "\uD83D",
                "\uDC4D",
                "a\uD83Db",
                "\0\0\0",
                "sechs\0",
                "\uFEFF",
                "\uFFFF",
                new string('\0', 5000),
            }
        )
            t.Same(
                "there and back " + Show(x).Substring(0, Math.Min(20, Show(x).Length)),
                Gives(() => s.Call("echoText", x)) == Show(x),
                true
            );
        // JSON has to be text that C#'s readers take: a half character stands there as \ud83d.
        t.Same(
            "a list with halves",
            Gives(() => s.Call("halfList")),
            Show("[\"a\\ud83d\",\"\\udc4db\",\"a\\u0000b\",\"\u2028\",\"\\\"\\\\\\n\"]")
        );
        t.Same(
            "the same list there and back",
            Gives(() => s.Call("echoList", "[\"a\\ud83d\",\"\\u0000\",\"\\/\"]")),
            Show("[\"a\\ud83d\",\"\\u0000\",\"/\"]")
        );
        foreach (string bad in new[] { "", "{", "[1,]", "nul", "[\"a]", "\"\\u12\"", "[1]x" })
            t.Check(
                "JSON that is none: " + bad,
                Gives(() => s.Call("echoList", bad)).StartsWith("ScriptException"),
                Gives(() => s.Call("echoList", bad))
            );
        t.Same(
            "a million letters",
            Tests.End(() =>
            {
                if (((string)s.Call("wide", 1000000)).Length != 1000000)
                    throw new Exception("another length");
            }),
            ""
        );
        string end = Gives(() => s.Call("echoText", new string('x', 20000000)));
        t.Check("a text that is too large", end.StartsWith("WasmTrap"), end);
    }

    static void Deep(Tests t)
    {
        Script s = new Game().Script;
        // In JavaScript this is a TypeError, which a script can catch and after which it goes on.
        string cycle = Gives(() => s.Call("cycle")),
            after = Gives(() => s.Call("seen"));
        t.Check("a list in itself ends", cycle.StartsWith("ScriptException") || cycle.StartsWith("WasmTrap"), cycle);
        t.Same("a list in itself is an error that the script survives", after, "\"\"");
        t.Same("and that it can catch", Gives(() => new Game().Script.Call("cycleCaught")), "\"caught\"");
        foreach (int n in new[] { 10, 200, 1000, 5000, 100000 })
        {
            string json =
                string.Concat(Enumerable.Repeat("{\"inner\":[", n))
                + "{\"inner\":[]}"
                + string.Concat(Enumerable.Repeat("]}", n));
            var clock = Stopwatch.StartNew();
            string gives = Gives(() => new Game().Script.Call("deep", n)),
                takes = Gives(() => new Game().Script.Call("depth", json));
            t.Check(
                "depth " + n,
                (gives == Show(json) || gives.StartsWith("WasmTrap") || gives.StartsWith("ScriptException"))
                    && (takes == n + "" || takes.StartsWith("WasmTrap"))
                    && clock.ElapsedMilliseconds < 5000,
                gives.Substring(0, Math.Min(50, gives.Length)) + " " + takes + " " + clock.ElapsedMilliseconds + " ms"
            );
            if (gives != Show(json) || takes.StartsWith("WasmTrap"))
                t.Note("depth " + n + ": gives " + (gives == Show(json) ? "all" : gives) + ", takes " + takes);
        }
    }

    static void Numbers(Tests t)
    {
        Script s = new Game().Script;
        foreach (
            double d in new[]
            {
                9007199254740991,
                9007199254740992,
                -9007199254740992,
                4294967296,
                2147483648,
                -2147483649,
                1e21,
                1.7976931348623157e308,
                2.2250738585072014e-308,
            }
        )
            t.Same("number " + d.ToString("R"), s.Call("echoNumber", d), d);
        t.Same(
            "a NaN with other bits",
            Gives(() => s.Call("echoNumber", BitConverter.Int64BitsToDouble(0x7FFA000000000400))),
            "NaN"
        );
        t.Same("minus nothing", 1 / (double)s.Call("echoNumber", -0.0), double.NegativeInfinity);
        t.Same(
            "numbers in JSON",
            Gives(() => s.Call("echoNumbers", "[9007199254740993,-0,1e400,1e21,0.1,5e-324,123456789012345680000]")),
            Show("[9007199254740992,0,null,1e+21,0.1,5e-324,123456789012345680000]")
        );
        // A long of the game, such as the number of a player, that no double can hold.
        string got = Gives(() => s.Call("echoNumber", 9007199254740993L));
        t.Check(
            "a long that is changed on its way",
            got.StartsWith("ArgumentException"),
            got + " comes back for 9007199254740993"
        );
    }

    static void Answers(Tests t, string modules)
    {
        var g = new Game();
        g.Script.Call("wait");
        g.Script.Answer(g.Ids[1], 2);
        g.Script.Answer(g.Ids[0], 1);
        g.Script.Answer(g.Ids[0], 9);
        t.Same("answers twice and in another order", g.Script.Call("seen"), "b2a1");
        foreach (object id in new object[] { null, "x", double.NaN, -1, 1e300, true, new byte[] { 1 } })
        {
            string said = Tests.End(() => g.Script.Answer(id, 5));
            t.Check(
                "an answer for " + Show(id),
                (said == "" || said.StartsWith("ArgumentException")) && (string)g.Script.Call("seen") == "b2a1",
                said + g.Script.Call("seen")
            );
        }
        var call = new Game();
        call.Script.Call("waitThen");
        call.Script.Answer(call.Ids[0], 8);
        t.Same("a number for a callback", call.Script.Call("seen"), "c8");
        call = new Game();
        call.Script.Call("waitThen");
        call.Script.Answer(call.Ids[0], 8.5);
        t.Same("a number with a fraction for a callback", call.Script.Call("seen"), "c8.5");
        call = new Game();
        call.Script.Call("waitAnswer");
        t.Same("a function of the game with the name answer", call.Ids.Count, 1);
        // build.mjs may also refuse the name: then there is no module.
        if (new FileInfo(Path.Combine(modules, "exports.wasm")).Length > 0)
        {
            Script own = new JzScript(Read(modules, "exports"), call.Functions);
            own.Call("run");
            t.Same(
                "a script that exports a function with the name answer",
                Tests.End(() => own.Advance(10)) + own.Call("seen") + own.Call("answer", 4),
                "t8"
            );
        }
        else
            t.Check("a script that exports a function with the name answer", true);
        var now = new Game();
        now.Functions["later"] = a =>
        {
            now.Script.Answer(a[1], 7);
            return null;
        };
        now.Functions["askThen"] = a =>
        {
            now.Script.Answer(a[0], 8);
            return null;
        };
        now.Script.Call("wait");
        t.Same("an answer before the question returns", now.Script.Call("seen"), "a7b7");
        now.Script.Call("waitThen");
        t.Same("a callback before the question returns", now.Script.Call("seen"), "a7b7c8");
        // A dialog of the event before is still open when the game starts it anew.
        var old = new Game();
        old.Script.Call("wait");
        var fresh = new Game();
        fresh.Script.Call("wait");
        fresh.Script.Answer(old.Ids[0], 5);
        t.Same("an answer for the script before this one", fresh.Script.Call("seen"), "");
        var broken = new Game(new Limits { Fuel = 3000000, Bytes = 32 << 20 });
        broken.Script.Call("wait");
        Tests.End(() => broken.Script.Call("noisy", 1e9));
        string end = Tests.End(() => broken.Script.Answer(broken.Ids[0], 1));
        t.Check("an answer for a script that broke", end.Contains("take a new one"), end);
    }

    static void Time(Tests t, string modules)
    {
        var g = new Game();
        int unhandled = 0;
        g.Script.Unhandled = e => unhandled++;
        g.Script.Call("beat");
        string end = Tests.End(() => g.Script.Advance(1000));
        t.Same("an error in a timer goes to Unhandled", end + unhandled, "1");
        t.Same(
            "an error in a timer takes no time from the others",
            g.Script.Time + " " + g.Script.Call("seen"),
            "1000 10"
        );

        // One frame of the game, with a script that is as slow in each timer as a call may be.
        var limits = new Limits { Fuel = 1000000, Bytes = 32 << 20 };
        g = new Game(limits);
        g.Script.Call("tick", 20000);
        g.Script.Advance(1);
        var clock = Stopwatch.StartNew();
        g.Script.Advance(1);
        double one = clock.Elapsed.TotalMilliseconds;
        clock.Restart();
        g.Script.Advance(1000);
        double all = clock.Elapsed.TotalMilliseconds;
        t.Check(
            "one Advance has a limit of time",
            all < one * 100,
            "1000 timers one after the other: " + all.ToString("F0") + " ms, and one takes " + one.ToString("F1")
        );

        var game = new Dictionary<string, Func<object[], object>>();
        double[] times = new double[2];
        for (int i = 0; i < 2; i++)
        {
            var s = new JzScript(Read(modules, "cancels"), game, new Limits { Fuel = 1000000, Bytes = 1 << 20 });
            if (i == 1)
                s.Call("fill", 0);
            clock.Restart();
            Tests.End(() => s.Call("loop"));
            times[i] = clock.Elapsed.TotalMilliseconds;
        }
        t.Check(
            "a timer that is cancelled costs what it takes",
            times[1] < times[0] * 10 + 20,
            "a million steps take "
                + times[1].ToString("F0")
                + " ms with 9,999 timers, "
                + times[0].ToString("F0")
                + " without"
        );

        int lines = 0;
        g = new Game();
        g.Script.Log = (a, b) => lines++;
        Tests.End(() => g.Script.Call("noisy", 1e9));
        t.Note(lines + " lines of console.log in one call with the usual limits");
    }

    static void Inside(Tests t, string modules)
    {
        foreach (int n in new[] { 5, 100, 240 })
        {
            var g = new Game();
            t.Same("script and game call each other " + n + " times", Gives(() => g.Script.Call("down", n)), n + "");
        }
        var deep = new Game();
        string end = Gives(() => deep.Script.Call("down", 100000));
        t.Same("too deep", end, "WasmTrap Limit");
        var other = new Game();
        var wide = new string('ß', 30000);
        other.Functions["again"] = a =>
        {
            other.Script.Call("echoText", wide);
            return 0;
        };
        other.Functions["text"] = a => a[0];
        string want = string.Concat(Enumerable.Range(0, 20).Select(i => "part " + i + "0")),
            bad = "";
        for (int i = 0; i < 60; i++)
            if ((string)other.Script.Call("keeps") != want)
                bad = "round " + i;
        t.Same("calls inside calls keep what the script has", bad, "");

        // A function of the game that throws: each class, also that of another module that broke.
        Module trap = Read(modules, "objects");
        var x = new Game();
        foreach (
            Exception e in new Exception[]
            {
                new Exception(""),
                new NullReferenceException(),
                new OutOfMemoryException(),
                new ScriptException("A", "b"),
                new AggregateException(),
            }
        )
        {
            x.Functions["number"] = a => throw e;
            t.Same("the game throws " + e.GetType().Name, Gives(() => x.Script.Call("calls", 1)), "-1");
        }
        var victim = new Instance(trap, null, new Store(new Limits { Fuel = 100000, Bytes = 1 << 20 }));
        x.Functions["number"] = a => victim.Call("forever");
        t.Same(
            "the game calls another module, which reaches its limit",
            Gives(() => x.Script.Call("calls", 1)) + " " + Gives(() => x.Script.Call("seen")),
            "-1 \"\""
        );
        var y = new Game();
        string wrong = "";
        foreach (object o in new object[] { 5u, (short)5, 5m, DayOfWeek.Friday, new int[1] })
        {
            y.Functions["number"] = a => o;
            string end2 = Gives(() => y.Script.Call("calls", 1));
            if (end2 != "-1" && end2 != "5")
                wrong += o.GetType().Name + ": " + end2 + "; ";
        }
        t.Same("the game gives what is no value of a script", wrong, "");
    }

    static void Scriptc(Tests t, string modules)
    {
        var none = new Dictionary<string, Func<object[], object>> { ["take"] = a => null };
        Module m = Read(modules, "scriptc");
        Func<Script> make = () => new ScriptcScript(m, none);
        foreach (
            object o in new object[]
            {
                null,
                true,
                "",
                "a\0b",
                "größer 👍",
                5.5,
                -0.0,
                double.NaN,
                double.PositiveInfinity,
                1e300,
            }
        )
            t.Same("scriptc " + Show(o), Gives(() => make().Call("echo", o)), Show(o));
        // Not as a literal: IL2CPP keeps those as UTF-8, where half a character has no place.
        string half = new string(new[] { 'a', '\uD83D' });
        t.Same("scriptc: half a character", Gives(() => make().Call("echo", half)), "\"a\\ud83d\"");
        foreach (string name in new[] { "letters", "high", "none" })
        {
            string end = Gives(() => make().Call(name));
            t.Check(
                "scriptc says " + name,
                end.StartsWith("WasmTrap") || end.Contains("\u221E") || end == "Infinity",
                end
            );
        }
        string made = Tests.End(() => new ScriptcScript(Read(modules, "scriptc-import-without-count"), none));
        t.Check("scriptc-import-without-count", made.StartsWith("WasmTrap"), made);
    }

    // WASI of the core for a program without a memory, which the module or C# asks.
    static void Wasi(Tests t, string modules)
    {
        Module m = Read(modules, "wasi-without-memory");
        foreach (string name in new[] { "run", "again" })
        {
            var arguments = name == "run" ? new long[0] : new long[] { 1, 0, 1, 0 };
            t.Same(
                "WASI without a memory: " + name,
                Tests.End(() => new Instance(m, new PocketWasm.Wasi().AddTo(new Imports(), m)).Call(name, arguments)),
                "WasmTrap Trap"
            );
        }
    }
}
