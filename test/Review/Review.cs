// The tests of the review of 2026-12-26: review [NAME ...] runs them all, or those whose names begin so. Each shows one finding of docs/research/2026-12-26-review.md.
// known.txt names those that fail today, with the cause. Ends with 1 when a test fails that the file does not name, or when a named one passes: take it out then.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using WasmCore;

sealed class Tests
{
    readonly Dictionary<string, string> known = new Dictionary<string, string>();
    readonly string[] only;
    int count,
        wrong,
        expected;

    // Each line of the file: the name of a test up to " | ", then the cause.
    public Tests(string file, string[] only)
    {
        this.only = only;
        foreach (string line in File.ReadAllLines(file))
        {
            int bar = line.IndexOf(" | ");
            if (bar > 0 && !line.StartsWith("#"))
                known[line.Substring(0, bar)] = line.Substring(bar + 3);
        }
    }

    // Runs a test, which gives null when all is right and what is wrong otherwise.
    public void Run(string name, Func<string> test)
    {
        if (only.Length > 0 && !Array.Exists(only, name.StartsWith))
            return;
        string what;
        try
        {
            what = test();
        }
        catch (Exception e)
        {
            what = "threw " + e.GetType().Name + ": " + e.Message;
        }
        count++;
        bool isKnown = known.ContainsKey(name);
        if (what == null && !isKnown)
            return;
        if (what == null)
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
        Console.WriteLine(count + " tests, " + wrong + " wrong, " + expected + " known faults");
        return wrong > 0 || count == 0 ? 1 : 0;
    }
}

static class Program
{
    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var only = new string[a.Length - 1];
        Array.Copy(a, 1, only, 0, only.Length);
        var t = new Tests(a[0], only);
        Cases.All(t);
        return t.Done();
    }
}

static class Wat
{
    static readonly string Folder = Path.Combine(
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile),
        ".cache",
        "csharp-wasm-core-tests",
        "review-wat"
    );

    // The bytes of a module in the text format, which wasm-tools translates once.
    public static byte[] Bytes(string text)
    {
        Directory.CreateDirectory(Folder);
        string name;
        using (var sha = SHA256.Create())
            name = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text)), 0, 10).Replace("-", "");
        string source = Path.Combine(Folder, name + ".wat"),
            file = Path.Combine(Folder, name + ".wasm");
        if (!File.Exists(file))
        {
            File.WriteAllText(source, text);
            var start = new ProcessStartInfo("wasm-tools") { RedirectStandardError = true, UseShellExecute = false };
            foreach (string one in new[] { "parse", source, "-o", file + ".new" })
                start.ArgumentList.Add(one);
            using (Process p = Process.Start(start))
            {
                string said = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0)
                    throw new InvalidOperationException("wasm-tools: " + said);
            }
            File.Move(file + ".new", file, true);
        }
        return File.ReadAllBytes(file);
    }

    public static Module Module(string text)
    {
        return new Module(Bytes(text));
    }

    // How a call ends: its first result, or the kind of the trap and its message.
    public static string Ends(Func<long> call)
    {
        try
        {
            return call().ToString();
        }
        catch (WasmTrap e)
        {
            return e.Kind + ": " + e.Message;
        }
    }
}
