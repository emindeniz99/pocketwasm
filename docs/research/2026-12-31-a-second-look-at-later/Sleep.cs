// Does a module hear that the app goes to the background? docs/research/2026-12-31-a-second-look-at-later.md. run.sh starts it, on the stand-in for Unity.
using System;
using System.IO;
using PocketWasm;
using UnityEngine;

static class Sleep
{
    // What a game can write today, and only before its release.
    sealed class Tells : MonoBehaviour
    {
        public WasmBehaviour Plugin;
        public string Said = "nothing";

        void OnApplicationPause(bool isPaused)
        {
            if (!isPaused)
                return;
            try
            {
                Plugin.Call("sleeps", 1);
                Said = "told";
            }
            catch (Exception e)
            {
                Said = e.GetType().Name + ": " + e.Message;
            }
        }
    }

    static void Main(string[] a)
    {
        var thing = new GameObject();
        var plugin = thing.AddComponent<WasmBehaviour>();
        plugin.Source = WasmSource.File;
        plugin.Place = Path.GetFullPath(a[0]);
        plugin.FrameFunction = "frame";
        // So small that the function of a frame always stands in the middle of its work.
        plugin.MillisecondsPerFrame = 0.01f;
        Scene.Frame();
        Scene.Frame();
        Console.WriteLine("started: " + (plugin.Instance != null) + ", error: " + (plugin.Error ?? "none"));

        // 1. The component alone.
        Scene.Return(true);
        Scene.Return(false);
        Console.WriteLine(
            "1. the app went to the back and came again. The module heard it " + plugin.Call("slept") + " times"
        );

        // 2. Three lines of the game, while the function of a frame stands in the middle.
        var tells = thing.AddComponent<Tells>();
        tells.Plugin = plugin;
        long before = plugin.Call("frames");
        Scene.Frame();
        Scene.Return(true);
        Console.WriteLine(
            "2. with OnApplicationPause of the game: "
                + tells.Said
                + ", heard "
                + plugin.Call("slept")
                + " times, and the frame that stood in the middle ended first: "
                + (plugin.Call("frames") - before)
        );

        // 3. The same in a plugin without a function for each frame, while a call of Begin stands in the middle.
        var other = new GameObject().AddComponent<WasmBehaviour>();
        other.Source = WasmSource.File;
        other.Place = plugin.Place;
        other.MillisecondsPerFrame = 0.01f;
        Scene.Frame();
        Scene.Frame();
        tells = other.gameObject.AddComponent<Tells>();
        tells.Plugin = other;
        other.Begin("long", (call, error) => { });
        Scene.Frame();
        Scene.Frame();
        Scene.Return(true);
        Console.WriteLine("3. while a call of Begin stands in the middle: " + tells.Said);
    }
}
