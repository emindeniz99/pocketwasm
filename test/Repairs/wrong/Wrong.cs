// Marks that cannot be. The compiler says what to write in their place: expected.txt.
using System.Collections.Generic;
using System.Threading.Tasks;
using LiveGame;

class NotPartial
{
    [CanRepair]
    public int WithCode(int a)
    {
        return a;
    }
}

class NoPart
{
    [CanRepair]
    public partial int Price(int a);

    int OldPrice(int a)
    {
        return a;
    }
}

partial class Many
{
    [CanRepair]
    public partial int NoCode(List<int> all, string name);

    [CanRepair]
    public partial int OtherCode(int a);

    long OldOtherCode(int a)
    {
        return a;
    }

    [CanRepair]
    partial void NoWord();

    void OldNoWord() { }

    [CanRepair]
    public partial void Two(int a);

    public void Two(string b) { }

    void OldTwo(int a) { }

    [CanRepair]
    public partial void Takes(Dictionary<string, int> all);

    void OldTakes(Dictionary<string, int> all) { }

    [CanRepair]
    public partial void Gives(out int a);

    void OldGives(out int a)
    {
        a = 1;
    }

    [CanRepair]
    public partial Task<int> Later();

    Task<int> OldLater()
    {
        return null;
    }

    [CanRepair("Many.Said")]
    public partial void Said();

    void OldSaid() { }

    [CanRepair("Many.Said")]
    public partial void Again();

    void OldAgain() { }

    [CanRepair("4 words")]
    public partial void Words();

    void OldWords() { }
}

partial class Generic<T>
{
    [CanRepair]
    public partial int Price(int a);

    int OldPrice(int a)
    {
        return a;
    }
}
