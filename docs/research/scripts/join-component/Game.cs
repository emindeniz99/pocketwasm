// A game with the shop: game FILE.wasm FOLDER [COUNT]. FILE is the joined module, which needs nothing about components in the game, or with WASM_COMPONENTS the component itself. Both print the same. COUNT: so many calls, and how long one took.
// What stands under "the glue" is what a tool would write for a studio: the layout of the types in shop.wit.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using WasmCore;

static class Game
{
    static readonly Dictionary<string, uint> prices = new Dictionary<string, uint> { ["sword"] = 25 };
    static bool isQuiet;

    struct Offer
    {
        public string Name;
        public uint Price;
        public string[] Tags;
    }

    static void Log(string text)
    {
        if (!isQuiet)
            Console.WriteLine("the plugin says: " + text);
    }

    static uint? Price(string name)
    {
        return prices.TryGetValue(name, out uint price) ? price : (uint?)null;
    }

#if WASM_COMPONENTS
    sealed class Shop
    {
        const string Host = "game:shop/host@1.0.0",
            Its = "game:shop/shop@1.0.0#";
        readonly ComponentInstance one;

        public Shop(byte[] file, Services services)
        {
            var store = new Store();
            Imports raw = services.AddTo(new Imports());
            one = new ComponentInstance(
                new ComponentFile(file),
                new ComponentImports()
                    .Add("app:services/raw", raw, "app")
                    .Add(Host, "log", c =>
                    {
                        Log((string)c[0]);
                        return null;
                    })
                    .Add(Host, "price", c => Price((string)c[0])),
                store
            );
        }

        public Offer[] Offers(uint level)
        {
            var all = (object[])one.Call(Its + "offers", level);
            var r = new Offer[all.Length];
            for (int i = 0; i < r.Length; i++)
            {
                var its = (object[])all[i];
                r[i].Name = (string)its[0];
                r[i].Price = (uint)its[1];
                r[i].Tags = Array.ConvertAll((object[])its[2], x => (string)x);
            }
            return r;
        }

        // Null and a rest, or why not.
        public string Buy(string name, uint gold, out uint left)
        {
            var answer = (Case)one.Call(Its + "buy", name, gold);
            left = answer.Index == 0 ? (uint)answer.Value : 0;
            return answer.Index == 0 ? null : (string)answer.Value;
        }
    }
#elif BARE
    // For the size of the rest: it starts the module and calls nothing.
    sealed class Shop
    {
        readonly Instance one;

        public Shop(byte[] file, Services services)
        {
            one = new Instance(new Module(file), services.AddTo(new Imports()));
        }

        public Offer[] Offers(uint level)
        {
            one.Call("offers", level);
            return new Offer[0];
        }

        public string Buy(string name, uint gold, out uint left)
        {
            left = 0;
            return Price(name) == null ? name : null;
        }
    }
#else
    // ---- the glue
    sealed class Shop
    {
        readonly Memory memory;
        readonly Function offers,
            offersDone,
            buy,
            buyDone,
            realloc;

        public Shop(byte[] file, Services services)
        {
            Imports imports = services
                .AddTo(new Imports())
                .Add("game:shop/host@1.0.0", "log", "ii:", c =>
                {
                    Log(c.Text(0));
                    return 0;
                })
                .Add("game:shop/host@1.0.0", "price", "iii:", c =>
                {
                    uint? price = Price(c.Text(0));
                    int to = c.Int(2);
                    c.Memory.WriteInt(to, price.HasValue ? 1 : 0);
                    c.Memory.WriteInt(to + 4, (int)price.GetValueOrDefault());
                    return 0;
                });
            var one = new Instance(new Module(file), imports);
            memory = one.Memory;
            offers = one.Function("game:shop/shop@1.0.0#offers");
            offersDone = one.Function("cabi_post_game:shop/shop@1.0.0#offers");
            buy = one.Function("game:shop/shop@1.0.0#buy");
            buyDone = one.Function("cabi_post_game:shop/shop@1.0.0#buy");
            realloc = one.Function("cabi_realloc");
        }

        string Text(int at)
        {
            return memory.Text(memory.ReadInt(at), memory.ReadInt(at + 4));
        }

        public Offer[] Offers(uint level)
        {
            int result = (int)offers.Call(level),
                at = memory.ReadInt(result);
            var r = new Offer[memory.ReadInt(result + 4)];
            for (int i = 0; i < r.Length; i++, at += 20)
            {
                r[i].Name = Text(at);
                r[i].Price = (uint)memory.ReadInt(at + 8);
                r[i].Tags = new string[memory.ReadInt(at + 16)];
                for (int k = 0; k < r[i].Tags.Length; k++)
                    r[i].Tags[k] = Text(memory.ReadInt(at + 12) + k * 8);
            }
            offersDone.Call(result);
            return r;
        }

        public string Buy(string name, uint gold, out uint left)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(name);
            int place = (int)realloc.Call(0, 0, 1, bytes.Length);
            memory.Write(place, bytes);
            int result = (int)buy.Call(place, bytes.Length, gold);
            bool isSold = (memory.ReadInt(result) & 255) == 0;
            left = isSold ? (uint)memory.ReadInt(result + 4) : 0;
            string why = isSold ? null : Text(result + 4);
            buyDone.Call(result);
            return why;
        }
    }
#endif

    static int Main(string[] a)
    {
        var watch = Stopwatch.StartNew();
        var services = new Services
        {
            Folder = a[1],
            Write = (stream, bytes) =>
            {
                if (!isQuiet)
                    Console.Write((stream == 1 ? "printed: " : "error: ") + Encoding.UTF8.GetString(bytes));
            },
        };
        services.WriteFile(
            "offers.txt",
            Encoding.UTF8.GetBytes("sword;10;sharp;new\nbread;1\nd\u00fcrum;4;hei\u00df\n")
        );
        var shop = new Shop(File.ReadAllBytes(a[0]), services);
        Console.Error.WriteLine("started in " + watch.Elapsed.TotalMilliseconds.ToString("0") + " ms");
        foreach (Offer one in shop.Offers(3))
            Console.WriteLine(one.Name + " for " + one.Price + ", " + string.Join(" and ", one.Tags));
        foreach (string name in new[] { "sword", "shield" })
        {
            string why = shop.Buy(name, 30, out uint left);
            Console.WriteLine(why == null ? "sold, " + left + " left" : "refused: " + why);
        }
        // So many that the memory of the program grows again and again, while that of WASI stands behind it and is in use.
        isQuiet = true;
        foreach (int count in new[] { 100, 3000, 60000 })
        {
            var text = new StringBuilder();
            for (int i = 0; i < count; i++)
                text.Append("thing ").Append(i).Append(';').Append(i % 1000).Append(";a tag;t").Append(i).Append('\n');
            services.WriteFile("offers.txt", Encoding.UTF8.GetBytes(text.ToString()));
            long sum = 0;
            Offer[] all = shop.Offers(2);
            foreach (Offer one in all)
            foreach (char c in one.Name + one.Tags[0] + one.Tags[1])
                sum = (sum * 31 + c + one.Price) % 1000000007;
            Console.WriteLine(all.Length + " offers, " + sum);
        }
        services.WriteFile("offers.txt", Encoding.UTF8.GetBytes("sword;10;sharp;new\nbread;1\n"));
        if (a.Length > 2)
        {
            int count = int.Parse(a[2]);
            // Twice, for the first time .NET compiles.
            for (int k = 0; k < 2; k++)
            {
                watch.Restart();
                for (int i = 0; i < count; i++)
                    shop.Buy("sword", 30, out _);
                double buys = watch.Elapsed.TotalMilliseconds * 1000 / count;
                watch.Restart();
                for (int i = 0; i < count; i++)
                    shop.Offers(3);
                if (k == 1)
                    Console.Error.WriteLine(
                        "one Buy takes "
                            + buys.ToString("0.0")
                            + " us, one Offers with a file "
                            + (watch.Elapsed.TotalMilliseconds * 1000 / count).ToString("0.0")
                            + " us"
                    );
            }
        }
        services.Close();
        return 0;
    }
}
