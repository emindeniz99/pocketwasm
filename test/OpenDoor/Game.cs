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

public static class Bag
{
    public static bool TryTake(string item, int count, out int left)
    {
        left = 10 - count;
        return left >= 0;
    }
}

public class Person
{
    int age = 40;
    readonly int kept = 1;
    public int old_price = 3;
    protected string Nick = "p";

    int Older(int years)
    {
        return age += years * kept;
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
    public Vector3 Home = new Vector3(1, 2, 3);
    public string[] Friends = { "Ada", "Bob" };
    public List<int> Scores = new List<int> { 5, 6 };
    public Dictionary<string, int> Coins = new Dictionary<string, int> { { "gold", 4 } };
    public event Action<int> LevelUp;
    public event Action Won;
    public Action<Vector3> Moved;
    public Func<int> Asks;
    public Action<string, Rarity> Found;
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

    // The public one is the only one that the small door sees, and the hidden one fits a text better.
    public string Hears(object what)
    {
        return "public";
    }

    string Hears(string what)
    {
        return "hidden";
    }

    public readonly TaskCompletionSource<int> Answer = new TaskCompletionSource<int>();

    public Task<int> Ask()
    {
        return Answer.Task;
    }

    public async Task Later(bool fails)
    {
        await Answer.Task;
        if (fails)
            throw new InvalidOperationException("too late");
    }

    public Task<Vector3> Where()
    {
        return Task.FromResult(Home);
    }

    public Task Never()
    {
        var gone = new TaskCompletionSource<int>();
        gone.SetCanceled();
        return gone.Task;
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

public struct Named
{
    public Score Score;
    public string Name;
}

public struct Score
{
    public int Points;
}

public class Nobody : MonoBehaviour { }

public class Never { }

// As tween libraries have them: a setting gives the same motion back, so its type is one of the method.
public class Motion
{
    public string Curve = "Linear";
    public Action Ended;
}

public sealed class Scaling : Motion
{
    public float To;
}

public enum Curve
{
    Linear,
    OutBack = 27,
}

public static class Motions
{
    public static Scaling Last;

    public static Scaling Scale(Transform what, float to)
    {
        return Last = new Scaling { To = to };
    }

    public static T SetCurve<T>(this T motion, Curve curve)
        where T : Motion
    {
        motion.Curve = curve.ToString();
        return motion;
    }

    public static T OnEnd<T>(this T motion, Action then)
        where T : Motion
    {
        motion.Ended += then;
        return motion;
    }
}

// As asset loaders have them. No line of this game calls one, so il2cpp made no code for any type.
public static class Files
{
    public static async Task<T> Load<T>(string name)
        where T : class
    {
        await Task.Yield();
        return (typeof(T) == typeof(string) ? name : null) as T;
    }

    public static Task<T> Load<T>(int number)
        where T : class
    {
        return Task.FromResult<T>(null);
    }

    public static T New<T>()
        where T : new()
    {
        return new T();
    }

    public static List<T> Three<T>(T one)
    {
        return new List<T> { one, one, one };
    }

    public static string Sizes<T>(T one, T[] more)
        where T : struct
    {
        return typeof(T).Name + " " + one.Equals(more[1]) + " " + more.Length;
    }

    // A method may take the address of such a one.
    public static string Raw<T>(T one)
        where T : unmanaged
    {
        return "raw " + typeof(T).Name;
    }

    public static T Least<T>(T a, T b)
        where T : IComparable<T>
    {
        return a.CompareTo(b) < 0 ? a : b;
    }

    public static string Both<T, U>(T a, U b)
    {
        return typeof(T).Name + " " + typeof(U).Name + " " + a + " " + b;
    }
}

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
