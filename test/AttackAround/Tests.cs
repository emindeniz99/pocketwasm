// Counts, and knows which faults stand. A test whose fault is named in known.txt has to fail: when it passes, the line goes out.
using System;
using System.Collections.Generic;
using System.IO;

sealed class Tests
{
    readonly Dictionary<string, string> known = new Dictionary<string, string>();
    int count,
        wrong,
        expected;

    // SLOW=1: names each test before which more than 0.3 seconds went by.
    readonly System.Diagnostics.Stopwatch clock =
        Environment.GetEnvironmentVariable("SLOW") == null ? null : System.Diagnostics.Stopwatch.StartNew();

    // Each line of the file: the part, the name of the test up to the first " | ", and the cause.
    public Tests(string file, string part)
    {
        foreach (string line in File.ReadAllLines(file))
#if MONO
            if (line.IndexOf("(only .NET)") < 0)
#else
            if (line.IndexOf("(only Mono)") < 0)
#endif
#if SAVED_START
                if (line.IndexOf("(only without saved starts)") < 0)
#else
                if (line.IndexOf("(only with saved starts)") < 0)
#endif
                    if (line.StartsWith(part + " "))
                    {
                        int bar = line.IndexOf(" | ");
                        known.Add(line.Substring(part.Length + 1, bar - part.Length - 1), line.Substring(bar + 3));
                    }
    }

    public void Note(string text)
    {
        Console.WriteLine("  " + text);
    }

    public void Same(string name, object got, object want)
    {
        Check(name, got + "" == want + "", "got " + got + ", want " + want);
    }

    public void Check(string name, bool good, string what = "")
    {
        count++;
        if (clock != null)
        {
            if (clock.ElapsedMilliseconds > 300)
                Console.WriteLine("SLOW " + clock.ElapsedMilliseconds / 1000.0 + " s: " + name);
            clock.Restart();
        }
        bool isKnown = known.Remove(name);
        if (good && !isKnown)
            return;
        what = what ?? "null";
        if (what.Length > 300)
            what = what.Substring(0, 300) + "...";
        if (good)
        {
            wrong++;
            Console.WriteLine("REPAIRED " + name + ": take it out of known.txt");
        }
        else if (isKnown)
        {
            expected++;
            Console.WriteLine("known " + name + ": " + what);
        }
        else
        {
            wrong++;
            Console.WriteLine("WRONG " + name + ": " + what);
        }
    }

    public int Done()
    {
        foreach (string name in known.Keys)
        {
            wrong++;
            Console.WriteLine("NOT TRIED " + name + ": known.txt names it, and no test has this name");
        }
        Console.WriteLine(count + " tests, " + wrong + " wrong, " + expected + " known faults");
        return wrong > 0 || count == 0 ? 1 : 0;
    }

    /// <summary>What an action ends in: "" or the exception.</summary>
    public static string End(Action act)
    {
        try
        {
            act();
            return "";
        }
        catch (PocketWasm.WasmTrap e)
        {
            return "WasmTrap " + e.Kind;
        }
        catch (Exception e)
        {
            return e.GetType().Name + ": " + e.Message;
        }
    }

    public static bool IsTrap(string end)
    {
        return end == "" || end.StartsWith("WasmTrap ");
    }
}
