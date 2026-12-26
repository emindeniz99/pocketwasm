// words.js in C#, for NativeAOT-LLVM.
using System;
using System.Collections.Generic;
using System.Linq;

static class Words
{
    static int Number(string text) =>
        int.TryParse(text, out int n) ? n : throw new FormatException("no number: " + text);

    static void Main()
    {
        var counts = new Dictionary<string, int>();
        long x = 1;
        for (int i = 0; i < 20000; i++)
        {
            x = x * 16807 % 2147483647;
            string word = "w" + x % 500;
            counts[word] = counts.GetValueOrDefault(word) + 1;
        }
        var all = counts.OrderByDescending(e => e.Value).ThenBy(e => e.Key, StringComparer.Ordinal).ToList();
        foreach (var e in all.Take(3))
            Console.WriteLine(e.Key + " " + e.Value);
        Console.WriteLine(
            all.Count + " words, hash " + all.Aggregate(0, (hash, e) => (hash * 31 + e.Value * e.Key.Length) % 1000003)
        );
        try
        {
            Console.WriteLine(Number("12") + Number("30"));
            Console.WriteLine(Number("12x"));
        }
        catch (FormatException e)
        {
            Console.WriteLine(e.Message);
        }
        Console.WriteLine("Grüße ✓");
    }
}
