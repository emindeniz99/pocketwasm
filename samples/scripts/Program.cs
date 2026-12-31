// A game that gets the weekend offer as a module: what a player sees, written as lines. run.sh starts it: offer.wasm
// In Unity, Advance belongs into Update with Time.deltaTime * 1000, and JsonUtility reads the JSON in the place of System.Text.Json.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using PocketWasm;
using PocketWasm.Scripts;

/// <summary>The shapes of game.d.ts that C# looks into.</summary>
sealed class Offer
{
    public string id { get; set; }
    public string title { get; set; }
    public double price { get; set; }
    public Item[] items { get; set; }
}

sealed class Window
{
    public string text { get; set; }
    public string[] buttons { get; set; }
    public double price { get; set; }
}

sealed class Item
{
    public string kind { get; set; }
    public int count { get; set; }
}

sealed class Game
{
    double coins = 350;
    readonly List<string> bought = new List<string>();
    readonly HashSet<string> given = new HashSet<string>();

    // The dialog that is open: what the player can touch, and whom the answer is for.
    string[] buttons;
    object question;

    /// <summary>What scripts can call. game.d.ts tells their authors the same.</summary>
    public Dictionary<string, Func<object[], object>> Functions()
    {
        return new Dictionary<string, Func<object[], object>>
        {
            ["playerName"] = a => "Ayşe",
            ["level"] = a => 12,
            ["coins"] = a => coins,
            ["bought"] = a => JsonSerializer.Serialize(bought),
            ["pay"] = a =>
            {
                var price = (double)a[0];
                if (!(price >= 0 && price <= coins))
                    throw new InvalidOperationException("not enough coins");
                coins -= price;
                return null;
            },
            // Once for each name.
            ["giveReward"] = a =>
            {
                if (!given.Add((string)a[0]))
                    return false;
                foreach (Item one in JsonSerializer.Deserialize<Item[]>((string)a[1]))
                    Console.WriteLine("  gets " + one.count + " " + one.kind);
                return true;
            },
            ["showOffer"] = a =>
            {
                var offer = JsonSerializer.Deserialize<Offer>((string)a[0]);
                Console.WriteLine(
                    "  shop: " + offer.title + " for " + offer.price + " coins, " + (double)a[1] / 60 + " minutes left"
                );
                return null;
            },
            ["hideOffer"] = a =>
            {
                bought.Add((string)a[0]);
                Console.WriteLine("  shop: empty");
                return null;
            },
            // The script waits for the answer. This function ends at once, and the game goes on.
            ["ask"] = a =>
            {
                buttons = JsonSerializer.Deserialize<string[]>((string)a[1]);
                question = a[2];
                Console.WriteLine("  dialog: " + a[0] + " [" + string.Join("] [", buttons) + "]");
                return null;
            },
            // The price stands on the first button, in the words of the game and not of the script.
            ["showWindow"] = a =>
            {
                var window = JsonSerializer.Deserialize<Window>((string)a[0]);
                buttons = window.buttons;
                question = a[1];
                Console.WriteLine(
                    "  window: " + window.text + " [" + string.Join("] [", buttons) + "], " + window.price + " coins"
                );
                return null;
            },
        };
    }

    public void Touch(Script script, string button)
    {
        Console.WriteLine("player touches " + button);
        object to = question;
        question = null;
        script.Answer(to, Array.IndexOf(buttons, button));
    }

    static int Main(string[] a)
    {
        var game = new Game();
        // A game takes the file from Loader, which checks who signed it: samples/two-engines shows that.
        var script = new JzScript(
            new Module(File.ReadAllBytes(a[0])),
            game.Functions(),
            new Limits { Fuel = 20000000, Bytes = 16 << 20 }
        );
        script.Log = (level, line) => Console.WriteLine("  log: " + line);
        try
        {
            Console.WriteLine(
                "the event begins: " + script.Call("start", "{\"minutes\":60,\"discount\":25,\"minimumLevel\":5}")
            );
            Console.WriteLine("player touches the offer");
            script.Call("touched");
            game.Touch(script, "Buy");
            game.Touch(script, "OK");
            Console.WriteLine("half an hour later");
            for (int second = 0; second < 1800; second++)
                script.Advance(1000);
            Console.WriteLine("player touches the offer");
            script.Call("touched");
            game.Touch(script, "Buy");
            Console.WriteLine("coins left: " + game.coins);
            return game.coins == 50 ? 0 : 1;
        }
        // The event ends here and the game goes on without it.
        catch (ScriptException e)
        {
            Console.WriteLine("the script has a mistake: " + e.Name + ": " + e.Message);
            return 1;
        }
        catch (WasmTrap e)
        {
            Console.WriteLine("the script was stopped: " + e.Kind + ", " + e.Message);
            return 1;
        }
    }
}
