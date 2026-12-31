// Each type or member here cannot be given to guests. ../run.sh compares what the generator says with expected.txt.
using System;
using System.Collections.Generic;
using PocketWasm;

[Guest("closed")]
public sealed class NotPartial { }

[Guest]
public sealed partial class Generic<T> { }

public static class Outside
{
    [Guest]
    public sealed partial class Inside { }
}

[Guest("copied")]
public partial struct RootStruct
{
    public int X;
}

[Guest]
public partial struct NoFields { }

[Guest]
public partial struct WrongField
{
    public DateTime When;
}

[Guest("same")]
public sealed partial class One { }

[Guest("same")]
public sealed partial class Two { }

[Guest("größe")]
public sealed partial class Umlaut { }

[Flags]
public enum Many
{
    A = 1,
    B = 2,
}

public sealed class Plain { }

[Guest("good")]
public sealed partial class Good
{
    public event Action Died;
    public static int Count;
    public Dictionary<string, int> Map;
    public Plain Other;
    public int[,] Table;
    public Many Flags;
    public int Works;

    public int this[int i] => i;

    public void Ref(ref int x) { }

    public T Of<T>() => default;

    public Action Later() => Died;

    public void Over(int x) { }

    public void Over(string x) { }
}

[GuestExports("offers")]
public sealed partial class Offers
{
    public partial void Works();

    public partial System.Threading.Tasks.Task<int> Later();

    public partial Good Object();

    public partial DateTime When();

    private partial int Closed();

    public partial int Twice(int x);

    [Guest("twice")]
    public partial int Again(int x);
}

[GuestExports("nothing")]
public sealed partial class NoFunctions { }

[GuestExports("no name")]
public sealed partial class NoName
{
    public partial void F();
}

[GuestExports("both"), Guest("both2")]
public sealed partial class Both
{
    public partial void F();
}

[GuestExports("made")]
public sealed partial class HasConstructor
{
    public HasConstructor() { }

    public partial void F();
}

[GuestExports("good")]
public sealed partial class NameOfAnother
{
    public partial void F();
}

[Guest("aged"), Since("the first one")]
public sealed partial class Aged
{
    [Since("1.3")]
    public int Right => 1;

    [Since("v1.3")]
    public int Wrong => 1;
}
