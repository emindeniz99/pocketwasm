// samples/two-engines/QuickJs.cs, which games copy: QuickJS as a module, and scripts that nobody compiled. Here the module is honest and the script is the stranger.
using System;
using System.IO;
using System.Linq;
using WasmCore;
#if SAVED_START
using WasmCore.Samples;
#endif

static class QuickPart
{
    static Module module;

    static QuickJs Make(Action<QuickJs> give)
    {
#if SAVED_START
        var q = new QuickJs();
        give(q);
        var imports = q.AddTo(new Imports { MissingFunctionsTrap = true });
        new Wasi().AddTo(imports, module);
        var instance = new Instance(module, imports, new Store(new Limits { Fuel = 200000000, Bytes = 64 << 20 }));
        instance.Call("_initialize");
        q.First(instance);
#else
        var q = new QuickJs(module);
        give(q);
#endif
        return q;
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

    static string Run(QuickJs q, string code)
    {
        string r = null;
        string end = Tests.End(() => r = Show(q.Run(code)));
        return end == "" ? r : end;
    }

    public static void All(Tests t, string file)
    {
        module = new Module(File.ReadAllBytes(file));
        object seen = null;
        QuickJs q = null;
        q = Make(x =>
        {
            x.Give("log", a =>
            {
                seen = a[0];
                return a[0];
            });
            x.Give("text", a => (string)a[0]);
            x.Give("again", a => x.Run((string)a[0]));
            x.Give("fails", a => throw new InvalidOperationException((string)a[0]));
        });

        foreach (double d in new[] { 0, -0.0, 9007199254740993, 1e300, 5e-324, double.NaN, double.PositiveInfinity })
            t.Check(
                "quick number " + Show(d),
                q.Run(
                    "log("
                        + (
                            double.IsNaN(d) ? "NaN"
                            : double.IsInfinity(d) ? "Infinity"
                            : 1 / d < 0 ? "-0"
                            : d.ToString("R")
                        )
                        + ")"
                )
                    is double got
                    && BitConverter.DoubleToInt64Bits(got) == BitConverter.DoubleToInt64Bits(d)
                    || double.IsNaN(d) && double.IsNaN((double)seen),
                Show(seen)
            );
        foreach (string s in new[] { "''", "'a\\0b'", "'größer 👍'", "'\\u2028'", "'x'.repeat(1000000)" })
            t.Same("quick text " + s, Run(q, "log(" + s + ") === " + s), "True");
        t.Same("quick text with half a character", Run(q, "log('a\\ud83d')"), "\"a\\ud83d\"");
        t.Same(
            "quick text with half a character from C#",
            Run(Make(x => x.Give("half", a => new string(new[] { 'a', '\uD83D' }))), "half() === 'a\\ud83d'"),
            "True"
        );
        foreach (string code in new[] { "null", "undefined", "({})", "(() => 1)", "Symbol('x')", "10n", "[1]" })
            t.Same("quick value " + code, Run(q, "log(" + code + ")"), "null");
        foreach (string code in new[] { "log()", "text(5)", "fails('größer')", "fails('')" })
            t.Same(
                "quick error " + code,
                Run(q, "try { " + code + "; 'no' } catch (e) { e instanceof Error ? 'error' : typeof e }"),
                "\"error\""
            );
        t.Same("quick many arguments", Run(q, "log(...new Array(20000).fill(7))"), "7");

        // What stands behind an await runs before Run comes back, and an error there is one of the script.
        const string later = "async function later(x) { await null; await 0; log(x); return x + 1 } ";
        foreach (
            var one in new[]
            {
                new[] { later + "later(1); 5", "5", "1" },
                new[] { later + "later(2)", "3", "2" },
                new[] { "Promise.resolve(3).then(log); 0", "0", "3" },
                new[]
                {
                    "let order = ''; Promise.resolve().then(() => { order += 'b'; log(order) }); order += 'a'; 1",
                    "1",
                    "\"ab\"",
                },
                new[] { "new Promise(() => {})", "null", "null" },
                new[]
                {
                    "(async () => { await null; throw new Error('gone') })(); 7",
                    "ScriptError: Error: gone",
                    "null",
                },
                new[] { "(async () => { await null; throw new Error('gone') })()", "ScriptError: Error: gone", "null" },
                new[] { "(async () => { try { await Promise.reject(4) } catch (e) { log(e) } })(); 8", "8", "4" },
                new[] { "Promise.reject(1).catch(() => {}); 9", "9", "null" },
                new[] { "(function f() { Promise.resolve().then(f) })()", "ScriptError: too much time", "null" },
                new[] { "Promise.resolve().then(() => { for (;;); }); 1", "ScriptError: too much time", "null" },
                // A script inside of a function of the game does not run the jobs of the one that called it.
                new[] { "let n = 0; Promise.resolve().then(() => log(++n)); again('1'); n", "0", "1" },
            }
        )
        {
            seen = null;
            string code = one[0].Replace("let ", "var ");
            t.Same("quick " + code, Run(q, code), one[1]);
            t.Same("quick, what it said: " + code, Show(seen), one[2]);
            t.Same("quick after " + code, Run(q, "1 + 1"), "2");
        }

        // The functions of the sample's game: a script may give any number.
        foreach (string price in new[] { "-1000", "NaN" })
        {
            var g = new Game();
            string gold = Run(Make(x => g.GiveTo(x)), "try { pay(" + price + ") } catch (e) { } gold()");
            t.Same("quick pay(" + price + ") in the sample", gold, "100");
        }

        // Whatever a script does, the next one runs.
        foreach (
            string code in new[]
            {
                "for (;;);",
                "(function f() { f() })()",
                "let a = []; for (;;) a.push(a.slice())",
                "'x'.repeat(2 ** 30)",
                "new Uint8Array(2 ** 31)",
                "let l = []; l.push(l); JSON.stringify(l)",
                "throw null",
                "throw { toString() { throw 5 } }",
                "}{",
                "import('x')",
                "/(a+)+$/.test('a'.repeat(40) + 'b')",
                "let d = []; for (let i = 0; i < 1e5; i++) d = [d]; JSON.stringify(d)",
                "[].concat(...new Array(1e6))",
                "Object.prototype.toString = null; log = null; globalThis.text = 5;",
                "again('for (;;);')",
                "again('(function f() { f() })()')",
                "again(\"import('x')\")",
                "again(\"again('throw 1')\")",
                "again(\"new Uint8Array(2 ** 31)\")",
            }
        )
        {
            var one = Make(x =>
            {
                x.Give("log", a => a[0]);
                x.Give("again", a => x.Run((string)a[0]));
            });
            string end = Run(one, code),
                after = Run(one, "[1, 2, 3].map(x => x * 2).join() + again('1 + 1')");
            t.Same(
                "quick goes on after " + code,
                (end.StartsWith("ScriptError") || !end.Contains("Exception") && !end.Contains("Trap") ? "" : end)
                    + after,
                "\"2,4,62\""
            );
        }
        // A script inside a script that is stopped, again and again: nothing may be left on the stack of QuickJS.
        string bad = "";
        for (int i = 0; i < 40 && bad == ""; i++)
        {
            Run(q, "try { again('x'.repeat(3) + '.y') } catch (e) { }");
            string r = Run(q, "again('6 * 7')");
            if (r != "42")
                bad = i + ": " + r;
        }
        t.Same("quick errors inside, 40 times", bad, "");
    }
}
