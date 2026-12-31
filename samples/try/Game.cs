using System;
using System.IO;
using System.Threading.Tasks;
using PocketWasm;

// What scripts may use of the game: the public members, and nothing else.
[Guest("game")]
public sealed partial class Game
{
    internal TextWriter Out;
    internal TaskCompletionSource<int> Window;

    public int Gold { get; private set; } = 60;
    public Hero Player { get; } = new Hero();

    public void Say(string text)
    {
        Out.WriteLine("   " + text);
    }

    public void Pay(int price)
    {
        if (price < 0 || price > Gold)
            throw new InvalidOperationException("not enough gold");
        Gold -= price;
    }

    // The player answers some frames later, and the script waits for it.
    public Task<int> Ask(string text, string[] buttons)
    {
        Out.WriteLine("   [" + text + " " + string.Join(" / ", buttons) + "]");
        return (Window = new TaskCompletionSource<int>()).Task;
    }
}

[Guest]
public sealed partial class Hero
{
    public string Name { get; } = "Ada";
    public int Hp { get; private set; } = 12;

    public void Heal(int points)
    {
        Hp += Math.Clamp(points, 0, 50);
    }
}
