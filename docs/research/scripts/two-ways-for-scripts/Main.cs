// A game that starts a module with WASI: without scripts, with QuickJs.cs (QUICK) or with ScriptHost (HOST). Both give scripts the same two functions.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PocketWasm;
#if QUICK
using PocketWasm.Samples;
#endif

#if HOST
[Guest("game")]
public sealed partial class Game
{
    double gold = 100;

    public void Log(string text)
    {
        Console.WriteLine(text);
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
    static string Usual(string[] a)
    {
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
#if QUICK
        double gold = 100;
        var scripts = new QuickJs();
        scripts.Give("log", x =>
        {
            Console.WriteLine((string)x[0]);
            return null;
        });
        scripts.Give("pay", x =>
        {
            var price = (double)x[0];
            if (!(price >= 0 && price <= gold))
                throw new InvalidOperationException("not enough gold");
            return gold -= price;
        });
        scripts.AddTo(imports);
#elif HOST
        ScriptHost scripts = new ScriptHost().Give(new Game());
        scripts.AddTo(imports);
#endif
        var instance = new Instance(module, imports, store);
        instance.Call("_initialize");
#if QUICK || HOST
        scripts.First(instance);
#if HOST
        scripts.Remember();
#endif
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
