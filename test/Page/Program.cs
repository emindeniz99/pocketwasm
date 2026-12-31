// page FOLDER WHAT: what a module may leave behind in one call of a browser, where nothing is given back before the frame ends. All at the usual limits. FOLDER: garbage.wasm, alone.wasm. WHAT: one of the cases, or "names" for all of them.
// One run of this program is one frame, so all cases together have to fit into a page: run.sh gives each a page of its own.
using System;
using System.IO;
using PocketWasm;

static class Program
{
    static int wrong;
    static long seen;

    static long MB
    {
        get { return GC.GetTotalMemory(false) >> 20; }
    }

    static void Is(string name, bool good, string said)
    {
        wrong += good ? 0 : 1;
        Console.WriteLine((good ? "ok     " : "WRONG  ") + name + ": " + said + ", " + MB + " MB");
    }

    static string End(Action f)
    {
        try
        {
            f();
            return "works";
        }
        catch (WasmTrap e)
        {
            return e.Kind + ": " + e.Message;
        }
    }

    static Instance Make(Module m, Store store = null)
    {
        store = store ?? new Store();
        Instance i = null;
        Imports imports = new Stacks(store).AddTo(new Imports());
        imports.Add("h", "text", "ii:", c =>
        {
            seen += c.Text(0).Length;
            return 0;
        });
        imports.Add("h", "bytes", "ii:", c =>
        {
            seen += c.Bytes(0).Length;
            return 0;
        });
        imports.Add("h", "own", "i:", c =>
        {
            seen += ("score " + c.Int(0)).Length;
            return 0;
        });
        imports.Add("h", "again", ":", c => 0);
        imports.Add("h", "catches", ":", c =>
        {
            End(() => i.Call("inner"));
            return 0;
        });
        return i = new Instance(m, imports, store);
    }

    // Some memory that is really there.
    static byte[] Take(int megabytes)
    {
        var r = new byte[megabytes << 20];
        for (int i = 0; i < r.Length; i += 4096)
            r[i] = 1;
        return r;
    }

    static int Main(string[] a)
    {
        string what = a.Length > 1 ? a[1] : "";
        var garbage = new Module(File.ReadAllBytes(Path.Combine(a[0], "garbage.wasm")));
        var names = new System.Collections.Generic.List<string>(garbage.ExportNames);
        names.RemoveAll(x => !x.StartsWith("endless"));
        if (what == "names")
        {
            names.AddRange(
                new[]
                {
                    "growing of a memory",
                    "memory",
                    "between",
                    "parts",
                    "game memory",
                    "two stores",
                    "one big text",
                    "browser texts",
                    "browser garbage",
                }
            );
#if WASM_NO_PIECES
            // There it is no copy.
            names.Remove("endless bytes");
#endif
#if WASM_SWITCHING
            names.Add("endless continuations");
#endif
            Console.WriteLine(string.Join("\n", names));
            return 0;
        }
        if (what.StartsWith("endless"))
        {
            Instance i = Make(
                what == "endless continuations"
                    ? new Module(File.ReadAllBytes(Path.Combine(a[0], "switching.wasm")))
                    : garbage
            );
            long before = MB;
            string end = End(() => i.Call(what));
            Is(what, end.StartsWith("Limit: more than 256 MB of garbage") && MB - before < 300, end);
        }
        else if (what == "growing of a memory")
        {
            Instance i = Make(garbage);
            string end = End(() => i.Call(what));
#if WASM_NO_PIECES
            Is(what, end.StartsWith("Limit: more than 256 MB of garbage"), end);
#else
            Is(what, end == "works" && MB < 100, end);
#endif
        }
        else if (what == "memory")
        {
            // The pages of its memory are counted when it grows, and taken when it writes.
            Instance i = Make(garbage);
            string end = End(() => i.Call("fill"));
            Is("255 MB of memory are no garbage", end == "works" && MB > 250, end);
        }
        else if (what == "between")
        {
            Instance i = Make(garbage);
            i.Call("small");
            byte[] game = Take(400);
            string end = End(() =>
            {
                seen += i.Memory.Read(10, 200000).Length;
                i.Call("small");
            });
            Is("what the game takes between two calls does not count", end == "works", end + " " + (game.Length >> 20));
        }
        else if (what == "parts")
        {
            Execution run = Make(garbage).Function("parts").Begin();
            byte[] game = null;
            int parts = 0;
            string end = End(() =>
            {
                while (!run.Run(20000))
                    if (++parts == 2)
                        game = Take(400);
            });
            Is(
                "nor between two parts of one",
                end == "works" && parts > 3 && game != null,
                end + ", " + parts + " parts"
            );
        }
        else if (what == "game memory")
        {
            // The game itself holds 300 MB of C# memory while a call runs; the call's own garbage is tiny, so it works.
            byte[] game = Take(300);
            Instance i = Make(garbage);
            string end = End(() => i.Call("small"));
            Is(
                "300 MB of the game's own memory does not end an honest call",
                end == "works",
                end + " " + (game.Length >> 20)
            );
        }
        else if (what == "two stores")
        {
            // One store holds 255 MB of counted memory; an honest call in another store is not ended by it: each call counts from its own start.
            Instance held = Make(garbage);
            held.Call("fill");
            Instance other = Make(garbage);
            string end = End(() => other.Call("small"));
            Is("another store's 255 MB does not end an honest call", end == "works" && MB > 250, end);
            GC.KeepAlive(held);
        }
        else if (what == "one big text")
        {
            // A store the game gave room for 2 GB: one call asks C# for a 200 MB text in a single step. The look before it stops the call before the string is made, so the page does not grow by it.
            Instance i = Make(garbage, new Store(new Limits { Bytes = 2L << 30 }));
            string end = End(() => i.Call("one big text"));
            Is(
                "one 200 MB text in a call is stopped before it is made",
                end.StartsWith("Limit: more than 256 MB of garbage") && MB < 300,
                end
            );
        }
        else if (what.StartsWith("browser"))
        {
            var alone = new Module(File.ReadAllBytes(Path.Combine(a[0], "alone.wasm")));
            if (!Browser.TryUse(alone, out string why))
            {
                Is(what, false, why);
                return 1;
            }
            Instance i = Make(alone);
            string end = End(() => i.Call(what == "browser texts" ? "endless texts" : "endless garbage of the game"));
            Is(what, end.StartsWith("Limit: more than 256 MB of garbage"), end);
        }
        return wrong;
    }
}
