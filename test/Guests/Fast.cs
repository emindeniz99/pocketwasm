#if WASM_FAST_JAVASCRIPT && WASM_FAST_LUA && !ENABLE_MONO
using System.IO;
using System.Linq;
using WasmCore;
using static Tests.Checks;

namespace Tests
{
    // The ticks Fast JavaScript and Fast Lua: a ScriptHost takes the C# for the very engine that it was made of, and for no other one.
    static class Fast
    {
        public static void All(string folder)
        {
            Engine(folder, "quickjs", "Fast JavaScript");
            Engine(folder, "lua", "Fast Lua");
            if (File.Exists(Path.Combine(folder, "python.wasm")))
            {
                Steps(File.ReadAllBytes(Path.Combine(folder, "python.wasm")), "python", out string why);
                Same(why, null, "Python has no such tick, and nothing is said");
            }
        }

        static void Engine(string folder, string name, string tick)
        {
            byte[] file = File.ReadAllBytes(Path.Combine(folder, name + ".wasm"));
            // As a server has it: the same engine with a section of its own, which means nothing.
            byte[] other = file.Concat(new byte[] { 0, 2, 1, 120 }).ToArray();
            long ours = Steps(file, name, out string why);
            Same(why, null, tick + ", nothing to say");
            long theirs = Steps(other, name, out why);
            Is(why != null && why.Contains("another file") && why.Contains(tick), tick + ", another engine: " + why);
            Is(ours != theirs, tick + " is on for its own engine and off for another one: " + ours);
            // Unity's editor interprets, so a limit that fits there has to fit a phone.
            Is(ours > theirs * 0.7 && ours < theirs * 1.4, tick + ", steps: " + ours + " and " + theirs);
        }

        static long Steps(byte[] file, string name, out string why)
        {
            var module = new Module(file);
            var scripts = new ScriptHost().Give(new Kinds());
            var store = new Store(new Limits { Bytes = 64 << 20 });
            var engine = new Instance(module, new Wasi().AddTo(scripts.AddTo(new Imports()), module), store);
            if (engine.Export("_initialize") != null)
                engine.Call("_initialize");
            scripts.First(engine);
            scripts.Run(
                name == "lua" ? "local t, n = {}, 0 for i = 1, 20000 do t[i % 50] = i n = n + #tostring(i) end"
                : name == "python" ? "n = 0\nfor i in range(100): n += i"
                : "{ const t = {}; let n = 0; for (let i = 1; i <= 20000; i++) { t[i % 50] = i; n += String(i).length } }"
            );
            why = module.WhySlow;
            return store.MostSteps - store.Fuel;
        }
    }
}
#endif
