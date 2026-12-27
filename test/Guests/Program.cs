// FOLDER, which run.sh fills. "FOLDER time": what a call costs. "files FOLDER": writes the files for who writes guests.
using System;
using System.IO;
using Tests;

static class Program
{
    static int Main(string[] a)
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
#if GUEST_FILES
        if (a[0] == "files")
        {
            WasmCore.Generated.GuestFiles.Write(a[1]);
            return 0;
        }
#endif
        byte[] file(string name) => File.ReadAllBytes(Path.Combine(a[0], name));
        if (a.Length > 1 && a[1] == "time")
        {
            foreach (string name in new[] { "rust", "kotlin", "kotlin-lowered" })
                if (File.Exists(Path.Combine(a[0], name + ".wasm")))
                {
                    Compiled.Time(name, file(name + ".wasm"));
                    Shapes.Time(name, file(name + ".wasm"));
                }
            return 0;
        }
        Compiled.Partner = new WasmCore.Module(file("partner.wasm"));
        Compiled.Good("Rust", file("rust.wasm"));
        Compiled.Holds("Rust", file("rust.wasm"));
        Compiled.Waits("Rust", file("rust.wasm"));
        Compiled.Turns(file("rust.wasm"));
        Compiled.Kept("Rust", file("rust.wasm"));
        Compiled.Good("C", file("c.wasm"));
        Compiled.Holds("C", file("c.wasm"));
        Compiled.Waits("C", file("c.wasm"));
        Compiled.Second(file("c.wasm"));
        Compiled.Partners(file("rust.wasm"));
        Compiled.Fails5000(file("c.wasm"));
        foreach (
            string name in new[]
            {
                "kotlin",
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
                "kotlin-lowered",
#endif
            }
        )
        {
            // Its compiler needs Java: plugins/guests/kotlin.sh.
            if (!File.Exists(Path.Combine(a[0], name + ".wasm")))
            {
                Console.WriteLine("LEFT OUT " + name);
                continue;
            }
            Compiled.Good("Kotlin", file(name + ".wasm"));
            Compiled.Holds(name, file(name + ".wasm"));
            Compiled.Words(name, file(name + ".wasm"));
            Compiled.Waits("Kotlin", file(name + ".wasm"));
            Compiled.Turns(file(name + ".wasm"));
            Compiled.Kept(name, file(name + ".wasm"));
            Offered.Good(file(name + ".wasm"));
        }
        Compiled.Lies(file("lies.wasm"));
        Compiled.Tells(file("words.wasm"));
        Gone.Plugins(file("gone.wasm"));
        Shapes.All(Path.Combine(a[0], "shapes"));
        Offered.Good(file("rust.wasm"));
        Offered.Lies(file("offers.wasm"));
        Damaged.All(file("liar.wasm"), 50000);
#if WASM_FAST_JAVASCRIPT && WASM_FAST_LUA && !ENABLE_MONO
        Fast.All(a[0]);
#endif
        foreach (string name in new[] { "JavaScript", "Lua", "Python" })
        {
            // It takes minutes to make: python.sh.
            if (name == "Python" && !File.Exists(Path.Combine(a[0], "python.wasm")))
            {
                Console.WriteLine("LEFT OUT Python");
                continue;
            }
            string script =
                name == "Lua" ? "script.lua"
                : name == "Python" ? "script.py"
                : "script.js";
            Scripted.All(
                new Language
                {
                    Name = name,
                    Module = new WasmCore.Module(
                        file(
                            name == "Lua" ? "lua.wasm"
                            : name == "Python" ? "python.wasm"
                            : "quickjs.wasm"
                        )
                    ),
                    Bare = name == "Python" ? new WasmCore.Module(file("python-bare.wasm")) : null,
                    Script = script,
                    Text = File.ReadAllText(Path.Combine(a[0], script)),
                    Older = name == "Lua" ? File.ReadAllText(Path.Combine(a[0], "older.lua")) : null,
                }
            );
        }
        Console.WriteLine(Checks.Count + " checks, " + Checks.Wrong + " wrong");
        return Checks.Wrong == 0 ? 0 : 1;
    }
}
