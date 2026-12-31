// What the tests need of the inside of the core.
using System;
using System.Collections.Generic;
using System.Linq;
using PocketWasm;
using PocketWasm.Converted;

/// <summary>For test/NoMemory alone.</summary>
public static class Inside
{
    /// <summary>A module with a memory, a place to allocate and one function for each that these imports have, which hands on what it gets. names: that of each.</summary>
    public static byte[] Forwards(Imports imports, List<string> names)
    {
        var items =
            (Dictionary<string, object>)
                typeof(Imports)
                    .GetField(
                        "items",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
                    )
                    .GetValue(imports);
        var b = new Build();
        foreach (var one in items.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            var type = (FuncType)one.Value.GetType().GetField("Type").GetValue(one.Value);
            int colon = one.Key.IndexOf(':'),
                length = int.Parse(one.Key.Substring(0, colon));
            b.Type(string.Concat(type.Params.Select(Letters.Show)), string.Concat(type.Results.Select(Letters.Show)))
                .Add(
                    2,
                    one.Key.Substring(colon + 1, length),
                    one.Key.Substring(colon + 1 + length),
                    0,
                    Build.U(names.Count)
                );
            names.Add(one.Key.Substring(colon + 1 + length) + " " + Letters.Show(type));
        }
        for (int i = 0; i < names.Count; i++)
        {
            string type = names[i].Substring(names[i].IndexOf(' ') + 1);
            var code = new List<byte>();
            for (int k = 0; k < type.IndexOf(':'); k++)
                code.AddRange(new byte[] { 0x20, (byte)k });
            b.Function(i, null, code.ToArray(), 0x10, Build.U(i)).Export("f" + i, 0, names.Count + i);
        }
        return b.Add(5, 0, 1).Export("memory", 2, 0).Bytes();
    }

    /// <summary>The two lists of things by their number that components have: gives numbers, takes some back, gives more, while the n-th array fails. arm: lets it fail; 0: no more. Null, or what is wrong.</summary>
    public static string Numbers(bool converted, int n, Action<int> arm, out bool over)
    {
        var store = new Store();
        Func<object, int> add;
        Func<int, object> get;
        Action<int> free;
        if (converted)
        {
            var tasks = new ComponentTasks(new Imports(), store);
            add = tasks.Keep;
            get = tasks.Look;
            free = tasks.Free;
        }
        else
        {
            var slots = new Slots(store);
            add = slots.Add;
            get = slots.Get;
            free = i => slots.Remove(i);
        }
        var there = new Dictionary<int, object>();
        over = true;
        arm(n);
        for (int i = 0; i < 60; i++)
        {
            var one = new object();
            try
            {
                int number = add(one);
                if (there.ContainsKey(number))
                    return "the number " + number + " for two things";
                there.Add(number, one);
            }
            catch (OutOfMemoryException)
            {
                over = false;
                arm(0);
                i--;
            }
            catch (Exception e)
            {
                return e.ToString();
            }
            if (i % 7 == 6)
            {
                int gone = there.Keys.First();
                free(gone);
                there.Remove(gone);
            }
        }
        arm(0);
        foreach (var one in there)
            if (get(one.Key) != one.Value)
                return "the number " + one.Key + " means something else";
        try
        {
            foreach (int one in there.Keys)
                free(one);
        }
        catch (Exception e)
        {
            return e.ToString();
        }
        return null;
    }
}
