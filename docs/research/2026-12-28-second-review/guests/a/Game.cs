using System; using System.Collections.Generic; using System.Threading.Tasks; using PocketWasm;
[Guest("game")]
public sealed partial class Game
{
    public int Gold { get; set; } = 60;
    public Hero Player { get; } = new Hero();
    public Secret Hidden = new Secret();
    public void Say(string text) { }
    public string Echo(string text) { return text + "!"; }
    public int Sum(int[] xs) { int s = 0; foreach (int x in xs) s += x; return s; }
    public int Count(List<string> xs) { return xs.Count; }
    public int Deep(List<List<List<int>>> xs) { return xs.Count; }
    public Offer Best(Offer a, Offer[] more) { return a; }
    public Rarity Next(Rarity r) { return r; }
    public byte[] Blob(byte[] b) { return b; }
    public Hero Make() { return new Hero(); }
    public int Use(Hero h) { return h.Hp; }
    public int? Maybe(int? x) { return x; }
    public Task<int> Ask(string text) { return (Window = new TaskCompletionSource<int>()).Task; }
    [GuestHidden] public TaskCompletionSource<int> Window;
    public Task<string> AskText(string q) { return (WindowT = new TaskCompletionSource<string>()).Task; }
    [GuestHidden] public TaskCompletionSource<string> WindowT;
    [GuestCanFail] public int Risky(int x) { if (x < 0) throw new InvalidOperationException("neg"); return x; }
}
[Guest] public sealed partial class Hero { public string Name { get; set; } = "Ada"; public int Hp { get; set; } = 12; public void Heal(int points) { Hp += points; } }
[Guest] public sealed partial class Secret { public string Key { get; } = "s3cret"; }
[Guest] public partial struct Offer { public string Name; public int Price; public Rarity Kind; public int[] Tags; }
public enum Rarity { Common, Rare = 5, Epic = 9 }
[GuestExports("shop")]
public sealed partial class Shop
{
    public partial string Greet(string name);
    public partial int[] Prices(int n);
    public partial Offer Pick(Offer[] offers);
    public partial List<string> Names();
    public partial Rarity Rare(Rarity r);
    public partial byte[] Raw();
    public partial int? Opt();
    [GuestCanFail] public partial int Try(int x);
}
