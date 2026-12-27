// The game of bench/converter.sh. NONE: it runs a module with WASI in slices, waits for a function of its own, has stacks, and uses texts, lists and tables as every game does. KNOWN: also a component whose types it knows. VALUES: also one with values of any type.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using WasmCore;
#if !NONE
using WasmCore.Converted;
#endif

static class Convert_
{
    static int Main(string[] a)
    {
        var store = new Store(new Limits());
        var names = new Dictionary<string, object>(StringComparer.Ordinal);
        var all = new List<object>();
        var watch = Stopwatch.StartNew();
        foreach (string name in a)
        {
            names[name.Substring(1)] = name;
            all.Add(name);
        }
        var services = new Services
        {
            Folder = a[1],
            Write = (stream, bytes) => Console.Write(Encoding.UTF8.GetString(bytes) + stream),
        };
        services.WriteFile("names.txt", Encoding.UTF8.GetBytes(names.TryGetValue(a[1], out object its) ? its + "" : a[0]));
        Imports imports = services.AddTo(new Imports());
        Pending waits = null;
        imports.Add(
            "game",
            "later",
            "i:i",
            c =>
            {
                waits = c.Wait();
                return 0;
            }
        );
        byte[] file = File.ReadAllBytes(a[0]);
        long sum = 0;
        var stacks = new Stacks(store);
        stacks.AddTo(imports);
        var core = new Instance(new Module(file), imports, store);
        sum += stacks.New(core.Function("run"), 0);
        Execution run = core.Begin("run", 1);
        while (!run.Run(20000))
            if (run.IsWaiting)
                waits.Done(1);
        sum += run.Steps;
        run.Stop();
        stacks.Stop();
#if KNOWN
        var tasks = new ComponentTasks(imports, store);
        tasks.Instance = new Instance(new Module(file), imports, store);
        TaskCall call = tasks.Begin("buy", 1, 2);
        while (!call.Run(20000))
            if (call.IsWaiting)
                waits.Done(1);
        sum += call.Result;
        call.Stop();
#elif !NONE
        ComponentImports host = new ComponentImports().Add("game:shop/host@1.0.0", "price", c => ((string)c[0]).Length);
        var one = new ComponentInstance(new ComponentModule(file), host, imports, store);
        sum += (uint)one.Call("game:shop/shop@1.0.0#buy", "sword", 30u);
        ComponentCall call = one.Begin("game:shop/shop@1.0.0#buy", "sword", 30u);
        while (!call.RunFor(2)) { }
        sum += (uint)call.Result;
#endif
        services.Close();
        return (int)sum + all.Count + (int)watch.Elapsed.TotalMilliseconds;
    }
}
