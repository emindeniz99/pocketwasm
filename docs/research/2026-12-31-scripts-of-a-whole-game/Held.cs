// ENGINE TIMES: what an engine holds after a script that needed much and ended, and behind Collect(), and what the process holds then. memory.sh compiles it for il2cpp too, so it is C# 9 and has no [Guest].
using System;
using System.Diagnostics;
using System.IO;
using PocketWasm;

static class Held
{
    static double Process()
    {
        foreach (string line in File.ReadAllLines("/proc/self/status"))
            if (line.StartsWith("VmRSS"))
                return double.Parse(line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)[1]) / 1024;
        return 0;
    }

    static void Main(string[] a)
    {
        bool isLua = a[0].Contains("lua");
        string row = isLua ? "{ id = 'item' .. i, chain = i, level = i % 12, next = 'item' .. (i + 1), tags = { 'a' .. i % 7, 'b' } }" : "{ id: 'item' + i, chain: i, level: i % 12, next: 'item' + (i + 1), tags: ['a' + i % 7, 'b'] }";
        string many = isLua ? "kept = {} do local t = {} for i = 1, 60000 do t[i] = " + row + " if KEEPS and i % 100 == 0 then kept[#kept + 1] = t[i] end end end" : "globalThis.kept = []; { const t = []; for (let i = 0; i < 60000; i++) { t.push(" + row + "); if (KEEPS && i % 100 == 0) kept.push(t[i]) } }";
        foreach (string keeps in new[] { "false", "true" })
        {
            var scripts = new ScriptHost();
            var store = new Store(new Limits { Bytes = 256 << 20, Fuel = long.MaxValue / 8 });
            var engine = new Instance(new Module(File.ReadAllBytes(a[0])), scripts.AddTo(new Imports()), store);
            engine.Call("_initialize");
            scripts.Start(engine);
            scripts.Run(many.Replace("KEEPS", keeps));
            long before = engine.Memory.BytesHeld;
            GC.Collect();
            double all = Process();
            var watch = Stopwatch.StartNew();
            scripts.Collect();
            double first = watch.Elapsed.TotalMilliseconds;
            long steps = store.MaxSteps - store.Fuel;
            GC.Collect();
            double left = Process(),
                best = 1e9;
            // il2cpp gives a block back to the system when it was free in some collections, one after the other.
            for (int i = 0; i < 10; i++)
                GC.Collect();
            double later = Process();
            for (int i = 0; i < 20; i++)
            {
                watch.Restart();
                scripts.Collect();
                best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
            }
            Console.WriteLine($"{Path.GetFileName(a[0]), -18} {(keeps == "true" ? "each 100th row kept" : "nothing kept"), -20} engine {before / 1048576.0, 5:0.0} -> {engine.Memory.BytesHeld / 1048576.0, 5:0.0} MB, process {all, 5:0.0} -> {left, 5:0.0} -> {later, 5:0.0} MB behind ten collections of C#, Collect {first, 6:0.0} ms, {steps} steps; once more {best:0.00} ms");
            GC.KeepAlive(engine);
        }
    }
}
