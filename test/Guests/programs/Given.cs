// What the class Kinds has no place for: objects in a struct, which a guest gives away when the game gives such a struct too, and else lends; values for arguments that are left out; a name that is a word of Kotlin. For given.kt. "files FOLDER", or FILE.wasm.
#nullable enable
using System;
using System.IO;
using PocketWasm;

[Guest]
public sealed partial class Hero
{
    public int Hp = 40;
    public string Name = "Ada";
}

[Guest]
public partial struct Hit
{
    public Hero Who;
    public int Points;
    public Hero? By;
    public Hero[] Near;
}

[Guest]
public partial struct Order
{
    public Hero To;
    public string What;
}

[Guest("object")]
public sealed partial class Game
{
    readonly Hero ada = new Hero();

    public Hit Last() =>
        new Hit
        {
            Who = ada,
            Points = 3,
            Near = new[] { ada, ada },
        };

    public int Strike(Hit h)
    {
        h.Who.Hp -= h.Points;
        return h.Who.Hp + h.Near.Length * 1000;
    }

    public string Send(Order o, Order[] more) => o.To.Name + o.What + more.Length + more[0].To.Name;

    public int Close(
        int x = -3,
        ulong big = ulong.MaxValue,
        string text = "a$b\"\n",
        double d = -1e300,
        float f = float.NaN
    ) =>
        x + (big == ulong.MaxValue ? 1 : 0) + text.Length * 10 + (d == -1e300 ? 1000 : 0) + (float.IsNaN(f) ? 5000 : 0);
}

static class M
{
    static void Main(string[] a)
    {
        if (a[0] == "files")
        {
            PocketWasm.Generated.GuestFiles.Write(a[1]);
            return;
        }
        var host = new GuestHost();
        var module = new Module(File.ReadAllBytes(a[0]));
        var x = new Instance(module, new Wasi().AddTo(new Game().AddTo(new Imports(), host), module));
        if (x.Call("go") != 0 || host.Objects != 0)
        {
            Console.WriteLine("WRONG in given.kt: " + x.Call("go") + ", held " + host.Objects);
            Environment.Exit(1);
        }
    }
}
