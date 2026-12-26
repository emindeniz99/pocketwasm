using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using UnityEngine;

// What a WebGL build of Unity does with a place outside of an array, without any engine.
public static class Small
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Read(int[] a, int i) { return a[i]; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Write(int[] a, int i, int x) { a[i] = x; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Length(string s) { return s.Length; }

    static string End(Func<string> f)
    {
        try { return f(); }
        catch (Exception e) { return e.GetType().Name; }
    }

    static void Say(string s) { UnityEngine.Debug.Log("SMALL " + s); }

    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        var a = new int[4];
        var b = new int[4];
        Say("read past the end: " + End(() => Read(a, 7).ToString()));
        Say("write past the end: " + End(() =>
        {
            Write(a, 4, 77);
            return "no exception";
        }));
        Say("the array beside it: " + string.Join(",", b));
        Say("an exception of its own: " + End(() => throw new FormatException()));
        foreach (int size in new[] { 16, 100, 1000, 10000 })
        {
            long at = GC.GetTotalMemory(false);
            var keep = new byte[size];
            long one = GC.GetTotalMemory(false) - at;
            for (int i = 0; i < 99; i++)
                keep = new byte[size];
            Say("GC.GetTotalMemory after 1 and 100 arrays of " + size + " bytes: " + one + ", " + (GC.GetTotalMemory(false) - at) + (keep == null ? "" : ""));
        }
        var w = Stopwatch.StartNew();
        System.Threading.Thread.Sleep(200);
        Say("Thread.Sleep(200) took " + w.ElapsedMilliseconds + " ms");
        Say("null: " + End(() => Length(null).ToString()));
        Say("END");
    }
}
