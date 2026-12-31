// The class that is attacked: small things of a game that nobody would think twice of.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PocketWasm;

[Guest]
public partial struct Shot
{
    public int at;
    public int x;
}

[Guest]
public partial class Hero
{
    public string Name = "Ada";
    public int Hp = 7;

    public int Heal(int by)
    {
        return Hp += by;
    }
}

public partial class Enemy : Hero { }

[Guest]
public partial class Boss : Enemy
{
    public int Armour = 3;
}

[Guest]
public partial class Key { }

[Guest]
public partial struct Step
{
    public Hero Hero;
    public int X;
}

[Guest]
public partial struct Deep
{
    public int A;
    public Step[] Steps;
    public Shot Shot;
    public List<string> Names;
}

public enum Rarity
{
    Common,
    Rare,
}

[Guest("game")]
public partial class Game
{
    [GuestHidden]
    public Hero Ada = new Hero();

    [GuestHidden]
    public Func<int, string> Back;

    [GuestHidden]
    public int Count;

    [GuestHidden]
    public List<string> Said = new List<string>();

    [GuestHidden]
    public List<TaskCompletionSource<Hero>> Asked = new List<TaskCompletionSource<Hero>>();

    [GuestHidden]
    public List<TaskCompletionSource<string>> Texts = new List<TaskCompletionSource<string>>();

    [GuestHidden]
    public string Page = "";

    [GuestHidden]
    public List<Hero> Team = new List<Hero>();

    public Shot Shot()
    {
        return new Shot { at = 77, x = 5 };
    }

    public int Low(int x)
    {
        return x;
    }

    public uint U32(uint x)
    {
        return x;
    }

    public byte U8(byte x)
    {
        return x;
    }

    public ulong U64(ulong x)
    {
        return x;
    }

    public short S16(short x)
    {
        return x;
    }

    public Hero Make()
    {
        Count++;
        return new Hero { Name = "made" };
    }

    public Hero Find()
    {
        return Ada;
    }

    public Hero Worst()
    {
        return new Boss { Name = "boss" };
    }

    public Boss Boss()
    {
        return null;
    }

    public Key Key { get; } = new Key();

    public void Move(Step step)
    {
        Count++;
    }

    public int Dig(Deep deep)
    {
        return deep.Steps.Length + deep.Names.Count + deep.Shot.x;
    }

    public Deep[] Holes(int count)
    {
        var r = new Deep[count];
        for (int i = 0; i < count; i++)
            r[i] = new Deep
            {
                A = i,
                Steps = new[]
                {
                    new Step { Hero = Ada, X = i },
                },
                Shot = Shot(),
                Names = new List<string> { "n" + i, "" },
            };
        return r;
    }

    public void Say(string text)
    {
        Said.Add(text);
    }

    public string Text(string text)
    {
        return text;
    }

    public string Load()
    {
        return Page;
    }

    public int Sum(int[] all)
    {
        int r = 0;
        foreach (int one in all)
            r += one;
        return r;
    }

    public int[] Row(int count)
    {
        return new int[count];
    }

    public Hero[] All()
    {
        return Team.ToArray();
    }

    public string Call(int n)
    {
        return Back(n);
    }

    [GuestCanFail]
    public string Try(int n)
    {
        return Back(n);
    }

    public Task<Hero> Ask()
    {
        var t = new TaskCompletionSource<Hero>();
        Asked.Add(t);
        return t.Task;
    }

    public Task<string> Read()
    {
        var t = new TaskCompletionSource<string>();
        Texts.Add(t);
        return t.Task;
    }
}
