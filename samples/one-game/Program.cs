// One class of the game for every guest: shop.js in QuickJS, shop.lua in Lua, and plugins in Rust, C++ and Go. run.sh starts it: FOLDER-OF-SCRIPTS quickjs.wasm lua.wasm PLUGIN.wasm ...
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using OneGame;
using WasmCore;

static class Program
{
    // The game's own window. The player answers some frames later.
    static TaskCompletionSource<int?> open;

    static Task<int?> Window(string text, string[] buttons)
    {
        Console.WriteLine("  [" + text + " " + string.Join(" / ", buttons) + "]");
        open = new TaskCompletionSource<int?>();
        return open.Task;
    }

    static void PlayScript(byte[] engine, string file)
    {
        Console.WriteLine(Path.GetFileName(file));
        var module = new Module(engine);
        var scripts = new ScriptHost().Give(new Game(Window));
        scripts.Failed += e => Console.WriteLine("  failed: " + e.Message + "\n" + e.Calls);
        // QuickJS takes the clock and random numbers from WASI. Lua takes nothing.
        Imports imports = new Wasi().AddTo(scripts.AddTo(new Imports()), module);
        var instance = new Instance(module, imports, new Store(new Limits { Fuel = 200000000, Bytes = 64 << 20 }));
        instance.Call("_initialize");
        scripts.First(instance);

        scripts.Run(File.ReadAllText(file), Path.GetFileName(file));
        for (int frame = 0; scripts.IsWaiting; frame++)
        {
            if (frame == 3)
                open.SetResult(0);
            scripts.Update();
        }
    }

    static void PlayPlugin(string file)
    {
        Console.WriteLine(Path.GetFileName(file));
        var module = new Module(File.ReadAllBytes(file));
        var host = new GuestHost();
        // The libraries of C++ and Go take a few functions of WASI. Rust takes nothing.
        Imports imports = new Wasi().AddTo(new Game(Window).AddTo(new Imports(), host), module);
        var plugin = new Instance(module, imports, new Store(new Limits { Fuel = 200000000, Bytes = 64 << 20 }));
        if (Array.IndexOf(module.ExportNames, "_initialize") >= 0)
            plugin.Call("_initialize");
        Execution call = plugin.Begin("shop");
        for (int frame = 0; !call.RunFor(2); frame++)
        {
            if (frame == 3)
                open.SetResult(0);
            host.Update();
        }
    }

    static int Main(string[] a)
    {
#if GUEST_FILES
        if (a[0] == "files")
        {
            WasmCore.Generated.GuestFiles.Write(a[1]);
            return 0;
        }
#endif
        PlayScript(File.ReadAllBytes(a[1]), Path.Combine(a[0], "shop.js"));
        PlayScript(File.ReadAllBytes(a[2]), Path.Combine(a[0], "shop.lua"));
        for (int i = 3; i < a.Length; i++)
            PlayPlugin(a[i]);
        return 0;
    }
}
