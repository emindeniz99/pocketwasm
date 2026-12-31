// One version of a game. save ENGINE STATE FILE: runs the library and saves the engine and a saved start. go ENGINE STATE FILE: goes on from both, and says what a script of before does.
using System;
using System.IO;
using PocketWasm;

static class App
{
    const string Js =
        "var hero = game.find(); function act() { game.sell(5); return 1 } function heal() { return game.find().heal(1) } function best() { return game.best().price } function cost() { return game.cost({ name: 'x', price: 4 }) } function level() { return game.level('low') } function old() { return hero.hp }";
    const string Lua =
        "hero = game.find() function act() game.sell(5) return 1 end function heal() return game.find():heal(1) end function best() return game.best().price end function cost() return game.cost({ name = 'x', price = 4 }) end function level() return game.level('low') end function old() return hero.hp end";

    static string Say(Func<object> f)
    {
        try
        {
            return (f() ?? "null") + "";
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message.Split('\n')[0];
        }
    }

    static int Main(string[] a)
    {
        bool lua = a[1].EndsWith("lua.wasm");
        var module = new Module(File.ReadAllBytes(a[1]));
        ScriptHost scripts = null;
        Game game = null;
        Imports New()
        {
            game = new Game();
            scripts = new ScriptHost().Add(game);
            return new Wasi().AddTo(scripts.AddTo(new Imports()), module);
        }
        void First(Instance i)
        {
            i.Call("_initialize");
            scripts.Start(i);
            scripts.Run(lua ? Lua.Replace("game.", "game:") : Js);
        }
        Imports imports = New();
        if (a[0] == "save")
        {
            Instance i = new SavedStart(a[3], 1).Start(
                module,
                imports,
                () => new Store(),
                First,
                scripts.StartRestored
            );
            File.WriteAllBytes(a[2], i.Save());
            return 0;
        }
        // By hand, as the page says.
        string how = Say(() =>
        {
            scripts.StartRestored(Instance.FromState(File.ReadAllBytes(a[2]), module, imports));
            return "taken";
        });
        Console.WriteLine("state " + how);
        if (how == "taken")
            Scripts();
        // Through a file: a state that is refused begins anew.
        imports = New();
        var saved = new SavedStart(a[3], 1);
        how = Say(() =>
            saved.Start(module, imports, () => new Store(), First, scripts.StartRestored) == null ? ""
            : saved.WasRestored ? "from the file"
            : "anew"
        );
        Console.WriteLine("start " + how);
        // Who forgets the last argument.
        imports = New();
        Console.WriteLine(
            "without Use "
                + Say(() =>
                {
                    new SavedStart(a[3], 1).Start(module, imports, () => new Store(), First);
                    return scripts.Call("act");
                })
        );
        void Scripts()
        {
            Console.WriteLine("act " + Say(() => scripts.Call("act")) + " did " + game.Did);
            foreach (string f in new[] { "heal", "best", "cost", "level", "old" })
                Console.WriteLine(f + " " + Say(() => scripts.Call(f)));
        }
        return 0;
    }
}
