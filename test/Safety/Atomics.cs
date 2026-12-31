#if WASM_ATOMICS || TRANSLATED
// Atomic instructions and shared memories: what the official tests of the proposal do not look at, because it is about pausing, C# and a store with one agent. TRANSLATED: test/Lower runs them with modules that tools/lower has translated.
using System;
using System.Diagnostics;
using System.Threading;
using PocketWasm;
using static Build;

static class Atomics
{
    static string End(Action a, string says = "")
    {
        try
        {
            a();
            return "returned";
        }
        catch (WasmTrap e)
        {
#if TRANSLATED
            // The module traps itself, without words. The place of a wait in the wrong call is the core's.
            if (says != "Begin")
                says = "";
#endif
            return e.Message.Contains(says) ? e.Kind.ToString() : e.Message;
        }
    }

    // Whether the memory is shared and has a maximum, 3 or 1, and its name.
    public static Func<int, string, byte[]> File = Bytes;

    static Module Made(int flag, string memory = "m")
    {
        return new Module(File(flag, memory));
    }

    // wait(at, expected, time) is 10 + what wait32 gives at at + 8, wait64 the same with 64 bits, notify(at, count), twice(at) waits two times for ever and adds 100, asks(at) calls h.
    public static byte[] Bytes(int flag, string memory)
    {
        return new Build()
            .Type("iil", "i")
            .Type("ill", "i")
            .Type("ii", "i")
            .Type("i", "i")
            .Type("iii", "i")
            .Add(2, "e", "h", 0, 3)
            .Add(2, "e", memory, 2, flag, 1, 2)
            .Function(0, null, 0x41, 10, 0x20, 0, 0x20, 1, 0x20, 2, 0xFE, 1, 2, 8, 0x6A)
            .Function(1, null, 0x41, 10, 0x20, 0, 0x20, 1, 0x20, 2, 0xFE, 2, 3, 8, 0x6A)
            .Function(2, null, 0x20, 0, 0x20, 1, 0xFE, 0, 2, 8)
            .Function(3, null, Repeat(2, 0x20, 0, 0x41, 0, 0x42, 0x7F, 0xFE, 1, 2, 8), 0x41, S(100), 0x6A, 0x6A)
            .Function(3, null, 0x20, 0, 0x10, 0)
            .Function(4, null, 0x20, 0, 0x20, 1, 0x20, 2, 0xFE, 0x48, 2, 0)
            .Function(3, null, 0x20, 0, 0xFE, 0x10, 2, 0)
            .Export("wait", 0, 1)
            .Export("wait64", 0, 2)
            .Export("notify", 0, 3)
            .Export("twice", 0, 4)
            .Export("asks", 0, 5)
            .Export("compare", 0, 6)
            .Export("load", 0, 7)
            .Bytes();
    }

    // A function that waits calls one of the store, which the store makes when it is needed first. Its number is in no list of the instance.
    static void Again(Action<bool, string> check)
    {
        Module module = Made(3);
        for (int i = 0; i < 2; i++)
        {
            var store = new Store { Now = () => 0 };
            var memory = new Memory(store, 1, 2);
#if !TRANSLATED
            memory.Shared = true;
#endif
            var imports = new Imports().Add("e", "h", "i:i", c => 0).Add("e", "m", memory);
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
            Lowered.AddTo(imports);
#endif
            var one = new Instance(module, imports, store);
            check(one.Call("wait", 0, 5, -1) == 11, "a wait in store " + i + " of one module");
        }
    }

    public static void All(Action<bool, string> check)
    {
        Again(check);
        long clock = long.MaxValue - 5000;
        HostFunction h = c => 0;
        var store = new Store { Now = () => clock };
#if !WASM_NO_PAUSE
        store.AnyOrder = true;
#endif
        var memory = new Memory(store, 1, 2);
#if !TRANSLATED
        memory.Shared = true;
#endif
        var imports = new Imports().Add("e", "h", "i:i", c => h(c)).Add("e", "m", memory);
        imports.Add("e", "own", new Memory(store, 1, 2));
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
        Lowered.AddTo(imports);
#endif
        var module = Made(3);
        Instance one = new Instance(module, imports, store),
            other = new Instance(module, imports, store);

        Memory asked = store.MemoryFor(module);
        check(
            asked.Pages == 1
                && End(() => new Instance(module, imports.Add("e", "m", asked), store)) == "returned"
                && store.MemoryFor(new Module(new Build().Bytes())) == null,
            "the memory that a module asks for"
        );

        imports.Add("e", "m", memory);
#if !TRANSLATED
        check(asked.Shared, "it is shared");

        // The number behind the last instruction, with operands that would fit it.
        byte[] none = new Build()
            .Type()
            .Add(5, 3, 1, 1)
            .Function(0, null, Repeat(3, 0x41, 0), 0xFE, 0x4F, 2, 0, 0x1A)
            .Bytes();
        check(End(() => new Module(none), "illegal opcode") == "Malformed", "a number that no instruction has");

        // Who shares.
        check(
            End(() => new Instance(Made(3, "own"), imports, store)) == "Unlinkable"
                && End(() => new Instance(Made(1), imports, store)) == "Unlinkable"
                && End(() => new Instance(Made(1, "own"), imports, store)) == "returned",
            "a shared memory only where one is wanted"
        );
#endif
#if !WASM_NO_WASI
        var spawns = new Module(
            new Build()
                .Type("i", "i")
                .Add(2, "wasi", "thread-spawn", 0, 0)
                .Function(0, null, 0x20, 0, 0x10, 0)
                .Export("f", 0, 1)
                .Bytes()
        );
        check(
            (int)new Instance(spawns, new Wasi().AddTo(new Imports(), spawns), store).Call("f", 1) == -1
                && new Instance(
                    spawns,
                    new Wasi().AddTo(new Imports().Add("wasi", "thread-spawn", "i:i", c => 5), spawns),
                    store
                ).Call("f", 1) == 5,
            "no thread starts, but for a game that has its own"
        );
#endif
        // A memory that is not shared: nobody can wait there, and nobody is woken.
        Instance alone = new Instance(Made(1, "own"), imports, store);
        check(
            End(() => alone.Call("wait", 0, 0, 0), "expected shared") == "Trap"
                && End(() => alone.Call("wait64", 0, 1, -1), "expected shared") == "Trap"
                && alone.Call("notify", 0, -1) == 0
                && End(() => alone.Call("notify", 2, 1), "unaligned") == "Trap"
                && End(() => alone.Call("notify", -8, 1), "out of bounds") == "Trap",
            "a memory of one alone"
        );
#if !WASM_NO_PIECES
        check(
            one.Call("load", 65532) == 0 && one.Call("compare", 4, 1, 2) == 0 && memory.BytesHeld == 0,
            "what only reads makes no piece"
        );
#endif
        check(
            one.Call("compare", 4, 0, 7) == 0 && other.Call("load", 4) == 7 && memory.ReadInt(4) == 7,
            "both instances see it"
        );
        memory.WriteInt(4, 0);

        // A call that cannot stop.
        check(
            one.Call("wait", 0, 1, -1) == 11 && one.Call("wait", 0, 0, 0) == 12 && one.Call("wait64", 0, 0, 0) == 12,
            "another value, and no time"
        );
        memory.WriteInt(12, 1);
        check(one.Call("wait64", 0, 0, 0) == 11, "the upper half counts too");
        memory.WriteInt(12, 0);
        check(
            End(() => one.Call("wait", 0, 0, -1), "Begin") == "Trap"
                && End(() => one.Call("wait64", 0, 0, 1000), "Begin") == "Trap",
            "a wait in a call that cannot"
        );
        check(
            End(() => one.Call("wait", 2, 0, 0), "unaligned") == "Trap"
                && End(() => one.Call("wait64", 4, 0, 0), "unaligned") == "Trap"
                && End(() => one.Call("wait", 65528, 0, 0), "out of bounds") == "Trap"
                && End(() => one.Call("wait", -8, 0, 0), "out of bounds") == "Trap"
                && End(() => one.Call("notify", -8, 1), "out of bounds") == "Trap",
            "places that no wait takes"
        );
        check(
            End(() => store.Notify(memory, 65536)) == "Trap"
                && End(() => store.Notify(memory, 65535)) == "Trap"
                && End(() => store.Notify(memory, 2)) == "Trap"
                && store.Notify(memory, 65532) == 0,
            "places that Notify takes"
        );
#if !WASM_NO_PAUSE
        // For ever, until another instance wakes it. What stands below on the stack is still there.
        Execution x = one.Begin("wait", 0, 0, -1);
        check(!x.Run(1000) && x.IsWaiting && !x.Run(1000) && !x.RunFor(1000), "it waits");
        check(
            other.Call("notify", 4, 1) == 0 && other.Call("notify", 0, 0) == 0 && x.IsWaiting,
            "another place, and nobody"
        );
        check(store.Notify((Memory)Of(store, imports), 8) == 0 && x.IsWaiting, "another memory");
        check(other.Call("notify", 0, -1) == 1 && !x.IsWaiting && other.Call("notify", 0, -1) == 0, "it is woken once");
        check(!x.IsDone && x.Run(1000) && x.Result == 10, "woken: " + x.Result);

        // Two times in one call, by C#.
        x = one.Begin("twice", 16);
        check(!x.Run(1000) && store.Notify(memory, 24) == 1 && !x.Run(1000) && x.IsWaiting, "it waits again");
        check(store.Notify(memory, 24) == 1 && x.Run(1000) && x.Result == 100, "and ends");

        // Time.
        x = one.Begin("wait64", 0, 0, 4000);
        check(!x.Run(1000) && x.IsWaiting, "it has time");
        clock += 3999;
        check(!x.Run(1000) && x.IsWaiting, "a nanosecond left");
        clock++;
        check(!x.IsWaiting && store.Notify(memory, 8) == 0 && x.Run(1000) && x.Result == 12, "timed out");
        x = one.Begin("wait", 0, 0, 2000);
        check(!x.Run(1000), "a time beyond the end of the clock");
        clock = long.MaxValue;
        check(!x.Run(1000) && store.Notify(memory, 8) == 1 && x.Run(1000) && x.Result == 10, "it does not come round");
        store.Now = null;
        var watch = Stopwatch.StartNew();
        x = one.Begin("wait", 0, 0, 30000000);
        while (!x.Run(1000))
            Thread.Sleep(1);
        check(
            x.Result == 12 && watch.ElapsedMilliseconds >= 29 && watch.ElapsedMilliseconds < 5000,
            "30 milliseconds of the device took " + watch.ElapsedMilliseconds
        );

        // Who came first is woken first, whichever goes on first.
        Execution y = other.Begin("wait", 0, 0, -1),
            z = one.Begin("wait", 0, 0, -1);
        x = one.Begin("wait", 0, 0, -1);
        x.Run(1000);
        y.Run(1000);
        z.Run(1000);
        check(store.Notify(memory, 8, 2) == 2 && !x.IsWaiting && !y.IsWaiting && z.IsWaiting, "two of three");
        check(x.Run(1000) && !z.Run(1000) && y.Run(1000) && x.Result + y.Result == 20, "both end, in this order");
        z.Stop();
        check(store.Notify(memory, 8) == 0, "one that was stopped is not woken");
        // Behind one that waits at another place.
        x = one.Begin("wait", 0, 0, -1);
        y = other.Begin("wait", 16, 0, -1);
        z = one.Begin("wait", 16, 0, -1);
        x.Run(1000);
        y.Run(1000);
        z.Run(1000);
        check(
            store.Notify(memory, 24) == 2 && x.IsWaiting && y.Run(1000) && z.Run(1000) && store.Notify(memory, 24) == 0,
            "two that came later, at another place"
        );
        check(store.Notify(memory, 8) == 1 && x.Run(1000) && x.Result == 10, "and then the first");

        // The time of the later one is over while Notify looks for them. The first one is woken all the same, or nobody ever wakes it.
        clock = 0;
        store.Now = () => clock;
        x = one.Begin("wait", 0, 0, -1);
        y = one.Begin("wait", 0, 0, 15);
        x.Run(1000);
        y.Run(1000);
        store.Now = () => clock += 10;
        int woken = store.Notify(memory, 8, 1);
        store.Now = () => clock += 100;
        check(
            woken == 1 && y.Run(1000) && y.Result == 12 && x.Run(1000) && x.Result == 10,
            "a time that ends while Notify counts"
        );
        // The time of the first one is over before. The second one gets the wake-up.
        clock = 0;
        store.Now = () => clock;
        x = one.Begin("wait", 0, 0, 15);
        y = one.Begin("wait", 0, 0, -1);
        x.Run(1000);
        y.Run(1000);
        clock = 20;
        check(store.Notify(memory, 8, 1) == 1 && y.Run(1000) && y.Result == 10, "who still waits is woken");
        check(x.Run(1000) && x.Result == 12, "and not who does not");
        // Woken in time, and it goes on when its time is long over.
        x = one.Begin("wait64", 0, 0, 1000);
        check(!x.Run(1000) && store.Notify(memory, 8) == 1, "woken in time");
        clock += 5000;
        check(!x.IsWaiting && x.Run(1000) && x.Result == 10, "a time that ends after the wake-up");
        store.Now = null;

        // Between C# functions nothing can stop.
        h = c => other.Call("wait", 0, 0, -1);
        check(End(() => one.Begin("asks", 1).Run(1000), "Begin") == "Trap", "a wait inside of a C# function");
        h = c => store.Notify(memory, 8);
        x = one.Begin("wait", 0, 0, -1);
        x.Run(1000);
        check(other.Call("asks", 1) == 1 && x.Run(1000) && x.Result == 10, "a C# function wakes");
#endif
#if !WASM_NO_SNAPSHOTS
        // Two have the memory, and a state of one would bring it back for both.
        string said = "";
        try
        {
            one.Save();
        }
        catch (InvalidOperationException e)
        {
            said = e.Message;
        }
        check(said.Contains("another module has too"), "a state of a memory that two have: " + said);
        // The store made one function for all of them, and a state of a program for threads is saved as always.
        var single = new Store();
        Memory its = single.MemoryFor(module);
        var gives = new Imports().Add("e", "h", "i:i", c => 0).Add("e", "m", its);
#if !WASM_NO_LOWERED && !WASM_NO_PIECES
        Lowered.AddTo(gives);
#endif
        var threads = new Instance(module, gives, single);
        byte[] state = threads.Save();
        its.WriteInt(8, 5);
        threads.Restore(state);
        check(its.ReadInt(8) == 0, "a state");
#endif
    }

    static Extern Of(Store store, Imports imports)
    {
        return new Instance(
            new Module(new Build().Add(2, "e", "own", 2, 1, 1, 2).Export("m", 2, 0).Bytes()),
            imports,
            store
        ).Export("m");
    }
}
#endif
