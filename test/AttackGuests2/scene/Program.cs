// KNOWN: SceneLife.cs on Strict.cs, and what only the stand-in can do: the network, the clock, Play and Stop, and a compile while the game plays. Works in the current folder.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using PocketWasm;
using UnityEngine;
using UnityEngine.Networking;

static class Program
{
    static Tests tests;

    static void Frames(int n)
    {
        for (int i = 0; i < n; i++)
            Engine.Frame();
    }

    static readonly byte[] life = Convert.FromBase64String(LifeModule.Base64);

    static void Functions(WasmBehaviour b)
    {
        b.Imports.Add("game", "tell", "i:", c => 0)
            .Add("game", "ask", ":i", c =>
            {
                SceneLife.Asked.Add(c.Later());
                return 0;
            });
    }

    static WasmBehaviour Url(string name = "")
    {
        var b = new GameObject("url").AddComponent<WasmBehaviour>();
        b.Source = WasmSource.Url;
        b.Place = "https://example.com/life.wasm";
        b.SignedName = name;
        b.FrameFunction = "frame";
        Functions(b);
        return b;
    }

    static void Server(byte[] file, int each, bool endless = false)
    {
        UnityWebRequest.File = file;
        UnityWebRequest.Each = each;
        UnityWebRequest.IsEndless = endless;
        UnityWebRequest.IsOffline = false;
        UnityWebRequest.Came = 0;
        UnityWebRequest.Asked = 0;
    }

    static void Network()
    {
        // The scene is left in the middle of a download.
        Server(life, 100);
        WasmBehaviour b = Url();
        Frames(2);
        UnityEngine.Object.Destroy(b.gameObject);
        Frames(2);
        tests.Check("a download whose object is gone ends", UnityWebRequest.Running == 0, "it goes on");
        Frames(100);
        tests.Check("no line comes of it", !Debug.Lines.Any(l => l.StartsWith("E")), Debug.Lines.LastOrDefault());

        // A server that never stops, and a limit of 16 MB that Update looks at.
        foreach (string how in new[] { "destroyed", "switched off" })
        {
            Server(life, 1000000, true);
            b = Url();
            Frames(2);
            if (how == "destroyed")
                UnityEngine.Object.Destroy(b.gameObject);
            else
                b.gameObject.SetActive(false);
            Frames(200);
            tests.Check(
                "an endless download after its object was " + how,
                UnityWebRequest.Came < 40000000,
                UnityWebRequest.Came / 1000000 + " MB have come, and the limit is 16"
            );
            UnityWebRequest.IsEndless = false;
            Engine.Open.Clear();
            UnityWebRequest.Running = 0;
            Engine.Quit();
        }

        // A player who goes back and forth between two scenes.
        Server(life, 10);
        for (int i = 0; i < 20; i++)
        {
            b = Url("life");
            Frames(2);
            UnityEngine.Object.Destroy(b.gameObject);
            Frames(1);
        }
        tests.Check(
            "20 visits while a download takes long",
            UnityWebRequest.Running <= 1,
            UnityWebRequest.Running + " downloads of one file at a time"
        );
        Frames(500);

        // Switched off in the middle of a download, which comes to its end meanwhile.
        Server(life, 100);
        b = Url();
        bool started = false;
        b.Started += x => started = true;
        Frames(2);
        b.gameObject.SetActive(false);
        Frames(100);
        bool early = started;
        b.gameObject.SetActive(true);
        Frames(3);
        tests.Check("a download that ends while its object is off", b.Error == null && b.Call("count") > 0, b.Error);
        tests.Note("Started " + (early ? "came while the object was off" : "waited"));
        Engine.Quit();

        // The app sleeps for an hour in the middle of a download, and the network is there again.
        Server(life, 100);
        b = Url();
        Frames(2);
        Engine.Sleep(3600);
        Frames(100);
        tests.Check("an hour in the background while a download runs", b.Instance != null, b.Error);
        Engine.Quit();
        // Seen on an Android phone: two minutes asleep count for the 60 seconds of a request, so it is a failed one when the player comes back.
        foreach (bool before in new[] { false, true })
        {
            Server(life, 40);
            b = Url("life");
            Frames(3);
            Engine.Sleep(120, before);
            string of = before ? ", when it hears of the error first" : ", when it hears first that it is back";
            tests.Same("a download that the player left" + of, UnityWebRequest.Asked, 2);
            Frames(100);
            tests.Check("and it runs" + of, b.Error == null && b.Call("count") > 0, b.Error);
            // Three minutes later nobody asks again.
            Engine.Sleep(120, before);
            Frames(10);
            tests.Same("one request more and not two" + of, UnityWebRequest.Asked, 2);
            Engine.Quit();
            foreach (string kept in Directory.GetFiles(Application.persistentDataPath, "wasm-life-*"))
                File.Delete(kept);
        }
        // No network at the first start, and a second later there is one.
        Server(life, 100);
        UnityWebRequest.IsOffline = true;
        b = Url();
        Frames(3);
        UnityWebRequest.IsOffline = false;
        Frames(3000);
        tests.Same("no network at the start: it asks once", UnityWebRequest.Asked, 1);
        b.Load();
        Frames(100);
        tests.Check("and Load asks again", b.Instance != null && b.Error == null, b.Error);
        Engine.Quit();
        Server(life, 100);
        UnityWebRequest.IsOffline = true;
        b = Url();
        Frames(3);
        UnityWebRequest.IsOffline = false;
        Engine.Sleep(60);
        Frames(100);
        tests.Check("so does the app that comes back to the front", b.Instance != null && b.Error == null, b.Error);
        Engine.Sleep(60);
        Frames(100);
        tests.Same("and not when it has one", UnityWebRequest.Asked, 2);
        Engine.Quit();
    }

    static void Clock()
    {
        WasmFile file = ScriptableObject.CreateInstance<WasmFile>();
        file.bytes = life;
        // An hour in the background, and an answer that waits.
        WasmBehaviour b = WasmBehaviour.Create(new GameObject("clock"), file);
        b.FrameFunction = "frame";
        Functions(b);
        Frames(10);
        float before = Bits.Float((int)b.Call("seconds"));
        Execution call = b.Instance.Begin("event");
        call.Run(1000);
        Engine.Frame(3600);
        SceneLife.Asked.Last().Done(7);
        bool done = call.Run(1000);
        Frames(1);
        float after = Bits.Float((int)b.Call("seconds"));
        tests.Check("an answer after an hour", done && call.Result == 7);
        tests.Check(
            "the seconds of a frame after an hour",
            after - before < 0.5,
            "the plugin gets " + (after - before) + " seconds"
        );
        Time.timeScale = 0;
        long count = b.Call("count");
        Frames(5);
        tests.Same(
            "a game that stands still calls the frame with 0 seconds",
            b.Call("count") - count + " " + (Bits.Float((int)b.Call("seconds")) - after),
            "5 0"
        );
        Time.timeScale = 1;
        Engine.Quit();
    }

    // ---- Play and Stop without a new domain

    // All objects that the static fields of the core reach, by their type.
    static Dictionary<string, int> Statics()
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var count = new Dictionary<string, int>();
        var open = new Stack<object>();
        foreach (System.Type t in typeof(Store).Assembly.GetTypes())
        {
            if (t.ContainsGenericParameters || t.Namespace == null || !t.Namespace.StartsWith("PocketWasm"))
                continue;
            RuntimeHelpers.RunClassConstructor(t.TypeHandle);
            foreach (FieldInfo f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                if (!f.IsLiteral && f.GetValue(null) is object o)
                    open.Push(o);
        }
        while (open.Count > 0)
        {
            object o = open.Pop();
            System.Type t = o.GetType();
            if (
                t.IsPrimitive
                || t.IsEnum
                || t.IsPointer
                || o is System.Type
                || o is MemberInfo
                || o is Assembly
                || o is System.Threading.Thread
                || !t.IsValueType && !seen.Add(o)
            )
                continue;
            count[t.Name] = count.TryGetValue(t.Name, out int n) ? n + 1 : 1;
            if (o is string)
                continue;
            if (o is Array a)
            {
                if (!t.GetElementType().IsPrimitive)
                    foreach (object x in a)
                        if (x != null)
                            open.Push(x);
                continue;
            }
            for (; t != null; t = t.BaseType)
                foreach (
                    FieldInfo f in t.GetFields(
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly
                    )
                )
                    if (!f.FieldType.IsPointer && !f.FieldType.IsByRefLike && f.GetValue(o) is object x)
                        open.Push(x);
        }
        return count;
    }

    // One time in Play: some frames, a call in the middle, a plugin that waits, a download that is not done, one that failed.
    static void Play(WasmFile file)
    {
        Server(life, 100);
        WasmBehaviour a = WasmBehaviour.Create(new GameObject("a"), file),
            b = WasmBehaviour.Create(new GameObject("b"), file),
            c = Url("kept"),
            d = WasmBehaviour.Create(new GameObject("d"), file);
        a.FrameFunction = "long";
        a.MillisecondsPerFrame = 0.5f;
        Functions(a);
        Functions(b);
        Frames(3);
        b.Instance.Begin("event").Run(1000);
        Engine.Quit();
        // The rest of the download comes when nobody plays.
        Frames(20);
    }

    static void Editor()
    {
        WasmFile file = ScriptableObject.CreateInstance<WasmFile>();
        file.bytes = life;
        Play(file);
        Debug.Lines.Clear();
        SceneLife.Asked.Clear();
        Dictionary<string, int> first = Statics();
        for (int i = 0; i < 100; i++)
            Play(file);
        Dictionary<string, int> last = Statics();
        string more = string.Join(
            ", ",
            last.Where(x => !first.TryGetValue(x.Key, out int n) || n != x.Value)
                .Select(x => x.Key + " " + (first.TryGetValue(x.Key, out int n) ? n : 0) + " to " + x.Value)
        );
        tests.Check("Play and Stop 100 times leaves nothing static", more == "", more);
        tests.Note(first.Values.Sum() + " objects in static fields of the core");
        tests.Check(
            "no exception after Stop",
            !Debug.Lines.Any(l => l.StartsWith("Exception")),
            Debug.Lines.FirstOrDefault(l => l.StartsWith("Exception"))
        );
        tests.Check("downloads after Stop", UnityWebRequest.Running == 0, UnityWebRequest.Running + " run");
        Engine.Quit();

        // Code is compiled while the game plays.
        Debug.Lines.Clear();
        var o = new GameObject("compile");
        WasmBehaviour b = WasmBehaviour.Create(o, file);
        b.FrameFunction = "frame";
        Functions(b);
        Frames(5);
        Engine.Compile();
        b = o.GetComponent<WasmBehaviour>();
        Frames(5);
        string said = Debug.Lines.LastOrDefault() ?? "";
        tests.Check(
            "a compile while the game plays",
            b.Instance != null || b.Error != null || said != "",
            "the plugin is gone, no frame runs, and no line says so. Call says: " + SayOf(() => b.Call("count"))
        );
        Engine.Quit();
    }

    static string SayOf(Action act)
    {
        try
        {
            act();
            return "nothing";
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }

    // What a destroyed component still holds when somebody of the game has it.
    static void Held()
    {
        WasmFile file = ScriptableObject.CreateInstance<WasmFile>();
        file.bytes = life;
        var list = new List<WasmBehaviour>();
        long before = GC.GetTotalMemory(true);
        for (int i = 0; i < 50; i++)
        {
            WasmBehaviour b = WasmBehaviour.Create(new GameObject("held"), file);
            Functions(b);
            Frames(2);
            list.Add(b);
            UnityEngine.Object.Destroy(b.gameObject);
            Frames(1);
        }
        long each = (GC.GetTotalMemory(true) - before) / 50 >> 10;
        tests.Note("a destroyed component that a list of the game has holds " + each + " KB");
        GC.KeepAlive(list);
    }

    // ---- the app that ends in the middle of a write

    // Until somebody ends this process: a file of 200 KB is kept again and again, and so is the state of a first start.
    static int Writes(string folder)
    {
        byte[] file = Big();
        var loader = new Loader(folder, (name, version, f) => true);
        for (int i = 1; ; i++)
        {
            loader.Keep("life", i, file);
            StartSaved(folder, i);
            Console.WriteLine(i);
        }
    }

    // The module with a custom section of 200 KB, so that a write takes a while.
    static byte[] Big()
    {
        const int n = 200000;
        var head = new byte[] { 0, (n & 127) | 128, (n >> 7 & 127) | 128, n >> 14, 1, (byte)'x' };
        return life.Concat(head).Concat(new byte[n - 2]).ToArray();
    }

    static SavedStart StartSaved(string folder, int version)
    {
        var b = new Imports().Add("game", "tell", "i:", c => 0).Add("game", "ask", ":i", c => 0);
        var saved = new SavedStart(folder + "/life.state", version);
        Instance i = saved.Start(new PocketWasm.Module(life), b, () => new Store(new Limits()), x => x.Call("library"));
        if (i.Call("loaded") != 77)
            throw new InvalidOperationException("the state has no library");
        return saved;
    }

    static void Killed()
    {
        var random = new Random(1);
        int gone = 0,
            back = 0,
            most = 0;
        string wrong = null;
        string folder = Path.GetFullPath("killed");
        Directory.CreateDirectory(folder);
        var before = 0;
        for (int i = 0; i < 25; i++)
        {
            var start = new System.Diagnostics.ProcessStartInfo("dotnet") { RedirectStandardOutput = true };
            start.ArgumentList.Add(typeof(Program).Assembly.Location);
            start.ArgumentList.Add("writes");
            start.ArgumentList.Add(folder);
            using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(start))
            {
                // It ends without a word, as when a player wipes the app away.
                p.StandardOutput.ReadLine();
                System.Threading.Thread.Sleep(random.Next(20));
                p.Kill();
                string rest = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                before = Math.Max(
                    1,
                    rest.Split('\n').Where(l => int.TryParse(l, out _)).Select(int.Parse).DefaultIfEmpty(1).Max()
                );
            }
            most = Math.Max(most, before);
            try
            {
                PocketWasm.Module kept = new Loader(folder, (name, version, f) => true).Find("life");
                gone += kept == null ? 1 : 0;
                // The version that was said to be kept is there, or the one after it.
                if (kept != null && new Loader(folder, (name, version, f) => true).Find("life", before) == null)
                    back++;
                StartSaved(folder, before);
            }
            catch (Exception e)
            {
                wrong = e.GetType().Name + ": " + e.Message;
            }
        }
        tests.Check(
            "25 apps that end in the middle of Keep or of a saved start",
            gone == 0 && back == 0 && wrong == null,
            gone + " have no module, " + back + " an older one, " + wrong
        );
        tests.Note(
            "up to " + most + " writes before the end; " + Directory.GetFiles(folder).Length + " files are left"
        );
        tests.Check(
            "no pile of files is left",
            Directory.GetFiles(folder).Length <= 6,
            string.Join(" ", Directory.GetFiles(folder).Select(Path.GetFileName))
        );
    }

    // The asset is imported again while the game plays: Unity writes the new bytes into the same object.
    static void Imported()
    {
        WasmFile file = ScriptableObject.CreateInstance<WasmFile>();
        file.bytes = life;
        WasmBehaviour a = WasmBehaviour.Create(new GameObject("a"), file);
        a.FrameFunction = "frame";
        Functions(a);
        Frames(3);
        file.bytes = Big();
        Frames(3);
        WasmBehaviour b = WasmBehaviour.Create(new GameObject("b"), file);
        b.FrameFunction = "frame";
        Functions(b);
        Frames(3);
        tests.Check(
            "a file that is imported again while its module runs",
            a.Call("count") > b.Call("count") && b.Call("count") > 0 && a.Error == null,
            a.Error
        );
        Engine.Quit();
    }

    static int Main(string[] a)
    {
        if (a[0] == "writes")
            return Writes(a[1]);
        tests = new Tests(a[0], "scene");
        Directory.CreateDirectory("persistent");
        SceneLife.Check = tests.Check;
        new GameObject("life").AddComponent<SceneLife>();
        for (int i = 0; i < 100000 && !SceneLife.IsDone; i++)
            Engine.Frame();
        tests.Check(
            "SceneLife came to its end",
            SceneLife.IsDone,
            string.Join(" | ", Debug.Lines.Skip(Math.Max(0, Debug.Lines.Count - 3)))
        );
        Engine.Quit();
        Debug.Lines.Clear();
        Network();
        Clock();
        Editor();
        Held();
        Imported();
        Killed();
        return tests.Done();
    }
}
