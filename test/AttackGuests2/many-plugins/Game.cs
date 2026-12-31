// One class for all partners of a game, and one for each of them.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PocketWasm;

[Guest]
public partial class Hero
{
    public string Name { get; set; } = "Ada";
    public int Hp { get; private set; } = 10;

    public int Heal(int by)
    {
        return Hp += by;
    }
}

[Guest("game")]
public partial class Game
{
    readonly Hero ada = new Hero();

    [GuestHidden]
    public List<string> Said = new List<string>();

    [GuestHidden]
    public List<TaskCompletionSource<string>> Asked = new List<TaskCompletionSource<string>>();

    // The game's way from one partner to another one.
    [GuestHidden]
    public Func<int, int, int> Partner = (who, x) => 0;

    [GuestHidden]
    public Func<int, string, Task<string>> Later;

    public int Gold { get; set; } = 100;

    public Hero First()
    {
        return ada;
    }

    public Hero Make()
    {
        return new Hero();
    }

    public void Say(string text)
    {
        Said.Add(text);
    }

    public Task<string> Ask(string text)
    {
        var t = new TaskCompletionSource<string>();
        Asked.Add(t);
        return t.Task;
    }

    [GuestCanFail]
    public int AskPartner(int who, int x)
    {
        return Partner(who, x);
    }

    // The same without a way to fail, for who has only numbers.
    public int CallPartner(int who, int x)
    {
        return Partner(who, x);
    }

    // The other partner answers some frames later.
    [GuestCanFail]
    public Task<string> WaitForPartner(int who, string text)
    {
        return Later(who, text);
    }
}

[Guest("shop")]
public partial class Shop
{
    public int Stock { get; private set; } = 1000000;

    public int Sell(int count)
    {
        return Stock -= count;
    }

    public string Offer(int n)
    {
        return "sword " + n;
    }

    // An object that the shared class gives, for the class of one partner.
    public int Dress(Hero hero)
    {
        return hero.Hp;
    }
}

[Guest("race")]
public partial class Race
{
    public int Laps { get; private set; }

    public int Lap(int seconds)
    {
        return Laps += seconds;
    }

    public Hero Driver()
    {
        return new Hero();
    }
}

[Guest("quiz")]
public partial class Quiz
{
    public int Points { get; set; }

    public string Question(int n)
    {
        return "what is " + n + "?";
    }
}

[Guest("farm")]
public partial class Farm
{
    public int Plants { get; set; }

    public string Name(int n)
    {
        return "field " + n;
    }
}

[Guest("garden")]
public partial class Garden
{
    public int Height { get; private set; }

    public int Grow(int by)
    {
        return Height = (Height + by) % 1000;
    }
}
