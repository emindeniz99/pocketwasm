// rules: for rules.py. A line out for each module of the file: 1 when it is right, or 0 and the reason.
using System;
using System.IO;
using PocketWasm;

foreach (string line in File.ReadLines(args[0]))
{
    try
    {
        new Module(Convert.FromBase64String(line.Split('\t')[3]));
        Console.WriteLine("1 ");
    }
    catch (WasmTrap e)
    {
        Console.WriteLine("0 " + e.Message.Split('\n')[0]);
    }
}
