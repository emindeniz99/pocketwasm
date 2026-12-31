// A game with a plugin that is a component: component PLUGIN.wasm. It calls the plugin with texts, records and lists, and the plugin calls the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PocketWasm;

static class Program
{
    const string Host = "game:shop/host@1.0.0",
        Shop = "game:shop/shop@1.0.0#",
        News = "game:shop/news@1.0.0#headlines";

    static readonly Dictionary<string, uint> prices = new Dictionary<string, uint> { ["sword"] = 25 };

    // What a real game loads from its server.
    static readonly Queue<HostCall> downloads = new Queue<HostCall>();

    static void Main(string[] a)
    {
        ComponentImports imports = new ComponentImports()
            .Add(Host, "log", c =>
            {
                Console.WriteLine("the plugin says: " + c[0]);
                return null;
            })
            .Add(Host, "price", c => prices.TryGetValue((string)c[0], out uint price) ? (object)price : null)
            .Add("game:shop/downloads@1.0.0", "load", c =>
            {
                downloads.Enqueue(c);
                return c.Later();
            });
        var plugin = new ComponentInstance(new ComponentFile(File.ReadAllBytes(a[0])), imports);

        foreach (object[] offer in (object[])plugin.Call(Shop + "offers", 3u))
            Console.WriteLine(offer[0] + " for " + offer[1] + ", " + string.Join(" and ", (object[])offer[2]));
        foreach (string name in new[] { "sword", "shield" })
        {
            var answer = (Case)plugin.Call(Shop + "buy", name, 30u);
            Console.WriteLine(answer.Name == "sold" ? "sold, " + answer.Value + " left" : "refused: " + answer.Value);
        }
        if (!plugin.Has(News))
            return;

        // Takes many frames. The plugin wants both pages at one time, and they come in another order.
        ComponentCall call = plugin.Begin(News, new object[] { new object[] { "/today", "/nowhere" } });
        int frame = 0;
        while (!call.RunFor(2))
        {
            frame++;
            if (call.IsWaiting && downloads.Count == 2 && frame > 3)
                downloads.Enqueue(downloads.Dequeue());
            if (frame <= 5 || downloads.Count == 0)
                continue;
            HostCall load = downloads.Dequeue();
            load.Done(
                (string)load[0] == "/today"
                    ? Case.Ok(Encoding.UTF8.GetBytes("A dragon was seen\nin the north"))
                    : Case.Error("not found")
            );
        }
        Console.WriteLine("news: " + string.Join("; ", (object[])call.Result));
    }
}
