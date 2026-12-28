// FOLDER [PART], which run.sh fills. PART: only plugins, kotlin, kotlin-lowered, others, shapes, offers, changes, fast, JavaScript, Lua or Python, for a page, which gives no memory back before the end of the program. "FOLDER time": what a call costs. "files FOLDER": writes the files for who writes guests.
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
#if !WASM_NO_GUEST_PLUGINS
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
#endif
        bool part(string name) => a.Length < 2 || a[1] == name;
        Compiled.Partner = new WasmCore.Module(file("partner.wasm"));
#if !WASM_NO_GUEST_PLUGINS
        if (part("plugins"))
            Plugins(file);
        if (part("others"))
            Others(file);
        if (part("shapes"))
            Shapes.All(Path.Combine(a[0], "shapes"));
        if (part("offers"))
            Offers(file);
        if (part("changes"))
            Damaged.Changes(file("changes.wasm"));
#endif
#if WASM_FAST_JAVASCRIPT && WASM_FAST_LUA && !ENABLE_MONO
        if (part("fast"))
            Fast.All(a[0]);
#endif
#if !WASM_NO_GUEST_PLUGINS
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
            if (!part(name))
                continue;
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
#endif
        foreach (string name in new[] { "JavaScript", "Lua", "Python" })
        {
            if (!part(name))
                continue;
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
            var engine = new WasmCore.Module(
                file(
                    name == "Lua" ? "lua.wasm"
                    : name == "Python" ? "python.wasm"
                    : "quickjs.wasm"
                )
            );
#if WASM_BROWSER
            if (!WasmCore.Browser.Use(engine, out string why))
                Console.WriteLine("interpreted: " + why);
#endif
            Scripted.All(
                new Language
                {
                    Name = name,
                    Module = engine,
                    Bare = name == "Python" ? new WasmCore.Module(file("python-bare.wasm")) : null,
                    Script = script,
                    Text = File.ReadAllText(Path.Combine(a[0], script)),
                    Older = name == "Lua" ? File.ReadAllText(Path.Combine(a[0], "older.lua")) : null,
                }
            );
        }
        Console.WriteLine(Checks.Count + " checks, " + Checks.Wrong + " wrong");
        return Checks.Wrong == 0 && Checks.Count > 0 ? 0 : 1;
    }

#if !WASM_NO_GUEST_PLUGINS
    static void Plugins(Func<string, byte[]> file)
    {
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
    }

    static void Others(Func<string, byte[]> file)
    {
        Compiled.Lies(file("lies.wasm"));
        Compiled.Tells(file("words.wasm"));
        Gone.Plugins(file("gone.wasm"));
    }

    static void Offers(Func<string, byte[]> file)
    {
        Offered.Good(file("rust.wasm"));
        Offered.Lies(file("offers.wasm"));
        Damaged.All(file("liar.wasm"), 50000);
        Damaged.Shapes(file("liar.wasm"), file("mute.wasm"));
        Damaged.Starts(file("liar.wasm"));
    }
#endif
}
