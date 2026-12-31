// The class that is attacked: what a game has beside the things of ../../AttackGuests/run/Game.cs.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PocketWasm;

public enum Mode
{
    Easy,
    Hard,
    VeryHard,
}

[Guest]
public partial struct Cell
{
    public int X;
    public int Y;

    // A word of Python.
    [Guest("from")]
    public int From;
}

[Guest]
public partial class Hero
{
    [GuestHidden]
    public int Secret = 4711;

    public int Hp { get; [GuestHidden] set; } = 7;
    public string Name { get; set; } = "Ada";

    public int Heal(int by)
    {
        return Hp += by;
    }

    public Hero Self()
    {
        return this;
    }
}

[Guest]
public partial class Boss : Hero
{
    // The numbers of the members differ from those of Vault.
    public int Rage { get; set; } = 3;
}

// Members in the same places as those of Hero, with other names.
[Guest]
public partial class Vault
{
    public int Coins { get; private set; } = 500;

    public string Label()
    {
        return "vault";
    }

    public int Open(int code)
    {
        return Coins = code;
    }
}

[Guest]
public partial class Quest
{
    // Asks "what then" of a quest, which has nothing to do with promises.
    public int Then()
    {
        return 5;
    }

    public int Number()
    {
        return 6;
    }
}

[Guest]
public partial class Odd
{
    [Guest("__proto__")]
    public int Proto
    {
        get { return 1; }
    }

    [Guest("constructor")]
    public int Made()
    {
        return 2;
    }

    [Guest("__index")]
    public int Index()
    {
        return 3;
    }

    [Guest("toString")]
    public string Shown()
    {
        return "odd";
    }

    public int Plain()
    {
        return 4;
    }
}

[Guest("game")]
public partial class Game
{
    [GuestHidden]
    public List<TaskCompletionSource<string>> Asked = new List<TaskCompletionSource<string>>();

    [GuestHidden]
    public List<string> Questions = new List<string>();

    [GuestHidden]
    public List<string> Said = new List<string>();

    [GuestHidden]
    public Func<string, object> Back;

    [GuestHidden]
    public Func<string, Task<string>> Answer;

    [GuestHidden]
    public Hero Ada = new Hero();

    // A game that never answers gives the same task to each, so none of it counts for the test.
    [GuestHidden]
    public readonly TaskCompletionSource<string> Silence = new TaskCompletionSource<string>();

    public int Gold { get; private set; } = 100;

    public Hero Find()
    {
        return Ada;
    }

    public Hero Make()
    {
        return new Hero();
    }

    public Boss Boss()
    {
        return new Boss();
    }

    public Vault Vault()
    {
        return new Vault();
    }

    public Quest Quest()
    {
        return new Quest();
    }

    public Odd Odd()
    {
        return new Odd();
    }

    public int Add(int a, int b)
    {
        return a + b;
    }

    public void Say(string text)
    {
        Said.Add(text);
    }

    public Task<string> Ask(string text)
    {
        Questions.Add(text);
        if (Answer != null)
            return Answer(text);
        var t = new TaskCompletionSource<string>();
        Asked.Add(t);
        return t.Task;
    }

    [GuestCanFail]
    public Task<string> Try(string text)
    {
        return Ask(text);
    }

    public Task<string> Never()
    {
        return Silence.Task;
    }

    public Task<int> Number(int x)
    {
        return Task.FromResult(x);
    }

    public string Call(string what)
    {
        return Back(what) + "";
    }

    public string Page(int length)
    {
        return new string('x', length);
    }

    public string Text(string text)
    {
        return text;
    }

    public int Paint(Cell[] cells)
    {
        return cells.Length;
    }

    public Cell[] Row(int count)
    {
        return new Cell[count];
    }

    public Cell First()
    {
        return new Cell
        {
            X = 3,
            Y = 4,
            From = 6,
        };
    }

    public int Move(Cell cell)
    {
        return cell.From + 1;
    }

    public Mode Now { get; set; } = Mode.VeryHard;

    public string Play(Mode mode)
    {
        return mode.ToString();
    }

    public string Greet(string name = "you")
    {
        return "hello " + (name ?? "nobody");
    }

    public string Level(int? level = 5)
    {
        return level == null ? "none" : level + "";
    }

    public int Raise(string why)
    {
        throw new InvalidOperationException(why);
    }

    [GuestCanFail]
    public int Fail(int x)
    {
        throw new InvalidOperationException("no");
    }

    public int Take(Hero hero)
    {
        return hero.Hp;
    }
}
