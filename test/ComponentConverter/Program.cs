// The converter on this engine.
//   files TOOL WASI2 FOLDER N FILE...    converts in slices, keeps, finds again, and takes N damaged ones of each file
//   values TOOL WAT-FOLDER               the side of C#, see Values.cs. The folder has the .wat files as .wasm
//   program TOOL WASI2 FILE FOLDER       runs a program for WASI 0.2
//   programs TOOL WASI2 TESTS EMPTY KNOWN [WASI3]
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using PocketWasm;
using PocketWasm.Converted;

static class Program
{
    static int wrong;

    static void Want(bool right, string what)
    {
        if (right)
            return;
        wrong++;
        Console.WriteLine("WRONG " + what);
    }

    public static byte[] Convert(byte[] tool, params byte[][] files)
    {
        return Convert(1e9, out _, tool, files);
    }

    // For a game that knows the functions.
    public static byte[] Convert(byte[] tool, bool isKnown, params byte[][] files)
    {
        var one = new ComponentConverter(tool, files) { IsKnown = isKnown };
        one.Run(1e9);
        return one.Result;
    }

    static byte[] Convert(double slice, out int slices, byte[] tool, params byte[][] files)
    {
        var one = new ComponentConverter(tool, files);
        slices = 1;
        while (!one.Run(slice))
            slices++;
        return one.Result;
    }

    static int Main(string[] a)
    {
        byte[] tool = File.ReadAllBytes(a[1]),
            wasi = a[0] == "values" || a[0] == "hurt" || a[0] == "hogs" ? null : File.ReadAllBytes(a[2]);
        if (a[0] == "values")
            return ValueTests.Run(tool, a[2]);
#if !WASM_NO_ASYNC
        if (a[0] == "hogs")
            return Hurt.Hogs(tool, a[2]);
        if (a[0] == "hurt")
            return Hurt.Run(tool, a[2], int.Parse(a[3]), int.Parse(a[4]));
#endif
        if (a[0] == "program")
            return Programs.One(tool, wasi, File.ReadAllBytes(a[3]), a[4]);
        if (a[0] == "programs")
            return Programs.All(tool, a.Skip(6).Select(File.ReadAllBytes).Prepend(wasi).ToArray(), a[3], a[4], a[5]);
        string folder = a[3];
        int count = int.Parse(a[4]);
        foreach (string path in a.Skip(5))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            byte[] file = File.ReadAllBytes(path);
            double first = 0,
                best = double.MaxValue;
            byte[] whole = null;
            for (int i = 0; i < 5; i++)
            {
                var watch = Stopwatch.StartNew();
                whole = Convert(1e9, out _, tool, file, wasi);
                double t = watch.Elapsed.TotalMilliseconds;
                if (i == 0)
                    first = t;
                best = Math.Min(best, t);
            }
            byte[] sliced = Convert(1, out int slices, tool, file, wasi);
            Want(sliced.SequenceEqual(whole), name + ": slices make another module");
            Want(
                ComponentConverter.Find(folder, name, tool, file, wasi) == null,
                name + " is there before it was kept"
            );
            var one = new ComponentConverter(tool, file, wasi);
            one.Run(1e9);
            var check = Stopwatch.StartNew();
            one.Keep(folder, name);
            double kept = check.Elapsed.TotalMilliseconds;
            check.Restart();
            Want(ComponentConverter.Find(folder, name, tool, file, wasi) != null, name + " is not found again");
            double found = check.Elapsed.TotalMilliseconds;
            var other = (byte[])wasi.Clone();
            other[other.Length - 1] ^= 1;
            Want(
                ComponentConverter.Find(folder, name, tool, file, other) == null,
                name + ": another plugin finds the old module"
            );
            Console.WriteLine(
                $"{name}: {file.Length} bytes, first {first:0} ms, then {best:0.0} ms, {slices} slices of 1 ms, checked and kept in {kept:0.0} ms, found in {found:0.0} ms, {whole.Length} bytes"
            );
            // Damaged ones: a reason, or a module that the validator refuses, or one that it takes.
            var random = new Random(7);
            int refused = 0,
                invalid = 0,
                whys = 0;
            double slowest = 0;
            for (int i = 0; i < count; i++)
            {
                var bad = (byte[])file.Clone();
                for (int k = random.Next(1, 4); k > 0; k--)
                    bad[random.Next(bad.Length)] = (byte)(
                        random.Next(2) == 0 ? random.Next(256) : bad[random.Next(bad.Length)]
                    );
                if (random.Next(4) == 0)
                    Array.Resize(ref bad, random.Next(bad.Length));
                var watch = Stopwatch.StartNew();
                try
                {
                    byte[] made = Convert(1e9, out _, tool, bad, wasi);
                    try
                    {
                        new Module(made);
                    }
                    catch (WasmTrap)
                    {
                        invalid++;
                    }
                }
                catch (WasmTrap e)
                {
                    refused++;
                    if (e.Message.StartsWith("the component cannot"))
                        whys++;
                }
                catch (Exception e)
                {
                    Want(false, name + " damaged " + i + ": " + e.GetType().Name);
                }
                slowest = Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
            }
            if (count > 0)
                Console.WriteLine(
                    $"  {count} damaged: {refused} refused, {whys} of them with a reason, {invalid} made a module that the check refuses, the slowest took {slowest:0} ms"
                );
        }
        Console.WriteLine("converter: " + wrong + " wrong");
        return wrong == 0 ? 0 : 1;
    }
}
