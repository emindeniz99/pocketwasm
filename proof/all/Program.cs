// all MODULE EXPECTED [PART OF] [NAME]: the module of module.mjs on the core, against what V8 said. A part is one of OF processes. It says each block of 2^28 operands with another checksum, and with FIND the first operand there.
using System;
using System.Collections.Generic;
using System.IO;
using PocketWasm;

static class All
{
    static int Main(string[] a)
    {
        if (a.Length < 2)
            return 0; // the script that builds it for il2cpp starts it once
        var module = new Module(File.ReadAllBytes(a[0]));
        int part = a.Length > 3 ? int.Parse(a[2]) : 0,
            of = a.Length > 3 ? int.Parse(a[3]) : 1,
            job = 0,
            bad = 0,
            good = 0;
        foreach (string line in File.ReadAllLines(a[1]))
        {
            string[] w = line.Split(' ');
            if (a.Length > 4 && w[0] != a[4])
                continue;
            for (int k = 0; k < 16; k++)
            {
                if (job++ % of != part)
                    continue;
                var store = new Store(new Limits { Fuel = long.MaxValue / 8 });
                var f = new Instance(module, new Imports(), store).Function(w[0]);
                string got = ((ulong)f.Call(k << 28, 1 << 28)).ToString("x16");
                if (got == w[k + 1])
                {
                    good++;
                    continue;
                }
                bad++;
                Console.WriteLine(
                    "WRONG "
                        + w[0]
                        + ": operands from "
                        + ((uint)(k << 28)).ToString("x8")
                        + ", "
                        + got
                        + " and not "
                        + w[k + 1]
                );
            }
        }
        Console.WriteLine(
            (bad == 0 ? "ALL_PASS " : "ALL_FAIL ") + good + " blocks of 268435456 operands, " + bad + " wrong"
        );
        return bad == 0 ? 0 : 1;
    }
}
