#if !WASM_NO_GC && !WASM_NO_EXCEPTIONS
using System;
using System.Collections.Generic;
using System.IO;
using WasmCore;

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

    // Gives how many went wrong.
    public static int Run(string folder, long steps, bool reasons = false)
    {
        int good = 0,
            wrong = 0;
        foreach (string file in File.ReadAllLines(Path.Combine(folder, "list.txt")))
        {
            var store = new Store(new Limits { Bytes = 8 << 20 });
            var stacks = new Stacks();
            var imports = new Imports();
            foreach (string t in new[] { "i32:i", "i64:l" })
                imports.Add("spectest", "print_" + t.Split(':')[0], t.Split(':')[1] + ":", c => 0);
            stacks.AddTo(imports);
            imports.Add(
                "glue",
                new Instance(new Module(File.ReadAllBytes(Path.Combine(folder, "glue.wasm"))), imports, store)
            );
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
                            new Module(File.ReadAllBytes(Path.Combine(folder, f[3]))),
                            imports,
                            store
                        );
                        good++;
                        continue;
                    }
                    if (f[0] == "register")
                    {
                        imports.Add(f[3], named[f[2]]);
                        good++;
                        continue;
                    }
                    string[] given = f[4] == "" ? new string[0] : f[4].Split(' '),
                        expected = f[5] == "" ? new string[0] : f[5].Split(' ');
                    var arguments = new long[given.Length];
                    for (int i = 0; i < given.Length; i++)
                        arguments[i] = Value(given[i], store);
                    Execution call = named[f[2]].Begin(f[3], arguments);
                    while (!stacks.Run(call, steps)) { }
                    got = "return";
                    if (call.Results.Length != expected.Length)
                        got = call.Results.Length + " results";
                    else
                        for (int i = 0; i < expected.Length; i++)
                            if (!Same(expected[i], call.Results[i], store))
                                got = "result " + i + ": " + call.Results[i];
                }
                catch (WasmTrap e)
                {
                    got =
                        e.Kind == TrapKind.Exception ? "exception"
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
