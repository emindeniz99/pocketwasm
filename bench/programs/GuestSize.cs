// A game that runs a module, for guest-size.sh. PLUGIN: it gives a class to a compiled guest; SCRIPTS: to a script engine. OFFERS: it calls what a compiled guest offers.
using System;
using System.IO;
using System.Threading.Tasks;
using PocketWasm;

#if !WASM_GUESTS
[AttributeUsage(AttributeTargets.All)]
sealed class GuestAttribute : Attribute
{
    public GuestAttribute(string name = null) { }
}

[AttributeUsage(AttributeTargets.All)]
sealed class GuestCanFailAttribute : Attribute { }
#endif

[Guest]
public partial struct Offer
{
    public string Name;
    public int Price;
    public bool IsNew;
}

[Guest]
public sealed partial class Hero
{
    public string Name { get; set; }
    public int Hp { get; private set; }

    public int Heal(int points)
    {
        return Hp += points;
    }
}

[Guest("game")]
public sealed partial class Game
{
    public readonly Hero Ada = new Hero();
    public double Gold { get; private set; }

    [GuestCanFail]
    public void Pay(double price)
    {
        if (price > Gold)
            throw new InvalidOperationException("not enough gold");
        Gold -= price;
    }

    public Offer[] Offers()
    {
        return new Offer[3];
    }

    public Task<int?> Ask(string text, string[] buttons)
    {
        return Task.FromResult((int?)(text.Length + buttons.Length));
    }

    public void Log(string text)
    {
        Console.WriteLine(text);
    }
}

#if OFFERS
[GuestExports("shop")]
public sealed partial class Shop
{
    public partial Offer[] Offers(int level);

    [GuestCanFail]
    public partial string Buy(string name);

    public partial int? Rating(Offer x);

    public partial void Close();
}
#endif

static class Program
{
    static void Main(string[] a)
    {
        if (a.Length == 0)
            return;
        var game = new Game();
        var module = new Module(File.ReadAllBytes(a[0]));
        Imports imports = new Imports().Add("game", "say", "ii:i", c =>
            {
                Console.WriteLine(c.Text(0));
                return 1;
            });
#if PLUGIN
        var host = new GuestHost();
        game.AddTo(imports, host);
        More.AddTo(imports);
        host.Update();
#endif
#if SCRIPTS
        var scripts = new ScriptHost().Add(game);
        More.Give(scripts);
        scripts.AddTo(imports);
#endif
        var instance = new Instance(module, imports, new Store(new Limits { Fuel = 1000000 }));
        Console.WriteLine(instance.Call("run", 41) + " " + instance.Memory.Pages);
#if SCRIPTS
        scripts.Start(instance);
        Console.WriteLine(scripts.Run(a[1]));
        Console.WriteLine(scripts.Call("f", 1, "text"));
        scripts.Update();
#endif
        game.Log(game.Gold + game.Ada.Name + game.Offers().Length);
        game.Pay(1);
        Console.WriteLine(game.Ask(a[0], a).IsCompleted + " " + game.Ada.Heal(3));
        More.Use();
#if OFFERS
        var shop = new Shop(instance);
        if (shop.Has("Buy"))
            Console.WriteLine(shop.Buy(a[0]) + shop.Offers(1).Length + shop.Rating(new Offer()));
        shop.Close();
        More.Call(instance);
#endif
    }
}
