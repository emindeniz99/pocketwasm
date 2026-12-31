// A game with the core, and with HELPER also with JzScript (or ScriptcScript): bench.sh compares the two, for the bytes that the class adds.
using System;
using System.Collections.Generic;
using System.IO;
using PocketWasm;

static class Program
{
    static void Main(string[] a)
    {
        if (a.Length == 0)
            return;
        var module = new Module(File.ReadAllBytes(a[0]));
#if !WASM_NO_WASI
        var imports = new Wasi { Write = (stream, bytes) => Console.WriteLine(bytes.Length), Now = () => 5 }.AddTo(
            new Imports(),
            module
        );
#else
        var imports = new Imports();
#endif
        var game = new Dictionary<string, Func<object[], object>>
        {
            ["say"] = x =>
            {
                Console.WriteLine(x[0]);
                return null;
            },
        };
        try
        {
#if JZ
            var s = new PocketWasm.Scripts.JzScript(module, game) { Log = (level, line) => Console.WriteLine(line) };
            Console.WriteLine(s.Call("run", 41, "text", new byte[3]));
            s.Advance(3);
            s.Answer(1);
#elif SCRIPTC
            var s = new PocketWasm.Scripts.ScriptcScript(module, game)
            {
                Log = (level, line) => Console.WriteLine(line),
            };
            Console.WriteLine(s.Call("run", 41, "text", new byte[3]));
            s.Advance(3);
            s.Answer(1);
#endif
            var instance = new Instance(module, imports.Add("game", "say", "ii:i", c =>
                {
                    game["say"](new object[] { c.Text(0) });
                    return 1;
                }), new Store(new Limits { Fuel = 1000000 }));
            Console.WriteLine(instance.Call("run", 41) + " " + instance.Memory.Pages);
        }
        catch (WasmTrap e)
        {
            Console.WriteLine(e.Kind + " " + e.Message);
        }
    }
}
