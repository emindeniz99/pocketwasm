#if !WASM_NO_GC && !WASM_NO_EXCEPTIONS || !WASM_NO_LOWERED && !WASM_NO_PIECES
// A game that has a plugin in one of five languages, plugins/plugin.*, as docs/languages.md shows it. The plugin has a function damage, asks the game for luck and prints a line.
using System;
using System.Text;
using PocketWasm;
using PocketWasm.Languages;

static class Plugin
{
    public static int Run(string language, byte[] file)
    {
        var said = new StringBuilder();
        int luck = 0;
        var store = new Store(new Limits { Fuel = 50000000, Bytes = 128 << 20 });
        var module = new Module(file);
        // What each plugin may ask for: here one function. Dart's numbers have 64 bits.
        Imports imports = new Imports { MissingFunctionsTrap = true }.Add(
            "game",
            "luck",
            language == "dart" ? "l:l" : "i:i",
            c => ++luck
        );
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
        Lowered.AddTo(imports);
#endif
        // OCaml exports no function of its own: it puts the function there.
        var functions = new Table(store, 'r', 1);
        if (language == "ocaml")
            imports.Add("game", "functions", functions);
        Instance plugin;
        switch (language)
        {
            case "java":
                var java = new TeaVm(store) { Print = (line, isError) => said.Append(line).Append('\n') };
                plugin = new Instance(module, java.AddTo(imports, module, file), store);
                java.Run(plugin);
                break;
            case "dart":
                var dart = new Dart(new Limits { Fuel = 50000000, Bytes = 128 << 20 })
                {
                    Print = line => said.Append(line).Append('\n'),
                };
                plugin = new Instance(module, dart.AddTo(imports, module), dart.Store);
                dart.Run(plugin);
                break;
            default:
                if (language == "moonbit")
                    MoonBit.AddTo(imports, line => said.Append(line).Append('\n'));
                new Wasi { Write = (stream, bytes) => said.Append(Encoding.UTF8.GetString(bytes)) }.AddTo(
                    imports,
                    module
                );
                plugin = new Instance(module, imports, store);
                // main of the plugin, where the language wants one. It returns at once, and the module stays.
                if (plugin.Export("_start") != null)
                    Wasi.Run(plugin);
                break;
        }

        // The game asks: once, and then often, so that the plugin's objects come and go.
        Function damage = language == "ocaml" ? functions[0] : plugin.Function("damage");
        long first = damage.Call(12, 5);
        string line1 = said.ToString();
        for (int i = 0; i < 20000; i++)
        {
            said.Clear();
            luck = 0;
            damage.Call(12, 5);
        }
        bool isRight = first == 27 && line1 == "Treffer: 8, 9, 10\n" && said.ToString() == line1;
        Console.WriteLine(
            (isRight ? "ok" : "FAILED")
                + "\t"
                + language
                + "\t"
                + file.Length
                + " bytes\t"
                + first
                + "\t"
                + line1.TrimEnd()
                + "\t"
                + plugin.Store.BytesUsed / 1024
                + " KB"
        );
        return isRight ? 0 : 1;
    }
}
#endif
