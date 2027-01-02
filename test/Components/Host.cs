#if !WASM_NO_ASYNC
// The side of C#: values of every type there and back, results that come later, streams, resources, calls inside of calls, and what happens after a mistake. The component is own/host.wat.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;
#if WASM_CONVERTED
using PocketWasm.Converted;
#endif

static class Host
{
    // In Unity it names the fields of the component too.
#if UNITY_5_3_OR_NEWER
    const string NoFuel =
        "out of fuel: more steps than Limits.Fuel, or than one of the two fields Million Steps of the component. Look for an endless loop, and raise the number if there is none.";
#else
    const string NoFuel = "out of fuel: more steps than Limits.Fuel. An endless loop?";
#endif

    static int tests,
        wrong;

    static void Same(string got, string want, string what)
    {
        tests++;
        if (got == want)
            return;
        wrong++;
        Console.WriteLine("WRONG " + what + ": " + got + ", want " + want);
    }

    // A value as text, with the type of its numbers.
    static string Show(object v)
    {
        if (v == null)
            return "null";
        if (v is string s)
            return "\"" + s + "\"";
        if (v is Case c)
            return c.Name + "(" + Show(c.Value) + ")";
        if (v is Array all)
        {
            var b = new StringBuilder(v is object[] ? "[" : all.GetType().GetElementType().Name + "[");
            foreach (object one in (IEnumerable)all)
                b.Append(Show(one)).Append(' ');
            return b.Append("]").ToString();
        }
        return v.GetType().Name + " " + v;
    }

    static string Error(Action run)
    {
        try
        {
            run();
            return "none";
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

    sealed class Thing
    {
        public uint Number;
    }

    // What the functions of C# saw.
    static HostCall slow;
    static string seen,
        dropped;
    static ComponentStream writer;
    static Func<HostCall, object> add = c => (uint)c[0] + (uint)c[1];

    static ComponentInstance Make(ComponentFile component, Limits limits = null)
    {
        const string host = "test:host/all@1.5.0";
        ComponentImports imports = new ComponentImports()
            .Add(host, "echo", c =>
            {
                seen = Show(c[0]);
                return c[0];
            })
            .Add(host, "add", c => add(c))
            .Add(host, "slow", c =>
            {
                slow = c.Later();
                return null;
            })
            .Add(host, "pipe", c => c.Stream(-1, out writer))
            .Add(host, "soon", c => new object[] { 5u, c.Stream(1, out writer) })
            .AddResource(host, "thing", x => dropped += "dropped " + ((Thing)x).Number + ";")
            .Add(host, "make", c => new Thing { Number = (uint)c[0] })
            .Add(host, "look", c => ((Thing)c[0]).Number * 2);
        return New(component, imports, new Store(limits));
    }

    static ComponentInstance New(ComponentFile component, ComponentImports imports = null, Store store = null)
    {
#if WASM_CONVERTED
        return new ComponentInstance(component.Module, imports, (Services)null, store);
#else
        return new ComponentInstance(component, imports, store);
#endif
    }

    static object[] All()
    {
        return new object[]
        {
            true,
            (sbyte)-5,
            (ushort)65000,
            long.MinValue,
            1.5f,
            0x1F600,
            "a text \u00e9\u4e00\U0001F600",
            new ushort[] { 1, 2, 65535 },
            new byte[] { 0, 255 },
            new object[] { new object[] { "one", 1u }, new object[] { "", uint.MaxValue } },
            new object[] { "x", "yz" },
            "some",
            new Case("some"),
            new Case("error", "why"),
            new Case("high"),
            5u,
            new Case("text", "t"),
            new object[] { (byte)7, (int)'q' },
            new ushort[] { 4, 3, 2, 1 },
        };
    }

    static void Values(ComponentInstance one)
    {
        object[] all = All();
        string want =
            "[Boolean True SByte -5 UInt16 65000 Int64 -9223372036854775808 Single 1.5 Int32 128512 \"a text \u00e9\u4e00\U0001F600\" UInt16[UInt16 1 UInt16 2 UInt16 65535 ] Byte[Byte 0 Byte 255 ] "
            + "[[\"one\" UInt32 1 ] [\"\" UInt32 4294967295 ] ] [\"x\" \"yz\" ] \"some\" some(null) error(\"why\") high(null) UInt32 5 text(\"t\") [Byte 7 Int32 113 ] UInt16[UInt16 4 UInt16 3 UInt16 2 UInt16 1 ] ]";
        Same(Show(one.Call("echo", new object[] { all })), want, "values of every type");
        Same(seen, want, "the same in C#");
        all[11] = null;
        all[12] = new Case("some", 3u);
        all[13] = Case.Ok(9u);
        all[14] = new Case(0);
        all[16] = new Case(1, 0.25);
        string back = Show(one.Call("echo", new object[] { all }));
        Same(
            back,
            want.Replace(
                    "\"yz\" ] \"some\" some(null) error(\"why\") high",
                    "\"yz\" ] null some(UInt32 3) ok(UInt32 9) low"
                )
                .Replace("text(\"t\")", "number(Double 0.25)"),
            "the other cases"
        );
        all[12] = new Case("none");
        Same(
            Show(((object[])one.Call("echo", new object[] { all }))[12]),
            "none(null)",
            "an option of an option that has nothing"
        );
        Same(Show(one.Call("add", 2u, 3u)), "UInt32 5", "numbers");
    }

    static void Later(ComponentInstance one)
    {
        ComponentCall call = one.Begin("slow", 1u);
        Same(call.Run(2000) + " " + call.IsWaiting, "False True", "a call that waits");
        // Another call meanwhile.
        Same(Show(one.Call("add", 2u, 3u)), "UInt32 5", "a call while another one waits");
        slow.Done(10u);
        Same(call.Run(2000) + " " + call.IsWaiting + " " + slow.Arguments[0], "False True 10", "the second wait");
        slow.Done(20u);
        Same(call.Run(2000) + " " + Show(call.Result), "True UInt32 20", "the result");
        Same(Error(() => slow.Done(1u)), "InvalidOperationException: the result is there already", "a second result");
        Same(Show(one.Call("give-up")) + " " + slow.IsCancelled, "UInt32 4 True", "a call that the component cancels");
        slow.Done(99u);
        one.Run(2000);
        Same(Show(one.Call("found")), "UInt32 0", "a result that nobody wants any more");
        // Two at a time: a function that waits without a callback lets no other of its component begin, unless it is not async.
        ComponentCall a = one.Begin("slow", 1u),
            b = one.Begin("slow", 2u);
        a.Run(2000);
        HostCall first = slow;
        b.Run(2000);
        Same((first == slow).ToString(), "True", "the second call waits for the first one");
        while (!a.Run(2000))
            slow.Done(7u);
        while (!b.Run(2000))
            slow.Done(8u);
        Same(Show(a.Result) + " " + Show(b.Result), "UInt32 7 UInt32 8", "both results");
    }

    static void Streams(ComponentInstance one)
    {
        var reader = (ComponentStream)one.Call("pipe");
        Same(Show(reader.Read(4)), "null", "nothing yet");
        Same(
            writer.Write(new byte[] { 1, 2, 3, 4, 5, 6 }) + " " + writer.IsBusy,
            "True True",
            "a write that is too long"
        );
        Same(Show(reader.Read(100)), "Byte[Byte 1 Byte 2 Byte 3 Byte 4 ]", "what the first read wanted");
        Same(Show(reader.Read(100)) + " " + writer.IsBusy, "Byte[Byte 5 Byte 6 ] False", "the rest");
        Same(
            Show(reader.Read(1)) + " " + Error(() => writer.Read(1)),
            "null InvalidOperationException: this end writes",
            "the wrong end"
        );
        writer.Close();
        Same(Show(reader.Read(1)) + " " + reader.IsClosed, "null True", "the end");
        // Through a component.
        ComponentStream mine = one.Stream("pass", 0, out ComponentStream into);
        var its = (ComponentStream)one.Call("pass", mine);
        into.Write(new byte[] { 9 });
        Same(Show(its.Read(10)), "Byte[Byte 9 ]", "a stream that went through a component");
        its.Close();
        Same(into.Write(new byte[] { 9 }) + " " + into.IsClosed, "False True", "nobody reads any more");
        Same(
            Error(() => mine.Read(1)),
            "InvalidOperationException: the stream was closed or given away",
            "a stream that was given away"
        );
        var soon = (object[])one.Call("soon");
        var future = (ComponentStream)soon[1];
        Same(Show(future.Read(1)), "null", "a future before");
        Same(
            Error(() => writer.Close()),
            "InvalidOperationException: a future needs its value before it is closed",
            "a future without a value"
        );
        writer.Write(new object[] { "now" });
        Same(Show(future.Read(1)) + " " + future.IsClosed, "[\"now\" ] True", "a future after");
    }

    static void Resources(ComponentInstance one)
    {
        dropped = "";
        Same(Show(one.Call("use", 21u)) + " " + dropped, "UInt32 42 dropped 21;", "a resource of C#");
        Same(
            Show(one.Call("take", new Thing { Number = 4 })) + " " + dropped,
            "UInt32 8 dropped 21;dropped 4;",
            "one that C# gives"
        );
        var box = (ComponentResource)one.Call("[constructor]box", 11u);
        Same(
            Show(one.Call("[method]box.number", box)) + " " + box.IsOwned,
            "UInt32 11 True",
            "a resource of the component"
        );
        one.Drop(box);
        Same(Show(one.Call("gone")), "UInt32 11", "it hears that C# let go");
        Same(Error(() => one.Drop(box)).Split(':')[0], "InvalidOperationException", "twice");
        box = (ComponentResource)one.Call("[constructor]box", 5u);
        one.Call("[static]box.eat", box);
        Same(Show(one.Call("gone")), "UInt32 16", "one that C# gave away");
        Same(Error(() => one.Drop(box)).Split(':')[0], "InvalidOperationException", "it is no more ours");
    }

    static void Mistakes(ComponentFile component)
    {
        ComponentInstance one = Make(component);
        // C# that a component calls, and that calls the component.
        add = c => (uint)c[0] == 0 ? 0u : (uint)one.Call("add", (uint)c[0] - 1, 0u) + 1;
        Same(Show(one.Call("add", 20u, 0u)), "UInt32 20", "calls inside of calls");
        ComponentCall sliced = one.Begin("add", 20u, 0u);
        int slices = 0;
        while (!sliced.Run(7))
            slices++;
        Same((slices > 2) + " " + Show(sliced.Result), "True UInt32 20", "the same in slices");
        ComponentCall waits = one.Begin("slow", 1u);
        waits.Run(1000);
        Same(
            Error(() => one.Call("add", 100000u, 0u)),
            "Limit: C# and components call each other too deep",
            "calls without end"
        );
        Same(
            Error(() => one.Call("gone")),
            "Trap: cannot enter component instance: an error stopped the components of this store",
            "after an error"
        );
        slow.Done(1u);
        Same(
            Error(() => waits.Run(1000)),
            "Trap: cannot enter component instance: an error stopped the components of this store",
            "a call that waited when the error came"
        );
        one = Make(component);
        add = c => throw new InvalidOperationException("mine");
        Same(Error(() => one.Call("add", 1u, 1u)), "InvalidOperationException: mine", "an exception of the game");
        one = Make(component);
        add = c => "a text";
        Same(
            Error(() => one.Call("add", 1u, 1u)).Split(':')[0],
            "Trap",
            "a result of another type than the interface says"
        );
        // A component of a stranger says itself which types its functions have. So a game that catches WasmTrap has to have caught everything.
        one = Make(component);
        add = c => null;
        Same(Error(() => one.Call("add", 1u, 1u)).Split(':')[0], "Trap", "no result");
        one = Make(component);
        add = c => (string)c[0];
        Same(
            string.Join(":", Error(() => one.Call("add", 1u, 1u)).Split(':').Take(2)),
            "Trap: a C# function wants other values than the component gives",
            "a C# function that wants other values"
        );
        one = Make(component);
        add = c => c.Stream(-1, out writer);
        Same(
            Error(() => one.Call("add", 1u, 1u)),
            "Trap: the type there is no stream and no future",
            "a C# function that gives a stream where none is wanted"
        );
        foreach (int i in new[] { 0, 7 })
            Same(
                Error(() => Make(component).Stream("add", i, out _)),
                "Trap: the type there is no stream and no future",
                "a parameter that is no stream, or not there: " + i
            );
        one = Make(component);
        Same(Error(() => one.Call("add", 1u)).Split(':')[0], "Trap", "too few arguments");
        one = Make(component);
        Same(
            Error(() => one.Call("nothing")),
            "Unlinkable: the component exports no function nothing",
            "a function that is not there"
        );
        Same(
            Error(() => one.Call("slow", 1u)),
            "InvalidOperationException: the component waits for a function of C#: call it with Begin",
            "a call that cannot wait"
        );
        string missing = Error(() => New(component));
        Same(missing.Split('#')[0], "Unlinkable: unknown import: test:host/all@1.2.3", "without functions");
        Same(
            missing.Split(new[] { ". " }, StringSplitOptions.None)[1],
            "ComponentImports.Add has to give it",
            "what to do then"
        );
        one = New(component, new ComponentImports { MissingFunctionsTrap = true });
        Same(
            Error(() => one.Call("add", 1u, 1u)),
            "Trap: nothing gives the function test:host/all@1.2.3#add",
            "a missing function when it is called"
        );
        // Work of C# whose size the component chose.
        one = Make(component, new Limits { Fuel = 100000 });
        add = c =>
        {
            c.Spend(1000000);
            return 0u;
        };
        Same(Error(() => one.Call("add", 1u, 1u)), "Limit: " + NoFuel, "work of C#");
        add = c => (uint)c[0] + (uint)c[1];
#if !WASM_NO_TRACES
        // An exception of a module becomes a trap at the edge of its component, and still says where it was.
        string where = "";
        try
        {
            Make(component).Call("throws");
        }
        catch (WasmTrap e)
        {
            where = e.Kind + " " + e.Calls;
        }
        Same(
            where.StartsWith("Trap ") + " " + (where.Split(new[] { "at " }, StringSplitOptions.None).Length - 1),
#if WASM_CONVERTED && WASM_NO_ASYNC
            // The function that calls the one of the component is one more.
            "True 3",
#elif WASM_CONVERTED
            // Also those of the task: its first function, who resumed it, whose turn it is, and the scheduler.
            "True 7",
#else
            "True 2",
#endif
            "the calls of a trap: " + where
        );
#endif
    }

    // turns FILE COUNT KILOBYTES NESTING [breaks]: C# and a component call each other so often on a thread with so much stack. For the number in Tasks that says what a turn takes: too little stack ends the process. IL2CPP does not listen to the size, there ulimit -s says it.
    public static string Deep(byte[] file, int count, int kilobytes, int nesting, bool breaks)
    {
        ComponentInstance one = null;
        string end = null;
        var was = add;
        add = c =>
        {
            uint left = (uint)c[0];
            if (left == 0 && breaks)
                throw new FormatException("mine");
            return left == 0 ? 0u : one.Call("add", left - 1, 0u);
        };
        one = Make(new ComponentFile(file), new Limits { Nesting = nesting });
        var thread = new System.Threading.Thread(
            () =>
            {
                try
                {
                    end = Show(one.Call("add", (uint)count, 0u));
                }
                catch (Exception e)
                {
                    end = (e as WasmTrap)?.Kind + " " + e.Message;
                }
            },
            kilobytes << 10
        );
        thread.Start();
        thread.Join();
        add = was;
        return end;
    }

#if !WASM_CONVERTED
    // The functions of C# as modules see them, in an app with gift and in one without. The question gets its answer in both, and a component needs what it asks for all the same.
    static void Asks(byte[] file)
    {
        string said = "";
        foreach (bool has in new[] { true, false })
        {
            string end = Error(() =>
            {
                int got = 0;
                var game = new Imports();
                if (has)
                    game.Add("game", "gift", "i:", c => got += c.Int(0));
                var imports = new ComponentImports().Add("test:old/game@1.0.0", game, "game");
                object play = new ComponentInstance(new ComponentFile(file), imports).Call("play");
                said += Show(play) + " " + got + ", ";
            });
            said += end + ". ";
        }
        Same(
            said,
            "Boolean True 5, none. Unlinkable: unknown import: game.gift. Imports.Add has to give it as \"i:\". ",
            "a component that asks"
        );
    }
#endif

#if !WASM_CONVERTED
    // The same as with values: what such a function gives after the component gave it up changes nothing.
    static void GivesUp(ComponentFile component)
    {
        Pending late = null;
        Imports functions = new Imports { MissingFunctionsTrap = true }.Add("game", "slow", "i:i", c =>
        {
            late = c.Later();
            return 0;
        });
        ComponentInstance one = New(component, new ComponentImports().Add("test:host/all@1.0.0", functions, "game"));
        Same(Show(one.Call("give-up")), "UInt32 4", "a C# function for modules that the component gives up");
        late.Done(99);
        one.Run(2000);
        Same(Show(one.Call("found")), "UInt32 0", "what it gives later");
    }
#endif

    public static int Run(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        var component = new ComponentFile(file);
#if !WASM_CONVERTED
        Asks(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(path), "asks.wasm")));
        Same(
            ComponentFile.Is(file)
                + " "
                + ComponentFile.Is(new byte[] { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0 })
                + " "
                + ComponentFile.Is(new byte[8]),
            "True False False",
            "what is a component"
        );
        GivesUp(component);
#endif
        ComponentInstance one = Make(component);
        Values(one);
        Later(one);
        Streams(one);
        Resources(one);
        Mistakes(component);
        // With the limits that every store has, C# and a component that call each other for ever end in a trap before the smallest stack of a phone is full, and C# hears of an error at the bottom.
        Same(Deep(file, 100000, 512, 250, false), "Limit C# and components call each other too deep", "too many turns");
        Same(Deep(file, 60, 512, 250, false), "UInt32 0", "as many turns as fit");
        Same(Deep(file, 60, 512, 250, true), " mine", "an error at the bottom of many turns");
        Console.WriteLine("the side of C#: " + tests + " tests, " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
#endif
