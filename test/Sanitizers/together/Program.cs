// together FILE: what docs/use.md allows several threads to do at the same time, for ThreadSanitizer, which looks for memory that two threads use without an order. One Module for many stores, results that come from another thread, and the files of Loader and SavedStart. FILE: random modules of test/Random. A program for il2cpp, so C# 9.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using PocketWasm;

static class Program
{
    // C# keeps a function without a name at its first use, on whatever thread that is. These are there before.
    static readonly FileCheck any = (name, version, file) => true;
    static readonly Func<Store> fresh = fresh;
    static readonly Action<Instance> nothing = one => { };

    static int tests,
        wrong;

    static void Wrong(string what)
    {
        Interlocked.Increment(ref wrong);
        lock (typeof(Program))
            Console.WriteLine("WRONG " + what);
    }

    static void Together(int count, Action<int> what)
    {
        var all = new Thread[count];
        using (var begins = new ManualResetEvent(false))
        {
            for (int i = 0; i < count; i++)
            {
                int me = i;
                all[i] = new Thread(() =>
                {
                    begins.WaitOne();
                    try
                    {
                        what(me);
                    }
                    catch (Exception e)
                    {
                        Wrong(e.ToString());
                    }
                });
                all[i].Start();
            }
            begins.Set();
            foreach (Thread one in all)
                one.Join();
        }
        Interlocked.Increment(ref tests);
    }

    static Imports Hosts(Store store)
    {
        return new Imports()
            .Add("h", "i", "i:i", c => unchecked(c.Int(0) * 3 + 1))
            .Add("h", "l", "l:l", c => unchecked(c.Long(0) * 3 + 1))
            .Add("h", "f", "f:f", c => Bits.Of(c.Float(0) / 2))
            .Add("h", "d", "d:d", c => Bits.Of(c.Double(0) / 2))
            .Add("h", "c", ":", c =>
            {
                store.Collect();
                return 0;
            })
            .Add("h", "e", "e:e", c => c.Long(0));
    }

    // All functions of the modules, in a store of its own.
    static string Run(Module[] modules)
    {
        var store = new Store(new Limits { Fuel = 200000, Registers = 1 << 16 });
        Imports imports = Hosts(store);
        var r = new StringBuilder();
        foreach (Module m in modules)
            try
            {
                var one = new Instance(m, imports, store);
                imports.Add("a", one);
                foreach (string name in m.ExportNames)
                    if (one.Export(name) is Function f)
                        try
                        {
                            string types = f.Signature;
                            int colon = types.IndexOf(':');
                            long[] with = types
                                    .Substring(0, colon)
                                    .SelectMany(
                                        (x, i) =>
                                            x == 'v'
                                                ? new[] { i * 7L, 3L }
                                                : new[] { x == 'r' || x == 'e' ? 0L : i * 7L }
                                    )
                                    .ToArray(),
                                results = new long[(types.Length - colon - 1) * 2];
                            if (one.Export("g0") is Global fuel && fuel.TypeName == 'i')
                                fuel.Value = 300;
                            f.Call(with, results);
                            r.Append(
                                    types.IndexOf('r', colon) < 0 && types.IndexOf('e', colon) < 0
                                        ? string.Join(" ", results)
                                        : "ref"
                                )
                                .Append('\n');
                        }
                        catch (WasmTrap e)
                        {
                            r.Append(e.Kind).Append('\n');
                        }
            }
            catch (WasmTrap e)
            {
                r.Append(e.Kind).Append('\n');
            }
        return r.ToString();
    }

    static int Main(string[] a)
    {
        int calls = 0;
        foreach (string line in File.ReadLines(a[0]))
        {
            string[] p = line.Split('\t');
            if (p[0] != "M" && p[0] != "G")
                continue;
            byte[][] files = p.Skip(2).Take(p[0] == "M" ? 2 : 1).Select(Convert.FromBase64String).ToArray();
            string want = Run(files.Select(f => new Module(f)).ToArray());
            // The first call of each function compiles it, in each store. The module is read from all sides then.
            Module[] shared = files.Select(f => new Module(f)).ToArray();
            Together(4, i =>
            {
                if (Run(shared) != want)
                    Wrong("seed " + p[1] + " gives something else beside others");
            });
            calls++;
        }

        // Results from another thread, while the game asks whether they are there.
        byte[] asks = new Build()
            .Type("", "i")
            .Add(2, "h", "ask", 0, 0)
            .Function(0, null, 0x10, 0, 0x10, 0, 0x6A)
            .Export("f", 0, 1)
            .Bytes();
        var module = new Module(asks);
        for (int k = 0; k < 50; k++)
        {
            Pending pending = null;
            var one = new Instance(module, new Imports().Add("h", "ask", ":i", c =>
                {
                    Volatile.Write(ref pending, c.Later());
                    return 0;
                }), new Store());
            bool isOver = false;
            Together(2, i =>
            {
                if (i == 0)
                {
                    Execution x = one.Begin("f");
                    while (!x.Run(100))
                        Thread.Yield();
                    if (x.Result != 42)
                        Wrong("two results from another thread are " + x.Result);
                    Volatile.Write(ref isOver, true);
                    return;
                }
                Pending last = null;
                while (!Volatile.Read(ref isOver))
                {
                    Pending now = Volatile.Read(ref pending);
                    if (now != null && now != last)
                        (last = now).Done(21);
                    else
                        Thread.Yield();
                }
            });
        }

        string folder = Path.Combine(Path.GetTempPath(), "together-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            Together(4, i =>
            {
                for (int k = 0; k < 20; k++)
                {
                    var loader = new Loader(folder, any);
                    loader.Keep("m", k + 1, asks);
                    if (loader.Find("m") == null)
                        Wrong("no module is there");
                    var start = new SavedStart(Path.Combine(folder, "state"), 3);
                    if (
                        start
                            .Start(
                                new Module(
                                    new Build().Type("", "i").Function(0, null, 0x41, 7).Export("f", 0, 0).Bytes()
                                ),
                                null,
                                () => new Store(),
                                nothing
                            )
                            .Call("f") != 7
                    )
                        Wrong("a saved start");
                }
            });
        }
        finally
        {
            Directory.Delete(folder, true);
        }
        Console.WriteLine(calls + " modules for four threads each, " + tests + " tests, " + wrong + " wrong");
        return wrong > 0 || calls == 0 ? 1 : 0;
    }
}
