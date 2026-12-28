// The door of unity/Samples/OpenDoor. files FOLDER: writes door.wit. FOLDER: the tests, with what run.sh put there. speed FOLDER: what a call takes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using WasmCore;
using WasmCore.Samples;

static class Program
{
    static Tests t;
    static string folder;

    static Argument A(object o)
    {
        return o == null ? default
            : o is string s ? new Argument { Text = s }
            : o is int i ? new Argument { Whole = i }
            : o is long l ? new Argument { Whole = l }
            : o is double d ? new Argument { Number = d }
            : o is bool b ? new Argument { Yes = b }
            : new Argument { Object = (Thing)o };
    }

    static Argument[] All(object[] a)
    {
        return a.Select(A).ToArray();
    }

    static string Say(Value v)
    {
        return v.Object != null ? "<" + v.Object.TypeName + ">"
            : v.Text != null ? "'" + v.Text + "'"
            : v.Whole != null ? v.Whole + ""
            : v.Number != null ? "~" + v.Number.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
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
        catch (DoorException e)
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

    static string CallAll(Thing o, string name, params object[] a)
    {
        return Try(() => string.Join(" ", o.CallAll(name, All(a)).Select(Say)));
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

    static void Scene()
    {
        SceneManager.Roots.Clear();
        SceneManager.Kept.Clear();
        var canvas = new GameObject("Canvas");
        var shop = new GameObject("Shop");
        var price = new GameObject("Price");
        canvas.transform.Below.Add(shop.transform);
        shop.transform.Below.Add(price.transform);
        ShopWindow window = shop.AddComponent<ShopWindow>();
        window.price = price.AddComponent<Label>();
        shop.SetActive(false);
        SceneManager.Roots.Add(new GameObject("Camera"));
        SceneManager.Roots.Add(canvas);
        SceneManager.Kept.Add(new GameObject("Music"));
    }

    // ---- What works

    static void Works()
    {
        var door = new OpenDoor();
        Thing player = door.TypeOf("Player").Get("Me").Object,
            type = door.TypeOf("Player"),
            bag = door.TypeOf("Inventory");
        t.Same("a static method", Call(bag, "Add", "key", 3) + Inventory.Count("key"), "null3");
        t.Same("its result", Call(bag, "Count", "key"), "3");
        t.Same("out", CallAll(bag, "TryTake", "key", 1), "True 2");
        t.Same(
            "ref and out",
            CallAll(player, "Turn", 5, door.Make("UnityEngine.Vector3", All(new object[] { 1, 2, 3 }))),
            "null 6 <UnityEngine.Vector3> 'out6'"
        );
        t.Same("a private one of the game", Call(player, "Older", 2), "42");
        t.Same("a private field below", Get(player, "age"), "42");
        t.Same("an override", Call(player, "Kind"), "'player'");
        t.Same("a field", Set(player, "Level", 8), "8");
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
        t.Same("an enum by its name", Set(player, "Rank", "Rare"), "'Rare'");
        t.Same("flags", Set(player, "Plays", "Monday, Friday"), "'Monday, Friday'");
        t.Same("null for int?", Set(player, "Pet", null), "null");
        t.Same("a number for int?", Set(player, "Pet", 4), "4");
        t.Same("an object", Set(player, "Friend", player), "<Player>");
        t.Check("the same class too", ReferenceEquals(type, door.TypeOf("Player")));
        t.Check("the same object is the same thing", ReferenceEquals(player.Get("Friend").Object, player));
        t.Same("null for an object", Set(player, "Friend", null), "null");
        t.Same("object takes a text", Set(player, "Any", "q"), "'q'");
        t.Same("object takes a number", Set(player, "Any", 5) + Player.Me.Any.GetType().Name, "5Int32");
        t.Same(
            "object takes a large number",
            Set(player, "Any", 1L << 40) + Player.Me.Any.GetType().Name,
            "1099511627776Int64"
        );
        t.Same("a constant", Get(type, "Most"), "99");
        t.Same(
            "a struct is a copy",
            Try(() =>
            {
                Thing home = player.Get("Home").Object;
                home.Set("x", A(9.5));
                string r = Say(home.Get("x")) + " " + Player.Me.Home.x;
                player.Set("Home", A(home));
                return r + " " + Player.Me.Home.x;
            }),
            "~9.5 1 9.5"
        );
        t.Same(
            "a static property of a struct",
            Try(() => Say(door.TypeOf("UnityEngine.Vector3").Get("one").Object.Get("magnitude"))).Substring(0, 5),
            "~1.73"
        );
        t.Same(
            "an operator",
            Try(() =>
                Say(
                    door.TypeOf("UnityEngine.Vector3")
                        .Call("op_Addition", All(new object[] { player.Get("Home").Object, player.Get("Home").Object }))
                        .Object.Get("y")
                )
            ),
            "~4"
        );
        t.Same(
            "a struct without a constructor",
            Try(() => Say(door.Make("UnityEngine.Vector3", new Argument[0]).Get("x"))),
            "~0"
        );
        t.Same("a new object", Try(() => Say(door.Make("Player", new Argument[0]).Get("Title"))), "'Knight'");

        t.Same("of five the text", Call(player, "Buy", "a"), "'text a'");
        t.Same("of five the whole number", Call(player, "Buy", 3), "'int 3'");
        t.Same("of five the number", Call(player, "Buy", 3.5), "'float 3.5'");
        t.Same("3.0 of a script is whole", Call(player, "Buy", 3.0), "'int 3'");
        t.Same("of five the object", Call(player, "Buy", player), "'player'");
        t.Same(
            "the best and not the first",
            string.Join(" ", new object[] { 1, 1L << 40, 1.5, "a", player }.Select(x => Call(player, "Take", x))),
            "'int' 'long' 'double' 'string' 'object'"
        );
        t.Same("a default", Call(player, "Buy", "a", 2), "'a 2 Rare'");
        t.Same("no default", Call(player, "Buy", "a", 2, "Common"), "'a 2 Common'");
        t.Same(
            "eight types",
            Try(() =>
            {
                Thing v = player
                    .Call("Go", All(new object[] { player.Get("Home").Object, 1, 255, 0.5, null, "ü", true, 2 }))
                    .Object;
                return Say(v.Get("x")) + Say(v.Get("y")) + Say(v.Get("z"));
            }),
            "~10.5~255.5~-1"
        );
        Thing numbers = door.Make("Numbers", new Argument[0]);
        foreach (
            var (field, least, most) in new[]
            {
                ("SByte", -128L, 127L),
                ("Byte", 0, 255),
                ("Short", -32768, 32767),
                ("UShort", 0, 65535),
                ("Int", int.MinValue, int.MaxValue),
                ("UInt", 0, uint.MaxValue),
            }
        )
        {
            t.Same(
                "the least and the most of " + field,
                Set(numbers, field, least) + " " + Set(numbers, field, most),
                least + " " + most
            );
            No("below " + field, Set(numbers, field, least - 1));
            No("above " + field, Set(numbers, field, most + 1));
        }
        t.Same(
            "Long",
            Set(numbers, "Long", long.MinValue) + " " + Set(numbers, "Long", long.MaxValue),
            long.MinValue + " " + long.MaxValue
        );
        No("below ULong", Set(numbers, "ULong", -1));
        t.Same("ULong", Set(numbers, "ULong", long.MaxValue), long.MaxValue + "");
        t.Same("Decimal", Set(numbers, "Decimal", 2.5), "~2.5");
        t.Same("Float", Set(numbers, "Float", 0.5), "~0.5");
        t.Same("Char", Set(numbers, "Char", "ü"), "'ü'");
        t.Same("params is an array", Call(player, "Sum", door.MakeArray("int", All(new object[] { 1, 2, 3 }))), "6");
        t.Same("a large number", Call(player, "Large"), "~1.8446744073709552E+19");

        t.Same(
            "an array",
            Try(() => string.Join(" ", player.Get("Friends").Object.Items().Select(Say))),
            "'Ada' 'Bob'"
        );
        t.Same(
            "into an array",
            Try(() =>
            {
                player.Get("Friends").Object.SetItem(1, A("Eve"));
                return Player.Me.Friends[1];
            }),
            "Eve"
        );
        t.Same(
            "a list",
            Try(() =>
            {
                Thing l = player.Get("Scores").Object;
                l.Call("Add", All(new object[] { 7 }));
                l.SetItem(0, A(1));
                return string.Join(" ", l.Items().Select(Say)) + " " + Say(l.Get("Count"));
            }),
            "1 6 7 3"
        );
        t.Same(
            "a dictionary",
            Try(() =>
            {
                Thing l = player.Get("Coins").Object;
                l.Call("Add", All(new object[] { "gem", 1 }));
                return string.Join(" ", l.Items().Select(Say))
                    + " "
                    + Say(l.Call("get_Item", All(new object[] { "gem" })));
            }),
            "'gold' 4 'gem' 1 1"
        );
        t.Same(
            "a list without end",
            Try(() =>
                player.Call("Endless", new Argument[0]).Object.Items(int.MaxValue).Length
                + " "
                + player.Call("Endless", new Argument[0]).Object.Items(3).Length
            ),
            "10000 3"
        );
        t.Same(
            "none or fewer",
            Try(() =>
                player.Get("Friends").Object.Items(0).Length + " " + player.Get("Friends").Object.Items(-5).Length
            ),
            "0 0"
        );
        t.Same(
            "what a member is",
            player.What("Buy")
                + player.What("Level")
                + player.What("Title")
                + player.What("nothing")
                + "."
                + player.What("GetType")
                + "."
                + player.What("LevelUp"),
            "methodvaluevalue..value"
        );
    }

    static void Unity()
    {
        Scene();
        var door = new OpenDoor();
        t.Same("an object that is off", Try(() => Say(door.Find("Canvas/Shop").Get("activeSelf"))), "False");
        t.Same("its component", Try(() => Say(door.Find("Canvas/Shop/Price", "Label").Get("text"))), "'5 €'");
        t.Same("anywhere", Try(() => door.Find("", "ShopWindow").TypeName), "ShopWindow");
        t.Same("of DontDestroyOnLoad", Try(() => door.Find("Music").TypeName), "UnityEngine.GameObject");
        t.Check(
            "none",
            door.Find("Canvas/No") == null
                && door.Find("No") == null
                && door.Find("") == null
                && door.Find("/") == null
                && door.Find("Camera", "Label") == null
        );
        Thing shop = door.Find("Canvas/Shop"),
            window = shop.Call("GetComponent", All(new object[] { door.TypeOf("ShopWindow") })).Object;
        t.Same(
            "a class goes as a Type",
            Call(window, "Open", "gems") + Get(shop, "activeSelf") + Get(window, "OpenedAt"),
            "nullTrue'gems'"
        );
        t.Same(
            "a new component",
            Try(() => shop.Call("AddComponent", All(new object[] { door.TypeOf("Label") })).Object.TypeName),
            "Label"
        );
        UnityEngine.Object.Destroy(
            (UnityEngine.Object)
                typeof(Thing)
                    .GetField(
                        "Target",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
                    )
                    .GetValue(window)
        );
        No("a destroyed one", Get(window, "OpenedAt"), "destroyed this ShopWindow");
        No("a destroyed one is called", Call(window, "Open", "a"), "destroyed");
        No("a destroyed one is set", Set(window, "OpenedAt", "a"), "destroyed");
        // Nobody may hold it back: null, and not an object that says it is gone.
        t.Same("a destroyed one is given", Call(shop, "GetComponent", door.TypeOf("ShopWindow")), "null");

        Thing player = door.TypeOf("Player").Get("Me").Object;
        var walk = player.Call("Walk", All(new object[] { false })).Object.Wait();
        MonoBehaviour.Frame();
        string first = Player.Me.Level + " " + walk.IsCompleted;
        MonoBehaviour.Frame();
        MonoBehaviour.Frame();
        t.Same("a coroutine", first + " " + Player.Me.Level + " " + walk.IsCompleted, "100 False 200 True");
        walk = player.Call("Walk", All(new object[] { true })).Object.Wait();
        for (int i = 0; i < 4; i++)
            MonoBehaviour.Frame();
        t.Same("a coroutine that fails", walk.Exception?.InnerException.Message, "InvalidOperationException: fell");
    }

    static void Waits()
    {
        var door = new OpenDoor();
        Thing player = door.TypeOf("Player").Get("Me").Object;
        var ask = player.Call("Ask", new Argument[0]).Object.Wait();
        var later = player.Call("Later", All(new object[] { false })).Object.Wait();
        var fails = player.Call("Later", All(new object[] { true })).Object.Wait();
        bool early = ask.IsCompleted || later.IsCompleted || fails.IsCompleted;
        Player.Me.Answer.SetResult(12);
        for (int i = 0; i < 200 && !(ask.IsCompleted && later.IsCompleted && fails.IsCompleted); i++)
            System.Threading.Thread.Sleep(5);
        t.Same(
            "a task",
            early + " " + Say(ask.Result) + " " + Say(later.Result) + " " + fails.Exception?.InnerException.Message,
            "False 12 null InvalidOperationException: too late"
        );
        t.Same(
            "a task with a struct",
            Say(player.Call("Place3", new Argument[0]).Object.Wait().Result),
            "<UnityEngine.Vector3>"
        );
        Player.Me.Level = 7;
        Thing up = door.Callback(),
            won = door.Callback(),
            moved = door.Callback(),
            found = door.Callback();
        t.Same(
            "an event takes a callback",
            Call(player, "add_LevelUp", up)
                + Call(player, "add_Won", won)
                + Set(player, "Moved", moved)
                + Set(player, "Found", found),
            "nullnull<System.Action`1[UnityEngine.Vector3]><System.Action`2[System.String,Rarity]>"
        );
        var before = up.Wait();
        Player.Me.Rise();
        Player.Me.Rise();
        t.Same(
            "who waits gets the first, and the second is kept",
            Say(before.Result) + " " + Say(up.Wait().Result) + " " + up.Wait().IsCompleted,
            "8 9 False"
        );
        t.Same("a callback without a value", Say(won.Wait().Result), "null");
        t.Same("with a struct", Try(() => Say(moved.Wait().Result.Object.Get("y"))), "~2");
        t.Same("with two", Try(() => string.Join(" ", found.Wait().Result.Object.Items().Select(Say))), "'key' 'Rare'");
        for (int i = 0; i < 3000; i++)
            Player.Me.Rise();
        int kept = 0;
        while (won.Wait().IsCompleted)
            kept++;
        t.Same("nobody asks: the last thousand stay", kept, 1000);
        No("a function with a result takes none", Set(player, "Asks", door.Callback()), "Func");
        No("a callback is no text", Set(player, "Title", door.Callback()));
        No("nothing to wait for", Try(() => Say(player.Wait().Result)), "nothing to wait for");
        Player.Me = new Player();
    }

    // ---- What stays closed, and what a guest does wrong

    static void Closed()
    {
        var door = new OpenDoor();
        Thing player = door.TypeOf("Player").Get("Me").Object;
        foreach (
            string name in new[]
            {
                "System.IO.File",
                "System.Diagnostics.Process",
                "System.Type",
                "System.Activator",
                "System.Reflection.Assembly",
                "System.Environment",
                "System.AppDomain",
                "System.Threading.Thread",
                "System.Net.Http.HttpClient",
                "System.Object",
                "System.String",
                "System.Runtime.InteropServices.Marshal",
                "System.Collections.Generic.List`1",
                "UnityEngine.Windows.File",
                "UnityEngine.Security",
                "UnityEngine.Hidden",
                "WasmCore.Module",
                "WasmCore.Samples.OpenDoor",
                "WasmCore.Samples.Thing",
                "WasmCore.Samples.Signal",
                "WasmCore.Samples.OpenDoor+DoorRunner",
                "",
                ".",
                "+",
                "Nothing",
                "Player[]",
                "Player*",
                "Player&",
                "System.IO.File, System.Runtime",
                "System.IO.File, mscorlib, Version=4.0.0.0",
                "Player\0",
                " Player",
                "Player\n",
                "System.Collections.Generic.List`1[[Player]]",
                "Player" + string.Concat(Enumerable.Repeat("[]", 3000)),
                "Player" + string.Concat(Enumerable.Repeat("+", 290)),
                new string('a', 10000000),
            }
        )
        {
            string short_ = name.Length > 40 ? name.Substring(0, 40) + ".." : name;
            var clock = Stopwatch.StartNew();
            string end = Try(() => door.TypeOf(name).TypeName);
            No("closed: " + short_, end);
            t.Check("quickly: " + short_, clock.ElapsedMilliseconds < 1000 && end.Length < 600);
            No("cannot be made: " + short_, Try(() => door.Make(name, new Argument[0]).TypeName));
            No("no array of: " + short_, Try(() => door.MakeArray(name, new Argument[0]).TypeName));
        }

        // An object of a closed class can be held and given back, and not used.
        Thing secret = player.Get("Secret").Object,
            files = player.Get("Folder").Object;
        No("the way over GetType", Call(player, "GetType"), "no GetType");
        No("a Type that the game has", Call(secret, "GetMethods"));
        No("its assembly", Get(secret, "Assembly"));
        No("a folder that the game has", Call(files, "GetFiles"));
        No("a folder's name", Get(files, "FullName"));
        No("a new folder", Call(files, "CreateSubdirectory", "x"));
        t.Same("it can be given back", Set(player, "Folder", files), "<System.IO.DirectoryInfo>");
        No("MemberwiseClone", Call(player, "MemberwiseClone"));
        No("Finalize", Call(player, "Finalize"));
        No("a function of the game's as an object", Call(player.Get("Moved").Object ?? player, "DynamicInvoke"));
        No("an open address", Call(door.TypeOf("UnityEngine.Application"), "OpenURL", "https://a.b"));
        t.Check("nothing was opened", Application.Opened == null);
        t.Same("beside it", Get(door.TypeOf("UnityEngine.Application"), "version"), "'" + Application.version + "'");
        No("not public in Unity", Get(player.Get("Me").Object == null ? player : player, "secret"));
        No("not public below a class of the game", Get(door.Make("Label", new Argument[0]), "secret"));

        // Closed by the studio, on each way.
        door = new OpenDoor();
        door.Closed.Add("Player.Token");
        door.Closed.Add("Inventory");
        door.Closed.Add("Person.age");
        player = door.TypeOf("Player").Get("Me").Object;
        foreach (string way in new[] { "Token", "<Token>k__BackingField", "age" })
        {
            No("a closed member: " + way, Get(player, way));
            No("a closed member is set: " + way, Set(player, way, "a"));
        }
        No("a closed member: get_Token", Call(player, "get_Token"));
        No("a closed member: set_Token", Call(player, "set_Token", "a"));
        No("a closed class", Try(() => door.TypeOf("Inventory").TypeName));
        t.Same("the others", Get(player, "Title"), "'Knight'");

        // Another list.
        door = new OpenDoor("Assembly-CSharp Nothing", "No.Such.Assembly", "UnityEngine.CoreModule UnityEngine");
        No("a namespace that is not named", Try(() => door.TypeOf("Player").TypeName));
        No("another namespace", Try(() => door.TypeOf("UnityEngine.SceneManagement.SceneManager").TypeName));
        t.Same("a named one", Try(() => door.TypeOf("UnityEngine.Vector3").TypeName), "UnityEngine.Vector3");
    }

    static void Wrong()
    {
        var door = new OpenDoor();
        Thing player = door.TypeOf("Player").Get("Me").Object,
            type = door.TypeOf("Player");
        No("no such method", Call(player, "Nothing"), "no Nothing");
        No("an empty name", Call(player, ""));
        string end = Call(player, new string('x', 10000000));
        No("a long name", end);
        t.Check("a long name is not said", end.Length < 300);
        No("an instance method of a class", Call(type, "Kind"), "open and static");
        No("an instance field of a class", Get(type, "Level"), "static");
        No("an instance property of a class", Get(type, "Title"), "static");
        No("a method as a field", Get(player, "Kind"));
        No("a field as a method", Call(player, "Level"));
        No("too many", Call(player, "Kind", 1), "it takes 0");
        No("too few", Call(player, "Older"), "years is missing");
        No("a text for a number", Call(player, "Older", "2"), "years is a System.Int32");
        No("null for a number", Call(player, "Older", new object[] { null }));
        No("a half for a whole", Call(player, "Older", 2.5));
        No("too large a number", Call(player, "Older", 1L << 40));
        No("too large with a point", Call(player, "Older", 1e300));
        No("no number", Call(player, "Older", double.NaN));
        No("yes for a number", Call(player, "Older", true));
        No("below zero for a byte", Call(player, "Go", player.Get("Home").Object, 1, -1, 0.5, null, "c", true, 2));
        No("two letters for one", Call(player, "Go", player.Get("Home").Object, 1, 1, 0.5, null, "cc", true, 2));
        No(
            "infinite for a decimal",
            Call(player, "Go", player.Get("Home").Object, 1, 1, double.PositiveInfinity, null, "c", true, 2)
        );
        No("another object", Set(player, "Friend", door.Make("UnityEngine.Vector3", new Argument[0])));
        No("a class for an object", Set(player, "Friend", type));
        No("a class for object", Set(player, "Any", type));
        No("no value of the enum", Set(player, "Rank", "Epic"));
        No("a number as the enum's name", Set(player, "Rank", "5"));
        No("a number for the enum", Set(player, "Rank", 5));
        No("an empty name of the enum", Set(player, "Rank", ""));
        No("a million names of flags", Set(player, "Plays", string.Concat(Enumerable.Repeat("Monday,", 1000000))));
        No("readonly", Set(player, "Born", 1));
        t.Same("it is as before", Player.Me.Born, 1990);
        No("a constant is set", Set(type, "Most", 1));
        No("a property that only takes is read", Get(player, "Written"));
        No("the method throws", Call(player, "Fails"), "InvalidOperationException: no more keys");
        No("the property throws", Get(door.Make("Label", new Argument[0]), "transform"), "NullReferenceException");
        No("generic", Call(player, "Same", 1), "generic");
        No("gives what lies on the stack", Call(player, "OnStack"), "Span");
        No("takes what lies on the stack", Call(player, "Eats", "a"), "Span");
        No("gives a struct of the stack", Call(door.Make("Holder", new Argument[0]), "Give"), "OnlyOnStack");
        No("gives a place", Call(player, "Place"));
        No("gives an address", Call(player, "Address"));
        No("a struct of the stack is made", Try(() => door.Make("OnlyOnStack", new Argument[0]).TypeName));
        No("an array of them", Try(() => door.MakeArray("OnlyOnStack", new Argument[0]).TypeName));
        No("a static class is made", Try(() => door.Make("Inventory", new Argument[0]).TypeName));
        No("no such constructor", Try(() => door.Make("Player", All(new object[] { 1, 2, 3 })).TypeName));
        No("a wrong entry", Try(() => door.MakeArray("int", All(new object[] { 1, "a" })).TypeName), "item 1");
        No(
            "a wrong entry later",
            Try(() =>
            {
                player.Get("Scores").Object.SetItem(0, A("a"));
                return "";
            })
        );
        No(
            "no such place",
            Try(() =>
            {
                player.Get("Scores").Object.SetItem(99, A(1));
                return "";
            })
        );
        No(
            "a place below zero",
            Try(() =>
            {
                player.Get("Friends").Object.SetItem(-1, A("a"));
                return "";
            })
        );
        No(
            "places of an object",
            Try(() =>
            {
                player.SetItem(0, A(1));
                return "";
            })
        );
        No("entries of an object", Try(() => player.Items().Length + ""));
        No(
            "a key that is not there",
            Try(() => Say(player.Get("Coins").Object.Call("get_Item", All(new object[] { "no" })))),
            "KeyNotFound"
        );
        No(
            "the same key twice",
            Try(() => Say(player.Get("Coins").Object.Call("Add", All(new object[] { "gold", 1 }))))
        );
        No("null as a key", Try(() => Say(player.Get("Coins").Object.Call("get_Item", All(new object[] { null })))));
        // An object in itself: nothing here walks into it.
        t.Same(
            "an object in itself",
            Try(() => player.Call("Loop", new Argument[0]).Object.Get("Friend").Object.Get("Friend").Object.TypeName),
            "Player"
        );
        Player.Me.Friend = null;
        // Fields that hold more than one of the kinds: the first counts, and nothing falls over.
        t.Same(
            "two kinds at once",
            Try(() =>
            {
                player.Set("Title", new Argument { Text = "a", Whole = 3 });
                return Player.Me.Title;
            }),
            "a"
        );
        Player.Me = new Player();
    }

    // Wrong names in a row cost a look into a table, and nothing stays of them.
    static void Many()
    {
        var door = new OpenDoor();
        Thing player = door.TypeOf("Player").Get("Me").Object;
        Call(player, "no");
        long before = GC.GetTotalMemory(true);
        for (int i = 0; i < 20000; i++)
        {
            Call(player, "no" + i);
            Try(() => door.TypeOf("No" + i).TypeName);
        }
        t.Check(
            "wrong names leave nothing",
            GC.GetTotalMemory(true) - before < 200000,
            GC.GetTotalMemory(true) - before + " bytes"
        );
        before = GC.GetTotalMemory(true);
        for (int i = 0; i < 20000; i++)
            door.Make("Player", new Argument[0]).Get("Friends");
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        t.Check(
            "objects that nobody has any more are gone",
            GC.GetTotalMemory(true) - before < 2000000,
            GC.GetTotalMemory(true) - before + " bytes"
        );
    }

    // ---- Guests

    static byte[] Bytes(string name)
    {
        return File.ReadAllBytes(Path.Combine(folder, name));
    }

    static ScriptHost Scripts(OpenDoor door, bool lua, ForSpeed fast = null)
    {
        ScriptHost s = new ScriptHost().Give(door).Give(fast ?? new ForSpeed());
        var engine = new Module(Bytes(lua ? "lua.wasm" : "quickjs.wasm"));
        var i = new Instance(
            engine,
            s.AddTo(new Imports()),
            new Store(new Limits { Fuel = 50000000, Bytes = 64 << 20 })
        );
        i.Call("_initialize");
        s.First(i);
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

    static void Languages(bool lua)
    {
        string of = lua ? ", Lua" : ", JavaScript";
        Scene();
        Player.Me = new Player();
        var door = new OpenDoor();
        ScriptHost s = Scripts(door, lua);
        int keys = Inventory.Count("key");
        t.Same(
            "the event of the sample" + of,
            Run(s, File.ReadAllText(Path.Combine(folder, lua ? "later.lua.txt" : "later.js.txt"))),
            ""
        );
        GameObject shop = SceneManager.Roots[1].transform.Below[0].gameObject;
        t.Same(
            "what it did" + of,
            shop.activeSelf
                + ((ShopWindow)shop.GetComponent(typeof(ShopWindow))).OpenedAt
                + ((ShopWindow)shop.GetComponent(typeof(ShopWindow))).price.text
                + shop.transform.localScale.x
                + " "
                + (Inventory.Count("key") - keys),
            "Truewinter3 €1.2 3"
        );
        Func<string, string, string> run = (js, l) => Run(s, lua ? l : js);
        t.Same(
            "numbers, texts and yes" + of,
            run(
                "var P = app.class('Player').Me; [P.Level, P.Title, P.Buy('a', 2), P.Buy(2.5), P.Pet, P.Friend === null, P.Sum(app.array('int', [1, 2]))].join()",
                "P = app.class('Player').Me return table.concat({P.Level, P.Title, P.Buy('a', 2), P.Buy(2.5), P.Pet, tostring(P.Friend == nil), P.Sum(app.array('int', {1, 2}))}, ',')"
            ),
            "7,Knight,a 2 Rare,float 2.5,3,true,3"
        );
        t.Same(
            "ref and out" + of,
            run(
                "P.callAll('Turn', 1, P.Home).filter(x => typeof x !== 'object').join()",
                "local a, b, c, d = P.callAll('Turn', 1, P.Home) return b .. ',' .. d"
            ),
            "2,out2"
        );
        t.Same("items" + of, run("P.Coins.items().join()", "return table.concat(P.Coins.items(), ',')"), "gold,4");
        t.Same(
            "put" + of,
            run(
                "P.Friends.put(0, 'Zoe'); P.Friends.items(1)[0]",
                "P.Friends.put(0, 'Zoe') return P.Friends.items(1)[1]"
            ),
            "Zoe"
        );
        No("the method throws" + of, run("P.Fails()", "P.Fails()"), "no more keys");
        t.Same(
            "yes and no" + of,
            run(
                "P.Any = true; var yes = P.Any; P.Any = false; yes + ',' + P.Any",
                "P.Any = true local yes = P.Any P.Any = false return tostring(yes) .. ',' .. tostring(P.Any)"
            ),
            "true,false"
        );
        if (!lua)
        {
            Run(s, "var level = 0; (async () => { level = (await P).Level; })(); 1");
            s.Update();
            t.Same("an await of an object", Run(s, "level"), "7");
        }
        t.Same(
            "a script catches it" + of,
            run("try { P.Fails(); } catch (e) { 'caught' }", "return pcall(P.Fails) and 'no' or 'caught'"),
            "caught"
        );
        No(
            "a class that is closed" + of,
            run("app.class('System.IO.File')", "app.class('System.IO.File')"),
            "no class"
        );
        No("a script's own object" + of, run("P.Any = { a: 1 }", "P.Any = { a = 1 }"), "takes no");
        No("a member that is not there" + of, run("P.Nothing", "return P.Nothing"), "no field or property Nothing");
        No(
            "arguments that are no list" + of,
            run("door.typeOf('Player').call('Kind', 5)", "door.typeOf('Player'):call('Kind', 5)")
        );
        No("a name that is no text" + of, run("door.typeOf(null)", "door.typeOf(nil)"));
        // Waits.
        run(
            "var got = []; (async () => { got.push(await P.Ask().wait()); const up = app.callback(); P.add_LevelUp(up); for (;;) got.push(await up.wait()); })(); 1",
            "got = {} coroutine.wrap(function() got[1] = P.Ask().wait() local up = app.callback() P.add_LevelUp(up) while true do got[#got + 1] = up.wait() end end)()"
        );
        Player.Me.Answer.SetResult(5);
        for (int i = 0; i < 20; i++)
        {
            System.Threading.Thread.Sleep(2);
            s.Update();
        }
        Player.Me.Rise();
        s.Update();
        Player.Me.Rise();
        s.Update();
        s.Update();
        t.Same("a task and an event" + of, run("got.join()", "return table.concat(got, ',')"), "5,8,9");
        // The game calls the script while the script calls the game, for as long as both like.
        Player.Me.Plugin = text => s.Call("back", text) + "";
        t.Same(
            "there and back" + of,
            run(
                "globalThis.back = x => x + '!'; P.AskPlugin('hi')",
                "function back(x) return x .. '!' end return P.AskPlugin('hi')"
            ),
            "hi!"
        );
        No(
            "there and back without end" + of,
            run(
                "globalThis.back = x => P.AskPlugin(x); back('hi')",
                "function back(x) return P.AskPlugin(x) end return back('hi')"
            )
        );
    }

    static void Plugin()
    {
        Scene();
        Player.Me = new Player();
        var host = new GuestHost();
        var p = new Instance(
            new Module(Bytes("later.wasm")),
            new OpenDoor().AddTo(new Imports(), host),
            new Store(new Limits { Fuel = 500000000, Bytes = 64 << 20 })
        );
        Func<long, string> said = at => System.Text.Encoding.UTF8.GetString(p.Memory.Read((int)(at >> 32), (int)at));
        int keys = Inventory.Count("key");
        t.Same("the event of the sample, Rust", said((long)p.Call("event")), "good");
        GameObject shop = SceneManager.Roots[1].transform.Below[0].gameObject;
        t.Same(
            "what it did, Rust",
            shop.activeSelf
                + ((ShopWindow)shop.GetComponent(typeof(ShopWindow))).OpenedAt
                + ((ShopWindow)shop.GetComponent(typeof(ShopWindow))).price.text
                + shop.transform.localScale.x
                + " "
                + (Inventory.Count("key") - keys),
            "Truewinter3 €1.2 3"
        );
        t.Same("it let go of all", host.Objects, 0);
        string[] wrong = said((long)p.Call("wrong")).Split('\n');
        string[] want =
        {
            "no class System.IO.File",
            "no more keys",
            "years is a System.Int32",
            "no field or property Nothing",
            "readonly",
            "Some(\"a 2 Rare\")",
            "Some(2)",
            "Some(Some(\"gold\"))",
        };
        for (int i = 0; i < want.Length; i++)
            t.Check(
                "in Rust: " + want[i],
                wrong.Length == want.Length && wrong[i].Contains(want[i]),
                string.Join(" | ", wrong)
            );
        t.Same(
            "50,000 frames that let go of nothing hold one object",
            Try(() =>
            {
                p.Call("frames", 50000);
                return host.Objects + "";
            }),
            "1"
        );
        Execution wait = p.Begin("waits");
        for (int i = 0; i < 40 && !wait.IsDone; i++)
        {
            wait.Run(10000000);
            host.Update();
            System.Threading.Thread.Sleep(2);
            if (i == 3)
                Player.Me.Answer.SetResult(5);
            if (i == 20 || i == 25)
                Player.Me.Rise();
        }
        t.Same("a task and an event, Rust", wait.IsDone ? said(wait.Result) : "waits", "Some(5) Some(8) Some(9)");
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
        var door = new OpenDoor();
        Thing player = door.TypeOf("Player").Get("Me").Object,
            bag = door.TypeOf("Inventory");
        Call(player, "Rise");
        Call(bag, "Count", "key");
        Console.WriteLine("the first use: " + clock.Elapsed.TotalMilliseconds.ToString("0.0") + " ms");
        Argument[] none = new Argument[0],
            key = All(new object[] { "key", 1 });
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
                    ? "bag = app.class('Inventory') P = app.class('Player').Me raw = door.typeOf('Inventory')"
                    : "var bag = app.class('Inventory'), P = app.class('Player').Me, raw = door.typeOf('Inventory')"
            );
            loop("a class with [Guest]", "fast.add('key', 1)", "fast.add('key', 1)");
            loop("bag.Add(..)", "bag.Add('key', 1)", "bag.Add('key', 1)");
            loop(
                "the door itself",
                "raw.call('Add', [{ text: 'key' }, { whole: 1 }])",
                "raw:call('Add', {{ text = 'key' }, { whole = 1 }})"
            );
            loop("P.Level", "P.Level", "local x = P.Level");
        }
    }

    static int Main(string[] a)
    {
        if (a[0] == "files")
        {
#if GUEST_FILES
            WasmCore.Generated.GuestFiles.Write(a[1]);
#endif
            return 0;
        }
        folder = a[a.Length - 1];
        if (a[0] == "speed")
        {
            Speed();
            return 0;
        }
        t = new Tests(Path.Combine(folder, "known.txt"), "door");
        Works();
        Unity();
        Waits();
        Closed();
        Wrong();
        // The page of the test gives the program one long frame, and WebGL collects garbage between frames only.
#if !UNITY_WEBGL
        Many();
#endif
        Languages(false);
        Languages(true);
        Plugin();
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
