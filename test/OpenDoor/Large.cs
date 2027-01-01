// What the large door has more than the small one, and what stays closed in it.
#if DOOR_LARGE
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using PocketWasm;
using PocketWasm.Samples;

static partial class Program
{
    static string All(Thing o, string name, params object[] a)
    {
        return Try(() => string.Join(" ", o.CallAll(name, All(a)).Select(Say)));
    }

    static string Items(Thing o, int most = 1000)
    {
        return Try(() => string.Join(" ", o.Items(most).Select(Say)));
    }

    // The window stands at Canvas/Shop here.
    static ShopWindow Deep()
    {
        ShopWindow window = Scene();
        var canvas = new GameObject("Canvas");
        canvas.transform.Below.Add(window.transform);
        SceneManager.Roots.Add(canvas);
        SceneManager.Kept.Clear();
        SceneManager.Kept.Add(new GameObject("Music"));
        return window;
    }

    static void Large()
    {
        ShopWindow window = Deep();
        OpenDoor door = Open();
        Thing player = door.TypeOf("Player").Get("Me").Object;
        t.Same("what the small one calls, and not what fits better", Call(player, "Hears", "a"), "'public'");
        t.Same("a private field", Set(player, "age", 41), "41");
        t.Same("a private method", Call(player, "Older", 2), "43");
        t.Same(
            "the best and not the first",
            string.Join(" ", new object[] { 1, 1L << 40, 1.5, "a", player }.Select(x => Call(player, "Take", x))),
            "'int' 'long' 'double' 'string' 'object'"
        );
        t.Same(
            "of several",
            Call(player, "Buy", "a") + Call(player, "Buy", 3) + Call(player, "Buy", player),
            "'text a''int 3''player'"
        );
        No("two fit as well", Call(player, "Buy", new object[] { null }), "more than one");
        t.Same("a default", Call(player, "Buy", "a", 2), "'a 2 Rare'");
        No("none fits", Call(player, "Buy", true), "does not take these arguments");
        t.Same("out", All(door.TypeOf("Bag"), "TryTake", "key", 3), "True 7");
        t.Same("ref", All(player, "Turn", 5), "null 6");
        No("no such method for callAll", All(player, "Nothing"), "no Nothing");
        No("generic", All(player, "Same", 1), "generic");

        // Unity itself.
        Thing shop = door.FindAt("Canvas/Shop");
        t.Same("an object that is off", Get(shop, "activeSelf"), "False");
        t.Same("a component at a place", Try(() => Get(door.FindAt("Canvas/Shop", "Label"), "Text")), "'5 €'");
        t.Same("of DontDestroyOnLoad", Try(() => Get(door.FindAt("Music"), "name")), "'Music'");
        t.Check(
            "none",
            new[] { "Canvas/No", "No", "", "/" }.All(x => door.FindAt(x) == null)
                && door.FindAt("Music", "Label") == null
        );
        t.Same("a class goes as a Type", Call(shop, "GetComponent", door.TypeOf("ShopWindow")), "<object>");
        t.Same(
            "a new struct",
            Try(() =>
            {
                door.FindAt("Canvas/Shop")
                    .Get("transform")
                    .Object.Set("localScale", A(door.Make("UnityEngine.Vector3", All(new object[] { 2, 3, 4 }))));
                return window.transform.localScale.y + "";
            }),
            "3"
        );
        t.Same(
            "a struct without arguments",
            Try(() => Say(door.Make("UnityEngine.Vector3", new Value[0]).Get("x"))),
            "0"
        );
        t.Same("a new object", Try(() => Say(door.Make("Player", new Value[0]).Get("Title"))), "'Knight'");
        No(
            "a static class is made",
            Try(() =>
            {
                door.Make("Inventory", new Value[0]);
                return "";
            }),
            "cannot be made"
        );
        No(
            "no such constructor",
            Try(() =>
            {
                door.Make("Player", All(new object[] { 1 }));
                return "";
            }),
            "does not take"
        );
        No("a hidden member of Unity", Get(door.Find("ShopWindow"), "secret"));
        No("a hidden method of Unity", Call(door.Find("ShopWindow"), "Hidden"));
        No("a readonly private field", Set(player, "kept", 2), "readonly");
        No("a class goes as no object", Set(player, "Any", door.TypeOf("Player")), "has to be");

        // Lists.
        t.Same("an array", Items(player.Get("Friends").Object), "'Ada' 'Bob'");
        t.Same(
            "into an array",
            Try(() =>
            {
                player.Get("Friends").Object.SetItem(1, A("Eve"));
                return Player.Me.Friends[1];
            }),
            "Eve"
        );
        Thing scores = player.Get("Scores").Object,
            coins = player.Get("Coins").Object;
        t.Same("a list", Call(scores, "Add", 7) + Get(scores, "Count") + Items(scores), "null35 6 7");
        t.Same(
            "a dictionary",
            Call(coins, "Add", "gem", 1) + Call(coins, "get_Item", "gem") + Items(coins),
            "null1'gold' 4 'gem' 1"
        );
        No("a key that is not there", Call(coins, "get_Item", "no"), "KeyNotFound");
        t.Same(
            "a list without end",
            Try(() => player.Call("Endless", new Value[0]).Object.Items(int.MaxValue).Length + ""),
            "10000"
        );
        t.Same("none", Items(scores, -5), "");
        t.Same("a new array", Items(door.MakeArray("int", All(new object[] { 1, 2 }))), "1 2");
        No(
            "a wrong entry",
            Try(() =>
            {
                door.MakeArray("int", All(new object[] { 1, "a" }));
                return "";
            }),
            "item 1"
        );
        No(
            "no such place",
            Try(() =>
            {
                scores.SetItem(99, A(1));
                return "";
            }),
            "no place 99"
        );
        No(
            "places of an object",
            Try(() =>
            {
                player.SetItem(0, A(1));
                return "";
            }),
            "no places"
        );
        No("entries of an object", Items(player), "no items");

        // Waiting.
        Func<string, object[], System.Threading.Tasks.Task<Value>> wait = (name, a) =>
            player.Call(name, All(a)).Object.Wait();
        var none = new object[0];
        var ask = wait("Ask", none);
        var later = wait("Later", new object[] { false });
        var fails = wait("Later", new object[] { true });
        var where = wait("Where", none);
        var never = wait("Never", none);
        bool early = ask.IsCompleted || later.IsCompleted || fails.IsCompleted;
        Player.Me.Answer.SetResult(12);
        for (int i = 0; i < 400 && !new[] { ask, later, fails, where, never }.All(x => x.IsCompleted); i++)
            System.Threading.Thread.Sleep(5);
        t.Same(
            "tasks",
            early + " " + Say(ask.Result) + " " + Say(later.Result) + " " + Say(where.Result),
            "False 12 null <object>"
        );
        t.Same(
            "tasks that fail",
            fails.Exception?.InnerException.Message + ", " + never.Exception?.InnerException.Message,
            "InvalidOperationException: too late, the game cancelled it"
        );
        var walk = wait("Walk", new object[] { false });
        MonoBehaviour.Frame();
        string first = Player.Me.Level + " " + walk.IsCompleted;
        MonoBehaviour.Frame();
        MonoBehaviour.Frame();
        t.Same("a coroutine", first + " " + Player.Me.Level + " " + walk.IsCompleted, "100 False 200 True");
        walk = wait("Walk", new object[] { true });
        for (int i = 0; i < 4; i++)
            MonoBehaviour.Frame();
        t.Same("a coroutine that fails", walk.Exception?.InnerException.Message, "InvalidOperationException: fell");
        No(
            "nothing to wait for",
            Try(() =>
            {
                player.Wait();
                return "";
            }),
            "nothing to wait for"
        );

        Generic(door, player);
        Thing scenes = door.TypeOf("UnityEngine.SceneManagement.SceneManager"),
            loads = scenes.Call("LoadSceneAsync", All(new object[] { "arena" })).Object;
        var loaded = loads.Wait();
        early = loaded.IsCompleted;
        SceneManager.Loading.End();
        t.Same(
            "an operation of Unity, and one that has ended",
            early + " " + Try(() => Say(loaded.Result.Object.Get("isDone")) + Say(loads.Wait().Result)),
            "False True<object>"
        );

        // Events of C#.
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
            "nullnull<object><object>"
        );
        var before = up.Wait();
        Player.Me.Rise();
        Player.Me.Rise();
        t.Same(
            "who waits gets the first, and the second is kept",
            Say(before.Result) + Say(up.Wait().Result) + up.Wait().IsCompleted,
            "89False"
        );
        t.Same(
            "without a value, with a struct, with two",
            Say(won.Wait().Result)
                + Try(() => Say(moved.Wait().Result.Object.Get("y")))
                + Items(found.Wait().Result.Object),
            "null2'key' 'Rare'"
        );
        for (int i = 0; i < 3000; i++)
            Player.Me.Rise();
        int kept = 0;
        while (kept < 5000 && won.Wait().IsCompleted)
            kept++;
        t.Same("nobody asks: the last thousand stay", kept, 1000);
        No("a function with a result takes none", Set(player, "Asks", door.Callback()), "Func");
        No("a callback is no text", Set(player, "Title", door.Callback()));

        // What stays closed.
        foreach (
            string name in new[]
            {
                "UnityEngine.Windows.File",
                "UnityEngine.Security",
                "System.IO.File",
                "System.Object",
                "PocketWasm.Samples.Signal",
                "PocketWasm.Samples.DoorRunner",
            }
        )
        foreach (OpenDoor one in new[] { door, new OpenDoor() })
            No(
                "closed: " + name,
                Try(() =>
                {
                    one.TypeOf(name);
                    return "open";
                }),
                "no class"
            );
        Thing app = door.TypeOf("UnityEngine.Application");
        No("an open address", Call(app, "OpenURL", "https://a.b"));
        No("an open address, over callAll", All(app, "OpenURL", "https://a.b"));
        t.Same("beside it", Application.Opened + Get(app, "version"), "'" + Application.version + "'");
        No("MemberwiseClone", Call(player, "MemberwiseClone"));
        door.Closed.Add("Player.Token");
        door.Closed.Add("Player.Kind");
        door.Closed.Add("Person.old_price");
        door.Closed.Add("Inventory");
        door.Closed.Add("Person.age");
        foreach (string way in new[] { "Token", "<Token>k__BackingField", "age", "old_price", "<", "<>" })
            No("a closed member: " + way, Get(player, way) + Set(player, way, "a"), "no public");
        No("a closed member: get_Token", Call(player, "get_Token"));
        No("a closed member: set_Token", All(player, "set_Token", "a"));
        No("a closed override, over the class below", Call(player, "Kind"));
        No(
            "a closed class",
            Try(() =>
            {
                door.TypeOf("Inventory");
                return "";
            }),
            "no class"
        );
        t.Same("the others", Get(player, "Title"), "'Knight'");
    }

    static string Of(Thing o, string method, string type, params object[] a)
    {
        return Try(() => Say(o.CallOf(method, type, All(a))));
    }

    // Generic methods, whose type is that of an argument or named by the guest.
    static void Generic(OpenDoor door, Thing player)
    {
        Thing motions = door.TypeOf("Motions"),
            files = door.TypeOf("Files"),
            shop = door.FindAt("Canvas/Shop"),
            scale = motions.Call("Scale", All(new object[] { shop.Get("transform").Object, 2 })).Object,
            end = door.Callback();
        t.Same(
            "settings of a motion",
            Call(motions, "SetCurve", scale, "OutBack") + Get(scale, "Curve") + Call(motions, "OnEnd", scale, end),
            "<object>'OutBack'<object>"
        );
        t.Same(
            "the same motion comes back",
            Try(() => Say(motions.Call("SetCurve", All(new object[] { scale, "Linear" })).Object.Get("To"))),
            "2"
        );
        t.Same(
            "its end",
            Try(() =>
            {
                Motions.Last.Ended();
                return end.Wait().IsCompleted + "";
            }),
            "True"
        );
        // il2cpp would take the player for a motion, and write into another field.
        No("no motion", Call(motions, "SetCurve", player, "OutBack"), "generic");
        No("no motion, named", Of(motions, "SetCurve", "Player", player, "OutBack"), "generic");
        No("nothing for a motion", Call(motions, "SetCurve", null, "OutBack"), "generic");
        t.Same("the class below stays as it is", Get(player, "Title") + Get(player, "Level"), "'Knight'200");

        // Named by the guest.
        var load = Try(() =>
        {
            var one = files.CallOf("Load", "string", All(new object[] { "shop" })).Object.Wait();
            for (int i = 0; i < 400 && !one.IsCompleted; i++)
                System.Threading.Thread.Sleep(5);
            return Say(one.Result);
        });
        t.Same("a file of a type", load, "'shop'");
        t.Same("the other method of that name", Of(files, "Load", "Player", 5), "<object>");
        No("a struct where a class is wanted", Of(files, "Load", "Score", "shop"), "generic");
        No("without its type", Call(files, "Load", "shop"), "callOf");
        t.Same(
            "a new one",
            Try(() => Say(files.CallOf("New", "Player", new Value[0]).Object.Get("Title"))),
            "'Knight'"
        );
        t.Same("a new struct", Try(() => Say(files.CallOf("New", "Score", new Value[0]).Object.Get("Points"))), "0");
        No("one that cannot be new", Of(files, "New", "string"), "generic");
        No("a static class", Of(files, "New", "Inventory"), "generic");
        No("a method that is not generic", Of(player, "Rise", "int"), "no Rise");
        No("two types", Of(files, "Both", "int", 1, 2), "generic");
        // Neither .NET nor il2cpp looks at "unmanaged", and the method would have the address of a text. il2cpp does not even show that a method asks for it, so "struct" means the same here.
        Thing points = files.CallOf("New", "Score", new Value[0]).Object,
            named = files.CallOf("New", "Named", new Value[0]).Object;
        t.Same(
            "numbers without a reference",
            Call(files, "Raw", points) + Of(files, "Raw", "Score", points),
            "'raw Score''raw Score'"
        );
        t.Same("a number", Of(files, "Raw", "int", 1), "'raw Int32'");
        t.Same("one of an enum", Of(files, "Raw", "Curve", "OutBack"), "'raw Curve'");
        No("a struct with a text in it", Call(files, "Raw", named), "generic");
        No("the same, named", Of(files, "Raw", "Named", named), "generic");
        No(
            "the same where a struct is wanted",
            Call(files, "Sizes", named, door.MakeArray("Named", All(new object[] { named, named }))),
            "generic"
        );
        No("a type that asks for another", Of(files, "Least", "int", 1, 2), "generic");

        // Of structs and numbers that no code uses so.
        Thing home = player.Get("Home").Object;
        t.Same(
            "a list of a struct",
            Try(() => Items(files.Call("Three", All(new object[] { home })).Object)),
            "<object> <object> <object>"
        );
        foreach (string type in new[] { "int", "double", "bool", "string", "object" })
            t.Same(
                "a list of " + type,
                Try(() =>
                    Items(
                        files
                            .CallOf(
                                "Three",
                                type,
                                All(
                                    new object[]
                                    {
                                        type == "bool" ? true
                                        : type == "string" ? (object)"a"
                                        : 7,
                                    }
                                )
                            )
                            .Object
                    )
                ),
                type == "bool" ? "True True True"
                    : type == "string" ? "'a' 'a' 'a'"
                    : "7 7 7"
            );
        t.Same(
            "an array of a number",
            Of(files, "Sizes", "int", 3, door.MakeArray("int", All(new object[] { 1, 3 }))),
            "'Int32 True 2'"
        );
        Thing score = door.Make("Score", new Value[0]);
        t.Same(
            "an array of a struct",
            Of(files, "Sizes", "Score", score, door.MakeArray("Score", All(new object[] { score, score }))),
            "'Score True 2'"
        );
        t.Same(
            "two types of arguments",
            Call(files, "Both", home, scale),
            "'Vector3 Scaling UnityEngine.Vector3 Scaling'"
        );
    }

    static void LargeScripts(bool lua)
    {
        string of = lua ? ", Lua" : ", JavaScript";
        ShopWindow window = Deep();
        ScriptHost s = Scripts(Open(), lua);
        s.Run(File.ReadAllText(Path.Combine(folder, lua ? "more.lua.txt" : "more.js.txt")));
        Func<string, string, string> run = (js, l) => Run(s, lua ? l : js);
        run("var P = get(door.typeOf('Player'), 'Me')", "P = get(door.typeOf('Player'), 'Me')");
        t.Same(
            "lists" + of,
            run(
                "items(array('int', [1, 2])).join() + items(get(P, 'Coins')).join()",
                "return table.concat(items(array('int', {1, 2})), ',') .. table.concat(items(get(P, 'Coins')), ',')"
            ),
            "1,2gold,4"
        );
        t.Same(
            "out" + of,
            run(
                "callAll(door.typeOf('Bag'), 'TryTake', 'key', 3).join()",
                "local r = callAll(door.typeOf('Bag'), 'TryTake', 'key', 3) return tostring(r[1]) .. ',' .. r[2]"
            ),
            "true,7"
        );
        t.Same(
            "a generic method" + of,
            run(
                "items(callOf(door.typeOf('Files'), 'Three', 'int', 4)).join()",
                "return table.concat(items(callOf(door.typeOf('Files'), 'Three', 'int', 4)), ',')"
            ),
            "4,4,4"
        );
        if (lua)
            run("", "coroutine.wrap(function() set(P, 'Title', 'bought ' .. wait(call(P, 'Ask'))) end)()");
        else
            t.Check(
                "the event of the large sample",
                !Run(s, File.ReadAllText(Path.Combine(folder, "large.js.txt"))).StartsWith("no:")
            );
        Player.Me.Answer.SetResult(3);
        for (int i = 0; i < 20; i++)
        {
            System.Threading.Thread.Sleep(2);
            s.Update();
        }
        Player.Me.Rise();
        for (int i = 0; i < 3; i++)
            s.Update();
        t.Same(
            "waiting" + of,
            Player.Me.Title + (lua ? "" : window.transform.localScale.x + ""),
            lua ? "bought 3" : "bought 3, level 81.5"
        );
    }
}
#endif
