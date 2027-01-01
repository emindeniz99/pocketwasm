#if !WASM_NO_GC && !WASM_NO_EXCEPTIONS || TRANSLATED
using System;
using System.Collections.Generic;
using System.IO;
using PocketWasm;

// The official tests of the stack switching proposal, after proposal/main.rs made calls of stacks-1 of its instructions: proposal.sh writes FOLDER/list.txt.
static class Official
{
    static long Value(string s, Store store)
    {
        string[] f = s.Split(':');
        return f[0] == "externref" ? store.Reference("object " + f[1]) : long.Parse(f[1]);
    }

    static bool Same(string s, long x, Store store)
    {
        string[] f = s.Split(':');
        if (f[0] == "externref")
            return "object " + f[1] == (string)store.Object(x);
        if (f[0] == "f64")
            return ulong.Parse(f[1]) == (ulong)x;
        return f[0] == "i32" ? (int)long.Parse(f[1]) == (int)x : long.Parse(f[1]) == x;
    }

    // Changes some bytes of each module and calls all its functions. With the validator only a trap may come of it, never a fault of the core; without it a fault is a trap too, and nothing else may happen.
    public static int Damage(string folder, int rounds, bool native)
    {
        var random = new Random(5);
        int refused = 0,
            returned = 0,
            trapped = 0,
            wrong = 0;
        var files = new List<string>();
        foreach (string file in Directory.GetFiles(folder, native ? "*.wasm" : "*.calls.wasm"))
            if (native ? !file.EndsWith(".calls.wasm") && !file.EndsWith("glue.wasm") : true)
                files.Add(file);
        files.Sort(StringComparer.Ordinal);
#if !TRANSLATED
        byte[] glue = File.ReadAllBytes(Path.Combine(folder, "glue.wasm"));
#endif
        for (int round = 0; round < rounds; round++)
            foreach (string file in files)
            {
                byte[] bytes = File.ReadAllBytes(file);
                for (int k = random.Next(3); k >= 0; k--)
                {
                    int at = random.Next(8, bytes.Length);
                    // Often to an instruction or type of the proposal, or to a small number.
                    int kind = random.Next(4);
                    bytes[at] = (byte)(
                        kind == 0 ? 0xE0 + random.Next(7)
                        : kind == 1 ? random.Next(12)
                        : kind == 2 ? bytes[at] + random.Next(3) - 1
                        : random.Next(256)
                    );
                }
                bool check = round % 2 == 0;
                try
                {
                    var store = new Store(
                        new Limits
                        {
                            Fuel = 20000,
                            Bytes = 2 << 20,
                            Depth = 200,
                            Registers = 5000,
                        }
                    );
                    var imports = new Stacks(store).AddTo(new Imports());
#if TRANSLATED
                    Lowered.AddTo(imports);
#else
                    if (!native)
                        imports.Add("glue", new Instance(new Module(glue), imports, store));
#endif
                    imports.MissingFunctionsTrap = true;
                    var module = new Module(bytes, check);
                    var one = new Instance(module, imports, store);
                    for (int again = 0; again < 2; again++)
                        foreach (string name in module.ExportNames)
                            if (one.Export(name) is Function f)
                            {
                                try
                                {
                                    Execution call = f.Begin(
                                        new long[
                                            f.Signature.IndexOf(':') + f.Signature.Split(':')[0].Split('v').Length - 1
                                        ]
                                    );
                                    for (int i = 0; i < 100 && !call.Run(200); i++) { }
                                    call.Stop();
                                    returned++;
                                }
                                catch (WasmTrap e) when (!check || e.Kind != TrapKind.Engine)
                                {
                                    trapped++;
                                }
#if !TRANSLATED
                                if (again == 0)
                                    store.Collect();
#endif
                            }
                }
                catch (WasmTrap e) when (!check || e.Kind != TrapKind.Engine)
                {
                    refused++;
                }
                catch (Exception e)
                {
                    if (wrong++ < 5)
                        Console.WriteLine(
                            "WRONG "
                                + Path.GetFileName(file)
                                + " in round "
                                + round
                                + (check ? "" : ", not checked")
                                + ": "
                                + e
                        );
                }
            }
        Console.WriteLine(
            files.Count * rounds
                + " damaged modules: "
                + refused
                + " refused, "
                + returned
                + " calls returned, "
                + trapped
                + " trapped, "
                + wrong
                + " wrong"
        );
        return wrong;
    }

#if WASM_SWITCHING && !WASM_NO_JOIN
    // A joined module goes while a continuation stands in it, and another one comes. Gives how many went wrong.
    public static int Left(string folder)
    {
        int wrong = 0;
        void same(string what, string got, string want)
        {
            if (got == want)
                return;
            wrong++;
            Console.WriteLine("WRONG " + what + ": got " + got + ", want " + want);
        }
        string end(Action a)
        {
            try
            {
                a();
                return "";
            }
            catch (WasmTrap e)
            {
                return e.Kind + ": " + e.Message;
            }
            catch (Exception e)
            {
                return e.GetType().Name + ": " + e.Message;
            }
        }
        byte[] file(string name) => File.ReadAllBytes(Path.Combine(folder, name + ".joined"));
        var module = new Module(file("left"));
        foreach (string how in new[] { "begin", "make" })
        foreach (bool leaves in new[] { false, true })
        {
            string said = "";
            Imports imports = new Joiner()
                .AddTo(new Imports())
                .Add("game", "say", "i:", c =>
                {
                    said += c.Int(0) + " ";
                    return 0;
                })
                .Add("game", "late", "i:", c => 0);
            var one = new Instance(module, imports);
            int join(string name)
            {
                byte[] b = file(name);
                one.Memory.Write(0, b);
                return (int)one.Call("join", b.Length);
            }
            string name = "a continuation of a joined module, " + how + " " + leaves;
            int id = join("left-first");
            one.Call(how, 0);
            if (leaves)
                one.Call("leave", id);
            int second = join("left-second");
            // The new one has its place in the table, and code. Nobody keeps this call.
            one.Call("try", 0);
            if (how == "make")
                one.Call("more");
            same(name, end(() => one.Call("more")) + said, "7 ");
            // Nothing stands in the first one any more, and its code goes when the joiner looks again.
            one.Call("forget");
            one.Store.Collect();
            long used = one.Store.BytesUsed;
            one.Call("leave", second);
            same(name + ": what goes at the end", (used - one.Store.BytesUsed > (leaves ? 2500 : 1000)) + "", "True");
        }
        // C# gives the module another function while a continuation stands in code that calls the old one.
        {
            string said = "";
            Imports imports = new Joiner().AddTo(new Imports()).Add("game", "say", "i:", c => 0);
            imports.MissingFunctionsTrap = true;
            var one = new Instance(module, imports);
            var other = new Instance(new Module(file("left-late")), new Imports().Add("game", "say", "i:", c =>
                {
                    said += c.Int(0) + " ";
                    return 0;
                }), one.Store);
            one.Call("begin", 1);
            same(
                "a link while a continuation stands in the module",
                end(() => one.Link("game", other)),
                "InvalidOperationException: a continuation stands in the module"
            );
            one.Call("forget");
            same("a link when nobody has the continuation any more", end(() => one.Link("game", other)), "");
            one.Call("begin", 1);
            one.Call("more");
            same("after the link", said, "5 ");
        }
        return wrong;
    }
#endif

    // Gives how many went wrong.
    public static int Run(string folder, long steps, bool reasons = false, bool native = false)
    {
        int good = 0,
            wrong = 0;
        foreach (string file in File.ReadAllLines(Path.Combine(folder, "list.txt")))
        {
            // Little room, so that continuations that nobody has end a test when they still count. The heap of a translated module begins with more.
#if TRANSLATED
            var store = new Store(new Limits { Bytes = 128 << 20 });
#else
            var store = new Store(new Limits { Bytes = 8 << 20 });
#endif
            var stacks = new Stacks(store);
            var imports = new Imports();
            foreach (string t in new[] { "i32:i", "i64:l" })
                imports.Add("spectest", "print_" + t.Split(':')[0], t.Split(':')[1] + ":", c => 0);
            stacks.AddTo(imports);
#if TRANSLATED
            // Each module has the glue in itself, and tools/lower has translated both.
            Lowered.AddTo(imports);
#else
            if (!native)
                imports.Add(
                    "glue",
                    new Instance(new Module(File.ReadAllBytes(Path.Combine(folder, "glue.wasm"))), imports, store)
                );
#endif
            var named = new Dictionary<string, Instance>();
            foreach (string line in File.ReadAllLines(Path.Combine(folder, file)))
            {
                string[] f = line.Split('\t');
                string got = "";
                try
                {
                    if (f[0] == "module")
                    {
                        named[""] = named[f[2]] = new Instance(
                            new Module(
                                File.ReadAllBytes(Path.Combine(folder, native ? f[3].Replace(".calls", "") : f[3]))
                            ),
                            imports,
                            store
                        );
                        good++;
#if !TRANSLATED
                        if (native && Array.IndexOf(named[""].Module.ExportNames, "takes") >= 0)
                            try
                            {
                                store.Collect();
                                long used = store.BytesUsed;
                                named[""].Call("some", 1000);
                                if (store.BytesUsed - used < 200000)
                                {
                                    wrong++;
                                    Console.WriteLine("WRONG 1000 continuations count " + (store.BytesUsed - used));
                                }
                                named[""].Call("takes", 0);
                                named[""].Call("takes", store.Reference("no continuation"));
                                wrong++;
                                Console.WriteLine("WRONG " + file + ":" + f[1] + " an object of C# is a continuation");
                            }
                            catch (WasmTrap e) when (e.Kind == TrapKind.Trap)
                            {
                                good++;
                            }
#endif
                        continue;
                    }
                    if (f[0] == "invalid")
                    {
                        if (!native)
                            continue;
                        try
                        {
                            new Module(File.ReadAllBytes(Path.Combine(folder, f[3])));
                            got = "a module";
                        }
                        catch (WasmTrap e) when (e.Kind == TrapKind.Invalid)
                        {
                            got = f[0];
                            if (reasons)
                                Console.WriteLine(file + ":" + f[1] + " refused: " + e.Message);
                        }
                    }
                    else if (f[0] == "register")
                    {
                        imports.Add(f[3], named[f[2]]);
                        good++;
                        continue;
                    }
                    else
                    {
                        string[] given = f[4] == "" ? new string[0] : f[4].Split(' '),
                            expected = f[5] == "" ? new string[0] : f[5].Split(' ');
                        var arguments = new long[given.Length];
                        for (int i = 0; i < given.Length; i++)
                            arguments[i] = Value(given[i], store);
                        Execution call = named[f[2]].Begin(f[3], arguments);
                        while (!call.Run(steps)) { }
                        got = "return";
                        if (call.Results.Length != expected.Length)
                            got = call.Results.Length + " results";
                        else
                            for (int i = 0; i < expected.Length; i++)
                                if (!Same(expected[i], call.Results[i], store))
                                    got = "result " + i + ": " + call.Results[i];
                    }
                }
                catch (WasmTrap e)
                {
                    got =
                        e.Kind == TrapKind.Exception ? "exception"
#if TRANSLATED
                        : f[0] == "exception" && e.Report().Contains("lower.uncaught_exception") ? "exception"
#endif
                        : e.Kind == TrapKind.Trap ? "trap"
                        : "" + e.Kind;
                    if (got != f[0] || reasons)
                        Console.WriteLine(file + ":" + f[1] + ": " + e.Message);
                }
                if (got == f[0])
                    good++;
                else
                {
                    wrong++;
                    Console.WriteLine("WRONG " + file + ":" + f[1] + " " + f[0] + ", but " + got);
                }
            }
            stacks.Stop();
        }
        Console.WriteLine(
            "official, "
                + (steps > 1000000 ? "whole" : "slices of " + steps + " steps")
                + ": "
                + good
                + " right, "
                + wrong
                + " wrong"
        );
        return wrong;
    }
}
#endif
