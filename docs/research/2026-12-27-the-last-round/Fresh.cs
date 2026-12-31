// What changed on the last day and the trial app does not try, with Unity's own objects: a hero that Destroy ended, plugins whose structs changed, what the repairs for Kotlin need, and in a build with Tiny an event that saves. Lines FRESH in the log and in fresh.txt.
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using PocketWasm;

#if WASM_GUESTS
[Guest]
public partial class Foe : MonoBehaviour
{
    public int Hp { get; set; } = 100;

    public int Hit(int by)
    {
        return Hp -= by;
    }

    [GuestCanFail]
    public int Bite()
    {
        return Hp -= 1;
    }
}

[Guest]
public partial struct Blow
{
    public Foe Who;
    public int Points;
}

[Guest("scene")]
public partial class Scene : MonoBehaviour
{
    [GuestHidden]
    public Foe Next;

    public Foe Nearest
    {
        get { return Next; }
    }

    public Foe Find()
    {
        return Next;
    }

#nullable enable
    public Foe? Seek()
    {
        return Next;
    }

#nullable disable

    public Foe[] All()
    {
        return new[] { Next };
    }

    public Blow Last()
    {
        return new Blow { Who = Next, Points = 5 };
    }

    public void Take(Foe foe) { }
}
#endif

public class Fresh : MonoBehaviour
{
    static readonly StringBuilder all = new StringBuilder();
    int wrong,
        right;

    static void Say(string text)
    {
        Debug.Log("FRESH " + text);
        all.Append(text).Append('\n');
        File.WriteAllText(Path.Combine(Application.persistentDataPath, "fresh.txt"), all.ToString());
    }

    void Is(string what, bool good, string found)
    {
        if (good)
            right++;
        else
            wrong++;
        Say((good ? "right: " : "WRONG: ") + what + ": " + found);
    }

    static string Words(Action f)
    {
        try
        {
            f();
            return "no error";
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message;
        }
    }

    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        new GameObject("Fresh").AddComponent<Fresh>();
    }

    IEnumerator Start()
    {
        Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
        Say(Application.platform + ", " + SystemInfo.operatingSystem + ", Unity " + Application.unityVersion);
#if WASM_GUESTS
        yield return Destroyed(true);
        yield return Destroyed(false);
        Structs();
        Kotlin();
#elif WASM_NO_FILES
        yield return Saves();
#endif
        Say("END: " + right + " right, " + wrong + " wrong");
        yield break;
    }

#if WASM_GUESTS
    static byte[] Read(string name)
    {
        return Resources.Load<WasmFile>(name).Bytes;
    }

    static Foe NewFoe()
    {
        return new GameObject("Foe").AddComponent<Foe>();
    }

    // Destroy ends an object at the end of the frame, DestroyImmediate at once. C# has the reference in both cases.
    IEnumerator Destroyed(bool atOnce)
    {
        string how = atOnce ? "DestroyImmediate" : "Destroy";
        var scene = new GameObject("Scene").AddComponent<Scene>();
        scene.Next = NewFoe();
        var plugin = new Instance(new Module(Read("gone")), scene.AddTo(new Imports()));
        ScriptHost scripts = new ScriptHost().Give(scene);
        var lua = new Module(Read("lua"));
        var engine = new Instance(lua, scripts.AddTo(new Imports()));
        if (Array.IndexOf(lua.ExportNames, "_initialize") >= 0)
            engine.Call("_initialize");
        scripts.First(engine);
        long number = plugin.Call("find");
        plugin.Call("seek", 64);
        Is(
            how + ", plugin, before",
            plugin.Call("hp", number) == 100 && plugin.Memory.ReadInt(64) == 1,
            "hp " + plugin.Call("hp", number)
        );
        scripts.Run("foe = scene.find()");
        object there = scripts.Run("return scene.find() ~= nil and foe:hit(1)");
        Is(how + ", Lua, before", Convert.ToInt32(there) == 99, "hit gives " + there);
        Foe old = scene.Next;
        if (atOnce)
            DestroyImmediate(old.gameObject);
        else
        {
            Destroy(old.gameObject);
            Is(
                "Destroy, the same frame: Unity still has it",
                scripts.Run("return scene.find() ~= nil") is bool b && b,
                "not nil"
            );
            yield return null;
        }
        Is(how + ", C#", old == null && !ReferenceEquals(old, null), "== null, and the reference is there");
        object none = scripts.Run(
            "return scene.find() == nil and scene.nearest == nil and scene.seek() == nil and scene.all()[1] == nil and scene.last().who == nil"
        );
        Is(how + ", Lua, all ways to it are nil", none is bool n && n, none + "");
        foreach (string use in new[] { "return foe:hit(1)", "return foe.hp", "foe.hp = 7", "return foe:bite()" })
        {
            string words = Words(() => scripts.Run(use));
            Is(how + ", Lua, " + use, words.Contains("the game has destroyed this Foe"), words.Split('\n')[0]);
        }
        foreach (string ask in new[] { "find", "nearest" })
        {
            string words = Words(() => plugin.Call(ask));
            Is(how + ", plugin, " + ask, words.Contains("a Foe for a guest is null"), words);
        }
        plugin.Call("seek", 64);
        Is(how + ", plugin, seek may give none", plugin.Memory.ReadInt(64) == 0, "none");
        string used = Words(() => plugin.Call("hit", number, 1));
        Is(how + ", plugin, hit", used.Contains("the game has destroyed this Foe"), used);
        scene.Next = NewFoe();
        object next = scripts.Run("return scene.find() ~= nil and scene.find().hp");
        Is(
            how + ", the next one is there",
            Convert.ToInt32(next) == 100 && plugin.Call("hp", plugin.Call("find")) == 100,
            "hp " + next
        );
        Destroy(scene.gameObject);
        yield return null;
        string gone = Words(() => scripts.Run("return scene.find()"));
        Is(how + ", the scene itself", gone.Contains("the game has destroyed this Scene"), gone.Split('\n')[0]);
    }

    // Files of test/Guests/shapes.sh. The name says what has to come.
    void Structs()
    {
        var scene = new GameObject("Scene").AddComponent<Scene>();
        foreach (
            string name in new[]
            {
                "good-same",
                "good-order-unused",
                "good-order-unsaid",
                "bad-blow-order",
                "bad-blow-more",
                "bad-blow-type",
                "bad-blow-name",
                "bad-blow-lent",
            }
        )
        {
            string words = Words(() => new Instance(new Module(Read(name)), scene.AddTo(new Imports())));
            Is(
                name,
                name.StartsWith("good", StringComparison.Ordinal)
                    ? words == "no error"
                    : words.Contains("made for another version of the game: the struct blow"),
                words
            );
        }
    }

    void Kotlin()
    {
        // game.boss.hp in each frame: the number of an object that the plugin has not closed is the same again, and there are 300 places.
        var scene = new GameObject("Scene").AddComponent<Scene>();
        scene.Next = NewFoe();
        var plugin = new Instance(
            new Module(Read("gone")),
            scene.AddTo(new Imports(), new GuestHost { MostObjects = 300 })
        );
        long first = plugin.Call("nearest"),
            last = 0;
        string words = Words(() =>
        {
            for (int i = 0; i < 20000; i++)
                last = plugin.Call("nearest");
        });
        Is(
            "one object 20,000 times",
            words == "no error" && first == last,
            words + ", number " + first + " and " + last
        );
        // The words of an exception that nobody caught.
        var throws = new Instance(new Module(Read("words")), scene.AddTo(new Imports()));
        words = Words(() => throws.Call("throws", 0));
        Is("an exception of the plugin has words", words == "WasmTrap: uncaught exception: words", words);
        Is("and the next call goes on", throws.Call("throws", 9) == 9, "9");
    }
#elif WASM_NO_FILES
    static readonly System.Reflection.BindingFlags hidden =
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

    static object Of(EventSample.DemoGame g, string name)
    {
        return typeof(EventSample.DemoGame).GetField(name, hidden).GetValue(g);
    }

    // The first start takes the gift of the day. The second one, after the app was ended, has to know that.
    IEnumerator Saves()
    {
        int starts = PlayerPrefs.GetInt("fresh");
        PlayerPrefs.SetInt("fresh", starts + 1);
        PlayerPrefs.Save();
        var on = new GameObject("Game");
        on.SetActive(false);
        var game = on.AddComponent<EventSample.DemoGame>();
        game.module = Resources.Load<WasmFile>("daily");
        game.about = Resources.Load<TextAsset>("daily-about");
        game.anyTime = true;
        on.SetActive(true);
        yield return new WaitForSeconds(2);
        string bag()
        {
            return string.Join(", ", ((EventSample.Owned)Of(game, "owned")).bag);
        }
        bool asks = Of(game, "window") != null;
        string before = game.Coins + " coins, bag [" + bag() + "], a window " + asks;
        if (starts == 0)
        {
            Is("the first start", asks && bag() == "", before);
            var answer = (Action<int>)Of(game, "answer");
            typeof(EventSample.DemoGame).GetField("window", hidden).SetValue(game, null);
            answer(0);
            yield return new WaitForSeconds(1);
            Is("the gift is taken", bag() != "" || game.Coins != 1000, game.Coins + " coins, bag [" + bag() + "]");
            PlayerPrefs.SetString("had", game.Coins + " coins, bag [" + bag() + "]");
            PlayerPrefs.Save();
        }
        else
            Is(
                "start " + (starts + 1) + " has what the one before had, and no second gift",
                before == PlayerPrefs.GetString("had") + ", a window False",
                before
            );
        string folder = Path.Combine(Application.persistentDataPath, "events");
        Say(
            "files: "
                + (Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length : 0)
        );
    }
#endif
}
