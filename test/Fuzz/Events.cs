// An event in a game: what the player, the clock, the store and the server do, in any order, and the game that ends and starts again. And the file that orders one.
using System;
using System.Collections.Generic;
using System.IO;
using EventSample;
using PocketWasm;
using PocketWasm.Scripts;
using Module = PocketWasm.Module;
using Type = PocketWasm.Type;

namespace Fuzz
{
    static class Events
    {
        static Module module;

        static Module TheEvent()
        {
            return module = module
                ?? new Module(
                    File.ReadAllBytes(
                        Environment.GetEnvironmentVariable("EVENT") ?? throw new Found("EVENT: the path of event.wasm")
                    )
                );
        }

        public static void Play(byte[] b)
        {
            var game = new TestGame();
            EventHost host = null;
            JzScript script = null;
            int at = 0,
                bags = 0;
            double passed = 0;
            byte next() => at < b.Length ? b[at++] : (byte)0;

            void Does(Action what)
            {
                try
                {
                    what();
                }
                catch (WasmTrap e)
                {
                    Modules.Good(e);
                }
                catch (ScriptException) { }
                // The game that ends in the middle of a gift.
                catch (IOException) when (game.Ends) { }
            }
            void Starts()
            {
                host?.End();
                game.Ends = false;
                game.Window = null;
                game.Picture = null;
                game.Reply = null;
                game.Store = null;
                game.Pays = null;
                host = new EventHost("event", game, new EventRules { ServerClock = 1 });
                script = new JzScript(TheEvent(), host.Functions, new Limits { Fuel = 5000000, Bytes = 16 << 20 });
                script.Clock = () => 20000.5 * 86400000 + passed;
                host.Begin(script);
                string settings =
                    "{\"minutes\":"
                    + (next() & 15)
                    + ",\"discount\":"
                    + next()
                    + ",\"minimumLevel\":"
                    + (next() & 15)
                    + "}";
                Does(() => script.Call("start", settings));
            }
            Starts();
            for (int i = 0; at < b.Length && i < 60; i++)
            {
                int what = next(),
                    with = next();
                int coins = game.Coins;
                switch (what % 11)
                {
                    case 0:
                        double by = with * with * 10.0;
                        passed += by;
                        Does(() => host.Advance(by));
                        break;
                    case 1:
                        Does(host.Touched);
                        break;
                    // An answer can come twice, and late.
                    case 2:
                        Does(() => game.Window?.Invoke(with - 2));
                        break;
                    case 3:
                        Does(() => game.Picture?.Invoke((with & 1) == 0));
                        break;
                    case 4:
                        Does(() => game.Reply?.Invoke(with * 3, (with & 1) == 0 ? "{}" : new string('[', with)));
                        break;
                    case 5:
                        Does(() => game.Store?.Invoke(new[] { "bought", "cancelled", "failed", "" }[with & 3]));
                        break;
                    case 6:
                        Does(() => game.Pays?.Invoke((with & 1) == 0));
                        break;
                    case 7:
                        game.Ends = with < 128;
                        break;
                    case 8:
                        Starts();
                        break;
                    // What the script keeps is what a player can change.
                    case 9:
                        foreach (string key in new List<string>(game.Kept.Keys))
                            if (game.Kept[key].Length > 0 && (with & 1) == 0)
                                game.Kept[key] = game.Kept[key].Substring(0, with % game.Kept[key].Length);
                        break;
                    default:
                        Does(() => script.Call("touched"));
                        break;
                }
                if (game.Coins < 0)
                    throw new Found("the player has " + game.Coins + " coins, before " + coins);
                if (game.Bag.Count > 200 && bags++ == 0 && game.Known.Count > 60)
                    throw new Found("more gifts than the rules allow");
            }
            host.End();
        }

        // The file of an order: whatever stands in it, it is not signed, and that is said and not thrown.
        public static void Order(byte[] b)
        {
            if (EventOrder.IsSigned(b, new byte[32]) && b.Length < 100)
                throw new Found("a signature that is none");
            var key = new byte[32];
            Array.Copy(b, key, Math.Min(b.Length, 32));
            var signature = new byte[64];
            Array.Copy(b, Math.Min(b.Length, 32), signature, 0, Math.Min(Math.Max(b.Length - 32, 0), 64));
            Ed25519.Check(key, signature, b, b.Length);
        }
    }
}
