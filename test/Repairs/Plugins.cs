// The same methods, repaired by the plugin in rust/.
using System;
using System.IO;
using LiveGame;
using WasmCore;

#if !WASM_NO_GUEST_PLUGINS
static partial class Program
{
    static Instance Plugin(Module module, GuestHost host, Imports imports = null)
    {
        return new Instance(
            module,
            repairs.AddTo(imports ?? new Imports(), module, host),
            new Store(new Limits { Fuel = 5000000 })
        );
    }

    static void Plugins()
    {
        New();
        var module = new Module(File.ReadAllBytes(Path.Combine(modules, "repair.wasm")));
        var host = new GuestHost();
        Instance plugin = Plugin(module, host);
        Is("a plugin", repairs.Use("shop-9", plugin, host), true);
        Is("repairs", Play(), Repaired);
        Is("again", Play(), Repaired);
        Is("and says nothing", Heard(), "");
        Is("it holds no object", host.Objects, 0);
        repairs.TakeOut("shop-9");
        Is("taken back", Play(), AsBuilt);

        void One(string what, int mode, string wanted, string heard, int calls)
        {
            var other = new GuestHost();
            Instance it = Plugin(module, other);
            it.Call("mode", mode);
            Is(what + ", is there", repairs.Use("p", it, other), true);
            shop.Said.Clear();
            Is(what, Try(() => shop.Price(sword, 1)), wanted);
            Is(what + ", the team hears", Heard(), heard);
            Is(what + ", the old code ran", shop.Said.Count, calls);
            // Its memory may be in the middle of something, so nothing of it answers any more.
            Is(what + ", all of it is out", repairs.By("Shop.Pay"), heard == "" ? "p" : null);
            Is(what + ", and then", shop.Price(sword, 1), heard == "" ? wanted : "20");
            Clean("p");
        }
        One("a trap", 1, "20", "p Shop.Price: Trap: unreachable", 1);
        One("no end", 2, "20", "p Shop.Price: Limit: out of fuel: more steps than Limits.Fuel. An endless loop?", 1);
        One("a trap after the old code", 3, "30", "p Shop.Price: Trap: unreachable", 1);
        One("it calls itself", 4, "1020", "", 1);

        // The old code throws, and the exception goes through the plugin.
        var third = new GuestHost();
        Instance one = Plugin(module, third);
        one.Call("mode", 5);
        repairs.Use("p", one, third);
        Is("the old code throws", Try(() => shop.Price(sword, -1)), "ArgumentException: no level -1");
        Is("nobody hears", Heard(), "");
        Is("the repair stays", shop.Price(sword, 1), 20);
        Is("for all", repairs.By("Shop.Best"), "p");
        one.Call("mode", 6);
        Is("no answer", shop.Best(new[] { sword, bow }, "").Name, "sword");
        Is("is a fault", Heard(), "p Shop.Best: the repair of Shop.Best gave nothing");
        Is("of this method alone", repairs.By("Shop.Best") + repairs.By("Shop.Price"), "p");

#if !WASM_NO_GUEST_SCRIPTS
        // A script beside it, for the method that is free now, and for one that is not.
        ScriptHost js = Engine("js");
        Is("a script beside it", Load(js, "repair('Shop.Best', (s, all) => all[all.length - 1])"), true);
        Is("answers", shop.Best(new[] { sword, bow }, "").Name, "bow");
        Is("what the plugin has", Load(js, "repair('Shop.Price', () => 1)", "t"), false);
        Is("is refused", Heard(), "t : repairs: Error: Shop.Price is repaired already, by p");
        Is("a plugin again, which takes its own place", repairs.Use("p", one, third), false);
        Is("but not that of the script", Heard(), "p : Shop.Best is repaired already, by s");
        Clean("s");

#else
        Clean("p");
#endif
        // One for a later app: it asks for a method that this one does not have.
        Module later = new Module(File.ReadAllBytes(Path.Combine(modules, "later.wasm")));
        var last = new GuestHost();
        Is(
            "a plugin for a later app",
            Try(() => Plugin(later, last)).Split(". ")[0],
            "WasmTrap: unknown import: guest:old/old.shop-cost"
        );
        Instance passed = Plugin(later, last, new Imports { MissingFunctionsTrap = true });
        Is("without that", repairs.Use("l", passed, last), false);
        Is("it is no repair here", Heard(), "l : this app has no method that a plugin calls shop-cost");
        Clean();
        // It has one of the functions, as when its author left the other lines out of repairs.wit.
        Module few = new Module(File.ReadAllBytes(Path.Combine(modules, "one.wasm")));
        Is("a plugin for one method", repairs.Use("o", Plugin(few, last), last), true);
        Is("has that one", repairs.By("Rules.Start") + repairs.By("Shop.Price"), "o");
        var rules = new Rules();
        rules.Begin();
        Is("which does nothing", rules.Starts, 0);
        Clean("o");
        // With other registers than the app has.
        Module wrong = new Module(File.ReadAllBytes(Path.Combine(modules, "wrong.wasm")));
        Is("a plugin with another form", repairs.Use("w", Plugin(wrong, last), last), false);
        Is(
            "does not begin",
            Heard(),
            "w : Unlinkable: the guest offers no guest:repairs/repairs#shop-price as the game knows it: its registers are l:i, not i:i"
        );
        Clean();
    }
}
#endif
