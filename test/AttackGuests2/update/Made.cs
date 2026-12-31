// made MODULES KNOWN: plugins and scripts that were made for one version of the app, in this one.
using System;
using System.IO;
using System.Linq;
using PocketWasm;

static class Made
{
#if APP2
    const int app = 2;
#else
    const int app = 1;
#endif

    static string Play(Action<Game> act)
    {
        var game = new Game();
        try
        {
            act(game);
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message.Split('\n')[0];
        }
        return string.Join("|", game.Said);
    }

    public static int Try(string folder, string known)
    {
        var tests = new Tests(known, "made-" + app);
        string[] good =  { "", "paid", "2 for 30", "lent 5", "gift", "worth 7", "worth 7" },
            parts =
            {
                "",
                "what both have",
                "a struct whose fields changed places",
                "a method with other arguments",
                "a method of the second app",
                "a struct with one field more",
                "a list of structs with one field more",
            };
        for (int made = 1; made <= 2; made++)
        for (int part = 1; part <= 6; part++)
        {
            string file = Path.Combine(folder, "made" + made + part + ".wasm"),
                name = "plugin for app " + made + ": " + parts[part];
            if (!File.Exists(file))
                continue;
            string said = Play(game =>
            {
                var module = new Module(File.ReadAllBytes(file));
                var p = new Instance(
                    module,
                    new Wasi().AddTo(game.AddTo(new Imports(), new GuestHost()), module),
                    new Store()
                );
                p.Call("_initialize");
                p.Call("play");
            });
            tests.Note(name + " -> " + said);
            // It does what it says, or it does not start and says which function.
            tests.Check(
                name,
                said == good[part]
                    || made != app
                        && (
                            said.Contains("import") && said.Contains("game")
                            || said.Contains("the struct bag has") && parts[part].Contains("places")
                            || said.Contains("the struct coin has") && parts[part].Contains("one field more")
                        ),
                said
            );
        }
        string[] scripts =
        {
            "game.say(game.pay(30))",
            "game.say(game.cost({ price: 30, count: 2 }))",
            "game.say(game.look({ worth: 7 }))",
            "game.say(game.lend(5))",
            "game.say(game.lend('Ada', 5))",
            "game.say(game.gift(5))",
            "game.say(game.gift ? game.gift(5) : 'an older game')",
        };
        foreach (bool lua in new[] { false, true })
        foreach (string script in scripts)
        {
            string text = lua
                ? script
                    .Replace("{ price: 30, count: 2 }", "{ price = 30, count = 2 }")
                    .Replace("worth: 7", "worth = 7")
                    .Replace(
                        "game.gift ? game.gift(5) : 'an older game'",
                        "game.gift and game.gift(5) or 'an older game'"
                    )
                : script;
            string said = Play(game =>
            {
                var module = new Module(File.ReadAllBytes(Path.Combine(folder, (lua ? "lua" : "quickjs") + ".wasm")));
                ScriptHost s = new ScriptHost().Add(game);
                var i = new Instance(module, new Wasi().AddTo(s.AddTo(new Imports()), module), new Store());
                if (module.ExportNames.Contains("_initialize"))
                    i.Call("_initialize");
                s.Start(i);
                s.Run(text, "event");
            });
            tests.Note((lua ? "lua " : "js  ") + text + " -> " + said);
            bool isNew = text.EndsWith("game.gift(5))") || text.Contains("'Ada'"),
                isOld = text.Contains("lend(5)") || text.Contains("worth");
            tests.Check(
                (lua ? "lua: " : "js: ") + text,
                app == 1 && isNew || app == 2 && isOld ? said.StartsWith("ScriptError") : !said.Contains("Error"),
                said
            );
        }
        return tests.Done();
    }
}
