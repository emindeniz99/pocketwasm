// Each part of a minute of Night.cs alone, many times: which one leaves something behind? For each part one line in log/parts.tsv: what Unity's own memory, the C library's and C#'s grew by, in bytes for one go, after ten goes that do not count.
#if WASM_GUESTS
using System;
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using PocketWasm;

public sealed partial class Night
{
    [StructLayout(LayoutKind.Sequential)]
    struct Allocated
    {
        public UIntPtr arena, ordblks, smblks, hblks, hblkhd, usmblks, fsmblks, uordblks, fordblks, keepcost;
    }

    [DllImport("c")]
    static extern Allocated mallinfo();

    // "cube": only the parts about the cube of the Orbit sample. "short": minutes with one part left out.
    bool isParts,
        isCube,
        isShort,
        isStill = false;
    long unity,
        native,
        managed;

    IEnumerator Look()
    {
        yield return Resources.UnloadUnusedAssets();
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            yield return null;
        }
        unity = Profiler.GetTotalAllocatedMemoryLong();
        native = (long)mallinfo().uordblks;
        managed = GC.GetTotalMemory(false);
    }

    IEnumerator Part(string name, int goes, Func<int, IEnumerator> go, int before = 10)
    {
        for (int i = 0; i < before; i++)
            yield return go(i);
        yield return Look();
        long unity0 = unity,
            native0 = native,
            managed0 = managed;
        for (int i = 0; i < goes; i++)
        {
            began = Time.realtimeSinceStartup;
            yield return go(i);
        }
        yield return Look();
        made.RemoveAll(x => !x.IsAlive);
        Write(
            "parts.tsv",
            DateTime.UtcNow.ToString("HH:mm:ss") + "\t" + name + "\tgoes=" + goes + "\tunity=" + (unity - unity0) / goes + "\tnative=" + (native - native0) / goes + "\tC#=" + (managed - managed0) / goes + "\talive=" + made.Count + "\tunity now=" + unity + "\tnative now=" + native + "\twrong=" + wrong
        );
    }

    static IEnumerator Once(Action what)
    {
        what();
        yield return null;
        yield return null;
    }

    static IEnumerator Frames(int n)
    {
        for (int i = 0; i < n; i++)
            yield return null;
    }

    IEnumerator Scene(int i)
    {
        yield return SceneManager.LoadSceneAsync("Scene" + i % 3, LoadSceneMode.Single);
    }

    IEnumerator Component(GameObject o)
    {
        yield return Frames(5);
        Destroy(o);
        yield return Frames(2);
    }

    IEnumerator Parts()
    {
        if (isShort)
        {
            yield return Shorts();
            yield break;
        }
        if (isCube)
        {
            yield return Cube();
            yield break;
        }
        for (int round = 1; round <= 2; round++)
        {
            Write("parts.tsv", "round " + round);
            isStill = true;
            yield return Part("nothing, 60 frames", 60, i => Frames(60));
            isStill = false;
            yield return Part("plugin and Lua in each frame, 60 frames", 60, i => Frames(60));
            isStill = true;
            yield return Part("scene", 60, Scene);
            yield return Part("an empty object", 60, i => Component(new GameObject("x")));
            yield return Part("component with a plugin", 60, i =>
            {
                WasmBehaviour b = WasmBehaviour.Create(new GameObject("Fly"), Resources.Load<WasmFile>("fly"));
                b.FrameFunction = "frame";
                return Component(b.gameObject);
            });
            yield return Part("Orbit sample", 60, i => Component(new GameObject("Orbit", typeof(PocketWasm.Samples.OrbitSample))));
            for (int e = 0; e < 5; e++)
            {
                int which = e;
                yield return Part("event " + e, 30, i => Played(which));
            }
            yield return Part("QuickJS", 40, i => Once(() => QuickJs(false)));
            yield return Part("QuickJS from its kept start", 40, i => Once(() => QuickJs(true)));
            yield return Part("Lua", 60, i => Once(() => Script("lua", out Instance _).Run("return game.hero:heal(1)")));
            yield return Part("plugin loaded, updated, let go", 60, i => Once(Plugin));
            yield return Part("a trap", 20, i => Bad(0));
            yield return Part("an endless one", 20, i => Bad(2));
            yield return Part("a greedy one", 20, i => Bad(4));
            yield return Part("a save", 100, i => Once(() => services.WriteFile("save", Content(++saved))));
            yield return Part("a look at the save", 60, i => Once(() => LookAtSave(false)));
            yield return Part("a line in the log", 60, i => Once(() => Debug.Log("NIGHT line " + i)));
        }
        Write("parts.tsv", "end");
    }

    IEnumerator ThenScene(GameObject o, int i)
    {
        yield return Frames(5);
        yield return Scene(i);
    }

    static GameObject CubeOf(bool isWithMaterial)
    {
        var o = new GameObject("Cube");
        o.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        MeshRenderer r = o.AddComponent<MeshRenderer>();
        if (isWithMaterial)
            r.material = new Material(Resources.Load<Shader>("orbit-cube"));
        return o;
    }

    // A whole minute of the night in two seconds, and then the same with one part left out. 30 goes have every scene, event and bad plugin.
    IEnumerator Short(int i, string without)
    {
        services.Close();
        services = Files();
        yield return Scene(i);
        if (without != "Orbit sample")
            new GameObject("Orbit").AddComponent<PocketWasm.Samples.OrbitSample>();
        if (without != "component")
            WasmBehaviour.Create(new GameObject("Fly"), Resources.Load<WasmFile>("fly")).FrameFunction = "frame";
        yield return Frames(10);
        if (without != "event")
            yield return Event(i % 5);
        if (without != "QuickJS")
            yield return Once(() => QuickJs(i % 2 == 1));
        if (without != "Lua")
            yield return Once(() => Script("lua", out Instance _).Run("return game.hero:heal(1)"));
        if (without != "plugin updated")
            yield return Once(Plugin);
        if (without != "bad plugins")
            yield return Bad(i % 6);
        if (without != "saves")
            yield return Once(() => services.WriteFile("save", Content(++saved)));
        EndEvent();
        yield return Frames(3);
    }

    IEnumerator Shorts()
    {
        foreach (string without in new[] { "nothing", "Orbit sample", "component", "event", "QuickJS", "Lua", "plugin updated", "bad plugins", "saves", "plugin and Lua in each frame", "nothing" })
        {
            isStill = without == "plugin and Lua in each frame";
            yield return Part("without " + without, 60, i => Short(i, without), 30);
        }
        Write("parts.tsv", "end");
    }

    // The sample leaves its cube to the scene, so a scene has to go with it, as in the night.
    IEnumerator Cube()
    {
        isStill = true;
        for (int round = 1; round <= 2; round++)
        {
            Write("parts.tsv", "cube, round " + round);
            yield return Part("a scene", 200, i => ThenScene(null, i));
            yield return Part("Orbit sample, then a scene", 200, i => ThenScene(new GameObject("Orbit", typeof(PocketWasm.Samples.OrbitSample)), i));
            yield return Part("component with a plugin, then a scene", 200, i =>
            {
                WasmBehaviour b = WasmBehaviour.Create(new GameObject("Fly"), Resources.Load<WasmFile>("fly"));
                b.FrameFunction = "frame";
                return ThenScene(b.gameObject, i);
            });
            yield return Part("a cube without a plugin, then a scene", 200, i => ThenScene(CubeOf(true), i));
            yield return Part("a cube without a material, then a scene", 200, i => ThenScene(CubeOf(false), i));
        }
        Write("parts.tsv", "end");
    }

    IEnumerator Played(int which)
    {
        yield return Event(which);
        EndEvent();
        yield return Frames(3);
    }
}
#endif
