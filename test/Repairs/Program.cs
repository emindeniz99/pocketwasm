// repairs MODULES: docs/repairs.md with each way to go wrong. repairs MODULES time: what a call costs.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using LiveGame;
using WasmCore;

static class RulesMarks
{
    public static readonly Repair Tax = new Repair("Rules.Tax"),
        Half = new Repair("Rules.Half"),
        Name = new Repair("Rules.Name"),
        Rate = new Repair("Rules.Rate");
}

[Guest("rules")]
public sealed partial class Rules
{
    public int Paid;

    public int Tax(int price)
    {
        if (RulesMarks.Tax.Takes(out int tax, price))
            return tax;
        Paid++;
        if (price == 666)
            throw new ArgumentException("the game says no");
        return price / 10;
    }

    public int Half(int price)
    {
        return RulesMarks.Half.Takes(out int half, price) ? half : price / 2;
    }

    public string Name(string text, float size, bool big)
    {
        return RulesMarks.Name.Takes(out string name, text, size, big) ? name : text;
    }

    public float Rate()
    {
        return RulesMarks.Rate.Takes(out float rate) ? rate : 1;
    }

    [GuestHidden, MethodImpl(MethodImplOptions.NoInlining)]
    public int Plain(int a, int b)
    {
        return a * b + 3;
    }
}

[GuestExports("fixes")]
public sealed partial class Fixes
{
    public partial int Tax(int price);

    public partial int Half(int price);
}

static class Program
{
    static int good,
        bad;
    static string folder,
        failed = "";
    static Shop shop = new Shop();
    static Rules rules = new Rules();
    static Item sword = new Item { Worth = 30 };
    static Repairs repairs;
    static ScriptHost scripts;

    static void Is(string what, object got, object want)
    {
        if (Equals(got, want))
        {
            good++;
            return;
        }
        bad++;
        Console.WriteLine("WRONG " + what + ": " + got + ", and not " + want);
    }

    // Runs a script as the page does, in an engine of its own.
    static void Js(string script, string by = "js")
    {
        failed = "";
        scripts = Scripts.Repair(repairs, shop, File.ReadAllBytes(Path.Combine(folder, "quickjs.wasm")), by, script);
    }

    static bool Said(string text)
    {
        bool did = failed.Contains(text);
        if (!did)
            Console.WriteLine("said: " + failed);
        return did;
    }

    static void Wrong(string what, string function, string says)
    {
        Js(
            "function f(x) { "
                + function
                + " } repairs.add('Rules.Tax', 'f'); function g(x) { return 9 } repairs.add('Rules.Half', 'g')"
        );
        Is(what + ": before", rules.Half(4), 9);
        Is(what + ": the game answers", rules.Tax(50), 5);
        Is(what + ": is told", Said("js Rules.Tax ") && Said(says), true);
        failed = "";
        Is(what + ": all of it is out", rules.Half(4), 2);
        Is(what + ": told once", rules.Tax(50) + failed, "5");
    }

    static double Best(int calls, Action act)
    {
        double best = double.MaxValue;
        for (int i = 0; i < 7; i++)
        {
            var watch = Stopwatch.StartNew();
            act();
            best = Math.Min(best, watch.Elapsed.TotalMilliseconds * 1e6 / calls);
        }
        return best;
    }

    static int Main(string[] a)
    {
        folder = a[0];
        repairs = new Repairs(
            Marks.Price,
            Marks.Open,
            RulesMarks.Tax,
            RulesMarks.Half,
            RulesMarks.Name,
            RulesMarks.Rate
        );
        repairs.Failed = (by, name, e) => failed += by + " " + name + " " + e.GetType().Name + " " + e.Message + "\n";
        if (a.Length > 1)
            return Time();

        Is("nobody repairs", shop.Price(sword, 5), -20);
        Js(File.ReadAllText(Path.Combine(folder, "page.js")));
        Is("the page: repaired, with the code of the app", shop.Price(sword, 5), 1);
        Is("the page: what was right stays", shop.Price(sword, 1), 20);
        repairs.TakeOut("js");
        Is("taken back", shop.Price(sword, 5), -20);
        Js("function open() {} repairs.add('Shop.Open', 'open')");
        shop.Open();
        Is("one that gives nothing", shop.Opened + failed, "0");
        repairs.TakeOut("js");
        shop.Open();
        Is("and runs again", shop.Opened, 1);
        Js("function open() { shop.open(); throw new Error('late') } repairs.add('Shop.Open', 'open')");
        shop.Open();
        Is("one that fails behind the code of the app: that does not run twice", shop.Opened, 2);
        shop.Open();
        Is("and the next call is the app's", shop.Opened, 3);

        Js(
            "function n(t, s, b) { return t + s + b } repairs.add('Rules.Name', 'n'); function r() { return 0.1 } repairs.add('Rules.Rate', 'r')"
        );
        Is("text, float and bool", rules.Name("ä", 1.5f, true), "ä1.5true");
        Is("a float", rules.Rate(), 0.1f);
        repairs.TakeOut("js");

        Wrong("an error", "return x.y.z", "ScriptError");
        Wrong("no end", "for (;;);", "stopped");
        Wrong("no answer", "", "gave nothing");
        Wrong("a text", "return '5'", "gave 5 for a Int32");
        Wrong("half a number", "return 1.5", "gave 1.5");
        Wrong("too large", "return 1e12", "gave 1000000000000 for a Int32");
        Wrong("all memory", "const a = []; for (;;) a.push(new Uint8Array(1e6))", "ScriptError");

        Js("function f(x) { repairs.add('Rules.Half', 'f') } repairs.add('Rules.Tax', 'f')");
        Is("add later is an error", rules.Tax(50) + rules.Half(4), 7);
        Is("and says so", Said("start of a script"), true);
        Js("repairs.add('Rules.Half', 'f'); repairs.add('Rules.Nothing', 'f')");
        Is("no such mark: nothing counts", rules.Half(4), 2);
        Is("no such mark: is told", Said("this app has no mark Rules.Nothing"), true);

        Js("function f(x) { return 1 } repairs.add('Rules.Tax', 'f')");
        Js("function f(x) { return 2 } repairs.add('Rules.Half', 'f'); repairs.add('Rules.Tax', 'f')", "second");
        Is("two for one: the first stays", rules.Tax(50), 1);
        Is("two for one: nothing of the second", rules.Half(4), 2);
        Is("two for one: is told", Said("js repairs Rules.Tax already"), true);
        int other = 0;
        var thread = new System.Threading.Thread(() => other = rules.Tax(50));
        thread.Start();
        thread.Join();
        Is("another thread has the code of the game", other, 5);
        repairs.TakeOut("js");

        // The code of the game throws inside of the repair: the game sees it as without one.
        var both = new ScriptHost().Give(rules).Give(repairs);
        var engine = new Instance(
            new Module(File.ReadAllBytes(Path.Combine(folder, "lua.wasm"))),
            both.AddTo(new Imports())
        );
        engine.Call("_initialize");
        both.First(engine);
        repairs.Run("lua", both, "function f(x) return rules.tax(x) + 100 end repairs.add('Rules.Tax', 'f')");
        Is("Lua, with the code of the app", rules.Tax(50), 105);
        string threw = "";
        try
        {
            rules.Tax(666);
        }
        catch (ArgumentException e)
        {
            threw = e.Message;
        }
        Is("an exception of the game stays one", threw, "the game says no");

        // A compiled plugin, taken back in the middle of its own call.
        failed = "";
        var host = new GuestHost();
        var fixes = new Fixes(
            new Instance(
                new Module(File.ReadAllBytes(Path.Combine(folder, "fixes.wasm"))),
                rules.AddTo(new Imports(), host)
            )
        );
        repairs.Add("plugin", "Rules.Tax", x => fixes.Tax((int)x[0]));
        repairs.Add("plugin", "Rules.Half", x => fixes.Half((int)x[0]));
        Is("a plugin", rules.Tax(50) + rules.Half(4), 13);
        Is("a trap: the game answers", rules.Tax(13), 1);
        Is("a trap: all of it is out", rules.Half(4), 2);
        Is("a trap: is told", Said("plugin Rules.Tax WasmTrap"), true);
        repairs.Add("plugin", "Rules.Tax", x =>
        {
            repairs.TakeOut("plugin");
            return 77L;
        });
        Is("taken back in its call: this one ends", rules.Tax(50), 77);
        Is("and the next is the game", rules.Tax(50), 5);
        Console.WriteLine("repairs: " + good + " right, " + bad + " wrong");
        return bad == 0 ? 0 : 1;
    }

    static int Time()
    {
        int sum = 0;
        const int n = 20000000;
        double plain = Best(n, () =>
        {
            for (int i = 0; i < n; i++)
                sum += rules.Plain(i, 3);
        });
        double marked = Best(n, () =>
        {
            for (int i = 0; i < n; i++)
                sum += rules.Half(i);
        });
        Console.WriteLine("ns a call: plain " + plain.ToString("0.0") + ", with a mark " + marked.ToString("0.0"));
        if (Many.Count > 0)
        {
            Many.All(1, 2);
            long before = GC.GetTotalMemory(true);
            double many = Best(20000 * Many.Count, () =>
            {
                for (int i = 0; i < 20000; i++)
                    sum += Many.All(i, 2);
            });
            Console.WriteLine(
                Many.Count + " in turn: " + many.ToString("0.0") + ", garbage " + (GC.GetTotalMemory(false) - before)
            );
        }
        // It counts its calls, so that none is missing in the time.
        Js(
            "let n = 0; function f(x) { return ++n } repairs.add('Rules.Half', 'f'); function price(item, level) { return Math.max(1, shop.price(item, level)) } repairs.add('Shop.Price', 'price')"
        );
        double script = Best(20000, () =>
        {
            for (int i = 0; i < 20000; i++)
                sum += rules.Half(i);
        });
        Is("each call came to the script", rules.Half(0), 140001);
        double old = Best(20000, () =>
        {
            for (int i = 0; i < 20000; i++)
                sum += shop.Price(sword, 5);
        });
        Is("the script of the page", shop.Price(sword, 5) + failed, "1");
        Console.WriteLine(
            "JavaScript, us: "
                + (script / 1000).ToString("0.0")
                + ", with an object and the code of the game "
                + (old / 1000).ToString("0.0")
        );
        return sum == 1 ? 1 : 0;
    }
}
