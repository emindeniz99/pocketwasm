// FOLDER, which run.sh fills. "files FOLDER": writes the files for who writes guests.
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
        Compiled.Good("Rust", file("rust.wasm"));
        Compiled.Waits("Rust", file("rust.wasm"));
        Compiled.Turns(file("rust.wasm"));
        Compiled.Good("C", file("c.wasm"));
        Compiled.Waits("C", file("c.wasm"));
        Compiled.Fails5000(file("c.wasm"));
        Compiled.Lies(file("lies.wasm"));
        Offered.Good(file("rust.wasm"));
        Offered.Lies(file("offers.wasm"));
        Damaged.All(file("liar.wasm"), 50000);
        foreach (string name in new[] { "JavaScript", "Lua" })
        {
            string script = name == "Lua" ? "script.lua" : "script.js";
            Scripted.All(
                new Language
                {
                    Name = name,
                    Module = new WasmCore.Module(file(name == "Lua" ? "lua.wasm" : "quickjs.wasm")),
                    Script = script,
                    Text = File.ReadAllText(Path.Combine(a[0], script)),
                }
            );
        }
        Console.WriteLine(Checks.Count + " checks, " + Checks.Wrong + " wrong");
        return Checks.Wrong == 0 ? 0 : 1;
    }
}
