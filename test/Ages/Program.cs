// ages FILE...: plays each plugin in the app of this age. "files FOLDER" writes the files for who makes plugins. run.sh makes the plugins.
using System;
using System.Collections.Generic;
using System.IO;
using PocketWasm;

namespace Ages
{
    static class Program
    {
#if NEWER
        const string Age = "the new app",
            Plays =
                "105 gold|Ada flies to 6|Grr has 43 left|sword at 30 with sword.png|sold|nobody wants a hat|the dice say 4|Ada has 105 gold",
            Careless = "106 gold";
#else
        const string Age = "the old app",
            Plays = "100 gold|Ada walks|no boss|sword at 30|no market|no dice|Ada has 100 gold",
            Careless = "Unlinkable: nothing gives the function guest:game/game.gift. A plugin can ask for it first";
#endif

        static int tests,
            wrong;

        static void Same(string got, string want, string what)
        {
            tests++;
            if (got == want)
                return;
            wrong++;
            Console.WriteLine("WRONG " + Age + ", " + what + ": got " + got + ", want " + want);
        }

        static string End(Func<string> f)
        {
            try
            {
                return f();
            }
            catch (WasmTrap e)
            {
                return e.Kind + ": " + e.Message;
            }
        }

        static int Main(string[] a)
        {
#if GUEST_FILES
            if (a[0] == "files")
            {
                PocketWasm.Generated.GuestFiles.Write(a[1]);
                return 0;
            }
#endif
            foreach (string file in a)
                Play(Path.GetFileNameWithoutExtension(file), new Module(File.ReadAllBytes(file)));
            Console.WriteLine(Age + ": " + tests + " tests of " + a.Length + " plugins, " + wrong + " wrong");
            return wrong == 0 && tests > 0 ? 0 : 1;
        }

        static void Play(string name, Module module)
        {
            var game = new Game();
            var host = new GuestHost();
            if (name.StartsWith("never-asks", StringComparison.Ordinal))
            {
                // It calls the same functions, so it needs them. What the game lacks is said before anything runs.
                string end = End(() =>
                {
                    Start(module, game, host);
                    return "starts";
                });
#if NEWER
                Same(end, "starts", name);
#else
                const string unknown = "Unlinkable: unknown import: guest:game/game.";
                Same(end.StartsWith(unknown, StringComparison.Ordinal) ? "" : end, "", name);
#endif
                return;
            }
            Instance plugin = null;
            Same(
                End(() =>
                {
                    plugin = Start(module, game, host);
                    return "starts";
                }),
                "starts",
                name + ", its start"
            );
            if (plugin == null)
                return;
            Same(End(() => Whole(plugin, game, host)), Plays, name);
            Same(host.Objects + "", "0", name + ", objects of the game that it still holds");
            game.Said.Clear();
            Same(
                End(() =>
                {
                    plugin.Call("careless");
                    return game.Gold + " gold";
                }),
                Careless,
                name + ", a call without a question"
            );
            Same(End(() => Whole(plugin, game, host)).Split('|')[1], Plays.Split('|')[1], name + ", after that");
        }

        static string Whole(Instance plugin, Game game, GuestHost host)
        {
            Execution call = plugin.Begin("play");
            for (int i = 0; i < 1000 && !call.Run(10000000); i++)
            {
                game.Thrown?.TrySetResult(4);
                host.Update();
            }
            return string.Join("|", game.Said);
        }

        static Instance Start(Module module, Game game, GuestHost host)
        {
            // Kotlin, Go and C++ ask the system for something. With Tiny it stands in the plugin: plugins/languages/alone.
            Imports imports = game.AddTo(new Imports(), host);
#if !WASM_NO_WASI
            new Wasi().AddTo(imports, module);
#else
            new Services().AddTo(imports);
#endif
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            Lowered.AddTo(imports);
#endif
            var plugin = new Instance(module, imports, new Store(new Limits { Fuel = 1000000000 }));
            foreach (string begin in new[] { "_initialize", "_start" })
                if (plugin.Export(begin) != null)
                    plugin.Call(begin);
            return plugin;
        }
    }
}
