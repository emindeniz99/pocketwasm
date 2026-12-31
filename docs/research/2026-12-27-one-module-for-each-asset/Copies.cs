// copies.sh: ten copies of a prefab with the component of the package, and an event of an asset that starts again. MODULES ORBIT time ROUNDS | MODULES ORBIT once small, event, again or none
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;
using PocketWasm;

static class Copies
{
    static byte[] small,
        large;

    static string[] names;
    static readonly HostFunction nothing = c => 0;

    static WasmFile Asset(byte[] bytes)
    {
        var file = ScriptableObject.CreateInstance<WasmFile>();
        file.name = "prefab";
        file.bytes = bytes;
        file.isChecked = true;
        return file;
    }

    // What Unity does when a game instantiates a prefab ten times: ten objects, and in the next frame each component starts.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Ten(WasmFile file)
    {
        Scene.Clear();
        var all = new WasmBehaviour[10];
        for (int i = 0; i < all.Length; i++)
        {
            all[i] = WasmBehaviour.Create(new GameObject(), file);
            for (int k = 0; k < names.Length; k += 2)
                all[i].Imports.Add(names[k], names[k + 1], null, nothing);
        }
        Scene.Frame();
        int good = 0;
        foreach (WasmBehaviour one in all)
            if (one.Instance != null)
                good++;
        if (good < 10)
            throw new Exception(all[0].Error);
        return good;
    }

    // The sample Event: the asset is there, and the event starts.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static string Event(WasmFile file)
    {
#if SHARED
        return Work.Event(file.Module, "offer");
#else
        return Work.Event(new PocketWasm.Module(file.Bytes), "offer");
#endif
    }

    static double Best(int rounds, Func<WasmFile> before, Action<WasmFile> f)
    {
        double best = 1e9;
        for (int i = 0; i < rounds; i++)
        {
            WasmFile file = before();
            var w = Stopwatch.StartNew();
            f(file);
            best = Math.Min(best, w.Elapsed.TotalMilliseconds);
        }
        return best;
    }

    static int Main(string[] a)
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        Work.File_ = name => File.ReadAllBytes(Path.Combine(a[0], name));
        small = File.ReadAllBytes(a[1]);
        large = Work.File_("offer.wasm");
        names = (string.Join("\n", new PocketWasm.Module(large).ImportNames) + "\n" + string.Join("\n", new PocketWasm.Module(small).ImportNames)).Split('\n');
        WasmFile used = Asset(large);
        Event(used);
        if (a[2] == "time")
        {
            int rounds = int.Parse(a[3]);
            Console.WriteLine("ms\tten small\tten large\tevent, first\tevent, again");
            Console.WriteLine("\t" + Best(rounds, () => Asset(small), f => Ten(f)).ToString("F3") + "\t" + Best(rounds, () => Asset(large), f => Ten(f)).ToString("F3") + "\t" + Best(rounds, () => Asset(large), f => Event(f)).ToString("F3") + "\t" + Best(rounds, () => used, f => Event(f)).ToString("F3"));
            return 0;
        }
        // Once before, for what the runtime makes at the first use.
        Ten(Asset(small));
        Ten(Asset(large));
        if (a[3] == "small")
            Ten(Asset(small));
        else if (a[3] == "large")
            Ten(Asset(large));
        else if (a[3] == "again")
            Event(used);
        return 0;
    }
}
