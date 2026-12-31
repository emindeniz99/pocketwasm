// The game whose plugin and scripts get a new version while they are in use.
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

// The second version of the app has the fields the other way round, and one method with another argument.
[Guest]
public partial struct Bag
{
#if APP2
    public int Count;
    public int Price;
#else
    public int Price;
    public int Count;
#endif
}

// The second version of the app has one field more.
[Guest]
public partial struct Coin
{
    public int Worth;
#if APP2
    public int Color;
#endif
}

[Guest("game")]
public partial class Game
{
    [GuestHidden]
    public List<TaskCompletionSource<string>> Asked = new List<TaskCompletionSource<string>>();

    [GuestHidden]
    public List<string> Said = new List<string>();

    [GuestHidden]
    public string State = "";

    [GuestHidden]
    public System.Action Reload = () => { };

    public int Gold { get; private set; } = 100;

    public Hero Make()
    {
        return new Hero();
    }

#if APP2
    // The next version of the app has this one, and the methods behind it move.
    public string Gift(int gold)
    {
        Gold += gold;
        return "gift";
    }
#endif

    public string Pay(int price)
    {
        Gold -= price;
        return "paid";
    }

    public string Cost(Bag bag)
    {
        return bag.Count + " for " + bag.Price;
    }

#if APP2
    public string Lend(string to, int gold)
#else
    public string Lend(int gold)
#endif
    {
        return "lent " + gold;
    }

    public string Look(Coin coin)
    {
        return "worth " + coin.Worth;
    }

    public string Sum(List<Coin> coins)
    {
        int sum = 0;
        foreach (Coin c in coins)
            sum += c.Worth;
        return "worth " + sum;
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

    // What a plugin wants its next version to know.
    public void Keep(string state)
    {
        State = state;
    }

    public string Kept()
    {
        return State;
    }

    public void Swap()
    {
        Reload();
    }
}
