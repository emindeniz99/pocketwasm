// A game that knows nothing of the door, as it stands in the shops. No line of it is for the test, but the names of what tries to break it say so.
using System;
using System.Collections.Generic;
using UnityEngine;

public enum Rarity
{
    Common,
    Rare = 5,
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
    public int? Pet = 3;
    public object Any = "x";
    public (int, int) Pair = (1, 2);
    public Player Friend;
    public Type Secret = typeof(System.IO.File);
    public System.IO.DirectoryInfo Folder = new System.IO.DirectoryInfo(".");
    public int Written
    {
        set { Level = value; }
    }

    public override string Kind()
    {
        return "player";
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

    public void Turn(ref int a)
    {
        a++;
    }

    public string Two(string a, string b)
    {
        return a + "," + b;
    }

    public string Bad => Friend.Friend.Title;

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

    public Func<string, string> Plugin;

    public string AskPlugin(string text)
    {
        return Plugin(text);
    }
}

public class Numbers
{
    public static Numbers One = new Numbers();
    public byte Byte;
    public short Short;
    public int Int;
    public uint UInt;
    public long Long;
    public decimal Decimal;
    public float Float;
}

public ref struct OnlyOnStack
{
    public int A;
}

public struct Score
{
    public int Points;
}

public class Nobody : MonoBehaviour { }

public class Never { }

public class Holder
{
    public static Score Copy { get; set; }

    public static OnlyOnStack Give()
    {
        return default;
    }
}

public class ShopWindow : MonoBehaviour
{
    public Label Price;
    public string OpenedAt = "";

    public void Open(string tab)
    {
        gameObject.SetActive(true);
        OpenedAt = tab;
    }
}

public class Label : MonoBehaviour
{
    public string Text { get; set; } = "5 €";
}
