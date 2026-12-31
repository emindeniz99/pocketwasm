#if WASM_SAMPLE_UI
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PocketWasm.Samples
{
    /// <summary>A player, as the file on the device has them.</summary>
    [Serializable]
    public sealed class Player
    {
        public string name = "";
        public int level,
            coins;
        public string[] bought = new string[0],
            things = new string[0];
    }

    // What game.d.ts.txt calls Offer and Item. The names are those of the JSON.
    [Serializable]
    public sealed class Item
    {
        public string kind = "";
        public int count;
    }

    [Serializable]
    public sealed class Offer
    {
        public string id = "",
            title = "",
            picture = "";
        public double price;
        public Item[] items = new Item[0];
    }

    [Serializable]
    sealed class WindowContent
    {
        public string text = "";
        public string[] buttons = new string[0];

        // JsonUtility fills it, and without the 0 the compiler warns that nobody does.
        public double price = 0;
    }

    [Serializable]
    sealed class Items
    {
        public Item[] list = new Item[0];
    }

    [Serializable]
    sealed class Texts
    {
        public string[] list = new string[0];
    }

    /// <summary>The functions of game.d.ts.txt for this game. A function gets null, bool, double, string and byte[], where a list or an object is a string with JSON, and gives the same. An exception is an Error in the script.</summary>
    sealed class EventGame
    {
        readonly string path = Path.Combine(Application.persistentDataPath, "event-sample.json");
        readonly Player player;

        public readonly Dictionary<string, Func<object[], object>> Functions;

        public EventGame(Player begin, bool forget, EventWindows windows, Action<object, object> answer)
        {
            player = begin;
            if (!forget)
                player = Load() ?? begin;
            windows.ShowPlayer(player);
            // The answer comes later: the last argument is what the script waits for.
            Func<object[], object> ask = a =>
            {
                windows.Ask((string)a[0], JsonUtility.FromJson<Texts>("{\"list\":" + a[1] + "}").list, place =>
                    answer(a[2], place)
                );
                return null;
            };
            Functions = new Dictionary<string, Func<object[], object>>
            {
                { "playerName", a => player.name },
                { "level", a => player.level },
                { "coins", a => player.coins },
                { "bought", a => List(JsonUtility.ToJson(new Texts { list = player.bought })) },
                {
                    "pay",
                    a =>
                    {
                        int price = (int)(double)a[0];
                        if (price < 0 || price > player.coins)
                            throw new InvalidOperationException("not enough coins");
                        player.coins -= price;
                        Save();
                        windows.ShowPlayer(player);
                        return null;
                    }
                },
                {
                    // Once for each name. The event gives an offer under its own name, so this is also what was sold.
                    "giveReward",
                    a =>
                    {
                        if (player.bought.Contains((string)a[0]))
                            return false;
                        foreach (Item one in JsonUtility.FromJson<Items>("{\"list\":" + a[1] + "}").list)
                            player.things = player.things.Append(one.count + " " + one.kind).ToArray();
                        player.bought = player.bought.Append((string)a[0]).ToArray();
                        Save();
                        windows.ShowPlayer(player);
                        return true;
                    }
                },
                {
                    "showOffer",
                    a =>
                    {
                        windows.Show(JsonUtility.FromJson<Offer>((string)a[0]), (double)a[1]);
                        return null;
                    }
                },
                {
                    "hideOffer",
                    a =>
                    {
                        windows.Hide((string)a[0]);
                        return null;
                    }
                },
                {
                    // The price on the first button is the game's word, whatever the text says.
                    "showWindow",
                    a =>
                    {
                        var window = JsonUtility.FromJson<WindowContent>((string)a[0]);
                        if (window.price > 0)
                            window.buttons[0] += ", " + window.price + " coins";
                        windows.Ask(window.text, window.buttons, place => answer(a[1], place));
                        return null;
                    }
                },
                { "ask", ask },
                { "askThen", ask },
            };
        }

        // {"list":[..]} without what stands around the list, for JsonUtility writes no list alone.
        static string List(string json)
        {
            return json.Substring(8, json.Length - 9);
        }

        // The file beside the other one is the only one when the game ended while it was saving. Then it takes that place at once, for the next Save writes over it.
        Player Load()
        {
            Player saved = Read(path);
            if (saved != null)
                return saved;
            saved = Read(path + ".part");
            if (saved == null)
                return null;
            try
            {
                Move();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            return saved;
        }

        static Player Read(string path)
        {
            try
            {
                return File.Exists(path) ? JsonUtility.FromJson<Player>(File.ReadAllText(path)) : null;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException)
            {
                Debug.LogWarning("The saved player cannot be read: " + e.Message, null);
                return null;
            }
        }

        // Written beside and then moved, so that a whole file is there whenever the game ends: the old one, or when that is deleted the one beside it, which Load reads too.
        // A real game asks its server before it gives something of value.
        void Save()
        {
            byte[] text = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(player));
            using (FileStream part = File.Create(path + ".part"))
            {
                part.Write(text, 0, text.Length);
                part.Flush(true); // to the disk, before the old one goes: the battery can be empty any time
            }
            Move();
        }

        void Move()
        {
            if (File.Exists(path))
                File.Delete(path);
            File.Move(path + ".part", path);
        }
    }
}
#endif
