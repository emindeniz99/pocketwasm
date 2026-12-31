// The lines for Kotlin on docs/compiled-plugins.md, as they stand there: run.sh takes them out of the page, and the class Market too. "files FOLDER", or SHOP.wasm MARKET.wasm.
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OneGame;
using PocketWasm;

static class Page
{
    static Instance New(string file, GuestHost host)
    {
        var module = new Module(File.ReadAllBytes(file));
        var game = new Game((text, buttons) => Task.FromResult<int?>(0));
        var plugin = new Instance(module, new Wasi().AddTo(game.AddTo(new Imports(), host), module));
        Wasi.Run(plugin);
        return plugin;
    }

    static int Main(string[] a)
    {
        if (a[0] == "files")
        {
            PocketWasm.Generated.GuestFiles.Write(a[1]);
            return 0;
        }
        var host = new GuestHost();
        New(a[0], host).Call("shop");
        var market = new Market(New(a[1], new GuestHost()));
        string said =
            string.Join(" ", market.Offers(3).Select(o => o.Name + " " + o.Price)) + ", " + market.Buy("sword");
        try
        {
            market.Buy("crown");
        }
        catch (GuestFailed e)
        {
            said += ", " + e.Message;
        }
        if (said == "sword 90, Thanks!, no crown" && host.Objects == 0)
            return 0;
        Console.WriteLine("WRONG the lines of the page: " + said + ", held " + host.Objects);
        return 1;
    }
}
