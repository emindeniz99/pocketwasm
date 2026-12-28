// A game with scripts and a plugin. With REPAIRS it has one marked method and what goes with it: what the first mark costs.
using System;
using LiveGame;
using WasmCore;

[Guest("shop")]
public sealed partial class Shop
{
    public int Bonus = 3;
    public string Name = "shop";

#if REPAIRS
    [CanRepair]
    public partial int Price(int item, int level);

    int OldPrice(int item, int level)
#else
    public int Price(int item, int level)
#endif
    {
        return item * level + Bonus;
    }
}

[GuestExports("plug")]
public sealed partial class Plug
{
    public partial int Price(int x);
}

static class Size
{
    static int Main(string[] a)
    {
        var shop = new Shop();
        Console.WriteLine("a game has this already");
        var module = new Module(System.IO.File.ReadAllBytes(a[0]));
        var host = new GuestHost();
        var scripts = new ScriptHost();
        Imports imports = shop.AddTo(new Imports(), host);
#if REPAIRS
        var repairs = new Repairs(new MarkedMethods());
        repairs.Failed += (by, method, e) => Console.WriteLine(by + method + e.Message);
        repairs.Give(scripts);
        repairs.AddTo(imports, module, host);
#endif
        scripts.Give(shop);
        var engine = new Instance(module, scripts.AddTo(imports));
        scripts.First(engine);
        scripts.Run("x", "x");
        scripts.Remember();
        scripts.Call("x", 1);
#if REPAIRS
        repairs.Use("p", engine, host);
        repairs.Run("p", scripts, engine);
#endif
        return shop.Price(1, 2) + new Plug(engine).Price(1);
    }
}

namespace LiveGame
{
    static class Same { }
}
