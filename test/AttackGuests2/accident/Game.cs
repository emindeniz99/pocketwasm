// A class as a game has it, whose heroes are objects of Unity: Destroy ends one, and then it equals null though C# still has it.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PocketWasm;

// What UnityEngine.Object does with ==.
public class UnityObject
{
    bool isGone;

    public static void Destroy(UnityObject o)
    {
        o.isGone = true;
    }

    public static bool operator ==(UnityObject a, UnityObject b)
    {
        return ReferenceEquals(a, b) || (a is null || a.isGone) && (b is null || b.isGone);
    }

    public static bool operator !=(UnityObject a, UnityObject b)
    {
        return !(a == b);
    }

    public override bool Equals(object o)
    {
        return ReferenceEquals(this, o);
    }

    public override int GetHashCode()
    {
        return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
    }

    // As transform or gameObject of a component.
    protected int Place
    {
        get { return isGone ? throw new InvalidOperationException("the object of type 'Hero' has been destroyed") : 3; }
    }
}

public enum Rank
{
    Low,
    High,
}

[Guest]
public partial struct Shot
{
    public int Points;
    public long Id;
}

[Guest]
public partial struct Hit
{
    public Hero Who;
    public int Points;
}

[Guest]
public partial class Hero : UnityObject
{
    public int Hp { get; set; } = 7;

    public int Heal(int by)
    {
        return Hp += by;
    }

    public int Where()
    {
        return Place;
    }
}

[Guest("game")]
public partial class Game
{
    [GuestHidden]
    public Hero Ada = new Hero();

    [GuestHidden]
    public string Got = "";

    [GuestHidden]
    public TaskCompletionSource<string> Asked;

    [GuestHidden]
    public Action Inside;

    public long Id { get; set; }

    // A property, as each game has one.
    public Hero Boss
    {
        get { return Ada; }
    }

    public Hero Find()
    {
        return Ada;
    }

    public Hero[] All()
    {
        return new[] { Ada, Ada, Ada };
    }

    public void Take(Hero hero)
    {
        Got =
            hero is null ? "none"
            : hero == null ? "a destroyed one"
            : "a hero";
    }

    public void Strike(Hit hit)
    {
        Got = "strike " + hit.Points;
    }

    public void Whole(int x)
    {
        Got = "int " + x;
    }

    public void Maybe(int? x = 5)
    {
        Got = "int? " + x;
    }

    public void Shoot(Shot shot)
    {
        Got = "shot " + shot.Points + " " + shot.Id;
    }

    public void Many(int[] x)
    {
        Got = "ints " + string.Join(" ", x);
    }

    public void Exact(double x)
    {
        Got = "double " + x.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    }

    public void Rough(float x)
    {
        Got = "float " + x.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    }

    public string Echo(string text)
    {
        Inside?.Invoke();
        return text;
    }

    public string[] Texts(string[] x)
    {
        return x;
    }

    [GuestCanFail]
    public int Pay(int price)
    {
        return price >= 0 ? price : throw new InvalidOperationException("no price");
    }

    public Task<string> Ask(string text)
    {
        return (Asked = new TaskCompletionSource<string>()).Task;
    }

    public Rank Next(Rank rank)
    {
        return rank == Rank.Low ? Rank.High : Rank.Low;
    }
}

[GuestExports("market")]
public sealed partial class Market
{
    public partial string Greet(string name);

    [GuestCanFail]
    public partial int Price(string name);
}
