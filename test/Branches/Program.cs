// Branches of the core that no other test takes, one by one: branches FOLDER [memory]. run.sh makes the folder, test/coverage.sh says which are missing. memory: only what .NET says when it has no more, with a heap of 512 MB.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using WasmCore;
using static Build;

static class Program
{
    static int tests,
        wrong;
    static string folder;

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
        foreach (
            Action test in a.Length > 1
                ? new Action[] { NoMemory }
                : new Action[]
                {
                    Distant,
                    ManyGlobals,
                    TooMany,
                    ManyTypes,
                    Files,
                    Values,
                    Linked,
                    Prepared,
#if !WASM_NO_PAUSE
                    Waits,
                    MovesAway,
                    TwoStores,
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
#if !WASM_NO_FILES
                    Lies,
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
        Console.WriteLine(tests + " tests, " + wrong + " wrong");
        return wrong > 0 ? 1 : 0;
    }

    // ---- the compiler

    // A function with a jump over more than 32,767 cells has other jumps, for those with a constant have 16 bits for the length: the sum over i below n, and 5 for each odd one.
    static void Distant()
    {
        foreach (int far in new[] { 10, 40000 })
        {
            var one = new Instance(
                new Module(
                    new Build()
                        .Type("i", "i")
                        .Function(
                            0,
                            Join(1, 2, I32),
                            Join(0x20, 1, 0x41, 0, 0x48, 0x04, 0x40), // if (i < 0)
                            Repeat(far, 0x41, 1, 0x21, 2),
                            0x0B,
                            Join(0x03, 0x40, 0x20, 1, 0x20, 0, 0x4E, 0x04, 0x40, 0x20, 2, 0x0F, 0x0B), // for (;;) if (i >= n) return sum
                            Join(0x20, 1, 0x41, 1, 0x71, 0x04, 0x40, 0x20, 2, 0x41, 5, 0x6A, 0x21, 2, 0x0B), // if (i & 1) sum += 5
                            Join(0x20, 2, 0x20, 1, 0x6A, 0x21, 2, 0x20, 1, 0x41, 1, 0x6A, 0x21, 1, 0x0C, 0, 0x0B), // sum += i; i++
                            0
                        )
                        .Export("f", 0, 0)
                        .Bytes()
                )
            );
            Same(one.Call("f", 10), 45 + 25, "jumps over " + far + " cells");
            Same(one.Call("f", 0), 0, "the first jump of it");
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
            "WasmCore.Module",
#endif
            "memory.discard"
        );
        Begins(End(() => new Memory(new Store(), -1)), "Limit: memory too large", "a memory below no page");
    }

    // ---- what C# does with a module

    static void Values()
    {
        var store = new Store();
        Same(new Table(store, 'e', 2)[1] == null, true, "a table of the game's own things gives no function");
        var fixed_ = new Global(store, 'i', 7);
        Same(End(() => fixed_.Value = 8), "InvalidOperationException: the global cannot be changed", "a constant");
        Same(fixed_.Value, 7, "and it stays");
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
                c.Result(1, second);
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
        Same(new Store(new Limits { Fuel = 12345 }).MostSteps, 12345, "MostSteps");
        Same(new Store(new Limits { Fuel = long.MaxValue }).MostSteps > 1L << 60, true, "MostSteps without a limit");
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
        Same(End(() => one.Call("f")), "Trap: nothing gives the function m.f", "before the link");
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
            one.Prepare(0) + " " + one.Prepare() + " " + one.Prepare(0) + " " + one.Call("f"),
            "False True True 4",
            "Prepare in no time"
        );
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
            said = End(() => one.Prepare());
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
        Same(End(() => one.Prepare()), paused, "Prepare while a call stands still");
        one.Store.AnyOrder = true;
        second.Run(100);
        // The second one ends, and the first one lies beside the stack.
        second.Stop();
        Same(End(() => one.Prepare()), paused, "Prepare while a call stands apart");
        first.Stop();
        Same(one.Prepare(), true, "and after them");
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
                first = c.Wait();
                again = c.Wait();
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
        long number = one.Call("make", 0, 1);
        Same(
            End(() => one.Prepare()),
            "InvalidOperationException: a module of the store has stacks",
            "Prepare beside a stack"
        );
        // Without garbage collection an owner changes nothing.
        Same(End(() => one.Call("own", number, 0)), "0", "an owner that is null");
        Same(End(() => one.Call("own", number + 5, 0)), "Trap: no such stack", "an owner for no stack");
        stacks.Stop();
        Same(one.Prepare(), true, "Prepare after it");
        const string noTable = "Trap: only a module with a table can make a stack";
        var none = new Instance(Read("no-table"), stacks.AddTo(new Imports()), store);
        Same(End(() => none.Call("make")), noTable, "a module without a table");
        Same(End(() => none.Call("new", 0, 0)), noTable, "C# that calls what a module would");
    }
#endif

    // ---- files on the disk

    static string Folder()
    {
        return Directory.CreateDirectory(Path.Combine(folder, "f" + Guid.NewGuid().ToString("N"))).FullName;
    }

#if !WASM_NO_LOADER
    static void Kept()
    {
        const int windows = unchecked((int)0x80070000);
        foreach (int number in new[] { 28, windows | 39, windows | 112 })
            Same(KeptFile.IsNoRoom(new IOException("", number)), true, "no room, " + number);
        Same(KeptFile.IsNoRoom(new IOException("", 5)) || KeptFile.IsNoRoom(new Exception()), false, "another error");
        string own = Folder();
        byte[] module = new Build().Type().Bytes();
        var loader = new Loader(own, null);
        // Names that only look like those of devices.
        foreach (string name in new[] { "lpta", "coma", "lpt", "lpt12" })
            Same(loader.Find(name) == null, true, name);
        Begins(End(() => loader.Find("lpt1")), "ArgumentException", "a printer");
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

#if !WASM_NO_FILES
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
        // One of 520 MB on the disk. What is no matter of files comes to the game.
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
