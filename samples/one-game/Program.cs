// One class of the game, three guests: shop.js in QuickJS, shop.lua in Lua, and a plugin in Rust. run.sh starts it: quickjs.wasm lua.wasm shop.wasm FOLDER-OF-SCRIPTS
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
        var scripts = new Scripts().Give(new Game(Window));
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

    static void PlayPlugin(byte[] file)
    {
        Console.WriteLine("shop.wasm, from Rust");
        var host = new GuestHost();
        var plugin = new Instance(new Module(file), new Game(Window).AddTo(new Imports(), host));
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
        PlayScript(File.ReadAllBytes(a[0]), Path.Combine(a[3], "shop.js"));
        PlayScript(File.ReadAllBytes(a[1]), Path.Combine(a[3], "shop.lua"));
        PlayPlugin(File.ReadAllBytes(a[2]));
        return 0;
    }
}
