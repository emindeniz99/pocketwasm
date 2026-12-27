// The game whose plugin and scripts get a new version while they are in use.
using System.Collections.Generic;
using System.Threading.Tasks;
using WasmCore;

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
