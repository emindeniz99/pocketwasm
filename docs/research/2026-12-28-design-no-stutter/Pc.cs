// Runs Frames.cs without Unity: Check/UnityStub.cs is the scene.
using System;
using System.IO;
using UnityEngine;
using PocketWasm;

static class Pc
{
    static int Main(string[] a)
    {
        Directory.CreateDirectory("persistent");
        Directory.CreateDirectory("cache");
        Frames.Load = name =>
        {
            var file = ScriptableObject.CreateInstance<WasmFile>();
            file.bytes = File.ReadAllBytes(Path.Combine(a[0], name + ".wasm"));
            file.isChecked = true;
            return file;
        };
        Frames.Text = name => File.ReadAllText(Path.Combine(a[1], name));
        new GameObject().AddComponent<Frames>();
        while (!Frames.IsDone)
        {
            Scene.Frame();
            // The rest of the frame belongs to others, and to the thread that reads.
            Frames.Clock.Stop();
            System.Threading.Thread.Sleep(1);
            Frames.Clock.Start();
        }
        foreach (string line in Debug.Lines)
            Console.WriteLine(line);
        return 0;
    }
}
