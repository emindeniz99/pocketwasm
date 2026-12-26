// Each type or member here cannot be given to guests. ../run.sh compares what the generator says with expected.txt.
using System;
using System.Collections.Generic;
using WasmCore;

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
