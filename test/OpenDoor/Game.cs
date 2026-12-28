// A game that knows nothing of the door, as it stands in the shops. No line of it is for the test, but the names of what tries to break it say so.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public enum Rarity
{
    Common,
    Rare = 5,
}

[Flags]
public enum Days
{
    Monday = 1,
    Friday = 2,
}

public static class Inventory
{
    static readonly Dictionary<string, int> bag = new Dictionary<string, int> { { "coin", 10 } };

    public static void Add(string item, int count)
    {
        bag.TryGetValue(item, out int have);
        bag[item] = have + count;
    }

    public static int Count(string item)
    {
        return bag.TryGetValue(item, out int have) ? have : 0;
    }

    public static bool TryTake(string item, int count, out int left)
    {
        left = Count(item) - count;
        if (left < 0)
            return false;
        bag[item] = left;
        return true;
    }
}

public class Person
{
    int age = 40;
    protected string Nick = "p";

    int Older(int years)
    {
        return age += years;
    }

    public virtual string Kind()
    {
        return "person";
    }
}

public sealed class Player : Person
{
    public static Player Me = new Player();
    public int Level = 7;
    public readonly int Born = 1990;
    public const int Most = 99;
    public string Title { get; set; } = "Knight";
    public string Token { get; set; } = "secret";
    public Rarity Rank = Rarity.Common;
    public Days Plays { get; set; }
    public Vector3 Home = new Vector3(1, 2, 3);
    public int? Pet = 3;
    public object Any = "x";
    public Player Friend;
    public string[] Friends = { "Ada", "Bob" };
    public List<int> Scores = new List<int> { 5, 6 };
    public Dictionary<string, int> Coins = new Dictionary<string, int> { { "gold", 4 } };
    public event Action<int> LevelUp;
    public event Action Won;
    public Action<Vector3> Moved;
    public Func<int> Asks;
    public Action<string, Rarity> Found;
    public DateTime Since = new DateTime(2020, 1, 2);
    public Type Secret = typeof(System.IO.File);
    public System.IO.DirectoryInfo Folder = new System.IO.DirectoryInfo(".");
    public Action<int> OnNumber;
    public int Written
    {
        set { Level = value; }
    }

    public override string Kind()
    {
        return "player";
    }

    public void Rise()
    {
        Level++;
        LevelUp?.Invoke(Level);
        Won?.Invoke();
        Moved?.Invoke(Home);
        Found?.Invoke("key", Rarity.Rare);
    }

    // The one that fits least stands first.
    public string Take(object what)
    {
        return "object";
    }

    public string Take(double what)
    {
        return "double";
    }

    public string Take(long what)
    {
        return "long";
    }

    public string Take(int what)
    {
        return "int";
    }

    public string Take(string what)
    {
        return "string";
    }

    // One name, five methods.
    public string Buy(string what)
    {
        return "text " + what;
    }

    public string Buy(int what)
    {
        return "int " + what;
    }

    public string Buy(float what)
    {
        return "float " + what;
    }

    public string Buy(string what, int count, Rarity rarity = Rarity.Rare)
    {
        return what + " " + count + " " + rarity;
    }

    public string Buy(Player who)
    {
        return who == null ? "nobody" : "player";
    }

    public Vector3 Go(Vector3 by, long l, byte b, decimal m, int? n, char c, bool yes, double d)
    {
        return new Vector3(by.x + l, b + (float)m, n ?? -1);
    }

    public void Turn(ref int a, ref Vector3 v, out string s)
    {
        a++;
        v.x += a;
        s = "out" + a;
    }

    public T Same<T>(T what)
    {
        return what;
    }

    public void Fails()
    {
        throw new InvalidOperationException("no more keys");
    }

    public Span<int> OnStack()
    {
        return default;
    }

    public string Eats(ReadOnlySpan<char> text)
    {
        return text.ToString();
    }

    public ref int Place()
    {
        return ref Level;
    }

    public IntPtr Address()
    {
        return new IntPtr(1234);
    }

    public Task<int> Ask()
    {
        return Answer.Task;
    }

    public readonly TaskCompletionSource<int> Answer = new TaskCompletionSource<int>();

    public async Task Later(bool fails)
    {
        await Answer.Task;
        if (fails)
            throw new InvalidOperationException("too late");
    }

    public Task<Vector3> Place3()
    {
        return Task.FromResult(new Vector3(4, 5, 6));
    }

    public IEnumerator Walk(bool fails)
    {
        Level = 100;
        yield return null;
        Level = 200;
        if (fails)
            throw new InvalidOperationException("fell");
    }

    public IEnumerable<int> Endless()
    {
        for (int i = 0; ; i++)
            yield return i;
    }

    public ulong Large()
    {
        return ulong.MaxValue;
    }

    public Func<string, string> Plugin;

    public string AskPlugin(string text)
    {
        return Plugin(text);
    }

    public Player Loop()
    {
        Friend = this;
        return this;
    }

    public int Sum(params int[] all)
    {
        int sum = 0;
        foreach (int one in all)
            sum += one;
        return sum;
    }
}

public class Numbers
{
    public sbyte SByte;
    public byte Byte;
    public short Short;
    public ushort UShort;
    public int Int;
    public uint UInt;
    public long Long;
    public ulong ULong;
    public decimal Decimal;
    public float Float;
    public char Char;
}

public ref struct OnlyOnStack
{
    public int A;
}

public class Holder
{
    public OnlyOnStack Give()
    {
        return default;
    }
}

public class ShopWindow : MonoBehaviour
{
    public Label price;
    public string OpenedAt = "";

    public void Open(string tab)
    {
        gameObject.SetActive(true);
        OpenedAt = tab;
    }
}

public class Label : MonoBehaviour
{
    public string text { get; set; } = "5 €";
}
