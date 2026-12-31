// What was made apart, in one game. files FOLDER: writes shop.wit. phone STEP MODULES KNOWN: app 1, then app 2, then app 1 again, on the phone in the current folder. objects MODULES KNOWN, constants MODULES KNOWN.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using EventSample;
using PocketWasm;
using PocketWasm.Scripts;
using UnityEngine;
using Item = EventSample.Item;
using Module = PocketWasm.Module;

static class Program
{
    static Tests t;
    static string modules;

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

    static byte[] Bytes(string name) => File.ReadAllBytes(Path.Combine(modules, name + ".wasm"));

    static Instance Plugin(Module module, Shop shop, GuestHost host, Store store = null, byte[] state = null)
    {
        Imports imports = new Wasi().AddTo(shop.AddTo(new Imports(), host), module);
        store = store ?? new Store(new Limits { Fuel = 50000000, Bytes = 32 << 20 });
        if (state != null)
            return Instance.FromState(state, module, imports, store);
        var p = new Instance(module, imports, store);
        p.Call("_initialize");
        return p;
    }

    // ---- 1: a plugin whose struct changed, beside events that save

    // The shop of this game is a plugin: the game asks it while an event gives something.
    public class Asks : DispatchProxy
    {
        public DemoGame Game;
        public Action Before;

        protected override object Invoke(MethodInfo method, object[] a)
        {
            if (method.Name == "Give")
                Before();
            try
            {
                return method.Invoke(Game, a);
            }
            catch (TargetInvocationException e)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
        }
    }

    static DemoGame Phone()
    {
        const BindingFlags hidden = BindingFlags.Static | BindingFlags.NonPublic;
        typeof(UnityGame).GetMethod("Forget", hidden).Invoke(null, null);
        Application.persistentDataPath = Path.GetFullPath(".");
        var game = new DemoGame();
        typeof(DemoGame).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, null);
        return game;
    }

    static string Reward(IEventGame game, string id)
    {
        var host = new EventHost("weekend", game, new EventRules());
        var script = new JzScript(
            new Module(Bytes("money")),
            host.Functions,
            new Limits { Fuel = 20000000, Bytes = 16 << 20 }
        );
        script.Clock = () => 20000d * 86400000;
        host.Begin(script);
        return (string)script.Call("tries", "count", id, "5");
    }

    static int Gems(DemoGame game)
    {
        var owned = (Owned)
            typeof(DemoGame).GetField("owned", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game);
        return owned.bag.Where(one => one.EndsWith("gem")).Sum(one => int.Parse(one.Split(' ')[0]));
    }

    static string Sells(Module module, out Instance plugin)
    {
        var shop = new Shop();
        Instance p = null;
        string end = End(() =>
        {
            p = Plugin(module, shop, new GuestHost());
            p.Call("sell");
        });
        plugin = p;
        return end != "" ? end : shop.Sold;
    }

    static void OnePhone(string step)
    {
        DemoGame game = Phone();
        var loader = new Loader(".", null);
        string say = step + ": ";
        if (step == "app 1")
        {
            loader.Keep("shop", 1, Bytes("shop1"));
            t.Same(say + "the plugin", Sells(loader.Find("shop"), out _), "2 for 30;");
            t.Same(say + "a reward", Reward(game, "a") + " " + Gems(game), "true 5");
        }
        else if (step == "app 2")
        {
            // The player updates the app. The plugin of before is on the phone, and so are the notes of the event.
            string end = Sells(loader.Find("shop"), out _);
            t.Check(
                say + "the plugin of before does not start, and names the struct",
                end.Contains("the struct offer"),
                end
            );
            t.Same(say + "the reward of before is not given again", Reward(game, "a") + " " + Gems(game), "false 5");
            // The game asks the plugin in the middle of a gift.
            var asks = DispatchProxy.Create<IEventGame, Asks>();
            ((Asks)(object)asks).Game = game;
            ((Asks)(object)asks).Before = () => Plugin(loader.Find("shop"), new Shop(), new GuestHost());
            end = "";
            try
            {
                end = Reward(asks, "b");
            }
            catch (Exception e)
            {
                end = e.GetType().Name;
            }
            t.Note("a plugin that is refused in the middle of a gift: " + end + ", the player has " + Gems(game));
            // The new plugin comes. The next start of the game closes what was open.
            loader.Keep("shop", 2, Bytes("shop2"));
            t.Same(say + "the new plugin", Sells(loader.Find("shop"), out _), "2 for 30;");
            game = Phone();
            Reward(game, "c");
            string again = Reward(game, "b");
            t.Same(say + "the gift that broke off came once", again + " " + Gems(game), "false 15");
        }
        else
        {
            t.Check(
                say + "the newest plugin is for app 2",
                Sells(loader.Find("shop"), out _).Contains("the struct offer")
            );
            t.Same(say + "the one before is still there", Sells(loader.Find("shop", 0, 1), out _), "2 for 30;");
            t.Same(
                say + "and all rewards",
                Reward(game, "a") + Reward(game, "b") + Reward(game, "c") + " " + Gems(game),
                "falsefalsefalse 15"
            );
        }
    }

    // ---- 2: the same number for the same object

    static void Objects()
    {
        var module = new Module(Bytes("shop1"));
        var shop = new Shop();
        var host = new GuestHost { MaxObjects = 50 };
        Instance p = Plugin(module, shop, host);
        string end = End(() =>
        {
            for (int i = 0; i < 100000; i++)
                p.Call("frame_leaks");
        });
        t.Same("the boss in 100,000 frames, never let go", end + host.Objects, "1");

        // A saved state, taken while the plugin holds the boss, for the same instance and for the next start.
        host = new GuestHost();
        p = Plugin(module, shop = new Shop(), host);
        int number = (int)p.Call("hold");
        byte[] state = p.Save();
        t.Same("the held boss", p.Call("held"), 7L);
        p.Restore(state);
        t.Same("the same instance goes back to the state: the boss is there", End(() => p.Call("held")), "");
        p.Call("let_go");
        t.Same("let go of once", host.Objects, 0);
        p.Restore(state);
        end = End(() => p.Call("held"));
        t.Check("back to a state whose boss was let go of since", end.Contains("holds no"), end);
        shop.Chief = new Hero { Hp = 99 };
        p.Call("frame_leaks");
        end = End(() => p.Call("held"));
        t.Check("and another hero does not take the number", end.Contains("holds no"), end);
        var next = new Shop();
        next.Chief.Hp = 99;
        host = new GuestHost();
        Instance q = Plugin(module, next, host, null, state);
        t.Same("the next start: a new boss, who stays", q.Call("frame_leaks"), 99L);
        end = End(() => q.Call("held"));
        t.Check("the number of the old one means nobody", end.Contains("holds no"), end);
        t.Check("a new boss gets another number", q.Call("hold") > number);
        t.Same("one object, got twice and let go of once", End(() => q.Call("let_go")) + host.Objects, "1");

        // A pile of calls that wait, each with the boss in its hand.
        foreach (bool letsGo in new[] { true, false })
        {
            shop = new Shop();
            host = new GuestHost();
            p = Plugin(module, shop, host);
            var pile = new List<Execution>();
            string wrong = "";
            for (int i = 0; i < 20; i++)
            {
                Execution x = p.Begin("waits", letsGo ? 1 : 0);
                x.Run(100000);
                pile.Add(x);
                // Others take the boss and let go meanwhile.
                if (p.Call("frame") != 7)
                    wrong += "a frame; ";
            }
            t.Same("20 calls wait with one boss" + letsGo, host.Objects + wrong, "1");
            t.Check("no state while calls wait", End(() => p.Save()) != "");
            foreach (int i in new[] { 5, 19, 0, 12 }.Concat(Enumerable.Range(0, 20)).Distinct())
                shop.Asked[i].SetResult(i);
            for (int turn = 0; turn < 50; turn++)
            {
                host.Update();
                foreach (Execution x in pile)
                    if (!x.IsDone)
                        End(() => x.Run(100000));
                if (p.Store.IsIdle)
                    p.Call("frame");
            }
            string got = string.Join(" ", pile.Select(x => x.IsDone ? x.Result + "" : "waits"));
            t.Same(
                "each has its answer and the boss" + letsGo,
                got,
                string.Join(" ", Enumerable.Range(0, 20).Select(i => i * 100 + 7))
            );
            t.Same("what is held then" + letsGo, host.Objects, letsGo ? 0 : 1);
        }

        // Half of the pile is stopped by the game: what they held stays counted, and the others go on.
        shop = new Shop();
        host = new GuestHost();
        p = Plugin(module, shop, host);
        Execution a = p.Begin("waits", 1),
            b = p.Begin("waits", 1);
        a.Run(100000);
        b.Run(100000);
        b.Stop();
        foreach (var one in shop.Asked)
            one.SetResult(3);
        for (int turn = 0; turn < 10 && !a.IsDone; turn++)
        {
            host.Update();
            a.Run(100000);
        }
        t.Same("one of two is stopped, the other has the boss", a.IsDone ? a.Result + "" : "waits", "307");
        t.Note("after a stopped call the plugin holds " + host.Objects);

        // Destroyed, and in the pool of the game: it comes back as the same object.
        shop = new Shop();
        host = new GuestHost();
        p = Plugin(module, shop, host);
        number = (int)p.Call("hold");
        shop.Chief.IsGone = true;
        end = End(() => p.Call("held"));
        t.Check("a destroyed boss says so", end.Contains("destroyed"), end);
        end = End(() => p.Call("frame"));
        t.Check("and is given to nobody", end.Contains("is null"), end);
        shop.Chief.IsGone = false;
        t.Same("it comes back", End(() => p.Call("held")) + p.Call("held"), "7");
        t.Same("and the plugin gets the same number", End(() => p.Call("frame")) + host.Objects, "1");
        // Another hero in its place, while the plugin still has the destroyed one. Both have the same hash in this game.
        Hero gone = shop.Chief;
        gone.IsGone = true;
        shop.Chief = new Hero { Hp = 5 };
        t.Same("another boss beside a destroyed one", p.Call("frame") + " " + host.Objects, "5 1");
        t.Same("a destroyed one can be let go of", End(() => p.Call("let_go")) + host.Objects, "0");
        t.Check("another boss has another number", p.Call("hold") != number && p.Call("held") == 5);

        // Scripts: held, destroyed, back to the start, there again.
        foreach (bool lua in new[] { false, true })
        {
            string of = lua ? ", lua" : ", js";
            shop = new Shop();
            Hero old = shop.Chief;
            var s = new ScriptHost().Add(shop);
            var engine = new Module(Bytes(lua ? "lua" : "quickjs"));
            var i = new Instance(
                engine,
                new Wasi().AddTo(s.AddTo(new Imports()), engine),
                new Store(new Limits { Fuel = 30000000, Bytes = 64 << 20 })
            );
            if (engine.ExportNames.Contains("_initialize"))
                i.Call("_initialize");
            s.Start(i);
            s.Run(
                lua
                    ? "kept = shop.boss() function hp() return kept.hp end"
                    : "var kept = shop.boss(); function hp() { return kept.hp }"
            );
            s.Checkpoint();
            old.IsGone = true;
            end = End(() => s.Call("hp"));
            t.Check("a script with a destroyed boss" + of, end.Contains("destroyed"), end);
            // Out of fuel: the engine goes back to what it remembers.
            End(() => s.Run(lua ? "while true do end" : "for (;;);"));
            shop.Chief = new Hero { Hp = 9 };
            t.Same(
                "a new boss after the way back" + of,
                End(() => s.Run(lua ? "other = shop.boss()" : "var other = shop.boss()"))
                    + s.Run(lua ? "return other.hp" : "other.hp"),
                "9"
            );
            end = End(() => s.Call("hp"));
            t.Check("the old one still says so" + of, end.Contains("destroyed"), end);
            old.IsGone = false;
            t.Same("and comes back" + of, End(() => s.Call("hp")) + s.Call("hp"), "7");
            t.Same("two objects then" + of, s.Objects, 3);
        }
    }

    // ---- 3: a global that never changes is a constant of the code

    static void Constants()
    {
        var module = new Module(Bytes("constants"));
        Func<Global, Global, Global, Global, Imports> with = (i, l, f, d) =>
            new Imports().Add("g", "i", i).Add("g", "l", l).Add("g", "f", f).Add("g", "d", d);
        Func<Store, int, Imports> game = (store, n) =>
            with(
                new Global(store, 'i', n),
                new Global(store, 'l', (long)n << 33),
                new Global(store, 'f', Bits.Of(n + 0.5f)),
                new Global(store, 'd', Bits.Of(n + 0.25))
            );
        // What the module says of itself without code that has constants: the globals as C# reads them.
        Func<Instance, string> reads = x =>
            string.Join(" ", new[] { "gi", "gl", "gf", "gd", "own", "sum" }.Select(n => ((Global)x.Export(n)).Value));
        Func<Instance, string> says = x =>
            string.Join(" ", new[] { "i", "l", "f", "d", "own", "sum" }.Select(n => x.Call("get_" + n)));
        var one = new Store();
        Instance a = new Instance(module, game(one, 5), one);
        string five = says(a);
        t.Same("the code has what C# reads", five, reads(a));
        byte[] state = a.Save();
        // Another instance in the same store, with other values, before and after the first one ran.
        Instance b = new Instance(module, game(one, 6), one);
        t.Check("a second instance has its own", says(b) != five && says(b) == reads(b), says(b));
        t.Same("and the first one keeps its", says(a), five);
        // The next version of the game gives other values: a state of before is refused, and nothing changes. What it computed from the old values would be wrong now.
        var two = new Store();
        Imports seven = game(two, 7);
        Instance c = new Instance(module, seven, two);
        string before = says(c),
            loop = c.Call("loop", 10) + "";
        t.Check(
            "a state with other constants is refused",
            End(() => c.Restore(state)).Contains("never changes"),
            End(() => c.Restore(state))
        );
        t.Same("the code has what C# reads after that", says(c), reads(c));
        t.Check("which is the game's", says(c) == before && before != five, says(c));
        t.Same("a loop that ran before", c.Call("loop", 10) + "", loop);
        // Two modules of one store share the globals of the game: a state of one changes them for neither.
        var three = new Store();
        Imports shared = game(three, 8);
        Instance d = new Instance(module, shared, three),
            e = new Instance(module, shared, three);
        says(d);
        says(e);
        string eight = says(e);
        End(() => d.Restore(state));
        t.Same("another instance with the same globals", says(e) + says(d), eight + eight);
        // With the values of before it comes back.
        t.Same("Continue in a new store", says(Instance.FromState(state, module, game(three, 5), three)), five);
        // A state that ends in the middle: whatever stands in the globals then, the code has the same.
        var four = new Store();
        Instance g = new Instance(module, game(four, 10), four);
        says(g);
        for (int cut = 12; cut < state.Length; cut += 4)
        {
            End(() => g.Restore(state.Take(cut).ToArray()));
            if (says(g) == reads(g))
                continue;
            t.Check("a state cut at " + cut, false, says(g) + " and C# reads " + reads(g));
            break;
        }
        // In the middle of a call nothing can be restored.
        Execution x1 = c.Begin("loop", 1000000);
        x1.Run(1000);
        t.Check(
            "a state in the middle of a call",
            End(() => c.Restore(state)).Contains("Invalid"),
            End(() => c.Restore(state))
        );
        t.Same("and the call ends as before", x1.Run(1000000000) + "" + x1.Result, "True" + c.Call("loop", 1000000));
    }

    static int Main(string[] a)
    {
        if (a[0] == "files")
        {
            PocketWasm.Generated.GuestFiles.Write(a[1]);
            return 0;
        }
        modules = a[a.Length - 2];
        t = new Tests(a[a.Length - 1], "joined");
        if (a[0] == "phone")
            OnePhone(a[1]);
        else if (a[0] == "objects")
            Objects();
        else
            Constants();
        return t.Done();
    }
}
