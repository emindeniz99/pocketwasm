// components damage FOLDER COUNT SEED [OUT]: damaged components. Takes those of the official tests, changes some bytes, and does with each what the test does: with the check and without it.
// Whatever happens has to end in a WasmTrap, soon, and without much memory. OUT: a folder for the damaged ones and a list of what the check said, for damage.sh, which asks wasm-tools the same.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using PocketWasm;

static class Damage
{
    sealed class Start
    {
        public byte[] Bytes;

        // Where modules stand in it: what is wrong inside of them is the business of other tests.
        public List<string[]> Calls = new List<string[]>();
    }

    static uint state;

    static int Next(int n)
    {
        state += 0x6D2B79F5;
        uint t = (state ^ state >> 15) * (1 | state);
        t = t + (t ^ t >> 7) * (61 | t) ^ t;
        return (int)((t ^ t >> 14) % (uint)n);
    }

    static readonly byte[] common =
    {
        0,
        1,
        2,
        3,
        4,
        5,
        6,
        7,
        8,
        9,
        10,
        11,
        12,
        13,
        14,
        15,
        0x10,
        0x11,
        0x12,
        0x20,
        0x21,
        0x23,
        0x40,
        0x41,
        0x42,
        0x43,
        0x3F,
        0x50,
        0x60,
        0x62,
        0x63,
        0x64,
        0x65,
        0x66,
        0x67,
        0x68,
        0x69,
        0x6A,
        0x6B,
        0x6D,
        0x6E,
        0x6F,
        0x70,
        0x71,
        0x72,
        0x73,
        0x79,
        0x7D,
        0x7F,
        0x80,
        0xFF,
    };

    static List<Start> Read(string folder)
    {
        var all = new List<Start>();
        foreach (string file in Directory.GetFiles(folder, "*.txt"))
        {
            var named = new Dictionary<string, Start>();
            Start now = null;
            foreach (string line in File.ReadAllLines(file))
            {
                string[] p = line.Split('\t');
                if (p[0] == "module" || p[0] == "define" || p[0] == "stop")
                {
                    now = new Start
                    {
                        Bytes = File.ReadAllBytes(Path.Combine(folder, Path.GetFileNameWithoutExtension(file), p[2])),
                    };
                    all.Add(now);
                    if (p[0] == "define")
                        named[p[3]] = now;
                }
                else if (p[0] == "instance")
                    now = named[p[2]];
                else if (p[0] == "return" || p[0] == "trap")
                    now.Calls.Add(p);
            }
        }
        all.Sort((a, b) => a.Bytes.Length - b.Bytes.Length);
        return all;
    }

    static byte[] Change(byte[] from)
    {
        var b = new List<byte>(from);
        for (int k = 1 + Next(Next(3) > 0 ? 1 : 5); k > 0 && b.Count > 12; k--)
        {
            int at = 8 + Next(b.Count - 8);
            switch (Next(9))
            {
                case 0:
                    b[at] ^= (byte)(1 << Next(8));
                    break;
                case 1:
                    b[at] = common[Next(common.Length)];
                    break;
                case 2:
                    b[at]++;
                    break;
                case 3:
                    b[at]--;
                    break;
                case 4:
                    b[at] = (byte)Next(256);
                    break;
                case 5:
                    b.RemoveAt(at);
                    break;
                case 6:
                    b.Insert(at, common[Next(common.Length)]);
                    break;
                case 7:
                    {
                        int n = Math.Min(b.Count - at, 1 + Next(30));
                        List<byte> part = b.GetRange(at, n);
                        b.InsertRange(8 + Next(b.Count - 8), part);
                    }
                    break;
                default:
                    if (at + 5 < b.Count)
                        for (int i = 0; i < 5; i++)
                            b[at + i] = (byte)(i < 4 ? 0xFF : 15);
                    break;
            }
        }
        if (Next(20) == 0)
            b.RemoveRange(b.Count / 2, Next(b.Count / 2));
        return b.ToArray();
    }

    public static int Run(string[] a)
    {
        List<Start> all = Read(a[1]);
        int count = int.Parse(a[2]),
            wrong = 0,
            taken = 0,
            ran = 0,
            calls = 0;
        state = uint.Parse(a[3]);
        string to = a.Length > 4 ? a[4] : null;
        var said = new StringBuilder();
        double slowest = 0;
        for (int n = 0; n < count; n++)
        {
            Start start = all[Next(all.Count)];
            byte[] bytes = Change(start.Bytes);
            for (int check = 1; check >= 0; check--)
            {
                string step = "read";
                long before = GC.GetAllocatedBytesForCurrentThread();
                var watch = Stopwatch.StartNew();
                string verdict = "1";
                try
                {
                    var component = new ComponentFile((byte[])bytes.Clone(), check == 1, 32 << 20);
                    taken += check;
                    step = "start";
                    var instance = new ComponentInstance(
                        component,
                        new ComponentImports { MissingFunctionsTrap = true },
                        new Store(
                            new Limits
                            {
                                Bytes = 32 << 20,
                                Fuel = 3000000,
                                Depth = 1000,
                                Registers = 1 << 14,
                            }
                        )
                    );
                    ran++;
                    step = "run";
                    foreach (string[] p in start.Calls)
                    {
                        if (!instance.Has(p[2]))
                            continue;
                        calls++;
                        try
                        {
                            instance.Call(p[2], new Program.Values(p[3]).All());
                        }
                        // The damage changed what the function takes.
                        catch (ArgumentException)
                        {
                            break;
                        }
                        catch (InvalidOperationException e)
                            when (e.Message.StartsWith("the component waits", StringComparison.Ordinal))
                        {
                            break;
                        }
                    }
                }
                catch (WasmTrap e)
                {
                    if (step == "read")
                        verdict = "0 " + e.Kind + ": " + e.Message;
                }
                catch (Exception e)
                {
                    wrong++;
                    Console.WriteLine(
                        "WRONG "
                            + n
                            + " (check "
                            + check
                            + ", "
                            + step
                            + "): "
                            + e.GetType().Name
                            + ": "
                            + e.Message
                            + "\n"
                            + e.StackTrace
                    );
                }
                double seconds = watch.Elapsed.TotalSeconds;
                long took = GC.GetAllocatedBytesForCurrentThread() - before;
                slowest = Math.Max(slowest, seconds);
                if (seconds > 3 || took > 3L << 30)
                {
                    wrong++;
                    Console.WriteLine(
                        "WRONG "
                            + n
                            + " (check "
                            + check
                            + ", "
                            + step
                            + "): "
                            + seconds
                            + " s, "
                            + (took >> 20)
                            + " MB, "
                            + bytes.Length
                            + " bytes long"
                    );
                    if (to != null)
                        File.WriteAllBytes(Path.Combine(to, "slow" + n + ".wasm"), bytes);
                }
                if (to == null || check == 0)
                    continue;
                File.WriteAllBytes(Path.Combine(to, n + ".wasm"), bytes);
                foreach (char c in verdict)
                    if (c < ' ')
                        verdict = verdict.Replace(c, ' ');
                said.Append(n + "\t" + verdict + "\n");
            }
        }
        if (to != null)
            File.WriteAllText(Path.Combine(to, "said.txt"), said.ToString());
        Console.WriteLine(
            count
                + " damaged components: the check took "
                + taken
                + ", "
                + ran
                + " started with or without it, "
                + calls
                + " calls, the slowest took "
                + slowest.ToString("0.0")
                + " s, "
                + wrong
                + " wrong"
        );
        return wrong > 0 ? 1 : 0;
    }
}
