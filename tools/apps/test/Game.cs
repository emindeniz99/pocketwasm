// One small game in four ages, by the ticks AFTER_1, AFTER_2 and AFTER_3: apps 1.9, 2.0, 2.1 and 3.0.
// game files FOLDER     what GuestFiles writes for this app
// game run FOLDER       runs each script in it alone in this app: a line "good NAME" or "bad NAME: why" for each. ENGINES has quickjs.wasm, lua.wasm and python.wasm.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PocketWasm;

namespace Tests
{
    /// <summary>How rare a thing is.</summary>
    public enum Rarity
    {
        Common,
        Rare,
#if AFTER_2
        Legendary,
#endif
    }

    [Guest]
    public sealed partial class Hero
    {
        public int Hp = 10;

        public int Hit(int by) => Hp -= by;
#if AFTER_2

        /// <summary>Up, for a while.</summary>
        public bool Fly(float height) => height > 0;
#endif
    }

    [Guest]
    public partial struct Offer
    {
        public string Name;
#if AFTER_2
        public string Left;
#endif
    }

    /// <summary>What scripts can do.</summary>
    [Guest("game")]
    public sealed partial class Game
    {
        public int Gold => 100;
        public Rarity Best;

        public void Pay(int price)
        {
            if (price > Gold)
                throw new InvalidOperationException("too dear");
        }
#if AFTER_1

        public Hero Hero() => new Hero();

        public Offer[] Offers()
        {
            var offer = new Offer { Name = "a sword" };
#if AFTER_2
            offer.Left = "two";
#endif
            return new[] { offer };
        }
#if !AFTER_3

        /// <summary>Only for a while.</summary>
        public void Old(int count) { }
#endif
#endif
#if AFTER_2

        public string Bonus => "a hat";

        /// <summary>Gives gold.</summary>
        public void Gift(int count, string why = "") { }
#endif
#if AFTER_3

        [Since("3.0")]
        public Task<int?> Ask(string text) => Task.FromResult<int?>(null);
#endif
    }
#if AFTER_2

    /// <summary>The shop of the game.</summary>
    [Guest("shop"), Since("2.1")]
    public sealed partial class Shop
    {
        public bool Buy(string name) => name != "";
    }
#endif

    static class Program
    {
        static void Main(string[] a)
        {
            if (a[0] == "files")
            {
                PocketWasm.Generated.GuestFiles.Write(a[1]);
                return;
            }
            string engines = Environment.GetEnvironmentVariable("ENGINES")!;
            var modules = new Dictionary<string, Module>();
            foreach (string at in Directory.GetFiles(a[1]).OrderBy(f => f, StringComparer.Ordinal))
            {
                string ending = Path.GetExtension(at),
                    engine = Path.Combine(
                        engines,
                        ending == ".lua" ? "lua.wasm"
                            : ending == ".py" ? "python.wasm"
                            : "quickjs.wasm"
                    );
                if (!File.Exists(engine))
                    continue;
                if (!modules.TryGetValue(engine, out Module? module))
                    modules[engine] = module = new Module(File.ReadAllBytes(engine));
                ScriptHost host = new ScriptHost().Add(new Game());
#if AFTER_2
                host.Add(new Shop());
#endif
                string? failed = null;
                host.Failed += e => failed ??= e.Message;
                Imports imports = host.AddTo(new Imports());
                if (ending == ".py")
                    imports = new Wasi().AddTo(imports, module);
                var instance = new Instance(module, imports);
                if (instance.Export("_initialize") != null)
                    instance.Call("_initialize");
                host.Start(instance);
                try
                {
                    host.Run(File.ReadAllText(at), Path.GetFileName(at));
                    for (int i = 0; i < 5; i++)
                        host.Update();
                }
                catch (ScriptError e)
                {
                    failed ??= e.Message;
                }
                Console.WriteLine(
                    (failed == null ? "good " : "bad ")
                        + Path.GetFileName(at)
                        + (failed == null ? "" : ": " + failed.Split('\n')[0])
                );
            }
        }
    }
}
