#if !WASM_NO_JOIN
// What an app has for years of a module that makes others while it runs: docs/doors.md, "wasm". Program.cs has the first tests of it, Joins.
using System;
using System.Collections.Generic;
using PocketWasm;
using static Build;

static class JoinDoor
{
    static Action<bool, string> check;

    // join(at, length), leave(id) and call(i, x), which calls place i of the table. notes(at, length) writes at 0 what join gives. "table", "memory", "add" and the variable "stack" are for what it joins.
    static byte[] Maker()
    {
        return new Build()
            .Type("ii", "i")
            .Type("i", "i")
            .Add(2, "wasm", "join", 0, 0)
            .Add(2, "wasm", "leave", 0, 1)
            .Add(2, "wasm", "error", 0, 0)
            .Add(4, 0x70, 0, 8)
            .Add(5, 0, 2)
            .Add(6, I32, 1, 0x41, 5, 0x0B)
            .Function(0, null, 0x20, 0, 0x20, 1, 0x10, 0)
            .Function(1, null, 0x20, 0, 0x10, 1)
            .Function(0, null, 0x20, 0, 0x20, 1, 0x10, 2)
            .Function(0, null, 0x20, 1, 0x20, 0, 0x11, 1, 0)
            .Function(0, null, 0x20, 0, 0x20, 1, 0x6A)
            .Export("memory", 2, 0)
            .Export("t", 1, 0)
            .Export("stack", 3, 0)
            .Export("join", 0, 3)
            .Export("leave", 0, 4)
            .Export("error", 0, 5)
            .Export("call", 0, 6)
            .Export("add", 0, 7)
            .Type("ii", "")
            .Function(2, null, 0x41, 0, 0x20, 0, 0x20, 1, 0x10, 0, 0x36, 2, 0)
            .Export("notes", 0, 8)
            .Bytes();
    }

    static Instance Make(Store store, Imports imports = null)
    {
        return new Instance(
            new Module(Maker()),
            new Joiner { Imports = imports }.AddTo(new Imports()),
            store ?? new Store(new Limits { Bytes = 4 << 20 })
        );
    }

    static long Hand(Instance to, byte[] file)
    {
        to.Memory.Write(1000, file);
        return to.Call("join", 1000, file.Length);
    }

    static string Why(Instance one)
    {
        return one.Memory.Text(100, (int)one.Call("error", 100, 300));
    }

    static string End(Action a)
    {
        try
        {
            a();
            return "returned";
        }
        catch (WasmTrap e)
        {
            return e.Kind.ToString();
        }
    }

    // At place 3 a function that gives its argument + n.
    static Build Plus(int n)
    {
        return new Build()
            .Type("i", "i")
            .Add(2, "env", "table", 1, 0x70, 0, 1)
            .Function(0, null, 0x20, 0, 0x41, S(n), 0x6A)
            .Add(9, 0, 0x41, 3, 0x0B, 1, 0);
    }

    public static void All(Action<bool, string> to)
    {
        check = to;
        Refused();
        Own();
#if WASM_NO_GC && !WASM_NO_LOWERED && !WASM_NO_PIECES
        Given();
#endif
        Nested();
        Odd();
#if !WASM_NO_STACKS
        Tasks();
#endif
        Function();
#if !WASM_NO_SNAPSHOTS
        Saved();
#endif
    }

    // An error is a number below 0, as everywhere at this door, and the plugin goes on.
    static void Refused()
    {
        Instance one = Make(null);
        check(Hand(one, new byte[8]) == -45 && Why(one).StartsWith("magic header"), "no module: " + Why(one));
        check(
            Hand(one, new Build().Add(2, "env", "x", 2, 0, 1).Bytes()) == -45,
            "an import that nobody gives: " + Why(one)
        );
        Store store = one.Store;
        long before = store.BytesUsed;
        // A memory of 64 MB where 4 are allowed, a table, and code that does not fit.
        foreach (
            byte[] large in new[]
            {
                new Build().Add(5, 0, S(1024)).Bytes(),
                new Build().Add(4, 0x70, 0, 0x80, 0x80, 0x80, 4).Bytes(),
                new Build().Add(6, I32, 1, 0x41, 5, 0x0B).Add(5, 0, S(1024)).Bytes(),
            }
        )
        {
            long id = Hand(one, large);
            check(id == -48 && Why(one).Contains("large"), "no room: " + id + " " + Why(one));
        }
        check(store.BytesUsed == before, "bytes that refused modules left: " + (store.BytesUsed - before));
        check(
            Hand(one, Plus(4).Bytes()) == 1 && one.Call("call", 3, 1) == 5,
            "the next one after those that had no room"
        );
        check(
            one.Call("leave", 0) == 0 && one.Call("leave", 1) == 0 && End(() => one.Call("leave", 1)) == "Trap",
            "leave says how many still wait"
        );
        // At place 3 what lets go of its own module.
        Hand(
            one,
            new Build()
                .Type("i", "i")
                .Add(2, "env", "table", 1, 0x70, 0, 1)
                .Add(2, "env", "leave", 0, 0)
                .Function(0, null, 0x20, 0, 0x10, 0)
                .Add(9, 0, 0x41, 3, 0x0B, 1, 1)
                .Bytes()
        );
        check(one.Call("call", 3, 1) == 1 && one.Call("leave", 0) == 0, "and that one waits whose function runs");
        // Too many steps are no answer: the call is over.
        store = new Store(new Limits { Fuel = 2000, Bytes = 4 << 20 });
        one = Make(store);
        check(End(() => Hand(one, Plus(4).Add(0, "x", new byte[500]).Bytes())) == "Limit", "a join without the steps");
        check(
            End(() => one.Call("notes", 1000, 300)) == "Limit" && one.Memory.ReadInt(0) == 0,
            "and nobody hears an answer"
        );
#if !WASM_NO_PAUSE
        Execution slow = one.Begin("notes", 1000, 300);
        check(
            End(() => slow.Run(1500)) == "Limit" && one.Memory.ReadInt(0) == 0,
            "nor in a call over many frames, at once"
        );
#endif

        // What a start function runs into is an error of the plugin, and no answer.
        one = Make(null);
        byte[] fills = new Build().Type().Add(2, "env", "memory", 2, 0, 1).Function(0, null, 0x10, 0).Add(8, 0).Bytes();
        check(End(() => Hand(one, fills)) == "Limit", "a start function that calls itself");
    }

    // A memory, a table and variables of its own go with a module. Before, 64 KB and a place for each table and variable stayed until the plugin ended.
    static void Own()
    {
        Instance one = Make(null);
        Store store = one.Store;
        Func<int, byte[]> own = n =>
            Plus(n)
                .Add(4, 0x70, 0, 100)
                .Add(5, 0, 1)
                .Add(6, I32, 1, 0x41, 9, 0x0B)
                .Add(6, I64, 0, 0x42, S(n), 0x0B)
                // Its argument + its variable, which is that sum from now on. Its memory and its table get larger each time.
                .Function(
                    0,
                    null,
                    Repeat(1, 0x41, 1, 0x40, 0, 0x1A, 0xD2, 0, 0x41, 10, 0xFC, 15, 1, 0x1A),
                    Repeat(1, 0x23, 0, 0x20, 0, 0x6A, 0x24, 0, 0x23, 0)
                )
                .Add(9, 0, 0x41, 4, 0x0B, 1, 1)
                .Add(9, 2, 1, 0x41, 2, 0x0B, 0, 1, 0)
                .Bytes();
        long before = 0;
        for (int i = 0; i < 20000; i++)
        {
            long id = Hand(one, own(i % 1000));
            if (
                id != 1
                || one.Call("call", 4, 1) != 10
                || one.Call("call", 4, 5) != 15
                || one.Call("call", 3, 1) != 1 + i % 1000
            )
            {
                check(false, "a module with its own things, number " + i + ": " + id + (id < 0 ? Why(one) : ""));
                return;
            }
            one.Call("leave", id);
            if (i == 10)
                before = store.BytesUsed;
        }
        check(
            store.BytesUsed == before,
            "bytes that 20,000 modules with their own things left: " + (store.BytesUsed - before)
        );

        // Two at once: neither has the things of the other one, nor those of the one that went before them.
        long first = Hand(one, own(1));
        one.Call("call", 4, 100);
        one.Call("leave", first);
        first = Hand(one, own(1));
        check(one.Call("call", 4, 0) == 9, "a variable begins anew");
        one.Call("call", 4, 1);
        long second = Hand(
            one,
            Plus(0)
                .Add(6, I32, 1, 0x41, 50, 0x0B)
                .Function(0, null, 0x23, 0, 0x20, 0, 0x6A, 0x24, 0, 0x23, 0)
                .Add(9, 0, 0x41, 5, 0x0B, 1, 1)
                .Bytes()
        );
        check(one.Call("call", 5, 1) == 51 && one.Call("call", 4, 0) == 10, "two with a variable each");
        one.Call("leave", first);
        check(one.Call("call", 5, 1) == 52, "the other one keeps its own when the first goes");
        one.Call("leave", second);

        // An ordinary module of the same store takes none of these places: the numbers of its own things follow each other.
        var plain = new Instance(new Module(Maker()), new Joiner().AddTo(new Imports()), store);
        check(Hand(plain, Plus(3).Bytes()) > 0 && plain.Call("call", 3, 1) == 4, "another module of the same store");
    }

#if WASM_NO_GC && !WASM_NO_LOWERED && !WASM_NO_PIECES
    // One of tools/lower gives an object of its own memory to the game and goes: that memory goes too, and not only for the limit.
    static void Given()
    {
        var all = Lowered.AddTo(new Imports());
        Instance one = Make(null, all);
        byte[] gives = new Build()
            .Type("i", "e")
            .Type()
            .Add(2, "lower", "box", 0, 0)
            .Add(5, 0, 1)
            .Function(1, null, 0x41, 0x7B, 0x10, 0, 0x1A)
            .Add(8, 1)
            .Add(11, 0, 0x41, 0, 0x0B, 1, 1)
            .Bytes();
        long before = GC.GetTotalMemory(true);
        for (int i = 0; i < 500; i++)
            one.Call("leave", Hand(one, gives));
        long more = GC.GetTotalMemory(true) - before;
        check(more < 4 << 20, "bytes that 500 memories left which nobody counts: " + more);
        GC.KeepAlive(one);
    }
#endif

    // A joined module joins one too: with what its own maker gives, and that one can let go of it when the first is gone.
    static void Nested()
    {
        var all = new Imports();
        all.Add("game", "seven", ":i", c => 7);
        Instance one = new Instance(
            new Module(Maker()),
            new Joiner { Imports = all }.AddTo(all),
            new Store(new Limits { Bytes = 4 << 20 })
        );
        byte[] inner = new Build()
            .Type("ii", "i")
            .Type("i", "i")
            .Type("", "i")
            .Add(2, "env", "table", 1, 0x70, 0, 1)
            .Add(2, "env", "add", 0, 0)
            .Add(2, "game", "seven", 0, 2)
            .Function(1, null, 0x20, 0, 0x10, 1, 0x10, 0)
            .Add(9, 0, 0x41, 4, 0x0B, 1, 2)
            .Bytes();
        one.Memory.Write(3000, inner);
        // At place 3 what joins the other one, once by the name that the game gives and once by that of its maker.
        foreach (string from in new[] { "wasm", "env" })
        {
            byte[] outer = new Build()
                .Type("ii", "i")
                .Type("i", "i")
                .Add(2, "env", "memory", 2, 0, 1)
                .Add(2, "env", "table", 1, 0x70, 0, 1)
                .Add(2, from, "join", 0, 0)
                .Function(1, null, 0x41, S(3000), 0x20, 0, 0x10, 0)
                .Add(9, 0, 0x41, 3, 0x0B, 1, 1)
                .Bytes();
            long id = Hand(one, outer),
                second = one.Call("call", 3, inner.Length);
            check(id == 1 && second == 2, "a joined module joins one: " + id + " " + second);
            check(one.Call("leave", id) == 0 && one.Call("call", 4, 1) == 8, "it works without who joined it");
            check(
                one.Call("leave", second) == 0 && End(() => one.Call("call", 4, 1)) == "Trap",
                "and goes as any other"
            );
        }

        // What a module of a later day asks for, and this app has not: the function answers that, and nothing ends.
        var later = new Instance(
            new Module(
                new Build()
                    .Type("i", "i")
                    .Type("", "i")
                    .Add(2, "wasm", "tomorrow", 0, 0)
                    .Add(2, "wasm", "HAS-tomorrow", 0, 1)
                    .Add(2, "wasm", "HAS-join", 0, 1)
                    .Function(1, null, 0x41, 1, 0x10, 0, 0x10, 1, 0x6A, 0x41, S(100), 0x10, 2, 0x6C, 0x6A)
                    .Export("asks", 0, 3)
                    .Bytes()
            ),
            new Joiner().AddTo(new Imports())
        );
        check(later.Call("asks") == 48, "a function of a later day, and the question for join: " + later.Call("asks"));
    }

    // What func.new of the proposal "JIT interface" does, from the same bytes of one function: a module around them that a tool knows before, and a function at the end of the table, whose place the new module writes down. docs/doors.md.
    static void Function()
    {
        Instance one = Make(null);
        // The code of a function (i32) -> i32 in an environment with add and the variable: add(x, variable) * 2.
        byte[] code = Build.Join(0, 0x20, 0, 0x23, 0, 0x10, 0, 0x41, 2, 0x6C, 0x0B);
        for (int i = 0; i < 100; i++)
        {
            byte[] around = new Build()
                .Type("ii", "i")
                .Type("i", "i")
                .Type()
                .Add(2, "env", "add", 0, 0)
                .Add(2, "env", "stack", 3, I32, 1)
                .Add(2, "env", "memory", 2, 0, 1)
                .Add(2, "env", "table", 1, 0x70, 0, 1)
                .Add(3, 1)
                .Add(10, U(code.Length), code)
                .Function(2, null, 0x41, 0, 0xD2, 1, 0x41, 1, 0xFC, 15, 0, 0x36, 2, 0)
                .Add(9, 3, 0, 1, 1)
                .Add(8, 2)
                .Bytes();
            long id = Hand(one, around);
            int at = one.Memory.ReadInt(0);
            check(
                id == 1 + i && at == 8 + i && one.Call("call", at, 10) == 30,
                "a function as func.new makes it: " + id + " at " + at + (id < 0 ? Why(one) : "")
            );
        }
    }

    // Who calls it, and what else a start function can do.
    static void Odd()
    {
        // A module that exports what it imports, and has no table.
        var bare = new Instance(
            new Module(
                new Build()
                    .Type("ii", "i")
                    .Type("i", "i")
                    .Add(2, "wasm", "join", 0, 0)
                    .Add(2, "wasm", "leave", 0, 1)
                    .Add(5, 0, 1)
                    .Function(0, null, 0x20, 0, 0x20, 1, 0x10, 0)
                    .Export("direct", 0, 0)
                    .Export("let", 0, 1)
                    .Export("join", 0, 2)
                    .Export("memory", 2, 0)
                    .Bytes()
            ),
            new Joiner().AddTo(new Imports())
        );
        check(
            End(() => bare.Call("direct", 0, 8)) == "Trap" && End(() => bare.Call("let", 1)) == "Trap",
            "C# joins nothing by the name of a module"
        );
        byte[] first = new Build().Add(2, "env", "memory", 2, 0, 1).Add(11, 0, 0x41, 60, 0x0B, 1, 7).Bytes();
        check(Hand(bare, first) == 1 && bare.Memory[60] == 7, "a module without a table joins one");
        check(Hand(bare, Plus(1).Bytes()) == -45, "and there is no table for it");

        // One whose start function lets go of it and fails, and one whose start function calls a function of the game that fails.
        var game = new Imports().Add("game", "fails", ":", c => throw new InvalidOperationException("the game"));
        Instance one = Make(null, game);
        long before = one.Store.BytesUsed;
        check(
            End(() =>
                Hand(
                    one,
                    new Build()
                        .Type("i", "i")
                        .Type()
                        .Add(2, "env", "leave", 0, 0)
                        .Function(1, null, 0x41, 1, 0x10, 0, 0x1A, 0x00)
                        .Add(8, 1)
                        .Bytes()
                )
            ) == "Trap",
            "a start function that lets go of its module and fails"
        );
        string said = "";
        try
        {
            Hand(one, new Build().Type().Add(2, "game", "fails", 0, 0).Function(0, null, 0x10, 0).Add(8, 1).Bytes());
        }
        catch (InvalidOperationException e)
        {
            said = e.Message;
        }
        check(said == "the game", "an exception of the game in a start function: " + said);
        check(one.Call("leave", 0) == 0 && Hand(one, Plus(4).Bytes()) == 1, "both are gone");
        one.Call("leave", 1);
        check(one.Store.BytesUsed - before < 1000, "bytes that they left: " + (one.Store.BytesUsed - before));
    }

#if !WASM_NO_STACKS
    // Stacks of joined functions, one that stands in the middle and one that has not begun: both keep their modules.
    static void Tasks()
    {
        var store = new Store(new Limits { Bytes = 4 << 20 });
        Instance one = Make(store, new Stacks(store).AddTo(new Imports()));
        // At place 6 what makes a stack of the function at a place, and at 7 what goes on with a stack.
        Hand(
            one,
            new Build()
                .Type("i", "i")
                .Type("ii", "i")
                .Add(2, "env", "table", 1, 0x70, 0, 1)
                .Add(2, "stacks-1", "new", 0, 1)
                .Add(2, "stacks-1", "resume", 0, 0)
                .Function(0, null, 0x20, 0, 0x41, 0, 0x10, 0)
                .Function(0, null, 0x20, 0, 0x10, 1)
                .Add(9, 0, 0x41, 6, 0x0B, 2, 2, 3)
                .Bytes()
        );
        // Writes its number behind the place where it stands still.
        Func<int, byte[]> task = at =>
            new Build()
                .Type("i", "")
                .Type()
                .Add(2, "env", "table", 1, 0x70, 0, 1)
                .Add(2, "env", "memory", 2, 0, 1)
                .Add(2, "stacks-1", "suspend", 0, 1)
                .Function(0, null, 0x10, 0, 0x41, 60, 0x41, at, 0x36, 2, 0)
                .Add(9, 0, 0x41, at, 0x0B, 1, 1)
                .Bytes();
        long a = Hand(one, task(4)),
            b = Hand(one, task(5)),
            unbegun = one.Call("call", 6, 4),
            stands = one.Call("call", 6, 5);
        check(one.Call("call", 7, stands) == 0, "a stack of a joined function stands still");
        check(one.Call("leave", b) == 1 && one.Call("leave", a) == 2, "stacks keep the modules of their functions");
        for (int i = 0; i < 20; i++)
            Hand(one, Plus(i).Bytes());
        check(one.Call("call", 7, stands) == 1 && one.Memory.ReadInt(60) == 5, "the one goes on with its own code");
        check(one.Call("leave", 0) == 1, "and its module goes");
        long other = Hand(one, Plus(1).Bytes());
        check(
            one.Call("call", 7, unbegun) == 0 && one.Call("leave", other) == 1,
            "the other one begins, and keeps no module but its own"
        );
        check(one.Call("call", 7, unbegun) == 1 && one.Memory.ReadInt(60) == 4, "and goes on with its own code");
        check(one.Call("leave", 0) == 0, "and its module goes too");
    }
#endif

#if !WASM_NO_SNAPSHOTS
    // A state has none of the modules that one joined, and its memory may say that they are there.
    static void Saved()
    {
        Instance one = Make(null);
        byte[] state = one.Save();
        // Its function stands in no table.
        long id = Hand(one, new Build().Type().Function(0, null).Bytes());
        foreach (Action a in new Action[] { () => one.Save(), () => one.Restore(state) })
            try
            {
                a();
                check(false, "a state with a joined module");
            }
            catch (InvalidOperationException e)
            {
                check(e.Message.StartsWith("the module joined others"), "a state with a joined module: " + e.Message);
            }
        one.Call("leave", id);
        one.Restore(one.Save());
        check(
            Instance.FromState(state, one.Module, new Joiner().AddTo(new Imports())).Call("add", 2, 3) == 5,
            "a state from before"
        );
    }
#endif
}
#endif
