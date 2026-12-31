// The game's side of a converted component, as test/Components/Host.cs tests the one of the loader: values of every type there and back, results that come later, resources, calls inside of calls, and mistakes. The component is values.wat. Then modules that lie (bad.wat), several components (two.wat, memories.wat), and what the converter refuses (refuse.txt).
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using PocketWasm;
using PocketWasm.Converted;
// The app that tries everything on a phone has the loader too, with the same names.
using Case = PocketWasm.Converted.Case;
using ComponentCall = PocketWasm.Converted.ComponentCall;
using ComponentImports = PocketWasm.Converted.ComponentImports;
using ComponentInstance = PocketWasm.Converted.ComponentInstance;
using ComponentResource = PocketWasm.Converted.ComponentResource;
using ComponentStream = PocketWasm.Converted.ComponentStream;
using HostCall = PocketWasm.Converted.HostCall;

static class ValueTests
{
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
        dropped = "";
    static Func<HostCall, object> add = c => (uint)c[0] + (uint)c[1];

    static ComponentInstance Make(ComponentModule component, Limits limits = null, Store store = null)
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
            .AddResource(host, "thing", x => dropped += "dropped " + ((Thing)x).Number + ";")
            .Add(host, "make", c => new Thing { Number = (uint)c[0] })
            .Add(host, "look", c => ((Thing)c[0]).Number * 2);
        return new ComponentInstance(component, imports, (Services)null, store ?? new Store(limits));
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
        all[15] = new[] { "a", "c" };
        all[16] = new Case(1, 0.25);
        Same(
            Show(one.Call("echo", new object[] { all })),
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
        // What the interface does not allow never reaches the component.
        foreach (
            var (place, value) in new (int, object)[]
            {
                (0, 1),
                (1, 128),
                (2, -1),
                (3, "1"),
                (5, 0xD800),
                (5, 0x110000),
                (6, null),
                (7, new uint[] { 1 }),
                (10, new object[] { 1 }),
                (13, new Case("nothing")),
                (14, new Case(2)),
                (15, 8u),
                (15, new[] { "d" }),
                (17, new object[] { 1 }),
                (18, new ushort[3]),
            }
        )
        {
            all = All();
            all[place] = value;
            Same(
                Error(() => one.Call("echo", new object[] { all })).Split(':')[0],
                "ArgumentException",
                "a value that does not fit at " + place
            );
        }
        // The one that was there the last time does not count.
        one.Call("echo", new object[] { All() });
        Same(
            Error(() => one.Call("echo", new object[] { All().Take(All().Length - 1).ToArray() })).Split(':')[0],
            "ArgumentException",
            "a record without its last value"
        );
    }

    static void Later(ComponentInstance one)
    {
        ComponentCall call = one.Begin("slow", 1u);
        Same(call.Run(100000) + " " + call.IsWaiting, "False True", "a call that waits");
        Same(Show(one.Call("add", 2u, 3u)), "UInt32 5", "a call while another one waits");
        slow.Done(10u);
        Same(call.Run(100000) + " " + call.IsWaiting + " " + slow.Arguments[0], "False True 10", "the second wait");
        slow.Done(20u);
        Same(call.Run(100000) + " " + Show(call.Result), "True UInt32 20", "the result");
        Same(Error(() => slow.Done(1u)), "InvalidOperationException: the result is there already", "a second result");
    }

    static void Resources(ComponentInstance one)
    {
        dropped = "";
        Same(Show(one.Call("use", 21u)) + " " + dropped, "UInt32 42 dropped 21;", "a resource of C#");
        for (uint i = 0; i < 100; i++)
            one.Call("take", new Thing { Number = 4 });
        Same(Show(one.Call("take", new Thing { Number = 4 })), "UInt32 8", "one that C# gives");
        Same(dropped.Length.ToString(), (11 + 101 * 10).ToString(), "each one ends once");
        var box = (ComponentResource)one.Call("[constructor]box", 11u);
        Same(
            Show(one.Call("[method]box.number", box)) + " " + box.IsOwned,
            "UInt32 11 True",
            "a resource of the component"
        );
        one.Drop(box);
        Same(Show(one.Call("gone")), "UInt32 11", "it hears that C# let go");
        Same(Error(() => one.Drop(box)).Split(':')[0], "InvalidOperationException", "twice");
        Same(Error(() => one.Call("[method]box.number", box)).Split(':')[0], "ArgumentException", "one that is gone");
        box = (ComponentResource)one.Call("[constructor]box", 5u);
        one.Call("[static]box.eat", box);
        Same(Show(one.Call("gone")), "UInt32 16", "one that C# gave away");
        Same(Error(() => one.Drop(box)).Split(':')[0], "InvalidOperationException", "it is no more ours");
    }

    static void Mistakes(ComponentModule component)
    {
        ComponentInstance one = Make(component);
        // C# that a component calls, and that calls the component.
        add = c => (uint)c[0] == 0 ? 0u : (uint)one.Call("add", (uint)c[0] - 1, 0u) + 1;
        Same(Show(one.Call("add", 20u, 0u)), "UInt32 20", "calls inside of calls");
        Same(Error(() => one.Call("add", 100000u, 0u)).Split(':')[0], "Limit", "calls without end");
        one = Make(component);
        add = c => throw new InvalidOperationException("mine");
        Same(Error(() => one.Call("add", 1u, 1u)), "InvalidOperationException: mine", "an exception of the game");
        // After an error a component is over, as with the loader.
        one = Make(component);
        add = c => "a text";
        Same(
            Error(() => one.Call("add", 1u, 1u)).Split(':')[0],
            "ArgumentException",
            "a result of another type than the interface says"
        );
        one = Make(component);
        Same(Error(() => one.Call("add", 1u)).Split(':')[0], "ArgumentException", "too few arguments");
        Same(
            Error(() => one.Call("nothing")),
            "Unlinkable: the component exports no function nothing",
            "a function that is not there"
        );
        string missing = Error(() => new ComponentInstance(component, null));
        Same(missing.Split('#')[0], "Unlinkable: unknown import: test:host/all@1.2.3", "without functions");
        Same(
            missing.Split(new[] { ". " }, StringSplitOptions.None)[1],
            "ComponentImports.Add has to give it",
            "what to do then"
        );
        one = new ComponentInstance(component, new ComponentImports { MissingFunctionsTrap = true });
        Same(
            Error(() => one.Call("add", 1u, 1u)),
            "Trap: nothing gives the function test:host/all@1.2.3#add",
            "a missing function when it is called"
        );
        add = c => (uint)c[0] + (uint)c[1];
        Same(
            Error(() => new ComponentModule(new byte[] { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0 })).Split(':')[0],
            "Malformed",
            "a module of something else"
        );
    }

    // Whatever a component gives, the game sees a WasmTrap and nothing else.
    static void Lies(ComponentModule component)
    {
        foreach (string lie in "overflow outside minus same tells case letter result option".Split(' '))
        {
            var one = new ComponentInstance(component, new ComponentImports().Add("tell", c => null));
            Same(Error(() => one.Call(lie)).Split(':')[0].Replace("Limit", "Trap"), "Trap", "a lie: " + lie);
        }
        var honest = new ComponentInstance(component, new ComponentImports().Add("tell", c => null));
        Same(((object[])honest.Call("few")).Length.ToString(), "3", "three lists in one place");
    }

    static void Memories(ComponentModule component)
    {
        var said = "";
        var one = new ComponentInstance(component, new ComponentImports().Add("say", c => said += c[0] + ";"));
        for (int i = 0; i < 3; i++)
        {
            Same(Show(one.Call("a", "x\u00e9")), "\"x\u00e9 from a\"", "a text into the first memory and back");
            Same(Show(one.Call("b", "\u4e00y")), "\"\u4e00y from b\"", "a text into another memory and back");
            // The first memory grows, and the other one moves.
            one.Call("grow");
        }
        Same(said, "x\u00e9;\u4e00y;x\u00e9;\u4e00y;x\u00e9;\u4e00y;", "what both said to the game");
        Same(Show(one.Call("throws", 0u)), "null", "a component with exceptions");
        Same(Error(() => one.Call("throws", 1u)).Split(':')[0], "Trap", "one that it does not catch");
    }

    // The types that stand in a module, damaged: somebody may send a module that no converter made. ArgumentException is what C# gets for a value that does not fit them.
    static void Damaged(byte[] made)
    {
        // They are the last data of the module, before the 16 bytes that say what it was made of.
        int from = made.Length - 16 - 2000;
        var random = new Random(3);
        int stopped = 0;
        for (int i = 0; i < 3000; i++)
        {
            var bad = (byte[])made.Clone();
            for (int k = random.Next(1, 4); k > 0; k--)
                bad[random.Next(from, bad.Length - 16)] = (byte)(
                    random.Next(3) == 0 ? random.Next(256) : random.Next(30)
                );
            foreach (string name in new[] { "echo", "add", "use", "take", "[constructor]box" })
            {
                string got = Error(() =>
                {
                    ComponentInstance one = Make(
                        new ComponentModule(bad),
                        new Limits { Fuel = 10000000, Bytes = 32 << 20 }
                    );
                    one.Call(
                        name,
                        name == "echo" ? new object[] { All() }
                            : name == "add" ? new object[] { 1u, 2u }
                            : name == "take" ? new object[] { new Thing() }
                            : new object[] { 7u }
                    );
                });
                if (got == "none")
                    continue;
                stopped++;
                string kind = got.Split(':')[0];
                bool isRight =
                    kind == "ArgumentException"
                    || kind == "InvalidCastException"
                    || Array.IndexOf(Enum.GetNames(typeof(TrapKind)), kind) >= 0;
                if (!isRight)
                    Same(got, "a WasmTrap", "damaged types " + i + ", " + name);
            }
        }
        Same((stopped > 1000).ToString(), "True", "damaged types that were noticed: " + stopped);
    }

    // Who ends an object of the game: only the one who has it, and only once.
    static void GamesResources(ComponentModule lone, ComponentModule lends)
    {
        var thing = new Thing { Number = 4 };
        dropped = "";
        ComponentInstance one = Make(lone);
        Same(
            Show(one.Call("sees", thing)) + Show(one.Call("sees", thing)),
            "UInt32 8UInt32 8",
            "a loan of the game, twice"
        );
        Same(dropped, "", "the end of a loan ends nothing");
        Same(ReferenceEquals(one.Call("back", thing), thing).ToString() + dropped, "True", "an object there and back");
        Same(Error(() => one.Call("gives", thing)), "Trap: unreachable", "a component gives away a loan");
        Same(Error(() => Make(lone).Call("twice", thing)), "Trap: unreachable", "one that lets go twice");
        Same(dropped, "dropped 4;", "the game hears of one end");

        dropped = "";
        one = Make(lends);
        Same(Show(one.Call("through", 5u)), "UInt32 20", "a thing lent from one component to another, twice");
        Same(dropped, "dropped 5;", "and its one end");
        dropped = "";
        Same(Show(one.Call("on", thing)) + dropped, "UInt32 8", "a loan of the game that is lent on");
        Same(Error(() => one.Call("guess", 5u)), "Trap: unreachable", "a number of another component");
    }

    static void Refused(byte[] tool, string folder)
    {
        foreach (string line in File.ReadAllLines(Path.Combine(folder, "refuse.txt")))
        {
            string[] p = line.Split('\t');
            string got = Error(() => Program.Convert(tool, File.ReadAllBytes(Path.Combine(folder, p[0] + ".wasm"))));
            Same(
                got.StartsWith("Unlinkable: the component cannot become a module: ") && got.Contains(p[1]) ? p[1] : got,
                p[1],
                "refused: " + p[0]
            );
        }
        Same(
            Error(() => Program.Convert(tool, tool)).Split(':').Last().Trim(),
            "this is a module already, not a component",
            "a module"
        );
        Same(
            Error(() => Program.Convert(tool, new byte[3])).Split(':').Last().Trim(),
            "this is no component",
            "no file of this kind"
        );
    }

    // Each letter at the border of a kind of byte or word, in each encoding, alone and among others.
    static void Texts(ComponentModule component)
    {
        ComponentInstance one = new ComponentInstance(component, new ComponentImports().Add("say", c =>
            {
                seen = (string)c[0];
                return c[0] + "!";
            }));
        var texts = new System.Collections.Generic.List<string> { "" };
        foreach (int c in new[] { 0, 0x7F, 0x80, 0xFF, 0x100, 0x7FF, 0x800, 0xD7FF, 0xE000, 0xFFFF, 0x10000, 0x10FFFF })
        {
            string letter = char.ConvertFromUtf32(c);
            texts.AddRange(
                new[] { letter, "a" + letter, letter + letter + "\u00ff", "\u4e00" + letter, letter + "\U0001F600z" }
            );
        }
        texts.Add(new string('x', 70001));
        texts.Add(new string('\u00e9', 70001));
        texts.Add(new string('\u4e00', 30001));
        foreach (string name in new[] { "eight", "sixteen", "latin", "there", "back" })
        {
            string bad = "";
            foreach (string text in texts)
                if ((string)one.Call(name, text) != text + "!" || seen != text)
                    bad += " " + Escaped(text);
            Same(bad, "", "texts, " + name);
        }
        // Without the bytes behind it each of these is no text: a letter of two bytes, one of four, half of a pair.
        foreach (string name in new[] { "eight", "wide", "narrow", "large", "sixteen", "latin" })
        {
            string said = "";
            uint tag = name == "large" || name == "latin" ? 0x80000000u : 0;
            foreach (
                var (at, length) in name == "eight" || name == "wide"
                    ? new[] { (600u, 3u), (600u, 2u), (604u, 4u), (604u, 3u) }
                    : new[] { (620u, 2u | tag), (620u, 1u | tag), (622u, 1u | tag), (640u, 2u | tag) }
            )
                said +=
                    Error(() =>
                            new ComponentInstance(component, new ComponentImports().Add("say", c => c[0])).Call(
                                name + "-raw",
                                at,
                                length
                            )
                        )
                        .Split(':')[0] + " ";
            Same(
                said,
                name == "eight" || name == "wide" ? "none Trap none Trap " : "none Trap Trap Trap ",
                "a text that is cut, " + name
            );
        }
        Same(one.Call("letter", 0x10FFFFu) + " " + one.Call("letter", 0xD7FFu), "1114111 55295", "letters");
        foreach (uint c in new[] { 0x110000u, 0xD800u, 0xDFFFu, 0xFFFFFFFFu })
            Same(
                Error(() =>
                        new ComponentInstance(component, new ComponentImports { MissingFunctionsTrap = true }).Call(
                            "letter",
                            c
                        )
                    )
                    .Split(':')[0],
                "Trap",
                "no letter " + c
            );
    }

    // How often a component is asked for memory, and for how much: it can see that. The numbers are those of the loader; the last one is for the answer of C#, which asks once.
    static void Asked(ComponentModule component)
    {
        var one = new ComponentInstance(component, new ComponentImports().Add("say", c => c[0]));
        string got = "";
        foreach (
            var (outer, inner) in new[]
            {
                ("narrow", "eight"),
                ("wide", "sixteen"),
                ("odd", "latin"),
                ("large", "eight"),
            }
        )
        {
            foreach (string text in new[] { "aaaa", "aaa\u00e9", "\u4e00a" })
            {
                one.Call(inner + "-asked");
                one.Call(outer, text);
                got += one.Call(inner + "-asked") + " ";
            }
            got += "| ";
        }
        Same(
            got,
            "404 4120505 2060404 | 808 100808 80404 | 404 50404 4080404 | 404 4080505 2060404 | ",
            "the sizes that a text asks for"
        );
    }

    static void Flow(ComponentModule component)
    {
        var one = new ComponentInstance(component, null);
        ComponentStream texts = one.Stream("first", 0, out ComponentStream into);
        ComponentCall call = one.Begin("first", texts);
        call.Run(100000);
        into.Write(new object[] { "a \u4e00", "b" });
        call.Run(100000);
        Same(call.Result + " " + into.IsClosed, "a \u4e00 True", "a stream of texts and nothing beside it");
    }

    // For a game that knows the functions, a place is one in the first memory.
    static void Order(byte[] module)
    {
        string said = "";
        var imports = new Imports().Add("test:game/log@1.0.0", "log", "ii:", c =>
        {
            said = Encoding.UTF8.GetString(c.Memory.Read(c.Int(0), c.Int(1)).ToArray());
            return 0;
        });
        new Instance(new Module(module), imports).Call("go");
        Same(said, "right", "the memory of the function of the game is the first one");
    }

    static string Escaped(string text)
    {
        var b = new StringBuilder();
        foreach (char c in text.Length > 9 ? text.Substring(0, 9) : text)
            b.Append(((int)c).ToString("X")).Append('.');
        return b.ToString();
    }

    static void Edges(ComponentModule component)
    {
        ComponentInstance one = new ComponentInstance(component, null);
        Same(
            one.Call("grow", 0)
                + " "
                + one.Call("grow", 3)
                + " "
                + one.Call("grow", -1)
                + " "
                + one.Call("grow", 65536)
                + " "
                + one.Call("grow", 2)
                + " "
                + one.Call("grow", 1)
                + " "
                + one.Call("size"),
            "1 -1 -1 -1 1 -1 3",
            "a memory grows to its limit"
        );
        Same(one.Call("second") + "", "3", "a function in a second table");
        Same(one.Call("bools") + "", (0x01010100u) + "", "each yes is a 1 for the next component");
        // 1 + 0x200 of the lane that was loaded, 10, 5, two times 10.
        Same(one.Call("vectors", 10u) + "", (1 + 0x200 + 10 + 5 + 20) + "", "vectors");
        // 1: at the start of the first module nothing was there yet. 100 from the memory, and two functions.
        Same(one.Call("filled") + "", "21101", "places that are filled after the start of their module");
        Same(one.Call("hello") + "", "hello", "a text in a memory that no code uses");
        Same(one.Call("other") + "", "1", "one that cannot grow");
        Same(
            one.Call("unused", 0u) + " " + one.Call("unused", 1u) + " " + one.Call("unused", 2u),
            "77 1077 2000",
            "a register that a case does not use is 0"
        );
        Same(one.Call("nulls") + "", "3", "references without a value");
        Same(one.Call("many") + "", "1785", "more values than registers");
        Same(one.Call("small") + " " + one.Call("after"), "4294967301.75 4294969563", "what runs after a small result");
    }

    // What a component takes and gives back again leaves nothing behind.
    static void Leaks(ComponentModule component)
    {
        var store = new Store();
        var one = Make(component, null, store);
        long after = 0;
        for (int round = 0; round < 3; round++)
        {
            for (uint i = 0; i < 300; i++)
            {
                one.Call("use", i);
                one.Call("take", new Thing { Number = 4 });
                one.Drop((ComponentResource)one.Call("[constructor]box", i));
            }
            // Many at a time, so that the list of handles grows.
            var all = new ComponentResource[600];
            for (uint i = 0; i < all.Length; i++)
                all[i] = (ComponentResource)one.Call("[constructor]box", i);
            foreach (ComponentResource box in all)
                one.Drop(box);
            if (round == 1)
                after = store.BytesUsed;
        }
        Same((store.BytesUsed - after).ToString(), "0", "bytes that stay behind");
    }

    // An interface of the game that uses a resource of a plugin, and functions that the game cannot have.
    static void Uses(ComponentModule component)
    {
        dropped = "";
        ComponentImports Game()
        {
            return new ComponentImports()
                .Add("test:game/shop@1.0.0", "price", c => 5u)
                .AddResource("test:game/shop@1.0.0", "thing", x => dropped += "dropped");
        }
        Same(
            Show(new ComponentInstance(component, Game()).Call("go")) + dropped,
            "UInt32 705",
            "a resource of a plugin in an interface of the game"
        );
        Same(
            Error(() => new ComponentInstance(component, Game()).Call("ask")),
            "Trap: unreachable",
            "a stream of streams from the game"
        );
        Same(
            Error(() => new ComponentInstance(component, Game()).Call("strange")).Split(':')[0],
            "Unlinkable",
            "a stream of streams for the game"
        );
    }

    public static int Run(byte[] tool, string folder)
    {
        ComponentModule Get(params string[] names)
        {
            byte[][] files = Array.ConvertAll(names, x => File.ReadAllBytes(Path.Combine(folder, x + ".wasm")));
            return new ComponentModule(Program.Convert(tool, files));
        }
        ComponentModule component = Get("values");
        ComponentInstance one = Make(component);
        Values(one);
        // An error of the game in the middle of a call leaves nothing behind that the next one would see.
        one = Make(component);
        Later(one);
        Resources(one);
        Mistakes(component);
        Lies(Get("bad"));
        Same(
            Show(new ComponentInstance(Get("two"), null).Call("context")),
            "UInt32 700",
            "the context of two components"
        );
        Memories(Get("memories"));
        GamesResources(Get("lone"), Get("lends"));
        Texts(Get("texts"));
        Asked(Get("texts"));
        Flow(Get("flow"));
        Same(
            Error(() => Program.Convert(tool, true, File.ReadAllBytes(Path.Combine(folder, "flow.wasm"))))
                .Split(':')
                .Last()
                .Trim(),
            "a stream or a future",
            "a stream for a game that knows the functions"
        );
        Order(Program.Convert(tool, true, File.ReadAllBytes(Path.Combine(folder, "order.wasm"))));
        byte[] ForOneThatKnows(string name)
        {
            return Program.Convert(tool, true, File.ReadAllBytes(Path.Combine(folder, name + ".wasm")));
        }
        Known.Test(ForOneThatKnows("known"), Same, Error);
        Same(
            Error(() => ForOneThatKnows("late-text")).Split(':').Last().Trim(),
            "an async function that gives a text or a list",
            "a text of an async function for a game that knows it"
        );
        Edges(Get("edges"));
        Leaks(component);
        Uses(Get("uses", "things"));
        Same(
            Error(() => Get("odd", "things")).Contains("not what its user says").ToString(),
            "True",
            "a plugin whose function gives something else"
        );
        Same(
            new ComponentInstance(Get("errors"), null).Call("why") + "",
            "",
            "an error context for another component: its message may be empty"
        );
        ComponentModule returns = Get("returns");
        string Gives(string name)
        {
            return Error(() => seen = new ComponentInstance(returns, null).Call(name) + "") is string e && e != "none"
                ? e.Split(':')[0]
                : seen;
        }
        Same(
            Gives("right") + " " + Gives("type") + " " + Gives("text") + " " + Gives("encoding"),
            "65 Trap a Trap",
            "what a task returns"
        );
        // C# has no words for a stream of streams. A stranger may name such a function, and only a call of it is a trap.
        ComponentModule unknown = Get("unknown");
        Same(
            string.Join(
                " ",
                new[] { "neither", "plain", "slow" }.Select(name =>
                    Error(() => new ComponentInstance(unknown, null).Call(name)).Split(':')[0]
                )
            ),
            "none Trap Trap",
            "functions of the game with a stream of streams"
        );
        Same(
            Error(() => new ComponentInstance(Get("twice"), new ComponentImports().Add("say", c => null))),
            "none",
            "types that have others twice, 90 times over"
        );
        Same(
            Error(() =>
            {
                var slow = new ComponentConverter(tool, File.ReadAllBytes(Path.Combine(folder, "values.wasm")))
                {
                    MaxSteps = 40000,
                };
                while (!slow.Run(1)) { }
            }),
            "Limit: the component takes too long to become a module",
            "one that takes too long"
        );
        Damaged(Program.Convert(tool, File.ReadAllBytes(Path.Combine(folder, "values.wasm"))));
        Refused(tool, folder);
        Console.WriteLine("the side of C#: " + tests + " tests, " + wrong + " wrong");
        return wrong;
    }
}
