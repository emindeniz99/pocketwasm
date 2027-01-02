// Branches of the core that no other test takes, one by one: branches FOLDER CELLS [memory | write]. run.sh makes the folder, test/coverage.sh says which are missing. memory: only what .NET says when it has no more, with a heap of 512 MB.
// CELLS: cells.txt, how many cells the compiler makes of programs. write: writes it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using PocketWasm;
using static Build;

static class Program
{
    static int tests,
        wrong;
    static string folder,
        list;
    static readonly List<string> made = new List<string>();

    static void Same(object got, object want, string what)
    {
        tests++;
        if (Equals(got + "", want + ""))
            return;
        wrong++;
        Console.WriteLine("WRONG " + what + ": got " + got + ", want " + want);
    }

    // What it gives, or how it ends: a trap by its kind, another exception by its name, and the message.
    static string End(Func<object> f)
    {
        try
        {
            return f() + "";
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

    static string End(Action f)
    {
        return End(() =>
        {
            f();
            return "";
        });
    }

    static void Begins(string got, string want, string what)
    {
        Same(got.StartsWith(want, StringComparison.Ordinal) ? want : got, want, what);
    }

    static Module Read(string name)
    {
        return new Module(File.ReadAllBytes(Path.Combine(folder, name + ".wasm")));
    }

    static int Main(string[] a)
    {
        folder = a[0];
        list = a[1];
        if (a.Length > 2 && a[2] == "write")
        {
            File.WriteAllText(list, Cells());
            return 0;
        }
        foreach (
            Action test in a.Length > 2
                ? new Action[] { NoMemory }
                : new Action[]
                {
                    SameCells,
                    Distant,
                    Moved,
                    ManyGlobals,
                    Edges,
                    TooMany,
                    ManyTypes,
                    Files,
                    Messages,
                    Unchecked,
                    Strange,
                    Constants,
                    Values,
                    Pieces,
                    Tables,
                    Thrown,
#if !WASM_NO_TRACES
                    Traces,
#endif
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
                    Translated,
#endif

                    Linked,
                    Prepared,
                    Grows,
                    Refused,
                    Unknown,
                    Asks,
                    MemoryOf,
                    NoRoom,
                    Reference,
#if !WASM_NO_TRACES
                    Told,
#endif
#if !WASM_NO_PAUSE
                    Waits,
                    MovesAway,
                    TwoStores,
                    Slices,
                    Later,
                    Leftover,
#if !WASM_NO_STACKS
                    OnStacks,
#endif
#endif
                    Idle,
#if !WASM_NO_STACKS
                    StacksOf,
#endif
#if !WASM_NO_LOADER
                    Kept,
#endif
#if !WASM_NO_SERVICES
                    Programs,
                    Doors,
#if !WASM_NO_FILES
                    Lies,
                    Starts,

#endif
#endif
                }
        )
            try
            {
                test();
            }
            catch (Exception e)
            {
                Same(e, "no exception", test.Method.Name);
            }
        // Faults/branches.py runs this a thousand times on the same folder.
        foreach (string one in made)
            Directory.Delete(one, true);
        Console.WriteLine(tests + " tests, " + wrong + " wrong");
        return wrong > 0 ? 1 : 0;
    }

    // ---- the compiler

    // What the compiler joins makes a module fast, and no result says that it stopped. So these are the cells of two programs, and a sum of all that is in them.
    static string Cells()
    {
        var r = new StringBuilder();
        foreach (string name in new[] { "quickjs", "lua", "joins", "far", "distant" })
        {
            Module module =
                name == "far" ? new Module(Far())
                : name == "distant" ? new Module(Jumps(40000, 40000, 40000))
                : Read(name);
            var imports = new Imports { MissingFunctionsTrap = true };
            var store = new Store(new Limits { Bytes = 1L << 30 });
            foreach (Item one in module.Imports)
                if (one.Kind == ExternKind.Memory)
                    imports.Add(one.Module, one.Name, new Memory(store, (int)one.Min, (int)Math.Min(one.Max, 65536)));
            var made = new Instance(module, imports, store);
            made.WarmUp();
            long cells = 0,
                functions = 0;
            ulong sum = 0;
            foreach (Extern one in made.Items[0])
                if (one is Function { Code: { } } f)
                {
                    functions++;
                    cells += f.Code.Length;
                    foreach (
                        long x in f
                            .Code.Concat(f.Constants ?? new long[0])
                            .Concat(new long[] { f.Given, f.Locals, f.Frame, f.Cost })
                    )
                        sum = (sum ^ (ulong)x) * 0x100000001B3;
                }
            r.Append(name + ": " + functions + " functions, " + cells + " cells, sum " + sum.ToString("x16") + "\n");
        }
        return r.ToString();
    }

    // What a plugin gets that asks for a function that the game has not.
    static void Unknown()
    {
        Module module = Read("unknown");
        Func<Imports, string, string> call = (imports, name) => End(() => new Instance(module, imports).Call(name));
        const string none = "Unlinkable: unknown import: own.tomorrow";
        Begins(call(new Imports(), "asks"), none, "nobody gives it");
        Begins(call(new Imports().AddUnknown("other"), "asks"), none, "another module has the answer");
        Same(call(new Imports().AddUnknown("own"), "tries"), Imports.NotThere, "a function that is not there");
        Same(call(new Imports().AddUnknown("own").Add("own", "there", ":i", c => 7), "asks"), 7, "one that is");
        var global = new Module(new Build().Add(2, "own", "number", 3, 0x7F, 0).Bytes());
        Begins(
            End(() => new Instance(global, new Imports().AddUnknown("own"))),
            "Unlinkable: unknown import: own.number",
            "what is no function has no answer"
        );
        // It would read the numbers wrongly.
        Begins(
            call(new Imports().AddUnknown("own").Add("own", "there", "i:", c => 7), "tries"),
            "Unlinkable: incompatible import type: own.there",
            "one of another type"
        );
        Same(
            call(new Imports { MissingFunctionsTrap = true }, "tries"),
            "Trap: nothing gives the function own.tomorrow. A plugin can ask for it first",
            "without the answer it is a trap"
        );
        var both = new Imports { MissingFunctionsTrap = true }.AddUnknown("own");
        Same(call(both, "tries"), -52, "the answer goes before the trap");
        // A game that looks before it loads a plugin hears the same.
        var other = new Instance(new Module(new Build().Type("i:i").Function(0, null).Export("f", 0, 0).Bytes()));
        Imports some = new Imports()
            .Add("own", "typed", "il:d", c => 0)
            .Add("own", "any", null, c => 0)
            .Add("own", "memory", new Memory(new Store(), 1))
            .Add("own", "table", new Table(new Store(), 'r', 1))
            .Add("own", "global", new Global(new Store(), 'i', 0, true))
            .Add("other", "f", other.Export("f"));
        foreach (
            string one in new[]
            {
                "typed il:d yes",
                "typed il: no",
                "typed yes",
                "any fff: yes",
                "memory no",
                "memory : no",
                "table no",
                "table : no",
                "global no",
                "global : no",
                "nothing no",
                "nothing : no",
            }
        )
        {
            string[] words = one.Split(' ');
            Same(
                some.CanImport("own", words[0], words.Length > 2 ? words[1] : null),
                words[^1] == "yes",
                "gives " + one
            );
        }
        string its = other.Function("f").Signature;
        Same(
            some.CanImport("other", "f", its) + " " + some.CanImport("other", "f", "l" + its),
            "True False",
            "of an instance"
        );
        Same(some.AddUnknown("own").CanImport("own", "nothing", ":"), true, "with an answer for what is not there");
        Same(both.CanImport("else", "nothing", ":"), true, "with a trap for it");
        // One of its own around each function of C#. The memory and the functions of an instance stay. A long name of a module has a length of two digits in the key.
        string seen = "";
        some.Add("twelve-chars", "g", "i:", c => 0)
            .Each(
                (names, was) =>
                {
                    seen += names[0] + "/" + names[1] + "/" + (names[2] ?? "any") + " ";
                    return was;
                }
            );
        Same(seen, "own/typed/il:d own/any/any twelve-chars/g/i: ", "each function of C#");
        // What gets other functions may get more meanwhile, and a copy keeps its own. Tiny has no copies.
        var asks = new Module(new Build().Type("", "i").Add(2, "a", "f", 0, 0).Export("f", 0, 0).Bytes());
        Imports first = new Imports().Add("a", "f", ":i", c => 1);
#if !WASM_NO_JOIN || !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        var copy = new Imports(first);
#endif
        first.Each(
            (names, was) =>
            {
                first.Add("a", "more", ":i", c => 5);
                return c => was(c) + 1;
            }
        );
        Same(
            new Instance(asks, first).Call("f") + " " + first.CanImport("a", "more"),
            "2 True",
            "a function around one"
        );
#if !WASM_NO_JOIN || !WASM_NO_SNAPSHOTS && !WASM_NO_SAVED_START
        Same(new Instance(asks, copy).Call("f") + " " + copy.CanImport("a", "more"), "1 False", "a copy");
#endif
        string refused = "";
        try
        {
            first.Each((names, was) => null);
        }
        catch (ArgumentNullException)
        {
            refused = "no function";
        }
        Same(refused + new Instance(asks, first).Call("f"), "no function2", "nothing in the place of a function");
        // What an app says of itself: the version of the package first, and a word for each part.
        string[] parts = Module.Parts.Split(' ');
        Same(
            Array.IndexOf(parts, "lower") > 0,
#if WASM_NO_LOWERED || WASM_NO_PIECES
            false,
#else
            true,
#endif
            "the words of this app: " + Module.Parts
        );
        Same(
            Array.IndexOf(parts, "join") > 0,
#if WASM_NO_JOIN
            false,
#else
            true,
#endif
            "the words of this app: " + Module.Parts
        );
        Same(
            Array.IndexOf(parts, "gc") > 0,
#if WASM_NO_GC
            false,
#else
            true,
#endif
            "the words of this app: " + Module.Parts
        );
    }

    // What C# may give for a reference to a function: one of the store's.
    static void Reference()
    {
        var one = new Instance(new Module(new Build().Type("r").Function(0, null).Export("f", 0, 0).Bytes()));
        Same(End(() => one.Call("f", 0)), "0", "none");
        Begins(End(() => one.Call("f", 99)), "Trap: not a reference ", "a number that is no function");
        // Eight bytes at the sum of a number and a constant, in one block of the memory and over the edge of two.
        var load = new Instance(
            new Module(
                new Build()
                    .Type("i", "l")
                    .Add(5, 0, 2)
                    .Function(0, null, 0x20, 0, 0x41, 8, 0x6A, 0x29, 0, 0)
                    .Export("f", 0, 0)
                    .Export("m", 2, 0)
                    .Bytes()
            )
        );
        foreach (int at in new[] { 16, 65532 })
        {
            load.Memory.WriteInt(at, 5);
            Same(load.Call("f", at - 8), 5, "a load at " + at);
        }
        // A place whose address the file does not have any more.
        byte[] short_ = Build.Join(
            new Build().Type("i", "").Add(3, 0).Add(5, 0, 1).Bytes(),
            10,
            7,
            1,
            5,
            0,
            0x20,
            0,
            0x28,
            2
        );
        Begins(End(() => new Instance(new Module(short_)).ToString()), "Malformed", "a file that ends in an address");
    }

    // A device without memory, noticed by C# that a module called, inside of C# that a module called.
    static void NoRoom()
    {
        var module = new Module(
            new Build()
                .Type()
                .Add(2, "e", "outer", 0, 0)
                .Add(2, "e", "inner", 0, 0)
                .Function(0, null, 0x10, 0)
                .Function(0, null, 0x10, 1)
                .Export("f", 0, 2)
                .Export("g", 0, 3)
                .Bytes()
        );
        foreach (string way in new[] { "call", "begin" })
        foreach (Exception what in new Exception[] { new OutOfMemoryException(), new IOException("x") })
        {
#if WASM_NO_PAUSE
            if (way == "begin")
                continue;
#endif
            Instance one = null;
            // A call of another store may begin there, and none of this one.
            var other = new Instance(
                module,
                new Imports().Add("e", "inner", ":", c => throw what).Add("e", "outer", ":", c => 0)
            );
            one = new Instance(
                module,
                new Imports()
                    .Add("e", "inner", ":", c => throw what)
                    .Add("e", "outer", ":", c =>
                    {
#if !WASM_NO_PAUSE
                        if (way == "begin")
                            other.Begin("g").Run(1000);
                        else
#endif
                            one.Call("g");
                        return 0;
                    })
            );
            Same(
                End(() => one.Call("f")).Split(':')[0],
                what is IOException ? "IOException" : "Limit",
                way + " with " + what.GetType().Name
            );
        }
    }

    // The memory that a module wants of its game.
    static void MemoryOf()
    {
        var store = new Store();
        Memory made = store.MemoryFor(
            new Module(new Build().Type().Add(2, "e", "f", 0, 0).Add(2, "e", "m", 2, 0, 3).Bytes())
        );
        Same(made.Pages, 3, "a memory as the module wants it");
        Same(store.MemoryFor(new Module(new Build().Type().Bytes())), null, "a module that wants none");
    }

#if !WASM_NO_TRACES
    static WasmTrap Trap(Action f)
    {
        try
        {
            f();
        }
        catch (WasmTrap e)
        {
            return e;
        }
        return null;
    }

    // What an error says of calls that there are not, and of functions whose code nobody has.
    static void Told()
    {
        WasmTrap none = Trap(() => new Module(new byte[] { 1 }));
        Same(none.Report(), none.Kind + ": " + none.Message + "\n", "a report without calls");
        Same(none.ToString().Contains("    at wasm:"), false, "and its text for a log");
        byte[] traps = new Build().Type().Function(0, null, 0x00).Export("f", 0, 0).Bytes();
        // Asked in the middle: the game that a module called looks at the error of another one.
        string asked = "";
        var one = new Instance(
            new Module(new Build().Type().Add(2, "e", "h", 0, 0).Function(0, null, 0x10, 0).Export("f", 0, 1).Bytes()),
            new Imports().Add("e", "h", ":", c =>
            {
                asked = Trap(() =>
                        new Instance(new Module(traps), null, c.Memory == null ? null : c.Memory.Store).Call("f")
                    )
                    .Report();
                return 0;
            })
        );
        one.Call("f");
        Same(asked.Contains("at wasm:wasm-function[0]"), true, "an error inside of a call: " + asked);
        // No room for the code: the place is where the function begins.
        var body = new List<byte>();
        for (int i = 0; i < 20000; i++)
            body.AddRange(new byte[] { 0x20, 0, 0x41, 7, 0x6A, 0x21, 0 });
        byte[] large = new Build().Type("i", "").Function(0, null, body.ToArray()).Export("f", 0, 0).Bytes();
        var small = new Instance(new Module(large), null, new Store(new Limits { Bytes = 200000 }));
        WasmTrap full = Trap(() => small.Call("f", 1));
        Same(full.Kind, TrapKind.Limit, "a store without room");
        Same(full.Calls.Contains("wasm-function[0]:0x"), true, "where the function begins: " + full.Calls);
        // A line that a name may not end.
        byte[] name = Encoding.UTF8.GetBytes("a\u2028b\u2029c\nd");
        byte[] map = Build.Join(1, name.Length + 3, 1, 0, name.Length, name),
            section = Build.Join(4, Encoding.UTF8.GetBytes("name"), map);
        byte[] named = Build.Join(traps, 0, section.Length, section);
        Same(
            Trap(() => new Instance(new Module(named)).Call("f")).Calls.Split('(')[0],
            "    at a?b?c?d ",
            "signs that begin a line"
        );
    }
#endif

    static void SameCells()
    {
        string got = Cells();
        Same(
            got,
            File.ReadAllText(list),
            "the compiler makes other cells. Fewer, or on purpose? test/Branches/run.sh write, and say why"
        );
    }

    // Functions whose variables lie before the edge of the window, over it and behind it, with instructions that would be joined where all are near.
    static byte[] Far()
    {
        var b = new Build().Type("ii", "i").Add(6, I32, 1, 0x41, 0, 0x0B).Add(5, 0, 1);
        foreach (int unused in new[] { 4060, 4084, 4090, 4200 })
        {
            object x = U(unused),
                y = U(unused + 1),
                l = U(unused + 2);
            b.Function(
                0,
                Join(2, U(unused), I32, 1, I64),
                Join(0x20, 0, 0x21, x, 0x20, 1, 0x21, y, 0x20, y, 0x21, 5, 0x20, 5, 0x21, 6), // copies
                Join(0x20, x, 0x41, 5, 0x6A, 0x21, x, 0x20, x, 0x20, y, 0x41, 2, 0x74, 0x6A, 0x21, y), // sums
                Join(0x20, x, 0x41, 4, 0x6A, 0x28, 2, 0, 0x21, 7, 0x20, y, 0x41, 2, 0x74, 0x28, 2, 0, 0x21, x), // loads
                Join(0x42, S(5L << 32), 0x21, U(unused + 2), 0x42, S((5L << 32) + 1), 0x21, l, 0x42, 1, 0x21, l), // constants
                Join(
                    0x02,
                    0x40,
                    0x20,
                    x,
                    0x20,
                    y,
                    0x48,
                    0x0D,
                    0,
                    0x20,
                    x,
                    0x41,
                    3,
                    0x71,
                    0x0D,
                    0,
                    0x20,
                    l,
                    0x50,
                    0x0D,
                    0,
                    0x0B
                ),
                Join(0x03, 0x40, 0x20, x, 0x41, 1, 0x6A, 0x22, x, 0x20, y, 0x48, 0x0D, 0, 0x0B),
                Join(0x23, 0, 0x41, 1, 0x6A, 0x24, 0, 0x20, x)
            );
        }
        return b.Bytes();
    }

    // The sum over i below n, and 5 for each odd one, and 1 for each below 3. With so many cells that do nothing before the loop, in its "if" and in it.
    static byte[] Jumps(int before, int inside, int between)
    {
        byte[] nothing(int count) => Repeat(count, 0x41, 1, 0x21, 2);
        return new Build()
            .Type("i", "i")
            .Function(
                0,
                Join(1, 2, I32),
                Join(0x20, 1, 0x41, 0, 0x48, 0x04, 0x40), // if (i < 0)
                nothing(before),
                0x0B,
                Join(0x41, 0, 0x21, 2, 0x03, 0x40), // for (;;)
                Join(0x20, 1, 0x20, 0, 0x4E, 0x04, 0x40, 0x20, 2, 0x0F, 0x0B), // if (i >= n) return sum
                Join(0x20, 1, 0x41, 1, 0x71, 0x04, 0x40, 0x20, 2, 0x41, 5, 0x6A, 0x21, 2), // if (i & 1) sum += 5
                Join(0x20, 2, 0x24, 0, nothing(inside), 0x23, 0, 0x21, 2, 0x0B),
                Join(0x20, 1, 0x41, 3, 0x48, 0x04, 0x40, 0x20, 2, 0x41, 1, 0x6A, 0x21, 2, 0x0B), // if (i < 3) sum += 1
                Join(0x20, 2, 0x24, 0, nothing(between), 0x23, 0, 0x21, 2),
                Join(0x20, 2, 0x20, 1, 0x6A, 0x21, 2, 0x20, 1, 0x41, 1, 0x6A, 0x21, 1, 0x0C, 0, 0x0B), // sum += i; i++
                0
            )
            .Add(6, I32, 1, 0x41, 0, 0x0B)
            .Export("f", 0, 0)
            .Bytes();
    }

    static void Moved()
    {
        int ran = 0;
        for (int seed = 0; seed < 1000; seed++)
        {
            string few = Shifted.Run(seed, 0);
            // A step more for many variables can be one too much.
            if (few.StartsWith("Limit", StringComparison.Ordinal))
                continue;
            ran++;
            foreach (int by in new[] { 4080, 4084, 4086, 4090 })
            {
                string many = Shifted.Run(seed, by);
                if (many != few && !many.StartsWith("Limit", StringComparison.Ordinal))
                    Same(many, few, "the program " + seed + " behind " + by + " variables");
            }
        }
        Same(ran > 700, true, "programs that ran: " + ran);
    }

    // A jump over more than 32,767 cells has another form, for those with a constant have 16 bits for the length.
    static void Distant()
    {
        const int far = 40000;
        foreach (
            var (before, inside, between) in new[]
            {
                (1, 1, 1),
                (far, 1, 1),
                (1, far, 1),
                (1, 1, far),
                (1, far / 2, far / 2),
                (far, far, far),
            }
        )
        {
            var one = new Instance(new Module(Jumps(before, inside, between)));
            string what = "jumps over " + before + ", " + inside + " and " + between + " cells";
            Same(one.Call("f", 10), 45 + 25 + 3, what);
            Same(one.Call("f", 0), 0, what + ", the first one");
        }
        // Nobody checked this one, and its function ends behind a comparison with a constant in a loop: the compiler looks at the operation behind it.
        var cut = new Module(
            new Build()
                .Type("i", "i")
                .Add(3, 0)
                .Add(10, 8, 0, 0x03, 0x40, 0x20, 0, 0x41, 5, 0x48)
                .Export("f", 0, 0)
                .Bytes(),
            false
        );
        Begins(End(() => new Instance(cut).Call("f", 1)), "Malformed: ", "a function without an end");
        // What the validator refuses is refused here too when nobody asked it.
        string runs(byte[] locals, params object[] code)
        {
            var one = new Module(new Build().Type("i", "i").Function(0, locals, code).Export("f", 0, 0).Bytes(), false);
            return End(() => new Instance(one, null, new Store(new Limits { Registers = 500 })).Call("f", 1));
        }
        Same(runs(Join(1, U(50000), I32), 0x20, 0), "Limit: more than 50,000 variables", "50,001 variables");
        Same(
            runs(Join(2, U(50001), I32, 1, 0x41), 0x20, 0),
            "Limit: more than 50,000 variables",
            "50,001 variables before one of no type"
        );
        Same(runs(Join(2, U(49998), I32, 1, I32), 0x20, 0), "Limit: call stack exhausted", "50,000 variables");
        foreach (int op in new[] { 0x20, 0x21, 0x22 })
            Same(
                runs(Join(1, 1, I32), 0x41, 1, op, 2, 0x20, 0),
                "Invalid: unknown local",
                "a variable that is not there"
            );
        Same(runs(null, 0x6A), "Invalid: type mismatch", "a sum of nothing");
        Same(
            runs(null, 0x20, 0, 0x02, 0x40, 0x1A, 0x0B, 0x20, 0),
            "Invalid: type mismatch",
            "an operand from outside of a block"
        );
        Same(
            runs(null, Repeat(5000, 0x20, 0), 0x00),
            "Limit: a function needs too many registers",
            "more operands than registers"
        );
    }

    // A cell has 12 bits for the number of a global in some instructions, and those behind have others.
    static void ManyGlobals()
    {
        const int last = 4096;
        var b = new Build()
            .Type("", "i")
            .Function(0, null, 0x23, U(last), 0x41, 5, 0x6A, 0x24, U(last), 0x23, U(last))
            .Function(0, null, 0x23, U(last), 0x41, 7, 0x6A)
            .Function(0, null, 0x23, U(last - 1), 0x41, 5, 0x6A, 0x24, U(last - 1), 0x23, U(last - 1))
            .Export("adds", 0, 0)
            .Export("reads", 0, 1)
            .Export("adds before", 0, 2);
        for (int i = 0; i <= last; i++)
            b.Add(6, I32, 1, 0x41, S(i), 0x0B);
        var one = new Instance(new Module(b.Bytes()));
        Same(one.Call("adds"), last + 5, "the global 4,096 gets a sum");
        Same(one.Call("reads"), last + 12, "and is part of one");
        Same(one.Call("adds before"), last + 4, "the one before it");
    }

    static void Edges()
    {
        // The last of 4,100 variables, in a store that translated nothing before: the first attempt finds out that they are many.
        byte[] last = new Build()
            .Type("i", "i")
            .Function(0, Join(1, U(4100), I32), 0x20, 0, 0x21, U(4100), 0x20, U(4100))
            .Export("f", 0, 0)
            .Bytes();
        Same(new Instance(new Module(last)).Call("f", 9), 9, "the variable 4,100");
        // The same when its first instruction reads one of them, each around the edge.
        for (int x = 4060; x < 4110; x++)
        for (int behind = 0; behind < 6; behind++)
        {
            byte[] first = new Build()
                .Type("i", "i")
                .Function(0, Join(1, U(x + behind), I32), 0x20, U(x), 0x20, 0, 0x6A)
                .Export("f", 0, 0)
                .Bytes();
            string said = End(() => new Instance(new Module(first)).Call("f", 9));
            if (said != "9")
                Same(said, 9, "the variable " + x + " first, of " + (x + behind + 1));
        }
        // Registers that grow are memory of the store: a call that needs all 100,000 leaves some 800,000 bytes.
        byte[] deep = new Build().Type().Function(0, Join(1, U(3000), I32), 0x10, 0).Export("f", 0, 0).Bytes();
        var grown = new Store(new Limits { Registers = 100000 });
        var grows = new Instance(new Module(deep), null, grown);
        long bytes = grown.BytesUsed;
        Begins(End(() => grows.Call("f")), "Limit: ", "a call without an end");
        bytes = grown.BytesUsed - bytes;
        Same(bytes > 700000 && bytes < 900000, true, "the bytes of registers that grew: " + bytes);
        // A number of 64 bits from a place that is a sum: in one piece of the memory, and across the edge of two.
        byte[] sum = new Build()
            .Type("i", "l")
            .Add(5, 1, 2, 2)
            .Function(0, null, 0x20, 0, 0x41, 16, 0x6A, 0x29, 0, 0)
            .Export("f", 0, 0)
            .Export("m", 2, 0)
            .Bytes();
        var summed = new Instance(new Module(sum));
        foreach (int at in new[] { 0, 8, 65520, 65524, 65528, 65532, 65535, 65536 })
        {
            summed.Memory.Write(at, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
            Same(summed.Call("f", at - 16), 0x0807060504030201, "64 bits at " + at);
        }
        // The size of a table is an instruction of two cells, and the second one is the number of the table: it can look like any instruction, such as a comparison just before a jump.
        byte[] sizes = new Build()
            .Type("i", "i")
            .Add(4, Func, 0, 1)
            .Function(0, null, 0xFC, 16, 0, 0x45, 0x04, I32, 0x41, 1, 0x05, 0x41, 2, 0x0B)
            .Export("f", 0, 0)
            .Bytes();
        var module = new Module(sizes);
        var store = new Store();
        int bad = 0;
        for (int i = 0; i < 1024; i++)
            if (new Instance(module, null, store).Call("f", 0) != 2)
                bad++;
        Same(bad, 0, "tables whose number looks like an instruction");
        // The arrays of the compiler stay for the next function, but not those of a very long one.
        var field = typeof(Store).GetField(
            "compiler",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        );
        store = new Store();
        new Instance(module, null, store).Call("f", 0);
        Same(field.GetValue(store) != null, true, "the arrays of a short function stay");
        new Instance(new Module(Jumps(70000, 1, 1)), null, store).Call("f", 0);
        Same(field.GetValue(store) == null, true, "and those of a long one go");
        store = new Store();
        new Instance(
            new Module(
                new Build()
                    .Type("i", "i")
                    .Function(0, null, Repeat(5000, 0x02, 0x40), Repeat(5000, 0x0B), 0x20, 0)
                    .Export("f", 0, 0)
                    .Bytes()
            ),
            null,
            store
        ).Call("f", 0);
        Same(field.GetValue(store) == null, true, "and those of 5,000 blocks in each other");
    }

    static void TooMany()
    {
        // 2^24 registers: 17,000 calls that each leave 1,000 results. The validator refuses a million, so without it.
        var b = new Build().Type(Types(0, I32), Types(1000, I32)).Type();
        b.Function(0, null, Repeat(1000, 0x41, 1)).Function(1, null, Repeat(17000, 0x10, 0), 0x00).Export("f", 0, 1);
        var limits = new Limits { Registers = 1 << 26, Bytes = 1L << 32 };
        Same(
            End(() => new Instance(new Module(b.Bytes(), false), null, new Store(limits)).Call("f")),
            "Limit: a function needs too many registers",
            "more registers than a call has bits for"
        );
        // 2^20 functions in a store. A call that takes over the copy before it has 20 bits for the number, so the one of the last function leaves the copy alone.
        const int all = (1 << 20) + 50;
        var many = new Build().Type().Type("i", "i");
        var bodies = new byte[(all + 1) * 3 + 4];
        U(all + 1).CopyTo(bodies, 0);
        Module[] both = new Module[2];
        byte[] count = U(all + 2),
            types = Repeat(all, 0),
            empty = Repeat(all, 2, 0, 0x0B),
            // f(x) gives x, and g(x) f(x + 0) with a copy before the call.
            own = Join(4, 0, 0x20, 0, 0x0B, 9, 1, 1, I32, 0x20, 0, 0x10, U(all), 0x0B),
            head = Join(0, 0x61, 0x73, 0x6D, 1, 0, 0, 0, 1, 9, 2, 0x60, 0, 0, 0x60, 1, I32, 1, I32);
        own[5] = (byte)(own.Length - 6);
        byte[] functions = Join(count, types, 1, 1),
            code = Join(count, empty, own),
            exports = Join(1, "g", 0, U(all + 1));
        var module = new Module(
            Join(head, 3, U(functions.Length), functions, 7, U(exports.Length), exports, 10, U(code.Length), code),
            true,
            1L << 40
        );
        var large = new Store(new Limits { Bytes = 1L << 40 });
        Same(new Instance(module, null, large).Call("g", 41), 41, "a call of the function 1,048,626");
        // A table more than its number has bits for.
        var store = new Store();
        for (int i = 1; i < 1 << 11; i++)
            new Table(store, 'r', 1);
        byte[] asks = new Build()
            .Type("i")
            .Add(4, Func, 0, 1)
            .Function(0, null, 0x20, 0, 0x20, 0, 0x11, 0, 0)
            .Export("f", 0, 0)
            .Bytes();
        Same(
            End(() => new Instance(new Module(asks), null, store).Call("f", 0)),
            "Trap: uninitialized element",
            "the table 2,047"
        );
        Same(
            End(() => new Instance(new Module(asks), null, store).Call("f", 0)),
            "Limit: too many types or tables",
            "the table 2,048"
        );
    }

    // 2^20 types in a store: more than the number of an indirect call has bits for.
    static void ManyTypes()
    {
        const int all = (1 << 20) + 1;
        const string letters = "\x7F\x7E\x7D\x7C";
        var types = new byte[all * 14];
        for (int i = 0; i < all; i++)
        {
            types[i * 14] = 0x60;
            types[i * 14 + 1] = 11;
            for (int k = 0; k < 11; k++)
                types[i * 14 + 2 + k] = (byte)letters[i >> k * 2 & 3];
        }
        byte[] section(int id, params object[] parts)
        {
            byte[] b = Join(parts);
            return Join(id, U(b.Length), b);
        }
        // Each of the two calls has one of the last types, and the 11 numbers that it takes.
        byte[] asks(int type)
        {
            byte[] body = Join(0, Arguments(type), 0x41, 0, 0x11, U(type), 0, 0x0B);
            return Join(U(body.Length), body);
        }
        byte[] Arguments(int type)
        {
            var r = new List<byte>();
            for (int k = 0; k < 11; k++)
                switch (type >> k * 2 & 3)
                {
                    case 0:
                        r.AddRange(Join(0x41, 0));
                        break;
                    case 1:
                        r.AddRange(Join(0x42, 0));
                        break;
                    case 2:
                        r.AddRange(Join(0x43, 0, 0, 0, 0));
                        break;
                    default:
                        r.AddRange(Join(0x44, 0, 0, 0, 0, 0, 0, 0, 0));
                        break;
                }
            return r.ToArray();
        }
        // The type of the two functions comes first, so that the others have the numbers from 1 on.
        byte[] file = Join(
            Join(0, 0x61, 0x73, 0x6D, 1, 0, 0, 0),
            section(1, U(all + 1), types, 0x60, 0, 0),
            section(3, 2, U(all), U(all)),
            section(4, 1, Func, 0, 1),
            section(7, 2, "before", 0, 0, "last", 0, 1),
            section(10, 2, asks(all - 3), asks(all - 1))
        );
        types = null;
        var limits = new Limits { Bytes = 1L << 40 };
        var one = new Instance(new Module(file, true, 1L << 40), null, new Store(limits));
        Same(End(() => one.Call("before")), "Trap: uninitialized element", "the type 1,048,575");
        Same(End(() => one.Call("last")), "Limit: too many types or tables", "one type more");
    }

    // ---- files that are no modules

    static void Files()
    {
        Same(
            End(() => new Module(new Build().Type(Types(0, I32), Types(1001, I32)).Bytes())),
            "Limit: more than 1000 parameters or results",
            "1,001 results"
        );
        byte[] table = new Build().Add(4, Func, 0, 1).Bytes();
        // The section says that it has a table, and the file ends there.
        Begins(
            End(() => new Module(Join(table.Take(8).ToArray(), 4, 4, 2, Func, 0, 1))),
            "Malformed: ",
            "the end before the second table"
        );
        foreach (int kind in new[] { 0x7F, 0x7E })
            Begins(
                End(() => new Module(new Build().Type().Add(2, "a", "", kind, 0).Bytes())),
#if WASM_PROPOSALS
                "",
#else
                "Malformed: ",
#endif
                "an import of the kind " + kind
            );
        // memory.discard
        byte[] discards = new Build().Type().Add(5, 0, 1).Function(0, null, 0x41, 0, 0x41, 0, 0xFC, 18, 0).Bytes();
        Begins(
            End(() => new Module(discards)),
#if WASM_NO_MEMORIES
            "Malformed: the module needs a part that WASM_NO_MEMORIES took out of this build",
#else
            "PocketWasm.Module",
#endif
            "memory.discard"
        );
        // Instructions that are none: those of the exceptions of before say how to translate them.
        for (int op = 0; op < 0x1A; op++)
            if (op > 5 && op < 0x0B && op != 8 && op != 0x0A || op > 0x15)
            {
                byte[] strange = new Build().Type().Function(0, null, op).Bytes();
                string said = End(() => new Module(strange));
                Begins(said, "Malformed: illegal opcode", "the instruction " + op);
                Same(said.Contains("--translate-to-exnref"), op < 0x0A || op > 0x17, "what it says of " + op);
            }
        Begins(End(() => new Memory(new Store(), -1)), "Limit: memory too large", "a memory below no page");
    }

    // What it says of a file that is none, to the letter: a part that is missing from this build is another matter than a mistake.
    static void Messages()
    {
        byte[] head(int version) => Join(0, 0x61, 0x73, 0x6D, version, 0, version > 9 ? 1 : 0, 0);
        void says(string want, string what, params object[] parts) =>
            Same(End(() => new Module(Join(parts))), "Malformed: " + want, what);
        string without(string part) => "the module needs a part that " + part + " took out of this build";
        const string component = "unknown binary version: a component, for ComponentFile and WASM_COMPONENTS";
        says("unknown binary version", "a version of tomorrow", head(2));
        says(component, "a component", head(13));
        says("integer representation too long", "a sixth byte", head(1), 1, 0x80, 0x80, 0x80, 0x80, 0x80, 0);
        says("integer too large", "33 bits", head(1), 1, 0x80, 0x80, 0x80, 0x80, 0x10);
        const string order = "unexpected content after last section: a section twice or in the wrong order";
        says(order, "tags behind globals", head(1), 6, 1, 0, 13, 1, 0);
        says(order, "the number of data segments behind the code", head(1), 10, 1, 0, 12, 1, 0);
        Same(
            End(() => new Module(new Build().Type().Type().Bytes(), true, 150)),
            "Limit: the module has too many parts",
            "two types with room for one"
        );
        foreach (int form in new[] { 0x40, 0x4C, 0x61 })
            says("malformed type", "the type " + form, new Build().Add(1, form, 0, 0).Bytes());
        foreach (int flag in new[] { 0x14, 0x10 })
            says("malformed limits flags", "a memory with " + flag, new Build().Add(5, flag, 0).Bytes());
#if !WASM_ATOMICS
        // With atomics the maximum that a shared one lacks is said first.
        says("malformed limits flags", "a memory with 18", new Build().Add(5, 0x12, 0).Bytes());
        const string shared = "malformed limits flags: a shared memory needs a build with WASM_ATOMICS";
        says(shared, "a shared memory", new Build().Add(5, 3, 0, 1).Bytes());
#endif
#if WASM_NO_MEMORIES
        foreach (int flag in new[] { 4, 5, 8, 13 })
            says(without("WASM_NO_MEMORIES"), "a memory with " + flag, new Build().Add(5, flag, 0, 1).Bytes());
#endif
        // A function of C# that says that it gives a function, and one that does not say so.
        byte[] gives = new Build()
            .Type("", "r")
            .Type("", "i")
            .Add(2, "h", "f", 0, 0)
            .Add(4, Func, 0, 1)
            .Function(1, null, 0x41, 0, 0x10, 0, 0x26, 0, 0x41, 0, 0x11, 1, 0)
            .Export("f", 0, 1)
            .Function(1, null, 0x41, 9)
            .Export("nine", 0, 2)
            .Bytes();
        foreach (bool isSaid in new[] { true, false })
        {
            Instance it = null;
            HostFunction host = c => it.Function("nine").Address;
            it = new Instance(new Module(gives), new Imports().Add("h", "f", isSaid ? ":r" : null, host));
            Same(
                End(() => it.Call("f")),
                isSaid
                    ? "9"
                    : "Trap: a C# function without a signature gave a number where the module wants a reference",
                "a function of C# that gives a function"
            );
        }
        const string noType =
#if WASM_NO_FUNCTION_REFERENCES
            "malformed value type";
#else
            "malformed heap type";
#endif
        byte[] type(int one) => new Build().Add(1, 0x60, 1, one, 0).Bytes();
#if !WASM_SWITCHING
        says(noType, "a value of the type 104", type(0x68));
#endif
        foreach (int one in new[] { 0x78, 0x79, 0x7A, 0x40 })
            says(noType, "a value of the type " + one, type(one));
#if WASM_NO_FUNCTION_REFERENCES
        foreach (int one in new[] { 0x6A, 0x6E, 0x77 })
            says(without("WASM_NO_GC"), "a value of the type " + one, type(one));
#if WASM_NO_EXCEPTIONS
        says(without("WASM_NO_EXCEPTIONS"), "an exception", type(0x69));
#endif
#if WASM_NO_SIMD
        says(without("WASM_NO_SIMD"), "a vector", type(0x7B));
#endif
        const string references = "WASM_NO_FUNCTION_REFERENCES";
        says(
            without(references),
            "a table with a start",
            new Build().Add(4, 0x40, 0, Func, 0, 1, 0xD0, Func, 0x0B).Bytes()
        );
        foreach (int form in new[] { 0x4D, 0x50, 0x5F })
            says(without("WASM_NO_GC"), "the type " + form, new Build().Add(1, form, 0, 0).Bytes());
#endif
        says(noType, "an import of a table with one", new Build().Add(2, "a", "b", 1, 0x40, 0, Func, 0, 1).Bytes());
        // What .NET throws in the middle of a module.
        Same(Store.Converted(new IndexOutOfRangeException(), true).Kind, TrapKind.Trap, "outside of the memory");
        Same(Store.Converted(new IndexOutOfRangeException()).Kind, TrapKind.Engine, "outside of an array of the core");
        Same(Store.Converted(new InvalidCastException(), true).Kind, TrapKind.Engine, "another mistake of the core");
        Same(Store.Converted(new OutOfMemoryException(), true).Kind, TrapKind.Limit, "no more memory");
        byte[] starts(int type, params object[] code) => new Build().Add(6, type, 0, Join(code), 0x0B).Bytes();
        says("integer too large", "a global that starts with 33 bits", starts(I32, 0x41, S(1L << 32)));
        Same(End(() => new Module(starts(I64, 0x42, S(1L << 32)))), "PocketWasm.Module", "and one that has 64");
#if WASM_PROPOSALS
        const string kinds = "malformed import kind";
#else
        const string kinds = "the module needs a proposal that is only in a build with WASM_PROPOSALS";
#endif
        foreach (int kind in new[] { 0x05, 0x7D, 0x7E, 0x7F })
            says(
                kind < 0x7E ? "malformed import kind" : kinds,
                "an import of the kind " + kind,
                new Build().Type().Add(2, "a", "b", kind, 0).Bytes()
            );
        // Instructions of parts that are missing, and flags of a load that are none.
        void body(string want, string what, params object[] code) =>
            says(want, what, new Build().Type().Add(5, 0, 1).Function(0, null, code).Bytes());
#if WASM_NO_FUNCTION_REFERENCES
        foreach (int op in new[] { 0x14, 0x15, 0xD4, 0xD5, 0xD6 })
            body(without(references), "the instruction " + op, op);
        foreach (int op in new[] { 0xD3, 0xFB })
            body(without("WASM_NO_GC"), "the instruction " + op, op);
#if WASM_NO_EXCEPTIONS
        foreach (int op in new[] { 0x08, 0x0A, 0x1F })
            body(without("WASM_NO_EXCEPTIONS"), "the instruction " + op, op);
#endif
#if WASM_NO_TAIL_CALLS
        foreach (int op in new[] { 0x12, 0x13 })
            body(without("WASM_NO_TAIL_CALLS"), "the instruction " + op, op);
#endif
#if WASM_NO_SIMD
        body(without("WASM_NO_SIMD"), "a vector", 0xFD);
#endif
        foreach (int one in new[] { 0x63, 0x64 })
            says(without(references), "a value of the type " + one, type(one));
#endif
#if !WASM_ATOMICS
        body("illegal opcode: atomic instructions need a build with WASM_ATOMICS", "an atomic one", 0xFE);
#endif
        foreach (int op in new[] { 0x16, 0x27, 0xC5, 0xD7, 0xFF })
            body("illegal opcode", "the instruction " + op, op);
        body("illegal opcode", "a number of 0xFC that is none", 0xFC, 23);
#if !WASM_PROPOSALS
        const string proposal = "the module needs a proposal that is only in a build with WASM_PROPOSALS";
        for (int op = 19; op < 23; op++)
            body(proposal, "0xFC " + op, 0xFC, op);
#endif
        body("malformed memop flags", "a load with an alignment of 2^32", 0x41, 0, 0x28, 32, 0, 0x1A);
        says(
            "unexpected end",
            "a function that ends in the middle of a load",
            new Build().Type().Add(5, 0, 1).Add(3, 0).Add(10, 5, 0, 0x41, 0, 0x28, 2).Bytes()
        );
        body("malformed block type", "a block of the type -65", 0x02, 0xBF, 0x7F, 0x0B);
#if !WASM_NO_VALIDATOR
        // The limits of the validator, which come before those of the compiler.
        string checks(byte[] locals, params object[] code) =>
            End(() => new Module(new Build().Type().Function(0, locals, code).Bytes()));
        Same(
            checks(null, Repeat((1 << 20) + 1, 0x41, 0), 0x00),
            "Limit: too many operands",
            "2^20 operands and one more"
        );
        Same(checks(Join(1, U(50001), I32)), "Limit: more than 50,000 variables", "50,001 variables");
        Same(checks(Join(2, U(uint.MaxValue), I32, 1, I32)), "Malformed: too many locals", "2^32 variables");
        Same(checks(null, 0x05), "Malformed: else without if", "else without if");
        Same(
            End(() => new Module(new Build().Type().Function(0, null, 0x02, 0x40, 0x0B).Bytes(), true, 1 << 20, -1000)),
            "Limit: too much work to check",
            "a module that takes too long to check"
        );
        // Behind the end of the code any type may stand there.
        Same(checks(null, 0x00, 0xD1, 0x1A), "PocketWasm.Module", "ref.is_null of nothing");
        Same(checks(null, 0x41, 0, 0xD1, 0x1A), "Invalid: type mismatch", "ref.is_null of a number");
#endif
        // The offset of a load has 64 bits in the file, whatever a memory has.
        byte[] nine = Repeat(9, 0xFF),
            zeros = Repeat(9, 0x80);
        body("integer too large", "an offset with 65 bits", 0x41, 0, 0x28, 2, nine, 2, 0x1A);
        body("integer representation too long", "an offset of 11 bytes", 0x41, 0, 0x28, 2, zeros, 0x80, 0, 0x1A);
#if WASM_NO_MEMORIES
        foreach (int last in new[] { 0, 1 })
        {
            byte[] wide = new Build().Type().Add(5, 0, 1).Function(0, null, 0x41, 0, 0x28, 2, nine, last, 0x1A).Bytes();
            Same(End(() => new Module(wide)), "Invalid: offset out of range", "an offset of 2^63 and more");
        }
#endif
        // A block whose type has two bytes for its number.
        var many = new Build();
        for (int i = 0; i < 300; i++)
            many.Type(
                i == 150 ? "i"
                    : i == 70 ? "ii"
                    : "",
                i == 150 || i == 70 ? "ii" : "l"
            );
        many.Type("i", "i")
            .Function(300, null, 0x20, 0, 0x02, S(150), 0x41, 2, 0x0B, 0x02, S(70), 0x41, 5, 0x6A, 0x0B, 0x6C)
            .Export("f", 0, 0);
        Same(new Instance(new Module(many.Bytes())).Call("f", 4), 28, "blocks of the types 70 and 150");
        byte[] wants = new Build().Type().Add(2, "m", "f", 0, 0).Bytes();
        Begins(
            End(() => new Instance(new Module(wants))),
            "Unlinkable: unknown import: m.f",
            "an instance without imports"
        );
    }

    // Nobody asked the validator, so the compiler has to see what it cannot translate.
    static void Unchecked()
    {
        string runs(params object[] code)
        {
            byte[] b = new Build()
                .Type("i", "i")
                .Add(4, Func, 0, 1)
                .Add(5, 0, 1)
                .Function(0, null, code)
                .Export("f", 0, 0)
                .Bytes();
            return End(() => new Instance(new Module(b, false)).Call("f", 1));
        }
        Same(
            runs(0x02, 0x40, 0x02, I32, 0x20, 0, 0x20, 0, 0x0E, 1, 0, 1, 0x0B, 0x1A, 0x0B, 0x20, 0),
            "Invalid: type mismatch",
            "a table of jumps to blocks with and without a value"
        );
    }

    // A cell with an operation that no compiler writes: nothing of the module changes.
    static void Strange()
    {
        byte[] sizes = new Build()
            .Type("i", "i")
            .Add(4, Func, 0, 1)
            .Function(0, null, 0xFC, 16, 0)
            .Export("f", 0, 0)
            .Bytes();
#if WASM_PROPOSALS
        const int above = 0x117;
#else
        const int above = 0x113;
#endif
        foreach (int op in new[] { 0x107, above })
        {
            var one = new Instance(new Module(sizes));
            Function f = one.Function("f");
            Same(f.Call(5), 1, "the size of a table");
            f.Code[0] = (byte)f.Code[0] | op << 8;
            Same(End(() => f.Call(5)), "Invalid: an operation that is not known", "the operation " + op);
        }
    }

    // The sums that a global starts with keep to their size.
    static void Constants()
    {
#if !WASM_NO_VALIDATOR
        byte[] sums = new Build()
            .Type("", "l")
            .Type("", "i")
            .Add(6, I64, 0, 0x42, S(5L << 32), 0x42, 7, 0x7C, 0x0B)
            .Add(6, I32, 0, 0x41, S(int.MaxValue), 0x41, 1, 0x6A, 0x0B)
            .Function(0, null, 0x23, 0)
            .Export("long", 0, 0)
            .Function(1, null, 0x23, 1, 0x41, 2, 0x6D)
            .Export("half", 0, 1)
            .Bytes();
        var one = new Instance(new Module(sums));
        Same(one.Call("long"), (5L << 32) + 7, "a sum of 64 bits");
        Same((int)one.Call("half"), int.MinValue / 2, "a sum that goes over 31 bits");
#endif
    }

    // ---- what C# does with a module

    // A memory of 4 GB of which nobody wrote anything takes no room.
    static void Pieces()
    {
#if !WASM_NO_PIECES
        byte[] fills = new Build()
            .Type("iii", "i")
            .Add(5, 0, U(65536))
            .Function(0, null, 0x20, 0, 0x20, 1, 0x20, 2, 0xFC, 11, 0, 0x20, 0, 0x28, 0, 0)
            .Export("fill", 0, 0)
            .Export("memory", 2, 0)
            .Bytes();
        var one = new Instance(new Module(fills), null, new Store(new Limits { Bytes = 1L << 40 }));
        Memory m = one.Memory;
        Same(m.BytesHeld, 0, "a memory without anything");
        Same(one.Call("fill", 70000, 0, 100) + " " + m.BytesHeld, "0 0", "nothing where nothing is");
        Same(
            (int)one.Call("fill", 70003, 0xAB, 9) + " " + m.BytesHeld,
            unchecked((int)0xABABABAB) + " 65536",
            "nine bytes"
        );
        string all = "";
        foreach (byte b in m.Read(70000, 16))
            all +=
                b == 0xAB ? "x"
                : b == 0 ? "."
                : "?";
        Same(all, "...xxxxxxxxx....", "and no more than those");
        Same(m.Read(65536 * 2 - 3, 65536 + 6).Length, 65542, "three pieces, of which nobody wrote to any");
        m[65536 * 3 - 1] = 7;
        ReadOnlySpan<byte> three = m.Read(65536 - 2, 65536 * 2 + 4);
        Same(three[65536 * 2 + 1] + " " + three[70003 - 65534] + " " + three.Length, "7 171 131076", "three pieces");
        m.WriteInt(-4, 12);
        Same(m.ReadInt(-4) + " " + m.ReadInt(-5), "12 3072", "the last number of 4 GB");
        const string much = "Limit: more than 2 GB at a time";
        Same(End(() => m.Read(0, int.MinValue).Length), much, "2 GB");
        Same(End(() => m.Read(0, 0x7FFFFFC8).Length), much, "one byte more than an array has");
#endif
    }

    static void Tables()
    {
        byte[] large = new Build().Add(4, Func, 0, U(300000000)).Bytes();
        Same(End(() => new Instance(new Module(large))), "Limit: table too large", "a table of 300,000,000");
        byte[] grows = new Build()
            .Type("i", "i")
            .Add(4, Func, 0, U(40000))
            .Function(0, null, 0xD0, Func, 0x20, 0, 0xFC, 15, 0)
            .Export("grow", 0, 0)
            .Bytes();
        var one = new Instance(new Module(grows));
        one.WarmUp();
        Same(one.Call("grow", 1), 40000, "a table grows");
        Same(one.Store.MaxSteps - one.Store.Fuel > 10000, true, "and the module pays for the copy");
        Same((int)one.Call("grow", 300000000), -1, "not by 300,000,000");
        // A thing of the game has a number too, and it is not that of a function.
        byte[] holds = new Build()
            .Type("e")
            .Add(4, 0x6F, 0, 1)
            .Function(0, null, 0x41, 0, 0x20, 0, 0x26, 0)
            .Export("set", 0, 0)
            .Export("table", 1, 0)
            .Bytes();
        one = new Instance(new Module(holds));
#if WASM_NO_GC
        one.Call("set", one.Function("set").Address);
#else
        one.Call("set", one.Store.Reference("mine"));
#endif
        Same(((Table)one.Export("table"))[0] == null, true, "a table of things has no functions");
    }

    static void Values()
    {
        var store = new Store();
        Same(new Table(store, 'e', 2)[1] == null, true, "a table of the game's own things gives no function");
        var fixed_ = new Global(store, 'i', 7);
        Same(End(() => fixed_.Value = 8), "Trap: the global cannot be changed", "a constant");
        Same(fixed_.Value, 7, "and it stays");
        Same(
            new Global(store, 'v', 1L << 40).Value,
            1L << 40,
            "the lower half of a vector, also where no module can have one"
        );
        Same(new Global(store, 'i', uint.MaxValue).Value, -1, "a number of 32 bits");
        // A second result that is too large.
        byte[] asks = new Build()
            .Type("", "ii")
            .Add(2, "h", "two", 0, 0)
            .Function(0, null, 0x10, 0)
            .Export("f", 0, 1)
            .Bytes();
        long second = 1L << 32;
        var one = new Instance(new Module(asks), new Imports().Add("h", "two", ":ii", c =>
            {
                c.SetResult(1, second);
                return 1;
            }));
        Same(
            End(() => one.Call("f")),
            "Trap: a C# function gave 4294967296, and the module takes 32 bits",
            "a second result with 33 bits"
        );
        second = -1;
        var results = new long[2];
        one.Function("f").Call(new long[0], results);
        Same((int)results[0] + " " + (int)results[1], "1 -1", "and one that fits");
        Same(new Store(new Limits { Fuel = 12345 }).MaxSteps, 12345, "MaxSteps");
        Same(new Store(new Limits { Fuel = long.MaxValue }).MaxSteps > 1L << 60, true, "MaxSteps without a limit");
        // A program that ends with an exception of the game.
        byte[] program = new Build()
            .Type()
            .Add(2, "h", "f", 0, 0)
            .Function(0, null, 0x10, 0)
            .Export("_start", 0, 1)
            .Bytes();
        Same(
            End(() =>
                new Instance(
                    new Module(program),
                    new Imports().Add("h", "f", ":", c => throw new InvalidCastException("mine"))
                ).Run()
            ),
            "InvalidCastException: mine",
            "Run passes an exception of the game on"
        );
    }

    // One file for an old app and a new one: asks.wat.
    static void Asks()
    {
        Module module = Read("asks");
        string seen = "";
        Func<Imports> old = () => new Imports().Add("own", "gold", ":i", c => 100);
        Func<Imports> newer = () =>
            old()
                .Add("own", "gift", "i:", c => (seen += "gift " + c.Int(0) + " ").Length)
                .Add("own", "[method]hero.fly", "ii:", c => (seen += "fly " + c.Int(1) + " ").Length)
                .Add("own", "[resource-drop]hero", "i:", c => 0)
                .Add("own", "a.b", ":", c => (seen += "point ").Length)
                .Add("own", "boss", ":i", c => 7)
                .Add("own", "[method]boss-object.hit", "i:i", c => (seen += "hit " + c.Int(0) + " ").Length)
                .Add("own", "[resource-drop]boss-object", "i:", c => (seen += "drop ").Length);
        Func<Imports, string, string> call = (imports, name) => End(() => new Instance(module, imports).Call(name));
        Same(call(old(), "asks"), 10000, "an old app says that it has one of six");
        Same(call(old(), "guarded"), 100, "and the plugin goes on without the others");
        Same(call(newer(), "asks"), 110111, "a new app has all but one");
        Same(call(newer(), "guarded") + ": " + seen, "100: gift 5 fly 2 hit 7 drop ", "and the plugin calls them");
        // It says that it asks, and calls all the same.
        const string none = "Trap: nothing gives the function own.";
        const string first = ". A plugin can ask for it first";
        Same(call(old(), "gift"), none + "gift" + first, "a call without a look at the answer");
        Same(call(old(), "point"), none + "a.b" + first, "one whose name has a point");
        Same(call(old(), "hit"), none + "[method]boss-object.hit" + first, "a method of a class that is not here");
        // Somebody gave the class another name, and what gives the object stayed.
        Same(
            call(old().Add("own", "boss", ":i", c => 7), "guarded"),
            none + "[method]boss-object.hit" + first,
            "an object of a class with another name here"
        );
        // The answer is that of the start.
        Imports later = old();
        var early = new Instance(module, later);
        later.Add("own", "gift", "i:", c => 0);
        Same(early.Call("asks"), 10000, "a function that the game gives to others later");
        // Its class is here, so somebody can have such an object, and nobody asked for hit.
        const string unknown = "Unlinkable: unknown import: own.";
        Begins(
            call(old().Add("own", "[resource-drop]boss-object", "i:", c => 0), "asks"),
            unknown + "[method]boss-object.hit",
            "a method that nobody asked for, of a class that the app has"
        );
        // What the game says itself goes before.
        Same(call(old().Add("own", "HAS-gift", ":i", c => 3), "asks"), 310000, "an answer of the game");
        Begins(
            call(newer().Add("own", "gift", "l:", c => 0), "asks"),
            "Unlinkable: incompatible import type: own.gift",
            "one of another type is no older app"
        );
        Same(call(old().AddUnknown("own"), "asks"), 10000, "the answer where what is missing gives -52");

        // PARAMETERS:RESULTS and names, all of them imports of "own".
        Func<string, Module> wants = list =>
        {
            var b = new Build();
            string[] all = list.Split(' ');
            foreach (string one in all)
                b.Type(one.Split('/')[1].Split(':')[0], one.Split('/')[1].Split(':')[1]);
            for (int i = 0; i < all.Length; i++)
                b.Add(2, "own", all[i].Split('/')[0], 0, i);
            return new Module(b.Bytes());
        };
        Func<Imports, string, string> starts = (imports, list) =>
            End(() =>
            {
                new Instance(wants(list), imports);
                return "starts";
            });
        foreach (
            string one in new[]
            {
                "HAS-gift/:i gift/: = starts",
                "gift/: HAS-gift/:i = starts",
                "HAS-gift/:i = starts",
                "HAS-gift/:i pay/: = pay",
                "gift/: = gift",
                // Asking for one thing says nothing of another one.
                "HAS-gift/:i gift/: [method]hero.fly/i: = starts",
                "HAS-gold/:i [resource-drop]hero/i: = starts",
                "HAS-gold/:i [constructor]hero/:i = [constructor]hero",
                "HAS-gold/:i [static]hero.make/:i = [static]hero.make",
                "HAS-gold/:i hero.fly/: = hero.fly",
                "[method]hero.fly/i: = [method]hero.fly",
                "[resource-drop]hero/i: = [resource-drop]hero",
                // A question of a later day, and names that only look like one.
                "HAS-gift/i:i gift/: = HAS-gift",
                "HAS-gift/: gift/: = HAS-gift",
                "HAS-gift/:l gift/: = HAS-gift",
                "has-gift/:i gift/: = has-gift",
                "THIS-HAS-gift/:i gift/: = THIS-HAS-gift",
                "[static]hero/:i = [static]hero",
                "[static]hero.fly/:i = [static]hero.fly",
                "HAS/:i = HAS",
                // By hand, for what a .wit file cannot name.
                "HAS-[method]hero.fly/:i = starts",
                "HAS-[constructor]hero/:i [constructor]hero/:i = starts",
            }
        )
        {
            string[] line = one.Split(" = ");
            Begins(starts(old(), line[0]), line[1] == "starts" ? "starts" : unknown + line[1], line[0]);
        }
        var memory = new Module(
            new Build().Type("", "i").Add(2, "own", "HAS-m", 0, 0).Add(2, "own", "m", 2, 0, 1).Bytes()
        );
        Begins(End(() => new Instance(memory, old())), unknown + "m", "only a function may be missing");
        var global = new Module(
            new Build().Type("", "").Add(2, "own", "gift", 0, 0).Add(2, "own", "HAS-gift", 3, I32, 0).Bytes()
        );
        Begins(End(() => new Instance(global, old())), unknown + "gift", "a global is no question");
        // A game that looks before it loads one hears what it gives, and samples/live-game thinks of the rest.
        Same(
            old().CanImport("own", "[method]boss-object.hit") || old().CanImport("own", "HAS-gift", ":i"),
            false,
            "what nobody gives"
        );
        // The module chooses how many are missing and how many it asks for.
        var many = new Build().Type("", "i");
        for (int i = 0; i < 2000; i++)
            many.Add(2, "own", "f" + i, 0, 0).Add(2, "own", "HAS-f" + i, 0, 0);
        var large = new Module(many.Bytes());
        var limits = new Limits { Fuel = 10000000 };
        Begins(End(() => new Instance(large, old(), new Store(limits))), "Limit: out of fuel", "a search without end");
        limits.Fuel = 1000000000;
        Same(End(() => new Instance(large, old(), new Store(limits)) + "").Length > 0, true, "2,000 questions");
        // And how long their names are, which are read and copied for each that is missing: here 400 MB of letters.
        string letters = new string('x', 200000);
        var wordy = new Build().Type("", "i");
        for (int i = 0; i < 1000; i++)
            wordy.Add(2, "own", "[method]hero.f" + i, 0, 0);
        wordy.Add(2, "own", "HAS-" + letters, 0, 0).Add(2, letters, "HAS-f", 0, 0);
        limits.Fuel = 300000000;
        Begins(
            End(() => new Instance(new Module(wordy.Bytes()), old(), new Store(limits))),
            "Limit: out of fuel",
            "names without end"
        );
    }

    static void Linked()
    {
        // Only a function may be missing.
        byte[] wants = new Build()
            .Type("", "i")
            .Add(2, "m", "g", 3, I32, 0)
            .Add(2, "m", "f", 0, 0)
            .Function(0, null, 0x10, 0, 0x23, 0, 0x6A)
            .Export("f", 0, 1)
            .Bytes();
        var module = new Module(wants);
        var imports = new Imports { MissingFunctionsTrap = true };
        Begins(End(() => new Instance(module, imports)), "Unlinkable: unknown import: m.g", "a global that is missing");
        // Link leaves an import that is no function alone.
        var store = new Store();
        imports.Add("m", "g", new Global(store, 'i', 30));
        var one = new Instance(module, imports, store);
        Begins(End(() => one.Call("f")), "Trap: nothing gives the function m.f", "before the link");
        byte[] gives = new Build().Type("", "i").Function(0, null, 0x41, 4).Export("f", 0, 0).Bytes();
        one.Link("m", new Instance(new Module(gives), null, store));
        Same(one.Call("f"), 34, "after it");
    }

    static void Prepared()
    {
        byte[] some = new Build()
            .Type("", "i")
            .Function(0, null, 0x41, 4)
            .Function(0, null, 0x10, 0)
            .Export("f", 0, 1)
            .Bytes();
        var one = new Instance(new Module(some));
        Same(
            one.WarmUp(0) + " " + one.WarmUp() + " " + one.WarmUp(0) + " " + one.Call("f"),
            "False True True 4",
            "Prepare in no time"
        );
    }

    // The registers of the store grow in a function of C# that a module calls far down in its code. That costs no steps and gives none.
    static void Grows()
    {
        byte[] calls = new Build()
            .Type()
            .Add(2, "h", "f", 0, 0)
            .Function(0, Join(1, 1, I32), Repeat(3000, 0x20, 0, 0x41, 1, 0x6A, 0x21, 0), 0x10, 0, 0x10, 0)
            .Export("calls", 0, 1)
            .Function(0, Join(1, U(3000), I32))
            .Export("large", 0, 2)
            .Function(0, null)
            .Export("nothing", 0, 3)
            .Bytes();
        Instance one = null;
        one = new Instance(new Module(calls), new Imports().Add("h", "f", ":", c =>
            {
                one.Call("large");
                return 0;
            }));
        one.WarmUp();
        var used = new List<long>();
        for (int i = 0; i < 3; i++)
        {
            one.Call("calls");
            used.Add(one.Store.MaxSteps - one.Store.Fuel);
        }
        Same(used[0] - used[1] + " " + (used[1] - used[2]), "0 0", "steps of a call in which the registers grow");
        one.Call("nothing");
        Same(one.Store.MaxSteps - one.Store.Fuel < 10, true, "steps of a function without code beside a long one");
    }

    // A module that ends itself after it got no more memory: the message says so, whatever C# called in between, and forgets it with the next call.
    static void Refused()
    {
        byte[] grows = new Build()
            .Type()
            .Add(2, "h", "f", 0, 0)
            .Add(5, 0, 1)
            .Function(0, null, 0x41, U(1000), 0x40, 0, 0x1A, 0x10, 0, 0x00)
            .Export("grows", 0, 1)
            .Function(0, null, 0x00)
            .Export("ends", 0, 2)
            .Function(0, null)
            .Export("nothing", 0, 3)
            .Bytes();
        Instance one = null;
        one = new Instance(
            new Module(grows),
            new Imports().Add("h", "f", ":", c => one.Call("nothing")),
            new Store(new Limits { Bytes = 1 << 20 })
        );
        Same(
            End(() => one.Call("grows")),
            "Trap: unreachable, after Limits.Bytes allowed no more memory",
            "the end after a refusal"
        );
        Same(End(() => one.Call("ends")), "Trap: unreachable", "and the next one");
    }

    // What nobody may do while a module runs or stands still.

    static void Idle()
    {
        const string busy = "InvalidOperationException: a module of the store is running";
        byte[] asks = new Build()
            .Type("i")
            .Add(2, "h", "f", 0, 0)
            .Function(0, null, 0x20, 0, 0x10, 0)
            .Export("f", 0, 1)
            .Function(0, null, 0x03, 0x40, 0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B)
            .Export("loop", 0, 2)
            .Bytes();
        Instance one = null;
        string said = "";
        var imports = new Imports().Add("h", "f", "i:", c =>
        {
            said = End(() => one.WarmUp());
            return 0;
        });
        one = new Instance(new Module(asks), imports);
        one.Call("f", 1);
        Same(said, busy, "Prepare from a function that the module calls");
#if !WASM_NO_PAUSE
        const string paused = "InvalidOperationException: a call into the store is paused";
        Execution first = one.Begin("loop", 1000000),
            second = one.Begin("loop", 1000);
        first.Run(100);
        Same(End(() => one.WarmUp()), paused, "Prepare while a call stands still");
        one.Store.AnyOrder = true;
        second.Run(100);
        // The second one ends, and the first one lies beside the stack.
        second.Stop();
        Same(End(() => one.WarmUp()), paused, "Prepare while a call stands apart");
        first.Stop();
        Same(one.WarmUp(), true, "and after them");
        Execution stops = null;
        one = new Instance(new Module(asks), new Imports().Add("h", "f", "i:", c =>
            {
                said = End(() => stops.Stop());
                return 0;
            }));
        stops = one.Begin("f", 1);
        Same(stops.Run(100000) + " " + said, "True " + busy, "a call that stops itself");
#endif
    }

#if !WASM_NO_PAUSE
    // ---- calls that stand still

    static Imports Ask(HostFunction ask)
    {
        return new Imports().Add("game", "ask", "i:i", ask);
    }

    static Instance WithStacks(Store store, HostFunction ask, out Stacks stacks)
    {
        stacks = new Stacks(store);
        return new Instance(Read("stacks"), stacks.AddTo(Ask(ask)), store);
    }

    static void Waits()
    {
        Pending first = null,
            again = null;
        Instance one = WithStacks(
            new Store(),
            c =>
            {
                first = c.Later();
                again = c.Later();
                return 0;
            },
            out Stacks stacks
        );
        Execution call = one.Begin("asks", 1);
        Same(call.Run(1000) + " " + (first == again), "False True", "who says twice that he waits has one answer");
        again.Done(12);
        Same(call.Run(1000) + " " + call.Result, "True 12", "and it comes");
    }

    // A call that moves away twice, first with many registers in one function and then with few in many: its place has room for the first, and has to get it for the second.
    static void MovesAway()
    {
        Instance one = WithStacks(new Store { AnyOrder = true }, c => 0, out Stacks stacks);
        foreach (int slice in new[] { 300, 700, 1300 })
        {
            Execution turns = one.Begin("turns");
            for (int i = 0; !turns.Run(slice); i++)
            {
                Execution other = one.Begin("rounds", 200);
                while (!other.Run(100)) { }
                Same(other.Result, 200, "the other one");
            }
            Same(turns.Result, 5 + 55, "a call that moves away in slices of " + slice);
        }
        // The same for a stack.
        long number = one.Call("make", 0, 20);
        Same(one.Call("resume", number) + " " + one.Call("sum"), "0 0", "a stack with 400 variables stands still");
        Same(one.Call("resume", number) + " " + one.Call("sum"), "0 12", "then below 20 calls");
        Same(one.Call("resume", number) + " " + one.Call("sum"), "1 222", "and comes to its end");
    }

    // What the device says while a function of C# runs is no matter of that function.
    static void Thrown()
    {
        byte[] asks = new Build().Type().Add(2, "h", "f", 0, 0).Function(0, null, 0x10, 0).Export("f", 0, 1).Bytes();
        Exception now = null;
        var one = new Instance(new Module(asks), new Imports().Add("h", "f", ":", c => throw now));
        foreach (bool inSlices in new[] { false, true })
        {
            Action call = () => one.Call("f");
#if !WASM_NO_PAUSE
            if (inSlices)
                call = () => one.Begin("f").Run(1000);
#endif
            now = new OutOfMemoryException();
            Same(
                End(call),
                "Limit: the device has no more memory",
                "no memory for a function of C#, in slices " + inSlices
            );
            now = new InvalidCastException("mine");
            Same(End(call), "InvalidCastException: mine", "an exception of the game, in slices " + inSlices);
        }
    }

#if !WASM_NO_TRACES
    static void Traces()
    {
        byte[] section(string name, params object[] parts)
        {
            byte[] all = Join(name, Join(parts));
            return Join(0, U(all.Length), all);
        }
        // $f ends, $g calls it, and the game's function calls $f. The names are those of a stranger.
        byte[] names = Join(4, 0, "h", 1, "a\u2028b\u2029c\nd", 2, "g", 3, ""),
            plain = new Build()
                .Type()
                .Add(2, "h", "f", 0, 0)
                .Function(0, null, 0x01, 0x00)
                .Export("f", 0, 1)
                .Function(0, null, 0x01, 0x10, 1)
                .Export("g", 0, 2)
                .Function(0, null, 0x10, 0)
                .Export("asks", 0, 3)
                .Function(0, Join(1, U(3000), I32), 0x10, 4)
                .Export("deep", 0, 4)
                .Export("game", 0, 0)
                .Bytes(),
            named = Join(plain, section("about", 1, 2, 3), section("name", 1, U(names.Length), names));
        // One that ends a call after so many of itself.
        byte[] turns = new Build()
            .Type("i")
            .Function(0, null, 0x20, 0, 0x45, 0x04, 0x40, 0x00, 0x0B, 0x20, 0, 0x41, 1, 0x6B, 0x10, 0)
            .Export("f", 0, 0)
            .Bytes();
        WasmTrap ends(Action f)
        {
            try
            {
                f();
            }
            catch (WasmTrap e)
            {
                return e;
            }
            return null;
        }
        Instance one = null;
        WasmTrap inside = null;
        string early = "";
        var imports = new Imports().Add("h", "f", ":", c =>
        {
            inside = ends(() => one.Call("f"));
            early = inside.Report();
            throw inside;
        });
        one = new Instance(new Module(named), imports, new Store(new Limits { Registers = 100000 }));
        int at = 0;
        while (named[at] != 0x01 || named[at + 1] != 0x00 || named[at + 2] != 0x0B)
            at++;
        string f = "    at a?b?c?d (wasm:wasm-function[1]:0x" + (at + 1).ToString("x") + ")\n",
            g = "    at g (wasm:wasm-function[2]:0x" + (at + 6).ToString("x") + ")\n";
        WasmTrap trap = ends(() => one.Call("g"));
        Same(trap.Calls, f + g, "the calls of a trap");
        Same(trap.ToString().EndsWith("\n" + trap.Calls), true, "and in the text of the exception");
        string report = trap.Report();
        Begins(report, "Trap: unreachable\nsteps: ", "a report");
        Same(report.EndsWith("\n" + f + g), true, "with its calls");
        Same(report.Contains("module: "), false, "a module without a name");
#if !WASM_NO_LOADER
        Module event_ = new Loader(Folder(), null).Read("event", 3, named);
        Same(
            ends(() => new Instance(event_, imports).Call("g")).Report().Contains("\nmodule: event 3\n"),
            true,
            "a module of the loader"
        );
#endif
        // Caught by C# in the middle of a call of the module: nobody knows the steps yet.
        trap = ends(() => one.Call("asks"));
        Same(early.Contains("steps: ") + " " + early.Contains("bytes: "), "False True", "a report from the middle");
        string asks = "    at wasm:wasm-function[3]:0x";
        Begins(trap.Calls, f + "    at a function of C#\n" + asks, "the calls on both sides of a function of C#");
        // A trap of a file, before any function ran.
        trap = ends(() => new Module(new byte[4]));
        Same(trap.Calls, "", "no calls");
        Same(trap.Report(), trap.Kind + ": " + trap.Message + "\n", "a report without calls");
        Same(trap.ToString().Contains(" at wasm") || trap.ToString().EndsWith("\n"), false, "a text without calls");
        // A function of the game that no module called: none ran, so there is nothing to tell but the error.
        one = new Instance(
            new Module(plain),
            new Imports().Add("h", "f", ":", c => throw new WasmTrap(TrapKind.Trap, "mine"))
        );
        Same(ends(() => one.Call("game")).Report(), "Trap: mine\n", "a report of a function of the game");
        // Both ends of a long way, and all of a short one. The place is that of the call, not of the start.
        one = new Instance(new Module(turns), null, new Store(new Limits { Depth = 500 }));
        foreach (int n in new[] { 30, 39, 40, 50, 63, 64, 100, 400 })
        {
            string[] lines = ends(() => one.Call("f", n)).Calls.Split('\n');
            Same(lines.Length - 1, n < 64 ? n + 1 : 65, "the lines of " + (n + 1) + " calls");
            Same(
                Array.Exists(lines, x => x == "    ... " + (n - 63) + " more calls"),
                n >= 64,
                "what is cut of " + (n + 1)
            );
            Same(lines[1] != lines[0] && lines[1] == lines[2], true, "the places of " + (n + 1) + " calls");
        }
        trap = ends(() => one.Call("f", 1000));
        Begins(trap.Calls, "    at wasm:wasm-function[0]:0x", "calls that are too deep");
        one = new Instance(new Module(named), imports, new Store(new Limits { Registers = 100000 }));
        // The start of a function that finds no registers, and many calls.
        trap = ends(() => one.Call("deep"));
        string calls = trap.Calls;
        Begins(calls, "    at wasm:wasm-function[4]:0x", "a function that did not begin");
        Same(calls.Split('\n').Length > 25 && calls.Length < 5000, true, "a recursion");
        Begins(calls.Split('\n')[1], "    at wasm:wasm-function[4]:0x", "the one that called it");
        // A function that cannot be translated has no cells.
        byte[] wrong_ = new Build().Type("", "i").Function(0, null, 0x6A).Export("f", 0, 0).Bytes();
        trap = ends(() => new Instance(new Module(wrong_, false)).Call("f"));
        Begins(trap.Calls, "    at wasm:wasm-function[0]:0x", "a function that nobody can translate");
        // Its cells are others now, or the limit is: the trace says less, and does not end in another trap.
        byte[] many = new Build()
            .Type()
            .Function(0, null, Repeat(300, 0x41, 1, 0x41, 2, 0x6A), 0x00)
            .Export("f", 0, 0)
            .Bytes();
        const string noPlace = "    at wasm:wasm-function[0]\n";
        var limits = new Limits();
        one = new Instance(new Module(many), null, new Store(limits));
        trap = ends(() => one.Call("f"));
        limits.Registers = 10;
        Same(trap.Calls, noPlace, "a function that is too large now");
        one = new Instance(new Module(many));
        trap = ends(() => one.Call("f"));
        Function made = one.Function("f");
        made.Code = made.Code.Concat(new long[1]).ToArray();
        Same(trap.Calls, noPlace, "a function with other cells");
#if !WASM_NO_STACKS && !WASM_NO_PAUSE
        // On a stack: the function that resumed it stands there too, and nobody wrote its code.
        one = WithStacks(new Store(), c => throw new WasmTrap(TrapKind.Trap, "mine"), out Stacks stacks);
        long number = one.Call("make", 2, 1);
        Same(ends(() => one.Call("resume", number)).Calls.Split('\n').Length > 3, true, "the calls of a stack");
#endif
    }
#endif

#if !WASM_NO_LOWERED && !WASM_NO_PIECES
    // What modules of tools/lower ask of the store. Their heap: test/Lower.
    static void Translated()
    {
        var store = new Store();
        Memory memory = store.MemoryFor(
            new Module(new Build().Type().Add(2, "m", "f", 0, 0).Add(2, "m", "m", 2, 1, 3, 5).Bytes())
        );
        Same(memory.Pages + " " + memory.Grow(3) + " " + memory.Grow(2), "3 -1 3", "a memory as a module wants it");
        Same(store.MemoryFor(new Module(new Build().Type().Bytes())) == null, true, "a module that wants none");
#if WASM_NO_FUNCTION_REFERENCES
        byte[] calls = new Build()
            .Type("r", "i")
            .Type("", "i")
            .Type("")
            .Add(2, "h", "f", 0, 2)
            .Add(4, Func, 0, 1)
            .Function(0, null, 0x41, 0, 0x20, 0, 0x26, 0, 0x41, 0, 0x11, 1, 0)
            .Export("f", 0, 1)
            .Function(1, null, 0x41, 9)
            .Export("nine", 0, 2)
            .Function(2, null, 0x10, 0)
            .Export("asks", 0, 3)
            .Bytes();
        Instance one = null;
        int given = 0;
        one = new Instance(new Module(calls), new Imports().Add("h", "f", ":", c =>
            {
                // So many that a look for those that nobody needs is due. Inside of a call it waits.
                object[] all = new object[5000];
                var references = new long[all.Length];
                for (int i = 0; i < all.Length; i++)
                    references[i] = one.Store.Reference(all[i] = new object());
                given = (int)one.Call("nine");
                for (int i = 0; i < all.Length; i++)
                    if (one.Store.Object(references[i]) != all[i])
                        given = -i;
                return 0;
            }));
        Same(one.Call("f", one.Function("nine").Address), 9, "a function that C# passes on");
        foreach (long bad in new[] { 99999, -1 })
            Same(End(() => one.Call("f", bad)), "Trap: not a reference to a function", "a number that is none: " + bad);
        Begins(End(() => one.Call("f")), "Trap: the function takes 1 arguments and got 0", "no reference");
        one.Call("asks");
        Same(given, 9, "a call from the middle of one that gave out many things");
        // Those in a table stay, and the others go when the next function begins.
        byte[] holds = new Build()
            .Type("e")
            .Add(4, 0x6F, 0, 1)
            .Function(0, null, 0x41, 0, 0x20, 0, 0x26, 0)
            .Export("put", 0, 0)
            .Bytes();
        one = new Instance(new Module(holds));
        object stays = new object();
        long kept = one.Store.Reference(stays),
            gone = 0;
        one.Call("put", kept);
        for (int i = 0; i < 3000; i++)
            gone = one.Store.Reference(new object());
        one.Call("put", kept);
        Same(one.Store.Object(kept) == stays, true, "an object in a table");
        Same(one.Store.Object(gone) == null, true, "one that nobody has");
#endif
    }
#endif

    // Calls in slices of time, and what a call that is over leaves behind.
    static void Slices()
    {
        byte[] loops = new Build()
            .Type("i", "i")
            .Function(0, null, 0x03, 0x40, 0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B, 0x41, 7)
            .Export("loop", 0, 0)
            .Bytes();
        var one = new Instance(new Module(loops));
        Execution all = one.Begin("loop", 200000);
        Same(all.RunFor(60000) + " " + all.Result, "True 7", "many slices in one call of RunFor");
        Execution endless = one.Begin("loop", -1);
        Same(endless.RunFor(3), false, "RunFor ends when its time is over");
        // One that is over is stopped, which changes nothing for the one that stands still.
        all.Stop();
        Execution next = one.Begin("loop", 1000);
        next.Run(100);
        all.Stop();
        while (!next.Run(100))
            endless.Stop();
        Same(next.Result, 7, "a call beside one that was stopped");
        Pending waits = null;
        Instance other = WithStacks(
            new Store(),
            c =>
            {
                waits = c.Later();
                return 0;
            },
            out Stacks stacks
        );
        Execution asks = other.Begin("asks", 1);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Same(
            asks.RunFor(30000) + " " + (watch.ElapsedMilliseconds < 20000),
            "False True",
            "RunFor does not wait for C#"
        );
        waits.Done(3);
        Same(asks.RunFor(30000) + " " + asks.Result, "True 3", "and goes on");
    }

    // What C# gives later, and what C# calls while one in slices stands far down.
    static void Later()
    {
        byte[] gives = new Build()
            .Type("", "r")
            .Type("", "i")
            .Add(2, "h", "f", 0, 0)
            .Add(4, Func, 0, 1)
            .Function(1, null, 0x41, 0, 0x10, 0, 0x26, 0, 0x41, 0, 0x11, 1, 0)
            .Export("f", 0, 1)
            .Function(1, null, 0x41, 9)
            .Export("nine", 0, 2)
            .Bytes();
        foreach (bool isSaid in new[] { true, false })
        {
            Pending waits = null;
            HostFunction host = c =>
            {
                waits = c.Later();
                return 0;
            };
            var it = new Instance(new Module(gives), new Imports().Add("h", "f", isSaid ? ":r" : null, host));
            Execution e = it.Begin("f");
            Same(e.Run(1000), false, "it waits for a function");
            waits.Done(it.Function("nine").Address);
            Same(
                End(() => e.Run(1000) + " " + e.Result),
                isSaid
                    ? "True 9"
                    : "Trap: a C# function without a signature gave a number where the module wants a reference",
                "a function that comes later"
            );
        }
        byte[] deep = new Build()
            .Type("i", "i")
            .Add(2, "h", "f", 0, 0)
            .Function(
                0,
                null,
                0x20,
                0,
                0x04,
                I32,
                0x20,
                0,
                0x20,
                0,
                0x41,
                1,
                0x6B,
                0x10,
                1,
                0x6A,
                0x05,
                0x41,
                5,
                0x10,
                0,
                0x0B
            )
            .Export("down", 0, 1)
            .Function(0, null, 0x20, 0, 0x41, 2, 0x6C)
            .Export("twice", 0, 2)
            .Bytes();
        Instance one = null;
        one = new Instance(
            new Module(deep),
            new Imports().Add("h", "f", "i:i", c => one.Call("twice", c.Int(0))),
            new Store(new Limits { Depth = 100 })
        );
        Execution down = one.Begin("down", 80);
        while (!down.Run(50)) { }
        Same(down.Result, 80 * 81 / 2 + 10, "C# calls the module when more than half of the depth is taken");
    }

    // The steps of the slices to come belong to a call in slices, and to no other one after it.
    static void Leftover()
    {
        byte[] fills = new Build()
            .Type("i", "i")
            .Add(2, "h", "f", 0, 0)
            .Add(5, 0, 16)
            .Function(0, null, 0x41, 0, 0x41, 1, 0x20, 0, 0xFC, 11, 0, 0x20, 0)
            .Export("fill", 0, 1)
            .Function(0, null, 0x20, 0, 0x10, 0)
            .Export("ask", 0, 2)
            .Bytes();
        var store = new Store(new Limits { Fuel = 5000 });
        long left = 0;
        var one = new Instance(new Module(fills), new Imports().Add("h", "f", "i:i", c =>
            {
#if !WASM_NO_SERVICES
                left = store.Left;
#endif
                return 0;
            }), store);
        Execution e = one.Begin("ask", 1);
        while (!e.Run(100)) { }
#if !WASM_NO_SERVICES
        Same(left > 4000 && left <= 5100, true, "a function of C# may use the slices to come: " + left);
#endif
#if !WASM_NO_SERVICES
        one.Call("ask", 1);
        Same(left > 4000 && left <= 5000, true, "a function of C# in a call without slices: " + left);
        e = one.Begin("ask", 1);
        while (!e.Run(100)) { }
#endif
        // 6,250 steps: more than a call has, and less than it had with what is left of the other one.
        Begins(End(() => one.Call("fill", 100000)), "Limit: out of fuel", "a call after one in slices");
        // The same when a module of another store calls it.
        e = one.Begin("ask", 1);
        while (!e.Run(100)) { }
        var from = new Instance(new Module(fills), new Imports().Add("h", "f", "i:i", c => one.Call("fill", 100000)));
        Begins(End(() => from.Call("ask", 1)), "Limit: out of fuel", "a call from another store after one in slices");
    }

#if !WASM_NO_STACKS
    // A stack that waits for C# gives the turn back to the function that resumed it.
    static void OnStacks()
    {
        var store = new Store();
        Pending waits = null;
        Instance large = new Instance(
            new Module(new Build().Type().Function(0, Join(1, U(3000), I32)).Export("f", 0, 0).Bytes()),
            null,
            store
        );
        bool grows = false;
        Instance one = WithStacks(
            store,
            c =>
            {
                if (grows)
                    large.Call("f");
                waits = c.Later();
                return 0;
            },
            out Stacks stacks
        );
        // The later one runs 30 instructions more until it waits, and only those cost steps.
        var steps = new List<long>();
        foreach (int function in new[] { 3, 4, 3, 4 })
        {
            Execution e = one.Begin("resume", one.Call("make", function, 1));
            Same(e.Run(100000) + " " + e.Result, "True 2", "a stack that waits");
            steps.Add(e.Steps);
            waits.Done(5);
            stacks.Stop();
        }
        Same(steps[3] - steps[2], 30, "steps until it waits, early and late in its function");
        // Who waits for any of them goes on at once when there is a result already.
        long asks = one.Call("make", 2, 1);
        Execution begins = one.Begin("resume", asks);
        begins.Run(1000);
        Execution all = one.Begin("wait", 6);
        Same(all.Run(1000) + " " + all.IsWaiting, "False True", "nothing came yet");
        waits.Done(5);
        Same(all.Run(1000) + " " + all.Result, "True 6", "it came");
        all = one.Begin("wait", 7);
        Same(all.Run(1000) + " " + all.IsDone, "True True", "it is there");
        stacks.Stop();
        // The registers get another place while C# has its turn.
        grows = true;
        long number = one.Call("make", 2, 1);
        Execution first = one.Begin("resume", number);
        Same(first.Run(100000) + " " + first.Result, "True 2", "a stack that waits when the registers have grown");
        waits.Done(8);
        Same(one.Call("resume", number) + " " + one.Call("sum"), "1 8", "and gets its result");
        // First few registers in many calls, then many in one.
        number = one.Call("make", 5, 20);
        Same(one.Call("resume", number) + " " + one.Call("sum"), "0 8", "a stack stands still below 20 calls");
        Same(one.Call("resume", number) + " " + one.Call("sum"), "0 210", "then with 400 variables");
        Same(one.Call("resume", number) + " " + one.Call("sum"), "1 222", "and comes to its end");
        // One with many operands goes on behind the variables of a function that has many too, where it did not run before.
        foreach (int many in new[] { 5000, 10000, 20000, 40000 })
        {
            store = new Store();
            stacks = new Stacks(store);
            byte[] tall = new Build()
                .Type("i")
                .Type("i", "i")
                .Type("ii", "i")
                .Type()
                .Add(2, "stacks-1", "new", 0, 2)
                .Add(2, "stacks-1", "resume", 0, 1)
                .Add(2, "stacks-1", "suspend", 0, 3)
                .Add(4, Func, 0, 1)
                .Add(9, 0, 0x41, 0, 0x0B, 1, 3)
                .Add(6, I32, 1, 0x41, 0, 0x0B)
                .Function(0, null, 0x10, 2, Repeat(20000, 0x20, 0, 0x41, 1, 0x6A), Repeat(19999, 0x6A), 0x24, 0)
                .Function(2, null, 0x20, 0, 0x20, 1, 0x10, 0)
                .Export("make", 0, 4)
                .Function(1, null, 0x20, 0, 0x10, 1)
                .Export("near", 0, 5)
                .Function(1, Join(1, U(many), I64), 0x20, 0, 0x10, 1)
                .Export("far", 0, 6)
                .Function(1, null, 0x23, 0)
                .Export("sum", 0, 7)
                .Bytes();
            var here = new Instance(new Module(tall), stacks.AddTo(new Imports()), store);
            number = here.Call("make", 0, 6);
            Same(here.Call("near", number), 0, "a stack before its operands");
            Same(
                here.Call("far", number) + " " + here.Call("sum", 0),
                "1 140000",
                "20,000 operands above " + many + " variables"
            );
        }
        Instance both = WithStacks(new Store { AnyOrder = true }, c => 0, out _);
        foreach (int slice in new[] { 300, 700, 1300 })
        {
            Execution turns = both.Begin("turns back");
            while (!turns.Run(slice))
            {
                Execution other = both.Begin("rounds", 200);
                while (!other.Run(100)) { }
            }
            Same(turns.Result, 5 + 55, "a call that moves away in slices of " + slice + ", with more registers later");
        }
    }
#endif

    // A module that C# goes on with calls one of another store, which calls the first one again. The steps go on from one to the other.
    static void TwoStores()
    {
        byte[] calls = new Build()
            .Type("i", "i")
            .Add(2, "h", "f", 0, 0)
            .Function(0, null, 0x20, 0, 0x10, 0, 0x41, 1, 0x6A)
            .Export("f", 0, 1)
            .Function(0, null, 0x03, 0x40, 0x20, 0, 0x41, 1, 0x6B, 0x22, 0, 0x0D, 0, 0x0B, 0x41, 7)
            .Export("loop", 0, 2)
            .Bytes();
        var module = new Module(calls);
        Instance a = null,
            b = null;
        a = new Instance(
            module,
            new Imports().Add("h", "f", "i:i", c => c.Int(0) > 0 ? b.Call("f", c.Int(0) - 1) : a.Call("loop", 1000))
        );
        b = new Instance(
            module,
            new Imports().Add("h", "f", "i:i", c => c.Int(0) > 0 ? a.Call("f", c.Int(0) - 1) : b.Call("loop", 1000))
        );
        foreach (int deep in new[] { 0, 1, 2, 3, 4, 5 })
        {
            long whole = a.Call("f", deep),
                used = 10000000000 - a.Store.Fuel;
            Same(whole, 8 + deep, "calls from store to store, " + deep + " deep");
            Execution e = a.Begin("f", deep);
            int slices = 1;
            while (!e.Run(500))
                slices++;
            Same(e.Result, 8 + deep, "the same in slices");
            // What another store uses is paid once.
            Same(
                Math.Abs(e.Steps - used) < 200 + deep * 200 ? "" : e.Steps + " and " + used,
                "",
                "and its steps, " + deep + " deep"
            );
        }
        // Who calls has no steps left, and neither has the one below.
        a = new Instance(
            a.Module,
            new Imports().Add("h", "f", "i:i", c => b.Call("loop", 1000000)),
            new Store(new Limits { Fuel = 5000 })
        );
        Begins(End(() => a.Call("f", 1)), "Limit: out of fuel", "steps of a store that has fewer");
    }
#endif

#if !WASM_NO_STACKS
    static void StacksOf()
    {
        var store = new Store();
        Instance one = WithStacks(store, c => 0, out Stacks stacks);
        Same(
            End(() => one.Call("make", 1, 0)),
            "Trap: indirect call type mismatch",
            "a stack of a function that takes 64 bits"
        );
        foreach (int function in new[] { 6, 7 })
            Same(
                End(() => one.Call("make", function, 0)),
                "Trap: indirect call type mismatch",
                "a stack of the function " + function
            );
        long number = one.Call("make", 0, 1);
        Same(
            End(() => one.WarmUp()),
            "InvalidOperationException: a module of the store has stacks",
            "Prepare beside a stack"
        );
        // Without garbage collection an owner changes nothing.
        Same(End(() => one.Call("own", number, 0)), "0", "an owner that is null");
        Same(End(() => one.Call("own", number + 5, 0)), "Trap: no such stack", "an owner for no stack");
        stacks.Stop();
        Same(one.WarmUp(), true, "Prepare after it");
        const string noTable = "Trap: only a module with a table can make a stack";
        var none = new Instance(Read("no-table"), stacks.AddTo(new Imports()), store);
        Same(End(() => none.Call("make")), noTable, "a module without a table");
        Same(End(() => none.Call("new", 0, 0)), noTable, "C# that calls what a module would");
    }
#endif

    // ---- files on the disk

    static string Folder()
    {
        string one = Directory.CreateDirectory(Path.Combine(folder, "f" + Guid.NewGuid().ToString("N"))).FullName;
        made.Add(one);
        return one;
    }

#if !WASM_NO_LOADER
    static void Kept()
    {
        const int windows = unchecked((int)0x80070000);
        foreach (int number in new[] { 28, windows | 39, windows | 112 })
            Same(KeptFile.IsNoRoom(new IOException("", number)), true, "no room, " + number);
        Same(
            KeptFile.IsNoRoom(new IOException("", 5)) || KeptFile.IsNoRoom(new Exception { HResult = 28 }),
            false,
            "another error"
        );
        string own = Folder();
        byte[] module = new Build().Type().Bytes();
        var loader = new Loader(own, null);
        // The check of a game may end in a trap for an older file: the game does not take that one.
        string strict = Folder();
        new Loader(strict, null).Keep("a", 5, module);
        var asks = new Loader(strict, (n, version, b) => version != 5 ? true : throw new WasmTrap(TrapKind.Trap, "no"));
        asks.Keep("a", 4, module);
        Same(asks.Find("a") != null, true, "a check that ends in a trap");
        // Names that only look like those of devices.
        foreach (string name in new[] { "lpta", "coma", "lpt", "lpt12" })
            Same(loader.Find(name) == null, true, name);
        Begins(End(() => loader.Find("lpt1")), "ArgumentException", "a printer");
        foreach (string name in new[] { "abc1", "xcom", "nul0" })
            Same(End(() => loader.Find(name)), "", name);
        // The mark of a file says whether the validator took it. This module gives nothing where it says a number.
        byte[] bad = new Build().Type("", "i").Function(0, null).Bytes();
        KeptFile.Write(Path.Combine(own, "marked.0"), 1, Loader.Checked, bad);
        KeptFile.Write(Path.Combine(own, "unmarked.0"), 1, Loader.Checked + 1, bad);
        Same((loader.Find("marked") != null) + " " + (loader.Find("unmarked") != null), "True False", "marks");
        // A newer file that the game does not take any more makes room for an older one.
        loader.Keep("b", 5, module);
        loader.Keep("b", 4, module);
        Same(new Loader(own, (n, version, b) => version != 5).Find("b") == null, true, "4 is not kept beside 5");
        new Loader(own, (n, version, b) => version != 5).Keep("b", 4, module);
        Same(
            new Loader(own, (n, version, b) => version != 5).Find("b") != null,
            true,
            "but in the place of a 5 that nobody takes"
        );
        // A check that throws says no.
        FileCheck refuses = (n, version, b) =>
            version == 6 ? true : throw new WasmTrap(TrapKind.Invalid, "not this one");
        new Loader(own, refuses).Keep("b", 6, module);
        Same(loader.Find("b") != null, true, "a check that throws takes no older file");
        // Each of the two places comes with the mark of its own file, the newer one first.
        foreach (int first in new[] { 0, 1 })
        {
            string both = Path.Combine(own, "both" + first);
            KeptFile.Write(both + "." + first, 7, 70, module);
            KeptFile.Write(both + "." + (1 - first), 6, 60, module);
            string seen = "";
            TwoPlaces.Find(both, (version, mark, b) =>
            {
                seen += version + ":" + mark + " ";
                return false;
            });
            Same(seen, "7:70 6:60 ", "two kept files");
            // Not above the last version that somebody wants.
            TwoPlaces.Write(both, 5, 50, module, (version, mark, b) => true, 6);
            seen = "";
            TwoPlaces.Find(both, (version, mark, b) =>
            {
                seen += version + " ";
                return false;
            });
            Same(seen, "5 ", "7 goes when 6 is the last");
            TwoPlaces.Write(both, 4, 40, module, (version, mark, b) => true, 5);
            Same(TwoPlaces.Find(both, (version, mark, b) => version == 4) == null, true, "4 does not come beside a 5");
        }
        // Somebody keeps a newer file in one place while this looks at the other, and the next one begins to write there. A pipe is that other place: it lets nobody read on before the newer file is there, and then has the half of one.
        if (!OperatingSystem.IsWindows())
            foreach (int kind in new[] { 0, 1, 2 })
            {
                // The third time the newer file goes to the place of the pipe, and the older one goes away.
                int first = Math.Min(kind, 1);
                string moves = Path.Combine(own, "moves" + kind);
                KeptFile.Write(moves + "." + first, 4, 0, module);
                System.Diagnostics.Process.Start("mkfifo", moves + "." + (1 - first)).WaitForExit();
                int newest = 0;
                var others = new System.Threading.Thread(() =>
                {
                    // Again and again, because Find may look again.
                    for (int i = 0; i == 0 || kind < 2 && newest == 0; i++)
                    {
                        using (
                            var pipe = new FileStream(
                                moves + "." + (1 - first),
                                FileMode.Open,
                                FileAccess.Write,
                                FileShare.ReadWrite
                            )
                        )
                        {
                            if (kind == 2)
                            {
                                File.Delete(moves + ".0");
                                File.Delete(moves + ".1");
                                KeptFile.Write(moves + ".0", 6, 0, module);
                            }
                            else if (i == 0)
                                KeptFile.Write(moves + "." + first, 6, 0, module);
                            pipe.Write(module, 0, module.Length / 2);
                        }
                        // Until Find has closed it.
                        System.Threading.Thread.Sleep(20);
                    }
                })
                {
                    IsBackground = true,
                };
                others.Start();
                TwoPlaces.Find(moves, (version, mark, b) =>
                {
                    newest = version;
                    return true;
                });
                Same(newest, 6, "a file that another process kept meanwhile, " + kind);
            }
        // An empty place is no version 0, which would be newer than one below it.
        TwoPlaces.Write(Path.Combine(own, "below"), -1, 0, module, (version, mark, b) => true, 9);
        Same(File.Exists(Path.Combine(own, "below.0")), true, "the version -1");
        // What nobody takes goes.
        string stale = Path.Combine(own, "stale");
        KeptFile.Write(stale + ".1", 9, 0, module);
        TwoPlaces.Write(stale, 3, 0, module, (version, mark, b) => false);
        Same(File.Exists(stale + ".0") + " " + File.Exists(stale + ".1"), "True False", "a file that nobody takes");
        Begins(End(() => KeptFile.Create(Path.Combine(own, "null"), null)), "NullReferenceException", "no bytes");
        Same(File.Exists(Path.Combine(own, "null")), false, "and no file");
        // A folder stands where the file goes. Nobody may read or delete it as one.
        Directory.CreateDirectory(Path.Combine(own, "a.0"));
        Directory.CreateDirectory(Path.Combine(own, "a.1"));
        Begins(
            End(() => loader.Keep("a", 1, module)),
            "UnauthorizedAccessException",
            "a folder in the place of the file"
        );
        Same(KeptFile.Delete(Path.Combine(own, "a.0")), false, "a folder is no file to delete");
        Begins(End(() => KeptFile.Delete("a\0")), "ArgumentException", "no name of a file");
        Begins(
            End(() => KeptFile.Write(Path.Combine(own, "large"), 1, 0, new byte[0x7FFFFFC7])),
            "IOException: a kept file may have up to 2 GB",
            "one that is too large"
        );
        Same(File.Exists(Path.Combine(own, "large")), false, "and no part of it is there");
    }
#endif

#if !WASM_NO_SERVICES
    // ---- programs

    static void Programs()
    {
        // The program: calls the interface, whose function f sleeps and calls the game.
        byte[] program = new Build()
                .Type()
                .Add(2, "wasi_snapshot_preview1", "f", 0, 0)
                .Add(2, "game", "g", 0, 0)
                .Add(5, 0, 1)
                .Function(0, null, 0x10, 0, 0x10, 1)
                .Export("memory", 2, 0)
                .Export("_start", 0, 2)
                .Bytes(),
            between = new Build()
                .Type()
                .Type("l")
                .Add(2, "env", "memory", 2, 0, 0)
                .Add(2, "app", "sleep", 0, 1)
                .Function(0, null, 0x42, 9, 0x10, 0)
                .Export("f", 0, 1)
                .Bytes();
        int called = 0;
        long slept = 0;
        var others = new Imports().Add("game", "g", ":", c =>
        {
            called++;
            return 0;
        });
        var services = new Services();
        Instance one = services.Start(new Module(program), new Module(between), others: others);
        Same(
            Services.Run(one) + " " + called,
            "0 1",
            "functions of the game beside those of a program, and nobody who sleeps"
        );
        services.Sleep = (c, n) => slept = n;
        Services.Run(one);
        Same(slept + " " + called, "9 2", "one who sleeps");
        // What becomes of its files at the end of a program is an error of its own only when the program has none.
        foreach (bool isRight in new[] { true, false })
        foreach (bool isDisk in new[] { true, false })
        {
            one.Store.Ended = () => throw (isDisk ? new IOException("full") : new InvalidCastException("mine"));
            string want =
                !isDisk ? "InvalidCastException: mine"
                : isRight ? "IOException: full"
                : "";
            Same(
                End(() => one.Store.End(isRight)),
                want,
                "the end of a program, right " + isRight + ", disk " + isDisk
            );
        }
    }

    // A module that calls the functions of Services as an interface does.
    static Instance Asks(Services services, long fuel = 1L << 40)
    {
        byte[] asks = new Build()
            .Type("i", "l")
            .Type("ii")
            .Type("iiiil", "i")
            .Type("il", "l")
            .Add(2, "app", "time", 0, 0)
            .Add(2, "app", "random", 0, 1)
            .Add(2, "app", "move", 0, 2)
            .Add(2, "app", "size", 0, 3)
            .Type("iiii", "i")
            .Type("i", "i")
            .Add(2, "app", "text", 0, 4)
            .Add(2, "app", "kind", 0, 5)
            .Add(5, 0, 1)
            .Function(0, null, 0x20, 0, 0x10, 0)
            .Export("time", 0, 6)
            .Function(1, null, 0x20, 0, 0x20, 1, 0x10, 1)
            .Export("random", 0, 7)
            .Function(2, null, 0x20, 0, 0x20, 1, 0x20, 2, 0x20, 3, 0x20, 4, 0x10, 2)
            .Export("move", 0, 8)
            .Function(3, null, 0x20, 0, 0x20, 1, 0x10, 3)
            .Export("size", 0, 9)
            .Function(4, null, 0x20, 0, 0x20, 1, 0x20, 2, 0x20, 3, 0x10, 4)
            .Export("door", 0, 10)
            .Function(5, null, 0x20, 0, 0x10, 5)
            .Export("ends", 0, 11)
            .Export("memory", 2, 0)
            .Bytes();
        return new Instance(new Module(asks), services.AddTo(new Imports()), new Store(new Limits { Fuel = fuel }));
    }

    static void Doors()
    {
        var services = new Services { Now = () => 5 };
        Instance one = Asks(services);
        long first = one.Call("time", 1);
        Same(one.Store.MaxSteps - one.Store.Fuel < 1000, true, "the time costs less than a file");
        Same(
            one.Call("time", 0) + " " + (first != 5) + " " + (one.Call("time", 1) >= first),
            "5 True True",
            "two clocks"
        );
        one.Call("random", 101, 66);
        ReadOnlySpan<byte> all = one.Memory.Read(100, 68);
        var words = new HashSet<int>();
        for (int i = 0; i < 16; i++)
            words.Add(BitConverter.ToInt32(all.Slice(1 + i * 4, 4)));
        // Two of 16 are the same once in 30 million times.
        Same(words.Count + " " + words.Contains(0) + " " + all[0] + " " + all[67], "16 False 0 0", "random bytes");
        // Who prints and has nobody who listens hears of it, once.
        TextWriter was = Console.Error;
        var said = new StringWriter();
        Console.SetError(said);
        try
        {
            string heard = "";
            services.Write = (stream, bytes) => heard += stream + ":" + bytes.Length;
            Same(one.Call("move", 1, 0, 3, 1, -1) + " " + heard + said, "3 1:3", "one that prints");
            services.Write = null;
            one.Call("move", 1, 0, 3, 1, -1);
            one.Call("move", 1, 0, 3, 1, -1);
        }
        finally
        {
            Console.SetError(was);
        }
        Same(
            said.ToString().Split('\n').Length + " " + said.ToString().StartsWith("PocketWasm: "),
            "2 True",
            "nobody listens"
        );
    }

#if !WASM_NO_FILES
    // What C# keeps between the calls of a file system.
    static void Starts()
    {
        string own = Folder();
        var services = new Services
        {
            Files = Read("starts"),
            Folder = own,
            MaxBytes = 1,
        };
        Instance one = Asks(services);
        string all = "";
        for (int i = 0; i < 4; i++)
            all += one.Call("time", 0);
        Same(all, "1222", "it starts again after an error, and not without one");
        string of = "IOException: the files in " + own + ": ";
        Same(End(() => services.ReadFile("a")), of + "error 9", "an error of the file system");
        const string later = "a later files.wasm wrote them. This one does not know the form, and touched nothing";
        Same(End(() => services.FileNames()), of + later, "a form of tomorrow");
        const int most = (1 << 20) + 1;
        Same(one.Call("size", 0, most) + " " + one.Call("size", 0, most + 1), "1 -51", "the limit of a program");
        // All three files count, and each once.
        string three = Folder();
        var other = new Services
        {
            Files = Read("starts"),
            Folder = three,
            MaxBytes = 1,
        };
        Instance two = Asks(other);
        two.Call("time", 0);
        Same(
            two.Call("size", 1, 600000) + " " + two.Call("size", 1, most - 1) + " " + two.Call("size", 0, 2),
            "1 1 -51",
            "a file grows to the limit, and then no other one"
        );
        Same(two.Call("size", 2, 1) + " " + two.Call("size", 2, 2), "1 -51", "nor the third one");
        // What was there before counts too.
        other.Close();
        other = new Services
        {
            Files = Read("starts"),
            Folder = three,
            MaxBytes = 1,
        };
        File.WriteAllBytes(Path.Combine(three, "files.0"), new byte[2 << 20]);
        two = Asks(other);
        Same(two.Call("size", 1, 2 << 20) + " " + two.Call("size", 1, (2 << 20) + 1), "1 -51", "a folder that is full");
        // Its files get shorter, and never longer than they are.
        Same(
            two.Call("door", 12, 0, 500, 0) + " " + new FileInfo(Path.Combine(three, "files.0")).Length,
            "500 500",
            "shorter"
        );
        Same(two.Call("door", 12, 0, 700, 0), 500, "not longer");
        other.Close();
        // The steps that each use of the door takes.
        services.Write = (stream, bytes) => { };
        services.Read = n => new byte[n];
        long steps(string name, params long[] a)
        {
            // The second time, for the first one translates the function.
            one.Call(name, a);
            one.Call(name, a);
            return one.Store.MaxSteps - one.Store.Fuel;
        }
        long none = steps("door", 6, 1, 0, 0);
        Same(steps("door", 6, 1, 0, 30000) - none, 30000, "a program pays once for what it prints");
        Same(steps("door", 5, 1, 0, 30000) - none, 30000, "and for what it reads");
        Same(steps("door", 12, 0, -1, 0) < 50000, true, "the size of a file costs less than the way to the disk");
        Same(steps("door", 12, 0, -2, 0) > 200000, true, "which costs so much");
        Same(
            steps("ends", 0) + " " + steps("ends", 1),
            steps("ends", 0) + " " + steps("ends", 0),
            "a call that goes on to its end pays for what it took"
        );
        Same(one.Call("door", 0, 2, 0, 0), 0, "no path");
        // A call that has said that it goes on to its end gets the steps for it, and others have an end where the program has.
        foreach (int isToEnd in new[] { 0, 1 })
        {
            var poor = Asks(
                new Services
                {
                    Files = Read("starts"),
                    Folder = Folder(),
                    Random = b => b.AsSpan().Fill(7),
                },
                40000
            );
            Begins(End(() => poor.Call("ends", isToEnd)), "Limit: out of fuel", "a program without steps");
            Same(poor.Memory.Read(1000, 1)[0], isToEnd * 7, "what the call did before");
        }
        // An error of the game is none of the files.
        services.Write = (stream, bytes) => throw new IOException("mine");
        Same(End(() => one.Call("door", 6, 1, 0, 1)), "IOException: mine", "the game throws");
        // The game may write more, and then the program may have that much too.
        services.WriteFile("a", new byte[4 << 20]);
        Same(new FileInfo(Path.Combine(own, "files.0")).Length, 4 << 20, "the limit is none for the game");
        services.WriteFile("a", new byte[3 << 20]);
        Same(
            one.Call("size", 0, 5 << 20) + " " + one.Call("size", 0, (5 << 20) + 1),
            "1 -51",
            "what the game wrote counts"
        );
        services.Close();
        services = new Services { Files = Read("starts"), Folder = Path.Combine(own, "none") };
        End(() => services.FileNames());
        string said = End(() => services.Flush());
        Begins(said, "IOException: the files in " + services.Folder + ": Could not find", "the error of the disk");
        try
        {
            services.Flush();
        }
        catch (IOException e)
        {
            Same(e.HResult, new DirectoryNotFoundException().HResult, "and its number");
        }
        // A disk without room, as Linux has it for tests, and a folder in the place of a file.
        string full = Folder();
        if (File.Exists("/dev/full"))
        {
            File.CreateSymbolicLink(Path.Combine(full, "files.1"), "/dev/full");
            Instance waits = Asks(
                new Services
                {
                    Files = Read("starts"),
                    Folder = full,
                    MaxBytes = 1 << 20,
                }
            );
            Same(waits.Call("size", 1, 1), -51, "a full disk");
            // The next call opens the file again.
            File.Move(Path.Combine(full, "files.1"), Path.Combine(full, "was"));
            Same(waits.Call("size", 1, 1), 1, "a disk that has room again");
        }
        full = Folder();
        Directory.CreateDirectory(Path.Combine(full, "files.0"));
        Same(
            Asks(new Services { Files = Read("starts"), Folder = full }).Call("size", 0, 1),
            -2,
            "a folder where the file goes"
        );
        Same(
            Asks(
                    new Services
                    {
                        Files = Read("starts"),
                        Folder = Folder(),
                        IsReadOnly = true,
                    }
                )
                .Call("door", 12, 2, -1, 0),
            -44,
            "no file"
        );
        // Two may read at the same time, and nobody writes then.
        string shared = Folder();
        for (int i = 0; i < 3; i++)
            File.WriteAllBytes(Path.Combine(shared, "files." + i), new byte[10]);
        foreach (int unused in new[] { 1, 2 })
        {
            one = Asks(
                new Services
                {
                    Files = Read("starts"),
                    Folder = shared,
                    IsReadOnly = true,
                }
            );
            Same(one.Call("door", 12, 0, -1, 0), 10, "one that only reads");
            Begins(End(() => one.Call("size", 0, 5)), "NotSupportedException", "and cannot write");
        }
        Same(
            Asks(new Services { Files = Read("starts"), Folder = shared }).Call("door", 12, 0, -1, 0),
            -29,
            "one that writes waits"
        );
        services = new Services { Files = Read("starts") };
        Same(Asks(services).Call("time", 0), 1, "a file system without a folder is asked too");
        // The real one takes more of the game than its own memory holds and than programs may write.
        own = Folder();
        services = new Services
        {
            Files = Read("disk"),
            Folder = own,
            MaxBytes = 1 << 20,
        };
        var large = new byte[30 << 20];
        new Random(1).NextBytes(large);
        services.WriteFile("large", large);
        services.Close();
        services = new Services
        {
            Files = Read("disk"),
            Folder = own,
            IsReadOnly = true,
        };
        Same(large.AsSpan().SequenceEqual(services.ReadFile("large")), true, "30 MB of the game come back");
        services.Close();
    }

    static void Lies()
    {
        string own = Folder();
        var services = new Services { Files = Read("files"), Folder = own };
        // The first call on a thread that ran no module.
        string said = "";
        var thread = new Thread(() => said = End(() => services.ReadFile("b").Length));
        thread.Start();
        thread.Join();
        Same(said, "1", "from a thread of its own, and a door to the memory of nobody");
        Same(
            End(() => services.ReadFile("a")),
            "IOException: a has 3000000000 bytes, and no array has so many",
            "a file of 3 GB"
        );
        Same(End(() => services.ReadFile("c").Length), "0", "a call that has its steps to the end already");
        Same(End(() => services.ReadFile("d").Length), "0", "a new file");
        services.Close();
        Same(File.Exists(Path.Combine(own, "files.0")), true, "is there");
        // What the disk refuses, by its number.
        services = new Services { Files = Read("files"), Folder = Path.Combine(own, "none") };
        int noFolder = services.ReadFile("d").Length;
        services = new Services
        {
            Files = Read("files"),
            Folder = Folder(),
            IsReadOnly = true,
        };
        int noFile = services.ReadFile("d").Length;
        Begins(
            End(() => services.WriteFile("d", new byte[1])),
            "InvalidOperationException: the services only read",
            "WriteFile of one that reads"
        );
        string taken = Folder();
        Directory.CreateDirectory(Path.Combine(taken, "files.0"));
        services = new Services { Files = Read("files"), Folder = taken };
        int refused = services.ReadFile("d").Length;
        Same(
            noFolder == noFile && noFile != refused && noFile > 1 && refused > 1,
            true,
            "numbers for errors: " + noFolder + " " + noFile + " " + refused
        );
        // What C# throws for a folder that has no name of one is no matter of a file.
        services = new Services { Files = Read("files"), Folder = "a\0b" };
        Begins(End(() => services.ReadFile("d")), "ArgumentException", "a folder with a letter that no name has");
        // Another thread, while this one is in a call.
        services = new Services { Files = Read("files"), Folder = own };
        services.Write = (stream, bytes) =>
        {
            var other = new Thread(() => said = End(() => services.ReadFile("b")));
            other.Start();
            other.Join();
        };
        services.ReadFile("e");
        Begins(said, "InvalidOperationException: another thread uses these Services now", "two threads at once");
    }
#endif
#endif

    // ---- no more memory

    static void NoMemory()
    {
        const string none = "Limit: the device has no more memory";
        // A file of 70 MB whose list of types would take 8 bytes for each of its bytes.
        var types = new byte[70 << 20];
        new byte[] { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0, 1 }.CopyTo(types, 0);
        int size = types.Length - 14;
        for (int i = 0; i < 5; i++)
            types[9 + i] = (byte)(size >> i * 7 & 127 | (i < 4 ? 128 : 0));
        int count = size - 5;
        for (int i = 0; i < 5; i++)
            types[14 + i] = (byte)(count >> i * 7 & 127 | (i < 4 ? 128 : 0));
        Same(End(() => new Module(types, true, long.MaxValue)), none, "a module whose lists do not fit");
#if !WASM_NO_LOADER
        // One of 520 MB on the disk. The exception comes to the game: a player whose file does not fit is not one who has none.
        string own = Folder(),
            path = Path.Combine(own, "large");
        using (var file = new FileStream(path + ".0", FileMode.Create))
            file.SetLength(520 << 20);
        types = null;
        Begins(End(() => new Loader(own, null).Find("large")), "OutOfMemoryException", "a kept file that does not fit");
        File.Delete(path + ".0");
#endif
    }
}
