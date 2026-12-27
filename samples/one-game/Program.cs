// One class of the game for every guest: shop.js in QuickJS, shop.lua in Lua, shop.py in Python, and plugins in Rust, C++, Go and Kotlin. run.sh starts it: FOLDER-OF-SCRIPTS FILE.wasm ..., where quickjs.wasm, lua.wasm and python.wasm are engines and the others plugins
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
    static int frames;

    static Task<int?> Window(string text, string[] buttons)
    {
        Console.WriteLine("  [" + text + " " + string.Join(" / ", buttons) + "]");
        frames = 0;
        open = new TaskCompletionSource<int?>();
        return open.Task;
    }

    static void Player()
    {
        if (open == null || ++frames < 3)
            return;
        TaskCompletionSource<int?> answer = open;
        open = null;
        answer.SetResult(0);
    }

    static void PlayScript(byte[] engine, string file)
    {
        Console.WriteLine(Path.GetFileName(file));
        var module = new Module(engine);
        var scripts = new ScriptHost().Give(new Game(Window));
        scripts.Failed += e => Console.WriteLine("  failed: " + e.Message + "\n" + e.Calls);
        // QuickJS and Python take the clock and random numbers from WASI. Lua takes nothing.
        Imports imports = new Wasi().AddTo(scripts.AddTo(new Imports()), module);
        var instance = new Instance(module, imports, new Store(new Limits { Fuel = 200000000, Bytes = 64 << 20 }));
        // Not in one that tools/started has started, such as Python.
        if (instance.Export("_initialize") != null)
            instance.Call("_initialize");
        scripts.First(instance);

        scripts.Run(File.ReadAllText(file), Path.GetFileName(file));
        while (scripts.IsWaiting)
        {
            Player();
            scripts.Update();
        }
    }

    static void PlayPlugin(string file)
    {
        Console.WriteLine(Path.GetFileName(file));
        var module = new Module(File.ReadAllBytes(file));
        var host = new GuestHost();
        // The libraries of C++, Go and Kotlin take a few functions of WASI. Rust takes nothing.
        Imports imports = new Wasi().AddTo(new Game(Window).AddTo(new Imports(), host), module);
        var plugin = new Instance(module, imports, new Store(new Limits { Fuel = 200000000, Bytes = 64 << 20 }));
        if (Array.IndexOf(module.ExportNames, "_initialize") >= 0)
            plugin.Call("_initialize");
        Execution call = plugin.Begin("shop");
        while (!call.RunFor(2))
        {
            Player();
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
        for (int i = 1; i < a.Length; i++)
        {
            string name = Path.GetFileName(a[i]),
                script = name == "quickjs.wasm" ? "shop.js"
                : name == "lua.wasm" ? "shop.lua"
                : name == "python.wasm" ? "shop.py"
                : null;
            if (script != null)
                PlayScript(File.ReadAllBytes(a[i]), Path.Combine(a[0], script));
            else
                PlayPlugin(a[i]);
        }
        return 0;
    }
}
