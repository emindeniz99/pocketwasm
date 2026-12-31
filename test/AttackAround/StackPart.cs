// stack measure [PART OF A NAME] MODULES: how much of the thread's own stack each way takes that calls itself or goes from C# into a module and back: at two depths, so also for one turn. The same program for .NET, Mono and IL2CPP.
// stack reach NAME DEPTH MODULES: so many turns along one way, with limits that are out of the way, on the thread that it has: web.mjs asks this in a browser, where nobody can look at the stack.
// stack hold NESTING NATIVESTACK NAME MODULES: goes along one way as deep as these limits allow, on a thread with the stack that ulimit -s says, for IL2CPP does not look at the size that new Thread gets but on iOS and Windows. When that is not enough the process ends.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using PocketWasm;

static unsafe class StackPart
{
    // ---- measuring: a colour below the stack that is used, and how much of it is gone afterwards
    const int Paint = 48 << 20;
    static byte* low;

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Colour()
    {
        byte* p = stackalloc byte[Paint];
        for (int i = 0; i < Paint; i++)
            p[i] = 0xA5;
        low = p;
    }

    static long Used(Action act)
    {
        long least = long.MaxValue;
        var thread = new Thread(
            () =>
            {
                byte here;
                // The first time also makes code and tables.
                act();
                for (int round = 0; round < 3; round++)
                {
                    Colour();
                    act();
                    byte* p = low;
                    while (*p == 0xA5)
                        p++;
                    least = Math.Min(least, &here - p);
                }
            },
            64 << 20
        );
        thread.Start();
        thread.Join();
        return least;
    }

    static string End(Action act)
    {
        try
        {
            act();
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

    // ---- the ways
    sealed class Way
    {
        public string Name;
        public int Few,
            Many;

        // Makes what it needs, and gives what to do with a depth. 1 << 20 is always too deep.
        public Func<Action<int>> Make;
    }

    static string folder;
    static int nesting = new Limits().Nesting;
    static bool reach;

    static Store Fresh()
    {
        return new Store(
            reach
                ? new Limits
                {
                    Nesting = nesting,
                    Registers = 1 << 24,
                    Depth = 1 << 24,
                }
                : new Limits { Nesting = nesting }
        );
    }

    static Module Read(string name)
    {
        return new Module(File.ReadAllBytes(Path.Combine(folder, name + ".wasm")));
    }

    static Instance Turns(Module m, Store store, Func<Instance> other = null)
    {
        Instance one = null;
        var imports = new Imports();
        imports.Add("e", "back", "i:i", c => c.Caller.Call("turn", c.Int(0)));
        imports.Add("e", "back-text", "iii:i", c => one.Call(c.Text(0) == "turn" ? "text" : "", c.Int(2)));
        imports.Add("e", "other", "i:i", c => other().Call("ping", c.Int(0)));
        one = new Instance(m, imports, store);
        return one;
    }

    static readonly List<Way> ways = new List<Way>
    {
        new Way
        {
            Name = "a module and C# in turns",
            Few = 20,
            Many = 50,
            Make = () =>
            {
                Instance i = Turns(Read("turns"), Fresh());
                return n => i.Call("turn", n);
            },
        },
        new Way
        {
            Name = "the same in slices",
            Few = 20,
            Many = 50,
            Make = () =>
            {
                Instance i = Turns(Read("turns"), Fresh());
                return n =>
                {
                    Execution run = i.Begin("turn", n);
                    while (!run.Run(100)) { }
                };
            },
        },
        new Way
        {
            Name = "the same with a text",
            Few = 20,
            Many = 50,
            Make = () =>
            {
                Instance i = Turns(Read("turns"), Fresh());
                return n => i.Call("text", n);
            },
        },
        new Way
        {
            Name = "the same, and C# catches and throws again",
            Few = 20,
            Many = 50,
            Make = () =>
            {
                Instance i = null;
                var imports = new Imports { MissingFunctionsTrap = true };
                imports.Add("e", "back", "i:i", c =>
                {
                    if (c.Int(0) == 0)
                        throw new WasmTrap(TrapKind.Trap, "mine");
                    try
                    {
                        return i.Call("turn", c.Int(0));
                    }
                    catch (WasmTrap)
                    {
                        throw;
                    }
                });
                i = new Instance(Read("turns"), imports, Fresh());
                return n =>
                {
                    try
                    {
                        i.Call("turn", n);
                    }
                    catch (WasmTrap e) when (e.Message == "mine") { }
                };
            },
        },
        new Way
        {
            Name = "an exception of the module that each turn catches and throws again",
            Few = 20,
            Many = 50,
            Make = () =>
            {
                Instance i = null;
                var imports = new Imports { MissingFunctionsTrap = true };
                imports.Add("e", "back", "i:i", c => i.Call("catch", c.Int(0)));
                i = new Instance(Read("turns"), imports, Fresh());
                return n => i.Call("caught", n);
            },
        },
        new Way
        {
            Name = "two stores in turns",
            Few = 20,
            Many = 50,
            Make = () =>
            {
                Module m = Read("turns");
                Instance a = null,
                    b = null;
                a = Turns(m, Fresh(), () => b);
                b = Turns(m, Fresh(), () => a);
                return n => a.Call("ping", n);
            },
        },
        new Way
        {
            Name = "functions of a module that call each other",
            Few = 100,
            Many = 8000,
            Make = () =>
            {
                Instance i = Turns(Read("turns"), Fresh());
                return n => i.Call("deep", n);
            },
        },
        new Way
        {
            Name = "modules whose start makes the next one",
            Few = 20,
            Many = 50,
            Make = () =>
            {
                Module m = Read("starts");
                return n =>
                {
                    int left = n;
                    var store = Fresh();
                    Imports imports = new Imports();
                    imports.Add("e", "next", ":", c =>
                    {
                        if (left-- > 0)
                            new Instance(m, imports, store);
                        return 0;
                    });
                    new Instance(m, imports, store);
                };
            },
        },
        new Way
        {
            Name = "invoke of Emscripten, as pcall of Lua",
            Few = 20,
            Many = 50,
            Make = () =>
            {
                Module m = Read("invokes");
                var i = new Instance(m, new PocketWasm.Languages.Emscripten().AddTo(new Imports(), m), Fresh());
                // Exceptions of C# are what costs time here.
                return n =>
                {
                    try
                    {
                        i.Call("go", n);
                    }
                    catch (WasmTrap e) when (e.Kind == TrapKind.Exception) { }
                };
            },
        },
        new Way
        {
            Name = "a script of JZ and the game",
            Few = 20,
            Many = 50,
            Make = () =>
            {
                PocketWasm.Scripts.JzScript script = null;
                Func<object[], object> same = a => a[0];
                script = new PocketWasm.Scripts.JzScript(
                    Read("values"),
                    new Dictionary<string, Func<object[], object>>
                    {
                        ["number"] = same,
                        ["text"] = same,
                        ["list"] = same,
                        ["later"] = same,
                        ["answer"] = same,
                        ["askThen"] = same,
                        ["again"] = a => script.Call("down", a[0]),
                    },
                    new Limits
                    {
                        Fuel = 100000000,
                        Bytes = 32 << 20,
                        Nesting = nesting,
                    }
                );
                return n => script.Call("down", (double)n);
            },
        },
#if WASM_COMPILED
        Compiled("small"),
        Compiled("long"),
        Compiled("stores"),
        Compiled("tree"),
        Compiled("many"),
        Compiled("wide"),
        Compiled("doubles"),
        Compiled("longs"),
        Compiled("calls"),
        Compiled("jumps"),
        Compiled("table"),
        Compiled("turn"),
        Compiled("both"),
#endif
    };

#if WASM_COMPILED
    // Functions of frames.py as C#. NativeStack says how much of the stack they may take.
    static Way Compiled(string function)
    {
        return new Way
        {
            Name = "compiled: " + function,
            Few = 20,
            Many = 60,
            Make = () =>
            {
                Module m = Read("frames");
                // A build without optimization interprets them.
                if (!Frames.Attach(m))
                    interpreted = ", interpreted";
                Instance i = null;
                var imports = new Imports();
                imports.Add("e", "back", "i:i", c => i.Call("turn", c.Int(0)));
                i = new Instance(
                    m,
                    imports,
                    new Store(
                        reach
                            ? new Limits
                            {
                                NativeStack = native,
                                Nesting = nesting,
                                Depth = 1 << 24,
                                Registers = 1 << 24,
                            }
                            : new Limits { NativeStack = native, Nesting = nesting }
                    )
                );
                var arguments = new long[function == "wide" ? 60 : 1];
                return n =>
                {
                    arguments[0] = n;
                    i.Call(function, arguments);
                };
            },
        };
    }

    static int native = new Limits().NativeStack;
#endif
    static string interpreted = "";

    // Things that go only so deep as they are.
    static IEnumerable<(string, Action)> Flat()
    {
        byte[] quick = File.ReadAllBytes(Path.Combine(folder, "quickjs.wasm")),
            turns = File.ReadAllBytes(Path.Combine(folder, "turns.wasm"));
        yield return ("nothing", () => { });
        yield return ("reading and checking QuickJS", () => new Module(quick));
        Module q = new Module(quick);
        yield return ("QuickJS starts, all its functions compiled", () =>
        {
            var i = new Instance(q, new Imports { MissingFunctionsTrap = true });
            while (!i.WarmUp()) { }
        });
        Instance one = Turns(Read("turns"), Fresh());
        yield return ("a call", () => one.Call("turn", 0));
        yield return ("a call that traps", () => End(() => one.Call("trap")));
        byte[] file = File.ReadAllBytes(Path.Combine(folder, "deep.wasm"));
        yield return ("reading 10,000 blocks, sums and constants in each other", () => new Module(file));
        var deep = new Instance(new Module(file), null, new Store(new Limits { Bytes = 16 << 20 }));
        yield return ("going through them", () => deep.Call("blocks"));
        yield return ("a list of 100,000 objects, and collections", () => deep.Call("list"));
        yield return ("garbage beside it", () => deep.Call("garbage"));
        var saved = new Instance(
            new Module(File.ReadAllBytes(Path.Combine(folder, "starts.wasm"))),
            new Imports { MissingFunctionsTrap = false }.Add("e", "next", ":", c => 0)
        );
        yield return ("saving and restoring a state", () => saved.Restore(saved.Save()));
        yield return ("a damaged file", () => End(() => new Module(turns.Take(200).ToArray())));
    }

    static int Measure(string part)
    {
        Console.WriteLine("bytes\tone turn\tway");
        foreach (var one in part == "" ? Flat() : new (string, Action)[0])
            Console.WriteLine(Used(one.Item2) + "\t\t" + one.Item1);
        foreach (Way w in ways.Where(x => x.Name.Contains(part)))
        {
            Action<int> act = w.Make();
            long few = Used(() => act(w.Few)),
                many = Used(() => act(w.Many));
            string end = "";
            // A script takes no more calls after a limit, so each time a new one.
            long all = Used(() => end = End(() => w.Make()(1 << 20)));
            Console.WriteLine(
                all
                    + "\t"
                    + ((many - few) / (double)(w.Many - w.Few)).ToString("F0")
                    + "\t"
                    + w.Name
                    + interpreted
                    + ", as deep as it goes: "
                    + end
            );
        }
        return 0;
    }

    static int Hold(string name)
    {
        Way w = ways.First(x => x.Name == name);
        Action<int> act = w.Make();
        string end = null;
#if WEB
        Console.WriteLine("HELD " + End(() => act(1 << 20)));
        return 0;
#else
        // Mono takes 1 MB when it gets no size. IL2CPP for Linux does not look at it.
        var thread = new Thread(
            () => end = End(() => act(1 << 20)),
            int.Parse(Environment.GetEnvironmentVariable("HOLD") ?? "0") << 10
        );
        thread.Start();
        thread.Join();
        Console.WriteLine("HELD " + end + interpreted);
        return 0;
#endif
    }

    static int Reach(string name, int depth)
    {
        reach = true;
        nesting = int.MaxValue >> 1;
#if WASM_COMPILED
        native = int.MaxValue;
#endif
        Way w = ways.First(x => x.Name == name);
        Action<int> act = w.Make();
        Console.WriteLine("REACHED " + End(() => act(depth)));
        return 0;
    }

    static int Main(string[] a)
    {
        folder = a[a.Length - 1];
        if (a[0] == "reach")
            return Reach(a[1], int.Parse(a[2]));
        if (a[0] == "hold")
        {
            // 0: the usual ones.
            if (a[1] != "0")
                nesting = int.Parse(a[1]);
#if WASM_COMPILED
            if (a[2] != "0")
                native = int.Parse(a[2]);
#endif
        }
        if (a[0] == "names")
        {
            foreach (Way w in ways)
                Console.WriteLine(w.Name);
            return 0;
        }
        return a[0] == "hold" ? Hold(a[3]) : Measure(a.Length > 2 ? a[1] : "");
    }
}
