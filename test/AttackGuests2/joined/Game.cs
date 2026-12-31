// The class of a game for plugins. The second version of the app has the fields of Offer the other way round.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PocketWasm;

// What UnityEngine.Object does with ==.
public class Thing
{
    [GuestHidden]
    public bool IsGone;

    public static bool operator ==(Thing a, Thing b) =>
        ReferenceEquals(a, b) || (a is null || a.IsGone) && (b is null || b.IsGone);

    public static bool operator !=(Thing a, Thing b) => !(a == b);

    public override bool Equals(object o) => ReferenceEquals(this, o);

    public override int GetHashCode() => 1;
}

[Guest]
public partial class Hero : Thing
{
    public int Hp { get; set; } = 7;
}

[Guest]
public partial struct Offer
{
#if APP2
    public int Count;
    public int Price;
#else
    public int Price;
    public int Count;
#endif
}

[Guest("shop")]
public partial class Shop
{
    [GuestHidden]
    public Hero Chief = new Hero();

    [GuestHidden]
    public readonly List<TaskCompletionSource<int>> Asked = new List<TaskCompletionSource<int>>();

    [GuestHidden]
    public string Sold = "";

    public Hero Boss() => Chief;

    public bool Has() => Chief != null;

    public void Sell(Offer offer) => Sold += offer.Count + " for " + offer.Price + ";";

    public Task<int> Ask()
    {
        var later = new TaskCompletionSource<int>();
        Asked.Add(later);
        return later.Task;
    }
}
