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

    static Instance Make(Module m)
    {
        var store = new Store();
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
                new[] { "growing of a memory", "memory", "between", "parts", "browser texts", "browser garbage" }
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
