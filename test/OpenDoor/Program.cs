// The door of unity/Samples/OpenDoor. With DOOR_LARGE the same tests run on the large door, OpenDoorLarge: that is the promise that what runs on the small one runs there. Only what the small one cannot do is left out then, in Limits, and Large.cs has what the large one has more. files FOLDER: writes door.wit. FOLDER: the tests, with what run.sh put there. speed FOLDER: what a call takes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using PocketWasm;
using PocketWasm.Samples;
using UnityEngine;
using UnityEngine.SceneManagement;

static partial class Program
{
#if DOOR_LARGE
    const bool IsLarge = true;
#else
    const bool IsLarge = false;
#endif
    static Tests t;
    static string folder;

    static Value A(object o)
    {
        return o == null ? default
            : o is string s ? new Value { Text = s }
            : o is bool b ? new Value { Yes = b }
            : o is Thing t ? new Value { Object = t }
            : new Value { Number = Convert.ToDouble(o) };
    }

    static Value[] All(object[] a)
    {
        return a.Select(A).ToArray();
    }

    static string Say(Value v)
    {
        return v.Object != null ? "<object>"
            : v.Text != null ? "'" + v.Text + "'"
            : v.Number != null ? v.Number.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
            : v.Yes != null ? v.Yes + ""
            : "null";
    }

    // What a call gives, as a text. Any exception but that of the door is a hole.
    static string Try(Func<string> work)
    {
        try
        {
            return work();
        }
        catch (InvalidOperationException e)
        {
            return "no: " + e.Message;
        }
        catch (Exception e)
        {
            return "HOLE " + e.GetType().Name + ": " + e.Message.Split('\n')[0];
        }
    }

    static string Call(Thing o, string name, params object[] a)
    {
        return Try(() => Say(o.Call(name, All(a))));
    }

    static string Get(Thing o, string name)
    {
        return Try(() => Say(o.Get(name)));
    }

    static string Set(Thing o, string name, object value)
    {
        return Try(() =>
        {
            o.Set(name, A(value));
            return Say(o.Get(name));
        });
    }

    static void No(string name, string got, string word = "")
    {
        t.Check(name, got.StartsWith("no: ") && got.Contains(word), got);
    }

    static ShopWindow Scene()
    {
        SceneManager.Roots.Clear();
        var shop = new GameObject("Shop");
        ShopWindow window = shop.AddComponent<ShopWindow>();
        window.Price = shop.AddComponent<Label>();
        shop.SetActive(false);
        SceneManager.Roots.Add(new GameObject("Camera"));
        SceneManager.Roots.Add(shop);
        Player.Me = new Player();
        return window;
    }

    static OpenDoor Open()
    {
        return new OpenDoor(typeof(Player).Assembly);
    }

    static void Works()
    {
        ShopWindow shop = Scene();
        OpenDoor door = Open();
        Thing type = door.TypeOf("Player"),
            player = type.Get("Me").Object,
            bag = door.TypeOf("Inventory");
        t.Same("a static method", Call(bag, "Add", "key", 3) + Inventory.Count("key"), "null3");
        t.Same("its result", Call(bag, "Count", "key"), "3");
        t.Same("an override", Call(player, "Kind"), "'player'");
        t.Same("a field", Set(player, "Level", 8) + Player.Me.Level, "88");
        t.Same("a property", Set(player, "Title", "König"), "'König'");
        t.Same(
            "a property that only takes",
            Try(() =>
            {
                player.Set("Written", A(9));
                return Player.Me.Level + "";
            }),
            "9"
        );
        t.Same("a constant", Get(type, "Most"), "99");
        t.Same("an enum by its name", Set(player, "Rank", "Rare") + Player.Me.Rank, "'Rare'Rare");
        t.Same("int?", Set(player, "Pet", null) + Set(player, "Pet", 4), "null4");
        t.Same("an object", Set(player, "Friend", player) + (Player.Me.Friend == Player.Me), "<object>True");
        t.Same("null for an object", Set(player, "Friend", null), "null");
        t.Same("yes", Set(player, "Any", true), "True");
        t.Same("by the number of arguments", Call(player, "Buy", "a", 2, "Common"), "'a 2 Common'");
        t.Same(
            "an object of a class that is not open goes back",
            Try(() =>
            {
                player.Set("Folder", player.Get("Folder"));
                return Player.Me.Folder.Name.Length > 0 ? "good" : "";
            }),
            "good"
        );
        t.Same(
            "a component that is off",
            Try(() => Call(door.Find("ShopWindow"), "Open", "gems") + shop.OpenedAt),
            "nullgems"
        );
        t.Same("none in the scene", Try(() => door.Find("Nobody") == null ? "null" : "one"), "null");
        // Each kind of number, to its ends.
        Thing numbers = door.TypeOf("Numbers").Get("One").Object;
        foreach (
            var (field, least, most) in new[]
            {
                ("Byte", 0L, 255L),
                ("Short", -32768, 32767),
                ("Int", int.MinValue, int.MaxValue),
                ("UInt", 0, uint.MaxValue),
                ("Long", -(1L << 53), 1L << 53),
            }
        )
        {
            t.Same(
                "the ends of " + field,
                Set(numbers, field, least) + " " + Set(numbers, field, most),
                least + " " + most
            );
            No("below " + field, Set(numbers, field, least - 2), "has to be");
            No("above " + field, Set(numbers, field, most + 2), "has to be");
            t.Same(field + " is as before", Get(numbers, field), most + "");
        }
        t.Same("Float", Set(numbers, "Float", 0.5), "0.5");
        Numbers.One.Long = (1L << 53) + 1;
        No("a long that no double has", Get(numbers, "Long"), "no number");
        No("a decimal", Get(numbers, "Decimal"), "no number");
        No("a decimal is set", Set(numbers, "Decimal", 1));
    }

    // The game without the line that keeps it: what is gone is said, and what is there works.
    static void Stripped()
    {
        Scene();
        Thing player = Open().TypeOf("Player").Get("Me").Object;
        No("a method that is gone", Call(player, "Two", "a", "b"), "Unity took it out");
        No("a property that is gone", Get(player, "Written"), "Unity took it out");
        No(
            "a class that is gone",
            Try(() =>
            {
                Open().TypeOf("Never");
                return "open";
            }),
            "no class Never"
        );
        t.Same("what the game uses is there", Get(player, "Level"), "7");
    }

    static void Wrong()
    {
        ShopWindow shop = Scene();
        OpenDoor door = Open();
        Thing type = door.TypeOf("Player"),
            player = type.Get("Me").Object,
            window = door.Find("ShopWindow");
        foreach (
            string name in new[]
            {
                "System.IO.File",
                "System.Type",
                "System.Collections.Generic.List`1",
                "PocketWasm.Module",
                "PocketWasm.Samples.OpenDoor",
                "PocketWasm.Samples.Thing",
                "",
                ".",
                "Nothing",
                "Player[]",
                "Player*",
                "Player\0",
                "System.IO.File, mscorlib, Version=4.0.0.0",
                "Player" + string.Concat(Enumerable.Repeat("[]", 3000)),
                new string('a', 10000000),
            }
        )
        {
            string end = Try(() =>
            {
                door.TypeOf(name);
                return "open";
            });
            No("closed: " + (name.Length > 40 ? name.Substring(0, 40) + ".." : name), end, "no class");
            t.Check("a name is not said whole", end.Length < 300);
        }
        // This file stands beside the game in a real one.
        OpenDoor own = new OpenDoor();
        foreach (string name in new[] { "PocketWasm.Samples.OpenDoor", "PocketWasm.Samples.Thing" })
            No(
                "the door opens no door: " + name,
                Try(() =>
                {
                    own.TypeOf(name);
                    return "open";
                }),
                "no class"
            );

        // What Unity stripped looks like what never was.
        No("no such method", Call(player, "Nothing"), "no public Nothing with 0 arguments, or Unity took it out");
        No("no such field", Get(player, "Nothing"), "no public Nothing, or Unity took it out");
        No("no such field to set", Set(player, "Nothing", 1), "no public Nothing");
        No("a long name", Call(player, new string('x', 10000000)));
        No("the way over GetType", Call(player, "GetType"), "no public");
        No("a Type that the game has", Call(player.Get("Secret").Object, "GetMethods"));
        No("a folder that the game has", Get(player.Get("Folder").Object, "FullName"));
        No("a field of a class that is not open", Get(player.Get("Pair").Object, "Item1"));
        No("too many arguments", Call(player, "Kind", 1), IsLarge ? "it takes 0" : "with 1 arguments");
        No("too few", Call(player, "Buy"), IsLarge ? "has to be a" : "with 0 arguments");
        No("an instance method of a class", Call(type, "Kind"), "needs an object");
        No("an instance field of a class", Get(type, "Level"), "needs an object");
        No("a text for a number", Set(player, "Level", "2"), "has to be a System.Int32");
        No("yes for a number", Set(player, "Level", true));
        No("null for a number", Set(player, "Level", null));
        No("a half for a whole", Set(player, "Level", 2.5));
        No("no number", Set(player, "Level", double.NaN));
        No("infinite", Set(player, "Level", double.PositiveInfinity));
        No("too large for a float", Set(door.TypeOf("Numbers").Get("One").Object, "Float", 1e300));
        No("a number for a text", Set(player, "Title", 1));
        No("another object", Set(player, "Friend", window));
        No("a class for an object", Set(player, "Friend", type), "has to be a Player");
        No("no value of the enum", Set(player, "Rank", "Epic"), "has to be a Rarity");
        No("a number as the enum's name", Set(player, "Rank", "5"));
        Player.Me.Rank = (Rarity)3;
        No("an enum's value without a name", Get(player, "Rank"));
        No("readonly", Set(player, "Born", 1), "readonly");
        No("a constant is set", Set(type, "Most", 1), "readonly");
        No("a property that only takes is read", Get(player, "Written"));
        No("a field of a copy", Set(door.TypeOf("Holder").Get("Copy").Object, "Points", 1), "is a copy");
        No("the method throws", Call(player, "Fails"), "Fails: InvalidOperationException: no more keys");
        No("the property throws", Get(player, "Bad"), "NullReferenceException");
        No("generic", Call(player, "Same", 1), "generic");
        No("gives what lies on the stack", Call(player, "OnStack"));
        No("takes what lies on the stack", Call(player, "Eats", "a"));
        No("gives a struct of the stack", Call(door.TypeOf("Holder"), "Give"));
        No("gives a place", Call(player, "Place"));
        No("gives an address", Call(player, "Address"));
        No("ref", Call(player, "Turn", 1));
        No("ref with nothing", Call(player, "Turn", new object[] { null }));
        t.Same("the level is as before", Player.Me.Level, 7);
        No("no component", Try(() => door.Find("Player") + ""), "no component");
        t.Same(
            "two kinds at once: an object before a text before yes",
            Try(() =>
            {
                player.Set("Title", new Value { Text = "a", Yes = true });
                return Player.Me.Title;
            }),
            "a"
        );

        UnityEngine.Object.Destroy(shop);
        No("a destroyed one is read", Get(window, "OpenedAt"), "destroyed this ShopWindow");
        No("a destroyed one is set", Set(window, "OpenedAt", "a"), "destroyed");
        No("a destroyed one is called", Call(window, "Open", "a"), "destroyed");
        No("a destroyed one is given to the game", Set(player, "Any", window), "destroyed");
        Player.Me.Any = shop;
        t.Same("a destroyed one comes as null", Get(player, "Any"), "null");
    }

    // What only the large door can.
    static void Limits()
    {
        Scene();
        OpenDoor door = Open();
        Thing player = door.TypeOf("Player").Get("Me").Object,
            window = door.Find("ShopWindow");
        No("private", Get(player, "age"));
        No("a private method", Call(player, "Older", 1));
        No("Unity's own members", Get(window, "gameObject"));
        No("two methods with as many", Call(player, "Buy", 1), "more than one Buy");
        No(
            "closed: UnityEngine.Time",
            Try(() =>
            {
                door.TypeOf("UnityEngine.Time");
                return "open";
            }),
            "no class"
        );
    }

    // ---- Guests

    static byte[] Bytes(string name)
    {
        return File.ReadAllBytes(Path.Combine(folder, name));
    }

    static ScriptHost Scripts(OpenDoor door, bool lua, ForSpeed fast = null)
    {
        ScriptHost s = new ScriptHost().Add(door).Add(fast ?? new ForSpeed());
        var engine = new Module(Bytes(lua ? "lua.wasm" : "quickjs.wasm"));
        var i = new Instance(
            engine,
            s.AddTo(new Imports()),
            new Store(new Limits { Fuel = 50000000, Bytes = 64 << 20 })
        );
        i.Call("_initialize");
        s.Start(i);
        s.Run(
            File.ReadAllText(Path.Combine(folder, lua ? "door.lua.txt" : "door.js.txt")),
            lua ? "door.lua" : "door.js"
        );
        return s;
    }

    static string Run(ScriptHost s, string script)
    {
        try
        {
            return s.Run(script) + "";
        }
        catch (ScriptError e)
        {
            return "no: " + e.Message;
        }
        catch (Exception e)
        {
            return "HOLE " + e.GetType().Name + ": " + e.Message;
        }
    }

    static string Did(ShopWindow shop, int keys)
    {
        return shop.gameObject.activeSelf + shop.OpenedAt + shop.Price.Text + (Inventory.Count("key") - keys);
    }

    static void Languages(bool lua)
    {
        string of = lua ? ", Lua" : ", JavaScript";
        ShopWindow shop = Scene();
        ScriptHost s = Scripts(Open(), lua);
        int keys = Inventory.Count("key");
        t.Same(
            "the event of the sample" + of,
            Run(s, File.ReadAllText(Path.Combine(folder, lua ? "later.lua.txt" : "later.js.txt"))),
            ""
        );
        t.Same("what it did" + of, Did(shop, keys), "Truewinter3 €3");
        Func<string, string, string> run = (js, l) => Run(s, lua ? l : js);
        run("var P = get(door.typeOf('Player'), 'Me')", "P = get(door.typeOf('Player'), 'Me')");
        t.Same(
            "yes, no and null" + of,
            run(
                "set(P, 'Any', false); const no = get(P, 'Any'); set(P, 'Any', null); no + ',' + get(P, 'Any')",
                "set(P, 'Any', false) local no = get(P, 'Any') set(P, 'Any', nil) return tostring(no) .. ',' .. tostring(get(P, 'Any'))"
            ),
            lua ? "false,nil" : "false,null"
        );
        t.Same(
            "null between arguments" + of,
            run("call(P, 'Two', null, 'b')", "return call(P, 'Two', nil, 'b')"),
            ",b"
        );
        t.Same(
            "an object there and back" + of,
            run(
                "set(P, 'Friend', P); get(get(P, 'Friend'), 'Title')",
                "set(P, 'Friend', P) return get(get(P, 'Friend'), 'Title')"
            ),
            "Knight"
        );
        No("the method throws" + of, run("call(P, 'Fails')", "call(P, 'Fails')"), "no more keys");
        t.Same(
            "a script catches it" + of,
            run(
                "try { call(P, 'Fails'); } catch (e) { 'caught' }",
                "return pcall(call, P, 'Fails') and 'no' or 'caught'"
            ),
            "caught"
        );
        No(
            "a class that is closed" + of,
            run("door.typeOf('System.IO.File')", "door.typeOf('System.IO.File')"),
            "no class"
        );
        No("a script's own object" + of, run("set(P, 'Any', { a: 1 })", "set(P, 'Any', { a = 1 })"));
        // The game calls the script while the script calls the game, for as long as both like.
        Player.Me.Plugin = text => s.Call("back", text) + "";
        No(
            "there and back without end" + of,
            run(
                "globalThis.back = x => call(P, 'AskPlugin', x); back('hi')",
                "function back(x) return call(P, 'AskPlugin', x) end return back('hi')"
            )
        );
    }

    static void Plugin()
    {
        ShopWindow shop = Scene();
        var host = new GuestHost();
        var p = new Instance(
            new Module(Bytes("later.wasm")),
            Open().AddTo(new Imports(), host),
            new Store(new Limits { Fuel = 500000000, Bytes = 64 << 20 })
        );
        Func<long, string> said = at => System.Text.Encoding.UTF8.GetString(p.Memory.Read((int)(at >> 32), (int)at));
        int keys = Inventory.Count("key");
        t.Same("the event of the sample, Rust", said((long)p.Call("event")), "good");
        t.Same("what it did, Rust", Did(shop, keys), "Truewinter3 €3");
        t.Same("it let go of all", host.Objects, 0);
        string[] wrong = said((long)p.Call("wrong")).Split('\n');
        string[] want =
        {
            "no class System.IO.File",
            "no more keys",
            "has to be a System.Int32",
            "no public Nothing",
            "readonly",
        };
        for (int i = 0; i < want.Length; i++)
            t.Check(
                "in Rust: " + want[i],
                wrong.Length == want.Length && wrong[i].Contains(want[i]),
                string.Join(" | ", wrong)
            );
    }

    // ---- What a call takes: the door against a class with [Guest], from C# and from guests

    static void Time(string name, int count, Action work)
    {
        work();
        GC.Collect();
        // Few calls, so that no collection comes in between.
        long before = GC.GetTotalMemory(false);
        for (int i = 0; i < 5000; i++)
            work();
        long bytes = GC.GetTotalMemory(false) - before;
        double best = double.MaxValue;
        for (int round = 0; round < 5; round++)
        {
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < count; i++)
                work();
            best = Math.Min(best, clock.Elapsed.TotalMilliseconds * 1e6 / count);
        }
        Console.WriteLine(
            name + ": " + best.ToString("0") + " ns, " + (bytes < 0 ? "?" : bytes / 5000 + "") + " bytes"
        );
    }

    static void Speed()
    {
        Scene();
        var clock = Stopwatch.StartNew();
        OpenDoor door = Open();
        Thing player = door.TypeOf("Player").Get("Me").Object,
            bag = door.TypeOf("Inventory");
        Call(bag, "Add", "key", 1);
        Console.WriteLine("the first use: " + clock.Elapsed.TotalMilliseconds.ToString("0.0") + " ms");
        Value[] key = All(new object[] { "key", 1 });
        var method = typeof(Inventory).GetMethod("Add");
        var given = new object[] { "key", 1 };
        const int N = 50000;
        Time("C#, Inventory.Add itself", N * 20, () => Inventory.Add("key", 1));
        Time("C#, a kept MethodInfo", N, () => method.Invoke(null, given));
        Time("C#, a MethodInfo looked for each time", N, () => typeof(Inventory).GetMethod("Add").Invoke(null, given));
        Time("C#, the door", N, () => bag.Call("Add", key));
        Time("C#, the door reads a field", N, () => player.Get("Level"));
        Time("C#, the door sets a property", N, () => player.Set("Title", key[0]));
        Time("C#, a class by its name", N, () => door.TypeOf("Inventory"));
        var fast = new ForSpeed();
        foreach (bool lua in new[] { false, true })
        {
            string of = lua ? "Lua, " : "JavaScript, ";
            ScriptHost s = Scripts(door, lua, fast);
            Action<string, string, string> loop = (name, js, l) =>
            {
                s.Run(
                    lua
                        ? "function work() for i = 1, 100 do " + l + " end end"
                        : "function work() { for (let i = 0; i < 100; i++) " + js + "; }"
                );
                double best = double.MaxValue;
                for (int i = 0; i < 40; i++)
                {
                    clock.Restart();
                    s.Call("work");
                    best = Math.Min(best, clock.Elapsed.TotalMilliseconds * 10);
                }
                Console.WriteLine(of + name + ": " + best.ToString("0.0") + " µs");
            };
            s.Run(
                lua
                    ? "bag = door.typeOf('Inventory') P = get(door.typeOf('Player'), 'Me')"
                    : "var bag = door.typeOf('Inventory'), P = get(door.typeOf('Player'), 'Me')"
            );
            loop("a class with [Guest]", "fast.add('key', 1)", "fast.add('key', 1)");
            loop("call(bag, 'Add', ..)", "call(bag, 'Add', 'key', 1)", "call(bag, 'Add', 'key', 1)");
            loop("get(P, 'Level')", "get(P, 'Level')", "local x = get(P, 'Level')");
        }
    }

    static int Main(string[] a)
    {
        if (a[0] == "files")
        {
#if GUEST_FILES
            PocketWasm.Generated.GuestFiles.Write(a[1]);
#endif
            return 0;
        }
        folder = a[a.Length - 1];
        if (a[0] == "stripped")
        {
            t = new Tests(Path.Combine(folder, "known.txt"), "door");
            Stripped();
            return t.Done();
        }
        if (a[0] == "speed")
        {
            Speed();
            return 0;
        }
        t = new Tests(Path.Combine(folder, "known.txt"), "door");
        Works();
        Wrong();
#if DOOR_LARGE
        Large();
#else
        Limits();
#endif
        Languages(false);
        Languages(true);
        Plugin();
#if DOOR_LARGE
        LargeScripts(false);
        LargeScripts(true);
#endif
        return t.Done();
    }
}

[Guest("fast")]
public sealed partial class ForSpeed
{
    public void Add(string item, int count)
    {
        Inventory.Add(item, count);
    }
}
