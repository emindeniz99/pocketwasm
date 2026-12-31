// One call into this core, beside the engines that the phone has: the same module, IL2CPP. Lines OWN in the log.
using System;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using PocketWasm;
using Debug = UnityEngine.Debug;

public static class OwnCalls
{
    static void Spread(string what, Action<int> run)
    {
        const int Turn = 1000;
        run(Turn);
        var all = new double[1000];
        for (int i = 0; i < all.Length; i++)
        {
            var watch = Stopwatch.StartNew();
            run(Turn);
            all[i] = watch.Elapsed.TotalMilliseconds / Turn;
        }
        all = all.OrderBy(x => x).ToArray();
        Debug.Log("OWN " + what + ": median " + (all[500] * 1000).ToString("F4") + " µs, 95 of 100 below " + (all[950] * 1000).ToString("F4") + ", of " + all.Length + " turns of " + Turn);
    }

    [RuntimeInitializeOnLoadMethod]
    static void Run()
    {
        Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        byte[] file = Resources.Load<TextAsset>("tiny").bytes;
        var watch = Stopwatch.StartNew();
        long told = 0;
        var instance = new Instance(new Module(file), new Imports().Add("app", "told", "i:i", c => { told++; return c.Int(0) + 1; }));
        long answer = instance.Call("add", 20, 22);
        Debug.Log("OWN " + Application.platform + ", Unity " + Application.unityVersion + (Debug.isDebugBuild ? ", DEVELOPMENT" : "") + ": the small module says " + answer + " after " + watch.Elapsed.TotalMilliseconds.ToString("F2") + " ms");
        Function add = instance.Function("add"), back = instance.Function("back");
        long[] two = { 20, 22 }, one = { 1 }, result = new long[1];
        Spread("the app calls add", n => { for (int i = 0; i < n; i++) add.Call(two, result); });
        Spread("the app calls back, which calls the app", n => { for (int i = 0; i < n; i++) back.Call(one, result); });
        Debug.Log("OWN told " + told + ", answers " + result[0]);
        Debug.Log("OWN END");
    }
}
