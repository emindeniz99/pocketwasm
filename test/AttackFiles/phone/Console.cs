// For check.sh: FullDisk.cs without Unity's engine.
using System;
using System.IO;
using PocketWasm;

static class Program
{
    static int Main(string[] a)
    {
        bool done = FullDisk.Run(new Module(File.ReadAllBytes(a[0])), a[1], int.Parse(a[2]), x =>
            Console.WriteLine("  " + x)
        );
        return FullDisk.Wrong > 0 ? 1
            : done ? 0
            : 3;
    }
}
