// A game that starts a module with WASI, and with HOST gives scripts a class with ten members. Usual is what each game has of .NET already: without it, whoever comes first would pay for all of that. parts.sh builds it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PocketWasm;

#if HOST
[Guest("game")]
public sealed partial class Game
{
    double gold = 100;

    public void Log(string text)
    {
        Console.WriteLine(text);
    }

    public int Level { get; private set; } = 3;
    public string Name { get; set; } = "Ada";
    public bool IsOpen { get; set; }

    public int Heal(int points)
    {
        return Level += points;
    }

    public string Greet(string who)
    {
        return Name + who;
    }

    public string[] Items(int count)
    {
        return new string[count];
    }

    public Task<int> Ask(string text, string[] buttons)
    {
        return Task.FromResult(text.Length + buttons.Length);
    }

    public Game Self()
    {
        return this;
    }

    public double Pay(double price)
    {
        if (!(price >= 0 && price <= gold))
            throw new InvalidOperationException("not enough gold");
        return gold -= price;
    }
}
#endif

static class Program
{
    // What each game has already: numbers and dates as texts, tables, lists, text in UTF-8, tasks, exceptions with a cause.
    static event Action<string> Heard;

    // Unity's modules have this mark on hundreds of members.
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    static string Usual(string[] a)
    {
        Action<string> say = Console.WriteLine;
        Heard += say;
        Heard("a");
        Heard -= say;
        Console.WriteLine((object)a);
        var bag = new Dictionary<string, object> { ["gold"] = 1.5, ["name"] = "Ada", ["level"] = 3L };
        var ids = new Dictionary<int, string> { [1] = "a" };
        var far = new Dictionary<long, string> { [1L << 40] = "b" };
        var any = new Dictionary<object, int> { [bag] = 1 };
        var names = new List<string>(bag.Keys);
        var things = new List<object> { 1, 2.5f, true, a };
        names.Sort(StringComparer.Ordinal);
        var text = new StringBuilder();
        foreach (KeyValuePair<string, object> one in bag)
            text.Append(one.Key).Append('=').Append(string.Format(CultureInfo.InvariantCulture, "{0:0.0} {1}", one.Value, 7));
        foreach (string word in text.ToString().Split(' '))
            if (double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out double x) && long.TryParse(word, out long y))
                things.Add(x + y);
        byte[] bytes = new UTF8Encoding(false, true).GetBytes(text.ToString() + DateTime.UtcNow.ToString("o"));
        var window = new TaskCompletionSource<string>();
        Waits(window.Task, names);
        window.SetResult(Encoding.UTF8.GetString(bytes));
        try
        {
            if (a.Length > 9)
                throw new InvalidOperationException("no", new ArgumentException("a", nameof(a)));
        }
        catch (Exception e) when (e.InnerException != null)
        {
            names.Add(e + "");
        }
        Array.Sort(bytes);
        var random = new Random(5);
        return string.Join("|", names.Concat(things.Select(t => t + ""))) + ids.Count + far.Count + any.Count + random.Next(3) + Convert.ToBase64String(bytes) + Guid.NewGuid();
    }

    static async void Waits(Task<string> t, List<string> names)
    {
        names.Add(await t);
    }

    static int Main(string[] a)
    {
        Console.WriteLine(Usual(a));
        var module = new Module(File.ReadAllBytes(a[0]));
        var imports = new Imports();
        new Wasi().AddTo(imports, module);
        var store = new Store(new Limits { Fuel = 50000000, Bytes = 32 << 20 });
#if HOST
        ScriptHost scripts = new ScriptHost().Give(new Game());
        scripts.AddTo(imports);
#endif
        var instance = new Instance(module, imports, store);
        instance.Call("_initialize");
#if HOST
        scripts.First(instance);
        try
        {
            Console.WriteLine(scripts.Run(a[1]));
        }
        catch (ScriptError e)
        {
            Console.WriteLine(e.Message);
        }
#endif
        return 0;
    }
}
