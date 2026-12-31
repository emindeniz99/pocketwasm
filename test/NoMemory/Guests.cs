// The objects that a plugin holds, and the numbers of components, while the n-th array fails.
using System;
using System.Collections.Generic;
using System.Linq;
using PocketWasm;

[Guest]
public sealed partial class Sword
{
    public int Id { get; set; }
}

[Guest("smith")]
public sealed partial class Smith
{
    public Sword[] All = Enumerable.Range(0, 40).Select(i => new Sword { Id = i }).ToArray();

    public Sword Get(int i) => All[i];
}

static class Guests
{
    public static void Run(Action<string, string> say)
    {
        foreach (bool converted in new[] { false, true })
            for (int n = 1; ; n++)
            {
                string wrong = Inside.Numbers(converted, n, x => Gate.Left = x, out bool over);
                Gate.Left = 0;
                if (wrong != null)
                    say(
                        "the numbers of " + (converted ? "a converted component" : "a component"),
                        "array " + n + ": " + wrong
                    );
                if (over)
                    break;
            }
        var names = new List<string>();
        byte[] file = Inside.Forwards(new Smith().AddTo(new Imports(), new GuestHost()), names);
        int get = names.FindIndex(x => x.Contains("get i:i")),
            id = names.FindIndex(x => x.Contains("]sword.") && x.EndsWith("id i:i", StringComparison.Ordinal)),
            drop = names.FindIndex(x => x.StartsWith("[resource-drop]", StringComparison.Ordinal));
        if (get < 0 || id < 0 || drop < 0)
            throw new Exception("the names are " + string.Join(", ", names));
        int failures = 0;
        for (int n = 1; ; n++)
        {
            var host = new GuestHost();
            var guest = new Instance(new Module(file), new Smith().AddTo(new Imports(), host), new Store());
            var numbers = new long[40];
            bool over = true;
            string wrong = null;
            Gate.Left = n;
            for (int i = 0; i < 40 && wrong == null; i++)
                try
                {
                    numbers[i] = guest.Call("f" + get, i);
                }
                catch (WasmTrap e) when (e.Kind == TrapKind.Limit && over)
                {
                    over = false;
                    Gate.Left = 0;
                    failures++;
                    i--;
                }
                catch (Exception e)
                {
                    wrong = e.ToString();
                }
            Gate.Left = 0;
            try
            {
                for (int i = 0; i < 40 && wrong == null; i++)
                    if (guest.Call("f" + id, numbers[i]) != i)
                        wrong = "the number of object " + i + " means another one";
                for (int i = 0; i < 40 && wrong == null; i++)
                    guest.Call("f" + drop, numbers[i]);
                if (wrong == null && host.Objects != 0)
                    wrong = host.Objects + " objects are held when all are dropped";
            }
            catch (Exception e)
            {
                wrong = e.ToString();
            }
            if (wrong != null)
                say("the objects of a plugin", "array " + n + ": " + wrong);
            if (over)
                break;
        }
        Console.WriteLine("guests: " + failures + " arrays failed");
    }
}
