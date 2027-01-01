// The program that check.mjs starts for the engines in C#.
//   check core PLAN MODULE    the module on PocketWasm
//   check engine PLAN MODULES the JavaScript text on the JavaScript engine in C#
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using PocketWasm;
using PocketWasm.Scripts;

static class Check
{
    static int Main(string[] a)
    {
        JsonNode plan = JsonNode.Parse(File.ReadAllText(a[1]));
        Func<Dictionary<string, Func<object[], object>>, long, Script> start;
        if (a[0] == "core")
        {
            var module = new Module(File.ReadAllBytes(a[2]));
            if (Array.IndexOf(module.ImportNames, "scriptc") >= 0)
                start = (game, _) => new ScriptcScript(module, game);
            else
            {
                // Those of the game, when the plan says them.
                JsonNode most = plan["limits"];
                start = (game, _) =>
                    new JzScript(
                        module,
                        game,
                        most == null
                            ? null
                            : new Limits { Fuel = (long)most["steps"], Bytes = (long)most["megabytes"] << 20 }
                    );
            }
        }
        else
        {
#if OWN_ENGINE
            JsonNode modules = JsonNode.Parse(File.ReadAllText(a[2]));
            start = (game, _) => new EngineScript(modules, (string)plan["prelude"], game);
#else
            Console.Error.WriteLine("this program was built without the JavaScript engine");
            return 2;
#endif
        }
        Console.WriteLine(Player.Play(plan, start));
        return 0;
    }
}
