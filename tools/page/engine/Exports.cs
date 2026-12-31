// What page/engine.js calls: tools/run with its files in the memory of the browser. What it writes to the terminal goes to the page.
using System;
using System.IO;
using System.Runtime.InteropServices.JavaScript;
using PocketWasm;

static partial class Exports
{
    static void Main() { }

    /// <summary>Puts a file where tools/run looks for it.</summary>
    [JSExport]
    internal static void Keep(string name, byte[] file)
    {
        string path = Path.Combine(AppContext.BaseDirectory, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, file);
    }

    /// <summary>One command of tools/run, and what it says.</summary>
    [JSExport]
    internal static string Run(string[] words)
    {
        var said = new StringWriter { NewLine = "\n" };
        Console.SetOut(said);
        words[0] = Path.Combine(AppContext.BaseDirectory, words[0]);
        Program.Run(words);
        return said.ToString();
    }
}

static partial class Program
{
    internal static int Run(string[] words) => Main(words);

    static partial void Give(ScriptHost scripts) => scripts.Add(new Game());
}
