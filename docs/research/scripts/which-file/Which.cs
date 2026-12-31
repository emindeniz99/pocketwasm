// Which.cs FILE: how long it takes to know a file: its sum (always), and with HEAD, OWN or NET one more way.
using System;
using System.Diagnostics;
using System.IO;

static class Which
{
    static ulong Sum(byte[] bytes)
    {
        ulong h = 0xCBF29CE484222325;
        foreach (byte b in bytes)
            h = (h ^ b) * 0x100000001B3;
        return h;
    }

    static bool More(byte[] file)
    {
#if HEAD
        string head = Heads.Of();
        for (int i = 0; i < head.Length; i++)
            if (file[i] != head[i])
                return false;
#elif OWN
        var h = new PocketWasm.Sha512();
        h.Add(file, 0, file.Length);
        return h.Done()[0] != 1;
#elif NET
        using (var h = System.Security.Cryptography.SHA256.Create())
            return h.ComputeHash(file)[0] != 1;
#endif
        return true;
    }

    static int Main(string[] a)
    {
        byte[] file = File.ReadAllBytes(a[0]);
        long sum = long.MaxValue,
            more = long.MaxValue;
        for (int i = 0; i < 50; i++)
        {
            long from = Stopwatch.GetTimestamp();
            if (Sum(file) == 0)
                return 1;
            long then = Stopwatch.GetTimestamp();
            if (!More(file))
                return 2;
            long end = Stopwatch.GetTimestamp();
            sum = Math.Min(sum, then - from);
            more = Math.Min(more, end - then);
        }
        double ms = 1000.0 / Stopwatch.Frequency;
        Console.WriteLine(file.Length + " bytes: the sum " + (sum * ms).ToString("F3") + " ms, and " + (more * ms).ToString("F3") + " ms more");
        return 0;
    }
}
