// repairs MODULES: marked methods, repaired by scripts and by a plugin. "files FOLDER": what the generator writes for who writes a plugin.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using LiveGame;
using WasmCore;

static partial class Program
{
    static int good,
        bad;
    static string modules;
    static readonly List<string> reports = new List<string>();
    static Repairs repairs;
    static Shop shop;
    static readonly Item sword = new Item(),
        bow = new Item { Name = "bow", Worth = 5 };

    static void Is(string what, object got, object wanted)
    {
        if (Equals(got + "", wanted + ""))
        {
            good++;
            return;
        }
        bad++;
        Console.WriteLine("WRONG " + what + "\n  got    " + got + "\n  wanted " + wanted);
    }

    static string Try(Func<object> act)
    {
        try
        {
            return act() + "";
        }
        catch (Exception e)
        {
            return Placeless(e.GetType().Name + ": " + e.Message);
        }
    }

    // Where in the few lines of Repairs.cs for scripts something is says nothing.
    static string Placeless(string text)
    {
        return Regex.Replace(text, @"repairs:\d+:\d+", "repairs");
    }

    // What the team heard since the last question.
    static string Heard()
    {
        string all = Placeless(string.Join(" | ", reports));
        reports.Clear();
        return all;
    }

    static void New()
    {
        repairs = new Repairs(new MarkedMethods());
        shop = new Shop();
        reports.Clear();
        repairs.Failed += (by, method, e) =>
            reports.Add(by + " " + method + ": " + (e is WasmTrap t ? t.Kind + ": " : "") + e.Message.Split('\n')[0]);
    }

    // Nothing of the test before is in the fields of the classes.
    static void Clean(params string[] by)
    {
        foreach (string one in by)
            repairs.TakeOut(one);
        Is(
            "nobody repairs anything",
            string.Join(
                    " ",
                    new[]
                    {
                        "Shop.Price",
                        "Shop.Pay",
                        "Shop.Best",
                        "Rules.Difficulty",
                        "rules.offers",
                        "Rules.Sum",
                        "Rules.Start",
                    }.Select(m => repairs.By(m))
                )
                .Trim(),
            ""
        );
    }

#if !WASM_NO_GUEST_SCRIPTS
    static ScriptHost Engine(string language, long fuel = 50000000)
    {
        var module = new Module(
            File.ReadAllBytes(
                Path.Combine(
                    modules,
                    (
                        language == "js" ? "quickjs"
                        : language == "lua" ? "lua"
                        : "python"
                    ) + ".wasm"
                )
            )
        );
        var scripts = new ScriptHost();
        repairs.Give(scripts);
        scripts.Give(shop);
        Imports imports = scripts.AddTo(new Imports());
        if (language != "lua")
            new Wasi().AddTo(imports, module);
        var engine = new Instance(module, imports, new Store(new Limits { Fuel = fuel }));
        if (language != "py")
            engine.Call("_initialize");
        scripts.First(engine);
        return scripts;
    }
#endif

    static string Show(IEnumerable<Offer> all)
    {
        return string.Join(", ", all.Select(o => o.Name + " " + o.Price + " " + o.Rarity));
    }

    static readonly Offer three = new Offer { Name = "c", Price = 3 };

    // What the game calls, whoever answers.
    static string Play()
    {
        var rules = new Rules();
        rules.Begin();
        shop.Said.Clear();
        shop.Gold = 100;
        string price = shop.Price(sword, 1) + " " + shop.Price(bow, 2);
        shop.Pay(10);
        return price
            + "; "
            + shop.Gold
            + "; "
            + shop.Best(new[] { sword, bow }, "price").Name
            + "; "
            + Rules.Difficulty(3, 1.5)
            + "; "
            + Show(rules.Offers(null, new List<string> { "a", "b" }, Rarity.VeryRare, true))
            + "; "
            + Rules.Sum(1L << 40, three, three, three, 2, new byte[5], "four")
            + "; "
            + rules.Starts
            + "; "
            + string.Join(", ", shop.Said);
    }

    const string AsBuilt = "20 -15; 90; sword; 4.5; a 1 VeryRare, b 1 VeryRare; 1099511627796; 1; old price, old price",
        Repaired =
            "150 105; 95; bow; 2.25; a 1 VeryRare, b 1 VeryRare, null VeryRare true 7 VeryRare; 1099511628796; 2; old price, old price, pays 10";

#if !WASM_NO_GUEST_SCRIPTS
    static void Languages()
    {
        foreach (string language in new[] { "js", "lua", "py" })
        {
            if (language == "py" && !File.Exists(Path.Combine(modules, "python.wasm")))
            {
                Console.WriteLine("LEFT OUT Python: test/Guests/python.sh says how to build it");
                continue;
            }
            New();
            Is("as built", Play(), AsBuilt);
            ScriptHost scripts = Engine(language, 500000000);
            Is(
                language + " runs",
                repairs.Run("shop-7", scripts, File.ReadAllText(Path.Combine(modules, "repair." + language)), language),
                true
            );
            Is(language + " says nothing", Heard(), "");
            // Scripts write an enum with a small letter.
            Is(language + " repairs", Play().Replace("null veryRare", "null VeryRare"), Repaired);
            Is(language + " again", Play().Replace("null veryRare", "null VeryRare"), Repaired);
            Is(language + " still says nothing", Heard(), "");
            Is("whose", repairs.By("Shop.Price"), "shop-7");
            repairs.TakeOut("shop-7");
            Is(language + " is taken back", Play(), AsBuilt);
            // The next version, in the same engine.
            Is(
                language + " again",
                repairs.Run(
                    "shop-8",
                    scripts,
                    language == "py" ? "repair('Shop.Price', lambda shop, item, level: 8)"
                        : language == "lua" ? "repair('Shop.Price', function() return 8 end)"
                        : "repair('Shop.Price', () => 8)",
                    language
                ),
                true
            );
            Is(language + " version 8", shop.Price(sword, 1), 8);
            Clean("shop-8");
        }
    }

    static bool Load(ScriptHost scripts, string code, string by = "s")
    {
        return repairs.Run(by, scripts, code, "js");
    }

    static void Mistakes()
    {
        New();
        ScriptHost js = Engine("js");
        void One(string what, string code, string wanted, string heard, int calls = 1)
        {
            shop.Said.Clear();
            Is(what + ", runs", Load(js, code), true);
            Is(what, Try(() => shop.Price(sword, 1)), wanted);
            Is(what + ", the team hears", Heard(), heard);
            Is(what + ", the old code ran", shop.Said.Count(x => x == "old price"), calls);
            Is(what + ", it is out", repairs.By("Shop.Price"), null);
            Is(what + ", and then", shop.Price(sword, 1), 20);
#if WASM_NO_SNAPSHOTS
            // Without saved states an engine that was stopped stays so.
            if (heard == Stopped)
            {
                Is(what + ", the engine is of no use", Load(js, "repair('Shop.Price', () => 1)"), false);
                Is(what + ", and says why", Heard(), "s : a script was stopped before, and Remember was never called");
                js = Engine("js");
            }
#endif
        }
        One(
            "an error",
            "repair('Shop.Price', () => { throw new Error('no') })",
            "20",
            "s Shop.Price: s:1:40: Error: no"
        );
        One(
            "a word that is not there",
            "repair('Shop.Price', (s, i) => i.wirth.x)",
            "20",
            "s Shop.Price: s:1:32: TypeError: cannot read property 'x' of undefined"
        );
        One(
            "a text for a number",
            "repair('Shop.Price', () => 'much')",
            "20",
            "s Shop.Price: repairs: TypeError: result: argument 1 should be a whole number from -2147483648 to 2147483647 and is a text"
        );
        One(
            "nothing",
            "repair('Shop.Price', () => {})",
            "20",
            "s Shop.Price: repairs: TypeError: result: argument 1 is missing, it should be a whole number from -2147483648 to 2147483647"
        );
        One(
            "a promise",
            "repair('Shop.Price', async () => 5)",
            "20",
            "s Shop.Price: repairs: TypeError: a promise cannot go to the game: write await before it"
        );
        One("no end", "repair('Shop.Price', () => { for (;;); })", "20", Stopped);
        One(
            "all memory",
            "repair('Shop.Price', () => { const a = []; for (;;) a.push(new Array(1000)); })",
            "20",
            Stopped
        );
        One(
            "calls without end",
            "repair('Shop.Price', () => { const f = () => f() + 1; return f() })",
            "20",
            "s Shop.Price: s:1:45: RangeError: Maximum call stack size exceeded"
        );
        One(
            "an error after the old code",
            "repair('Shop.Price', (s, i, l) => { old(i, 0); throw new Error('late') })",
            "30",
            "s Shop.Price: s:1:58: Error: late"
        );
        One(
            "too few for the old code",
            "repair('Shop.Price', (s, i, l) => old(i))",
            "20",
            "s Shop.Price: repairs: TypeError: old: argument 2 is missing, it should be a whole number from -2147483648 to 2147483647"
        );
        One(
            "something else for the old code",
            "repair('Shop.Price', (s, i, l) => old(s, 1))",
            "20",
            "s Shop.Price: repairs: TypeError: old: argument 1 should be a Item"
        );

        // The old code throws: that is the game's own, and the repair stays.
        Is("it throws", Try(() => shop.Price(sword, -1)), "ArgumentException: no level -1");
        Load(js, "repair('Shop.Price', (s, i, l) => old(i, l) + 1)");
        Is("it throws through a repair", Try(() => shop.Price(sword, -1)), "ArgumentException: no level -1");
        Is("and the team hears nothing", Heard(), "");
        Is("the repair stays", shop.Price(sword, 1), 21);
        Load(
            js,
            "repair('Shop.Price', (s, i, l) => { try { return old(i, l) } catch (e) { return e.message.length } })"
        );
        Is("a repair for that", shop.Price(sword, -1), "no level -1".Length);
        Load(js, "repair('Shop.Price', (s, i, l) => { try { old(i, l) } catch (e) { null.x } })");
        Is("a repair that fails at that", Try(() => shop.Price(sword, -1)), "ArgumentException: no level -1");
        Is("and is out", Heard(), "s Shop.Price: s:1:66: TypeError: cannot read property 'x' of null");

        // A call of the same method from inside.
        Load(js, "repair('Shop.Price', (s, i, l) => s.price(i, l) + 1000)");
        shop.Said.Clear();
        Is("it calls itself", shop.Price(sword, 1), 1020);
        Is("which is the old code, once", string.Join(", ", shop.Said), "old price");

        // One repair uses another method that is repaired too, and then its own old code.
        Load(
            js,
            "repair('Shop.Price', (s, i, l) => old(i, l) + s.best2(i) + old(i, 0)); repair('Shop.Best', (s, all, by) => { shop.say('best ' + s.price(all[0], 2)); return old(all, by) })"
        );
        Is("a member that no guest sees", Try(() => shop.Price(sword, 1)), "20");
        Is("is an error", Heard(), "s Shop.Price: s:1:55: TypeError: not a function");
        repairs.TakeOut("s");

        // Taken back while it runs.
        Load(js, "repair('Shop.Price', (s, i, l) => { s.say('out'); return old(i, l) + 5 })");
        var game = shop;
        shop.Hears = x =>
        {
            if (x == "out")
                repairs.TakeOut("s");
        };
        Is("the call that runs ends", shop.Price(sword, 1), 25);
        Is("and the next one is old", shop.Price(sword, 1), 20);
        shop.Hears = null;
        Is("and nobody complains", Heard(), "");

        // And while it runs another one comes, or it is loaded again.
        Load(js, "repair('Shop.Price', (s, i, l) => { s.say('again'); return 1 })");
        shop.Hears = x =>
        {
            if (x == "again")
                Load(js, "repair('Shop.Price', () => 2)", "t");
        };
        Is("another one in the middle", shop.Price(sword, 1), 1);
        Is("is refused", Heard(), "t : repairs: Error: Shop.Price is repaired already, by s");
        shop.Hears = null;
        Is("and the first one stays", shop.Price(sword, 1), 1);

        // Two repair the same.
        Is("a second one", Load(js, "repair('Shop.Pay', () => {}); repair('Shop.Price', () => 3)", "u"), false);
        Is("says so", Heard(), "u : " + "repairs: Error: Shop.Price is repaired already, by s");
        Is("nothing of it stays", repairs.By("Shop.Pay"), null);
        Is(
            "an app without it",
            Load(js, "if (!repairs.has('Shop.Cost')) shop.say('older'); repair('Shop.Cost', () => 3)", "u"),
            false
        );
        Is("it says so", Heard(), "u : repairs: Error: this app has no method Shop.Cost that can be repaired");
        Is("a mistake in the script", Load(js, "repair('Shop.Pay', () => {}); }", "u"), false);
        Is("the place", Heard().StartsWith("u : u:1:3"), true);
        Clean("s");

        // The old code later.
        Load(
            js,
            "let keep; repair('Shop.Price', (s, i, l) => { keep = () => old(i, l); return 4 }); repair('Shop.Pay', () => keep())"
        );
        Is("it keeps the old code", shop.Price(sword, 1), 4);
        shop.Pay(1);
        Is(
            "of another method",
            Heard(),
            "s Shop.Pay: repairs: TypeError: old: argument 1 should be a whole number from -2147483648 to 2147483647 and is an object of the game"
        );
        Is("which paid", shop.Gold, 99);
        Is(
            "after the call",
            Try(() => js.Run("keep()", "x")),
            "ScriptError: repairs: Error: the old code runs only while a repair answers a call"
        );
        Is(
            "a repair too late",
            Try(() => js.Run("repair('Shop.Pay', () => 1)", "x")),
            "ScriptError: repairs: Error: repair stands outside of functions that run later"
        );

        // While a script of the same engine runs.
        Is(
            "a script calls a repaired method",
            js.Run("const it = shop.best([shop.first()], ''); shop.price(it, 1)", "x"),
            4
        );
        Is("nothing is wrong with that", Heard(), "");
        // C# asks while it writes a value for a script: the old code runs, and the repair stays.
        js.Run("globalThis.count = a => a.length", "x");
        Is("a value in the middle", js.Call("count", new Asks(() => shop.Price(sword, 1))), 1);
        Is("had the old price", Asks.Got, 20);
        Is(
            "the team hears once",
            Heard(),
            "s Shop.Price: a script cannot run while a value for another one is written"
        );
        js.Call("count", new Asks(() => shop.Price(sword, 1)));
        Is("and not again", Heard(), "");
        Is("the repair stays", shop.Price(sword, 1), 4);

        // Another thread has the old code.
        int other = 0;
        var thread = new Thread(() => other = shop.Price(sword, 1));
        thread.Start();
        thread.Join();
        Is("another thread", other, 20);
        repairs.Failed += (a, b, c) => throw new Exception("a listener with a mistake");
        Load(js, "repair('Shop.Price', () => x)");
        Is("a listener with a mistake", Try(() => shop.Price(sword, 1)), "20");
        Clean("s");
        Is(
            "without a name",
            Try(() =>
            {
                new Repairs(new MarkedMethods()).TakeOut("nobody");
                return "nothing";
            }),
            "nothing"
        );
    }

    const string Stopped =
        "s Shop.Price: the script was stopped: out of fuel: more steps than Limits.Fuel. An endless loop?";

    // A list that asks the game when somebody reads it.
    sealed class Asks : ArrayList
    {
        readonly Func<object> ask;
        public static object Got;

        public Asks(Func<object> ask)
            : base(new object[] { 1 })
        {
            this.ask = ask;
        }

        public override object this[int at]
        {
            get { return Got = ask(); }
            set { }
        }
    }
#endif

    static int Main(string[] a)
    {
#if GUEST_FILES
        if (a[0] == "files")
        {
            WasmCore.Generated.GuestFiles.Write(a[1]);
            return 0;
        }
#endif
        modules = a[0];
#if !WASM_NO_GUEST_SCRIPTS
        Languages();
        Mistakes();
#endif
#if !WASM_NO_GUEST_PLUGINS
        Plugins();
#endif
        Console.WriteLine("repairs: " + good + " right, " + bad + " wrong");
        return bad == 0 ? 0 : 1;
    }
}
