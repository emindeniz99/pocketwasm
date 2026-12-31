// A program that gives out what the module "app" gives it, on Services as a game uses them.
using System;
using System.Collections.Generic;
using System.Text;
using PocketWasm;

sealed class App
{
    static readonly string[] names =
    {
        "text iiii i",
        "time i l",
        "random ii ",
        "sleep l ",
        "exit i ",
        "kind i i",
        "open iiii i",
        "close ii i",
        "note il l",
        "move iiiil i",
        "seek ili l",
        "size il l",
        "change iiiiiii i",
        "entry iiii i",
        "info iiii i",
        "times iiill i",
    };
    static Module module;
    public readonly Services Services;
    public readonly Instance Instance;
    public readonly Limits Limits;

    public App(Services services, Limits limits = null)
    {
        Services = services;
        Limits = limits ?? new Limits();
        Instance = new Instance(module = module ?? Make(), services.AddTo(new Imports()), new Store(Limits));
    }

    static Module Make()
    {
        var b = new Build();
        for (int i = 0; i < names.Length; i++)
        {
            string[] p = names[i].Split(' ');
            var code = new List<object>();
            for (int k = 0; k < p[1].Length; k++)
            {
                code.Add(0x20);
                code.Add(k);
            }
            code.Add(0x10);
            code.Add(i);
            b.Type(p[1], p[2])
                .Add(2, "app", p[0], 0, i)
                .Function(i, null, code.ToArray())
                .Export(p[0], 0, names.Length + i);
        }
        return new Module(b.Add(5, 0, 32).Export("memory", 2, 0).Bytes());
    }

    public long this[string name, params long[] a]
    {
        get { return Instance.Call(name, a); }
    }

    public int Text(int at, string s)
    {
        byte[] b = Encoding.UTF8.GetBytes(s);
        Instance.Memory.Write(at, b);
        return b.Length;
    }

    public long Open(string path, int how, int from = 3)
    {
        return this["open", from, 0, Text(0, path), how];
    }

    public long Change(int what, string path, string to = "", int folder = 3)
    {
        return this["change", what, folder, 0, Text(0, path), 3, 5000, Text(5000, to)];
    }

    public long Write(long file, byte[] b, long offset = -1)
    {
        Instance.Memory.Write(100000, b);
        return this["move", file, 100000, b.Length, 1, offset];
    }

    public byte[] Read(long file, int length, long offset = -1)
    {
        long n = this["move", file, 100000, length, 0, offset];
        return n < 0 ? null : Instance.Memory.Read(100000, (int)n).ToArray();
    }
}
