// The life of a scene with the components of the package. Runs on Strict.cs, and in a real editor: put this file and LifeModule.cs into a project with the package, add SceneLife to an empty object and press Play. The Console says at the end how many are wrong.
// STRICT: on the stand-in, where the network and the clock can be told what to do.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using WasmCore;
using Object = UnityEngine.Object;

public class SceneLife : MonoBehaviour
{
    // Name, good, and what came instead.
    public static Action<string, bool, string> Check;
    static int tried,
        wrong;
    public static bool IsDone;
    static readonly List<string> red = new List<string>();

    static void Say(string name, bool good, string what)
    {
        tried++;
        if (Check != null)
        {
            Check(name, good, what);
            return;
        }
        if (!good)
            wrong++;
        Debug.Log((good ? "LIFE right " : "LIFE WRONG ") + name + (good ? "" : ": " + what));
    }

    static WasmFile file;

    static WasmFile Asset()
    {
        if (file != null)
            return file;
        file = ScriptableObject.CreateInstance<WasmFile>();
        file.name = "life";
        typeof(WasmFile)
            .GetField("bytes", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(file, Convert.FromBase64String(LifeModule.Base64));
        return file;
    }

    public static readonly List<int> Told = new List<int>();
    public static Action<int> OnTell;
    public static readonly List<Pending> Asked = new List<Pending>();

    static void Functions(WasmBehaviour b)
    {
        b.Imports.Add("game", "tell", "i:", c =>
        {
            Told.Add(c.Int(0));
            OnTell?.Invoke(c.Int(0));
            return 0;
        });
        b.Imports.Add("game", "ask", ":i", c =>
        {
            Asked.Add(c.Wait());
            return 0;
        });
    }

    static WasmBehaviour Make(string name, string frame = "frame")
    {
        WasmBehaviour b = WasmBehaviour.Create(new GameObject(name), Asset());
        b.FrameFunction = frame;
        Functions(b);
        return b;
    }

    static string End(Action act)
    {
        try
        {
            act();
            return "";
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message.Split('\n')[0];
        }
    }

    // As first-plugin.md shows it: the functions of the game come in an Awake of the same object.
    public class Gives : MonoBehaviour
    {
        void Awake()
        {
            Functions(GetComponent<WasmBehaviour>());
        }
    }

    // The loop of docs/guests.md and unity/README.md.
    public class Loop : MonoBehaviour
    {
        public WasmBehaviour Plugin;
        public long Result = -1;

        public IEnumerator Solve(int n)
        {
            Execution call = Plugin.Instance.Begin("solve", n);
            while (!call.RunFor(0.2))
                yield return null;
            Result = call.Result;
        }
    }

    // Calls the plugin while its own object ends.
    public class Last : MonoBehaviour
    {
        public WasmBehaviour Plugin;
        public static string Said = "";

        void OnDestroy()
        {
            string count = "",
                end = End(() => count = "count " + Plugin.Call("count"));
            Said = count + end;
        }
    }

    IEnumerator Start()
    {
        yield return Again();
        yield return Two();
        yield return Off();
        yield return Lost();
        yield return Stopped();
        yield return Ends();
        yield return Copies();
        yield return Listeners();
        IsDone = true;
        if (Check == null)
            Debug.Log("LIFE " + tried + " tests, " + wrong + " wrong");
    }

    // ---- a scene that is loaded again

    static WeakReference[] Watch(WasmBehaviour b)
    {
        return new[] { new WeakReference(b.Instance), new WeakReference(b.Instance.Module) };
    }

    IEnumerator Again()
    {
        Scene first = SceneManager.GetActiveScene();
        var all = new List<WeakReference>();
        int errors = 0,
            frames = 0;
        for (int i = 0; i < 200; i++)
        {
            Scene scene = SceneManager.CreateScene("life " + i);
            SceneManager.SetActiveScene(scene);
            // Half of them end in the middle of a long call.
            WasmBehaviour b = Make("plugin", i % 2 == 0 ? "frame" : "long");
            b.MillionStepsPerFrame = 1;
            yield return null;
            yield return null;
            errors += b.Error == null ? 0 : 1;
            if (b.Instance != null)
            {
                all.AddRange(Watch(b));
                frames += b.Call("count") > 0 ? 1 : 0;
            }
            b = null;
            SceneManager.SetActiveScene(first);
            yield return SceneManager.UnloadSceneAsync(scene);
        }
        for (int i = 0; i < 5; i++)
        {
            GC.Collect();
            yield return null;
        }
        int alive = 0;
        foreach (WeakReference w in all)
            alive += w.IsAlive ? 1 : 0;
        Say(
            "a scene 200 times: each one runs",
            errors == 0 && all.Count == 400 && frames == 200,
            errors + " errors, " + all.Count / 2 + " started, " + frames + " had a frame"
        );
        // Mono and IL2CPP take any number on the stack for a reference, so some can stay.
        Say("a scene 200 times: nothing stays", alive <= 10, alive + " of " + all.Count + " are alive");
    }

    // ---- two scenes with the same plugin

    IEnumerator Two()
    {
        Scene first = SceneManager.GetActiveScene(),
            a = SceneManager.CreateScene("a"),
            b = SceneManager.CreateScene("b");
        SceneManager.SetActiveScene(a);
        WasmBehaviour one = Make("one");
        SceneManager.SetActiveScene(b);
        yield return null;
        yield return null;
        WasmBehaviour two = Make("two");
        SceneManager.SetActiveScene(first);
        yield return null;
        yield return null;
        long x = one.Call("count"),
            y = two.Call("count");
        Say("two scenes with one plugin count for themselves", x > y && y > 0, x + " and " + y);
        yield return SceneManager.UnloadSceneAsync(a);
        yield return null;
        Say("one goes and the other one plays on", two.Call("count") > y && two.Error == null, two.Error);
        yield return SceneManager.UnloadSceneAsync(b);
    }

    // ---- switched off and on

    IEnumerator Off()
    {
        WasmBehaviour b = Make("off", "long");
        b.MillionStepsPerFrame = 1;
        for (int i = 0; i < 3; i++)
            yield return null;
        b.gameObject.SetActive(false);
        long count = b.Instance.Store.IsBusy ? -1 : 0;
        for (int i = 0; i < 20; i++)
            yield return null;
        b.gameObject.SetActive(true);
        for (int i = 0; i < 60; i++)
            yield return null;
        count = b.Call("count");
        Say(
            "switched off in the middle of a long call, and on",
            count > 0 && b.Error == null,
            "count " + count + " " + b.Error
        );
        // While it is off, the game can call it.
        b.enabled = false;
        long before = b.Call("count");
        for (int i = 0; i < 20; i++)
            yield return null;
        Say("no frame while it is off", b.Call("count") == before, before + " and " + b.Call("count"));
        Destroy(b.gameObject);

        // Switched off before it started.
        b = Make("late");
        b.gameObject.SetActive(false);
        yield return null;
        yield return null;
        string end = End(() => b.Call("count"));
        b.gameObject.SetActive(true);
        yield return null;
        yield return null;
        Say("off before its start, and on", end.Contains("not loaded yet") && b.Call("count") > 0, end);
        Destroy(b.gameObject);
        yield return null;
    }

    // ---- a loop that has lost its object

    IEnumerator Lost()
    {
        foreach (string how in new[] { "switched off", "destroyed" })
        {
            WasmBehaviour b = Make("plugin");
            yield return null;
            yield return null;
            var owner = new GameObject("window").AddComponent<Loop>();
            owner.Plugin = b;
            owner.StartCoroutine(owner.Solve(20000000));
            yield return null;
            // The window closes in the middle of the call.
            if (how == "destroyed")
                Destroy(owner.gameObject);
            else
                owner.gameObject.SetActive(false);
            yield return null;
            yield return null;
            string end = End(() => b.Call("count"));
            Say("a call after the object of a coroutine was " + how, end == "", end);
            int told = Told.Count;
            for (int i = 0; i < 20; i++)
                yield return null;
            Say(
                "the Frame Function after the object of a coroutine was " + how,
                Told.Count > told,
                "it is not called any more, and no line says so: Error is " + (b.Error ?? "null")
            );
            if (how == "switched off")
            {
                owner.gameObject.SetActive(true);
                for (int i = 0; i < 20; i++)
                    yield return null;
                Say(
                    "the coroutine after its object is on again",
                    owner.Result == 20000000,
                    "Unity does not go on with it, and nobody else does"
                );
                Destroy(owner.gameObject);
            }
            Destroy(b.gameObject);
            yield return null;
        }
    }

    // What a game can do about it today: keep the call and stop it in OnDisable, or let nothing cut it off.
    public class Careful : MonoBehaviour
    {
        public WasmBehaviour Plugin;
        Execution call;

        public IEnumerator Solve(int n)
        {
            call = Plugin.Instance.Begin("solve", n);
            while (!call.RunFor(0.2))
                yield return null;
            call = null;
        }

        void OnDisable()
        {
            call?.Stop();
        }
    }

    IEnumerator Stopped()
    {
        WasmBehaviour b = Make("plugin");
        yield return null;
        yield return null;
        var owner = new GameObject("window").AddComponent<Careful>();
        owner.Plugin = b;
        owner.StartCoroutine(owner.Solve(20000000));
        yield return null;
        Destroy(owner.gameObject);
        yield return null;
        yield return null;
        int told = Told.Count;
        for (int i = 0; i < 5; i++)
            yield return null;
        string end = End(() => b.Call("count"));
        Say(
            "a window that stops its call in OnDisable",
            Told.Count > told && end == "" && b.Error == null,
            end + " " + b.Error
        );
        Destroy(b.gameObject);
        yield return null;
    }

    // ---- destroyed in a call, and calls from the end

    IEnumerator Ends()
    {
        foreach (bool now in new[] { false, true })
        {
            WasmBehaviour b = Make("ends itself");
            GameObject o = b.gameObject;
            red.Clear();
            int lines = Lines();
            OnTell = n =>
            {
                if (n == 2)
                    if (now)
                        DestroyImmediate(o);
                    else
                        Destroy(o);
            };
            for (int i = 0; i < 6; i++)
                yield return null;
            OnTell = null;
            long count = b.Instance.Call("count");
            Say(
                "a function of the game that destroys the object of the plugin" + (now ? " at once" : ""),
                count == 2 && Lines() == lines,
                "count " + count + ", lines: " + LastLine()
            );
        }

        foreach (bool before in new[] { false, true })
        foreach (string frame in new[] { "frame", "long" })
        {
            var o = new GameObject("both");
            Last last = before ? o.AddComponent<Last>() : null;
            WasmBehaviour b = WasmBehaviour.Create(o, Asset());
            b.FrameFunction = frame;
            b.MillionStepsPerFrame = 1;
            Functions(b);
            last = last ?? o.AddComponent<Last>();
            last.Plugin = b;
            yield return null;
            yield return null;
            Destroy(o);
            yield return null;
            Say(
                "a call from OnDestroy, " + (before ? "before" : "behind") + " the plugin, with " + frame,
                Last.Said.StartsWith("count "),
                Last.Said
            );
        }

        // A plugin that waits for the player when its object goes, and the answer that comes then.
        WasmBehaviour waits = Make("waits", "");
        yield return null;
        yield return null;
        Execution call = waits.Instance.Begin("event");
        call.Run(1000);
        Destroy(waits.gameObject);
        yield return null;
        yield return null;
        string end = End(() =>
        {
            Asked[Asked.Count - 1].Done(5);
            call.Run(1000);
        });
        Say("an answer for a plugin whose object is gone", end == "" && call.Result == 5, end);
    }

    // ---- copies

    IEnumerator Copies()
    {
        // Functions of the game from an Awake of the same object, as the page shows it.
        WasmBehaviour b = WasmBehaviour.Create(new GameObject("with Awake"), Asset());
        b.gameObject.AddComponent<Gives>();
        b.FrameFunction = "frame";
        for (int i = 0; i < 5; i++)
            yield return null;
        GameObject copy = Instantiate(b.gameObject);
        yield return null;
        yield return null;
        WasmBehaviour other = copy.GetComponent<WasmBehaviour>();
        Say(
            "a copy whose object gives the functions",
            other.Error == null && other.Call("count") < b.Call("count"),
            other.Error
        );
        Destroy(copy);
        Destroy(b.gameObject);

        // Functions from outside: the copy has none of them.
        b = Make("from outside");
        yield return null;
        copy = Instantiate(b.gameObject);
        yield return null;
        yield return null;
        other = copy.GetComponent<WasmBehaviour>();
        Say(
            "a copy without the functions says what to do",
            other.Error != null && other.Error.Contains("in Awake"),
            other.Error
        );
        Destroy(copy);
        Destroy(b.gameObject);
        yield return null;

        // A template that is switched off, and its copies: First is no field that Unity saves.
        string folder = Application.temporaryCachePath;
        Directory.CreateDirectory(folder);
        string name = "life-" + Guid.NewGuid().ToString("N");
        var template = new GameObject("template");
        template.SetActive(false);
        b = WasmBehaviour.Create(template, Asset());
        template.AddComponent<Gives>();
        var saved = template.AddComponent<WasmSavedStart>();
        saved.FileName = name;
        saved.First = i => i.Call("library");
        copy = Instantiate(template);
        copy.SetActive(true);
        yield return null;
        yield return null;
        other = copy.GetComponent<WasmBehaviour>();
        long loaded = other.Instance == null ? -1 : other.Call("loaded");
        // It cannot have the library. It must not write a state without it for the others, though, or has to say so.
        template.SetActive(true);
        yield return null;
        yield return null;
        Say(
            "a saved start after a copy without First",
            b.Instance != null && b.Call("loaded") == 77,
            "the copy has "
                + loaded
                + " and wrote its state, and the object with First goes on from it: "
                + (b.Instance == null ? b.Error : b.Call("loaded") + "")
        );
        Destroy(copy);
        Destroy(template);
        yield return null;
    }

    // ---- listeners of the game that throw

    IEnumerator Listeners()
    {
        WasmBehaviour b = Make("listener");
        b.Started += x => throw new InvalidOperationException("the listener fails");
        for (int i = 0; i < 4; i++)
            yield return null;
        Say("the plugin after a listener of Started that throws", b.Instance != null && b.Call("count") > 0, b.Error);
        Destroy(b.gameObject);

        b = Make("function");
        OnTell = n =>
        {
            if (n == 2)
                throw new InvalidOperationException("the game fails");
        };
        for (int i = 0; i < 6; i++)
            yield return null;
        OnTell = null;
        Say(
            "a function of the game that throws in a frame is said",
            b.Error != null && b.Error.Contains("the game fails") && b.Error.Contains("not called any more"),
            b.Error
        );
        Say("a call after that", b.Call("count") == 2, "");
        Destroy(b.gameObject);
        yield return null;
    }

#if STRICT
    static int Lines()
    {
        return Debug.Lines.Count;
    }

    static string LastLine()
    {
        return Debug.Lines.Count == 0 ? "" : Debug.Lines[Debug.Lines.Count - 1];
    }
#else
    static bool listens;

    static int Lines()
    {
        if (!listens)
            Application.logMessageReceived += (text, stack, type) =>
            {
                if (type != LogType.Log)
                    red.Add(text);
            };
        listens = true;
        return red.Count;
    }

    static string LastLine()
    {
        return red.Count == 0 ? "" : red[red.Count - 1];
    }
#endif
}
