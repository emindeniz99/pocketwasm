// Runs the tests of test/OpenDoor in a player, one part after the other, and writes what they say into door.txt. "END" is its last line: without it the app has died.
#if WASM_GUESTS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using PocketWasm.Samples;
using UnityEngine;

public sealed class DoorPlayer : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        new GameObject("DoorPlayer").AddComponent<DoorPlayer>().StartCoroutine(Program.Play());
    }
}

static partial class Program
{
    static readonly List<GameObject> made = new List<GameObject>();

    static void Clear()
    {
        foreach (GameObject one in made)
            if (one != null)
                UnityEngine.Object.DestroyImmediate(one);
        made.Clear();
    }

    static string Text(string name)
    {
        return Resources.Load<TextAsset>("door/" + name).text;
    }

    public static IEnumerator Play()
    {
        string to = Application.persistentDataPath + "/door.txt";
        var o = new StreamWriter(to, false) { AutoFlush = true };
        Console.SetOut(o);
        o.WriteLine(Text("about") + ", " + SystemInfo.deviceModel + ", " + SystemInfo.operatingSystem + ", " + System.Globalization.CultureInfo.CurrentCulture.Name);
        folder = Application.persistentDataPath + "/files";
        Directory.CreateDirectory(folder);
        foreach (TextAsset one in Resources.LoadAll<TextAsset>("door"))
            File.WriteAllBytes(folder + "/" + one.name, one.bytes);
        t = new Tests(folder + "/known.txt", "door");
        yield return null;
        var parts = new List<(string, Func<IEnumerator>)>();
        Action<string, Action> add = (name, act) => parts.Add((name, () => Once(act)));
        if (Text("mode") == "stripped")
            add("stripped", Stripped);
        else
        {
            add("works", Works);
            add("wrong", Wrong);
#if DOOR_LARGE
            parts.Add(("large", Large));
            add("Unity itself", Real);
#else
            add("limits", Limits);
#endif
            add("JavaScript", () => Languages(false));
            add("Lua", () => Languages(true));
            add("Rust", Plugin);
#if DOOR_LARGE
            parts.Add(("large, JavaScript", () => LargeScripts(false)));
            parts.Add(("large, Lua", () => LargeScripts(true)));
#endif
        }
        foreach (var (name, begin) in parts)
        {
            o.WriteLine("-- " + name);
            IEnumerator part = begin();
            for (bool more = true; more; )
            {
                try
                {
                    more = part.MoveNext();
                }
                catch (Exception e)
                {
                    t.Check(name + " goes to its end", more = false, e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
                }
                yield return null;
            }
        }
        t.Done();
        o.WriteLine("END");
    }

    static IEnumerator Once(Action act)
    {
        act();
        yield break;
    }

#if DOOR_LARGE
    // What only the real UnityEngine can show: what link.xml keeps of it, and what a guest hears of the rest.
    static void Real()
    {
        ShopWindow window = Deep();
        OpenDoor door = Open();
        // DoorEditor writes each public member that the types in link.xml have in the editor.
        foreach (var type in Text("kept").Split('\n').Where(x => x != "").GroupBy(x => x.Split(' ')[0]))
        {
            string end = Try(() => door.TypeOf(type.Key) != null ? "" : "null");
            t.Same("stays: " + type.Key, end, "");
            Type real = AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetType(type.Key)).FirstOrDefault(x => x != null);
            string[] gone = type.Select(x => x.Split(' ')[1])
                .Where(x => real != null && real.GetMember(x, (BindingFlags)62).Length == 0)
                .ToArray();
            Console.WriteLine("  " + type.Key + ": " + type.Count() + " names, gone: " + string.Join(" ", gone));
        }
        Thing shop = door.FindAt("Canvas/Shop"),
            place = shop.Get("transform").Object;
        t.Same("SetActive", Call(shop, "SetActive", true) + window.gameObject.activeSelf, "nullTrue");
        t.Same("a vector's own method", Call(door.Make("UnityEngine.Vector3", All(new object[] { 3, 4, 0 })), "ToString"), "'(3.00, 4.00, 0.00)'");
        t.Same("Rotate", Call(place, "Rotate", 0, 90, 0) + Mathf.Round(window.transform.eulerAngles.y), "null90");
        t.Same("Instantiate", Try(() => Say(door.TypeOf("UnityEngine.Object").Call("Instantiate", All(new object[] { shop })).Object.Get("name"))), "'Shop(Clone)'");
        t.Same("a text of the scene", Try(() => Get(door.FindAt("Hud/Price", "UnityEngine.UI.Text"), "text") + Set(door.FindAt("Hud/Price", "UnityEngine.UI.Text"), "text", "3") + Get(door.FindAt("Hud/Price", "UnityEngine.UI.Text"), "fontSize")), "'5''3'14");
        t.Same("Time", Get(door.TypeOf("UnityEngine.Time"), "timeScale"), "1");
        Thing kept = door.TypeOf("UnityEngine.PlayerPrefs");
        t.Same("PlayerPrefs", Call(kept, "SetInt", "door", 4) + Call(kept, "GetInt", "door"), "null4");
        t.Same("a color", Try(() => Say(door.Make("UnityEngine.Color", All(new object[] { 1, 0, 0 })).Get("r"))), "1");
        No("a hidden field of Unity", Get(door.Find("ShopWindow"), "m_CachedPtr"));
        No("a hidden method of Unity that is there", Call(door.Find("ShopWindow"), "GetCachedPtr"));
        // What the list does not name is there or it is not, and a guest hears a sentence.
        foreach (string name in new[] { "UnityEngine.Rigidbody", "UnityEngine.Animator", "UnityEngine.AudioSource", "UnityEngine.Material", "UnityEngine.Rect", "UnityEngine.Random", "UnityEngine.Screen", "UnityEngine.Camera", "UnityEngine.Canvas", "UnityEngine.UI.Text", "UnityEngine.AndroidJavaObject", "UnityEngine.Networking.UnityWebRequest" })
        {
            string end = Try(() => Call(door.TypeOf(name), "Nothing"));
            Console.WriteLine("  " + name + ": " + end);
            t.Check("a sentence for " + name, end.StartsWith("no: "), end);
        }
        Thing app = door.TypeOf("UnityEngine.Application");
        foreach (string name in new[] { "systemLanguage", "absoluteURL", "genuine", "platform" })
        {
            string end = Get(app, name);
            Console.WriteLine("  Application." + name + ": " + end);
            t.Check("no hole for Application." + name, !end.StartsWith("HOLE"), end);
        }
        No("Quit", Call(app, "Quit"));
    }
#endif
}
#endif
