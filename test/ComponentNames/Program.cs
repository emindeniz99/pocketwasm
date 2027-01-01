// Only on Mono, by test/mono.sh: a module of a converted component with 16,384 exports whose names have one hash code there. The table of them in plugins/components/host/ConvertedComponent.cs has to take as long as for other names: .NET's own hash made it 2.4 s against 0.01.
// The names are made as in test/Guests/Scripted.cs. On .NET each run has another hash, and this says nothing.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using PocketWasm;
using PocketWasm.Converted;
using ComponentInstance = PocketWasm.Converted.ComponentInstance;

static class Program
{
    const int Rounds = 14;

    // Two pieces for each round: whichever of the two a name takes in each, Mono 6.8 gives the same code.
    static void Pieces(out string[] one, out string[] two)
    {
        one = new string[Rounds];
        two = new string[Rounds];
        uint p = 12874512,
            q = 0,
            luck = 1;
        uint draw() => luck = luck * 1664525 + 1013904223;
        // Two letters of the part that a script can write as they are.
        uint letters() => 0x4E00 + draw() % 0x5000 | 0x4E00 + (draw() >> 8) % 0x5000 << 16;
        bool isGood(uint x) => (x & 0xFFFF) - 0x4E00 < 0x5000 && (x >> 16) - 0x4E00 < 0x5000;
        uint turn(uint x, int by) => x << by | x >> 32 - by;
        void mix()
        {
            q ^= p;
            p = turn(p, 20) + q;
            q = turn(q, 9) ^ p;
            p = turn(p, 27) + q;
            q = turn(q, 19);
        }
        string text(uint a, uint b) => new string(new[] { (char)a, (char)(a >> 16), (char)b, (char)(b >> 16) });
        for (int round = 0; round < Rounds; round++)
        {
            uint hadP = p,
                hadQ = q;
            var seen = new Dictionary<uint, KeyValuePair<uint, uint>>();
            for (bool isFound = false; !isFound; )
            {
                uint x = letters();
                p = hadP + x;
                q = hadQ;
                mix();
                if (!seen.TryGetValue(q, out KeyValuePair<uint, uint> old))
                {
                    seen.Add(q, new KeyValuePair<uint, uint>(x, p));
                    continue;
                }
                for (int i = 0; i < 200 && !isFound && old.Key != x; i++)
                {
                    uint more = letters(),
                        other = more + p - old.Value;
                    if (!isGood(other))
                        continue;
                    isFound = true;
                    one[round] = text(x, more);
                    two[round] = text(old.Key, other);
                    p += more;
                    mix();
                }
            }
        }
    }

    static void Number(List<byte> to, int n)
    {
        do
        {
            to.Add((byte)(n > 127 ? n & 127 | 128 : n));
            n >>= 7;
        } while (n > 0);
    }

    static void Section(List<byte> to, byte id, List<byte> body)
    {
        to.Add(id);
        Number(to, body.Count);
        to.AddRange(body);
    }

    // "task type", which says that a converter made it, and a function without anything under each name.
    static byte[] Module(List<string> names)
    {
        var all = new List<byte> { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0 };
        Section(all, 1, new List<byte> { 2, 0x60, 3, 0x7F, 0x7F, 0x7F, 1, 0x7F, 0x60, 0, 0 });
        Section(all, 3, new List<byte> { 2, 0, 1 });
        var exports = new List<byte>();
        Number(exports, names.Count + 1);
        foreach (string name in new[] { "task type" }.Concat(names))
        {
            byte[] letters = Encoding.UTF8.GetBytes(name);
            Number(exports, letters.Length);
            exports.AddRange(letters);
            exports.Add(0);
            exports.Add((byte)(name == "task type" ? 0 : 1));
        }
        Section(all, 7, exports);
        Section(all, 10, new List<byte> { 2, 4, 0, 0x41, 1, 0x0B, 2, 0, 0x0B });
        return all.ToArray();
    }

    static double Seconds(string[] one, string[] two, bool isChosen, out int codes)
    {
        var names = new List<string> { "" };
        for (int i = 0; i < Rounds; i++)
            names = names.SelectMany(s => new[] { s + one[i], s + (isChosen ? two[i] : one[i] + "a") }).ToList();
        codes = names.Select(x => x.GetHashCode()).Distinct().Count();
        var module = new ComponentModule(new Module(Module(names)));
        var watch = Stopwatch.StartNew();
        try
        {
            new ComponentInstance(module, null, (Imports)null, new Store());
        }
        // It has nothing of what a converter writes. The table of its names is made before anybody looks.
        catch (WasmTrap) { }
        return watch.Elapsed.TotalSeconds;
    }

    static int Main()
    {
        Pieces(out string[] one, out string[] two);
        Seconds(one, two, false, out _);
        double usual = Seconds(one, two, false, out _),
            chosen = Seconds(one, two, true, out int codes);
        bool isRight = chosen < usual + usual + 1;
        Console.WriteLine(
            (isRight ? "right" : "WRONG")
                + " exports of a converted component with names of "
                + codes
                + " hash code"
                + (codes == 1 ? "" : "s, which says nothing: this is not the hash of Mono 6.8")
                + ": "
                + chosen.ToString("0.00")
                + " s, and "
                + usual.ToString("0.00")
                + " s with other names"
        );
        return isRight ? 0 : 1;
    }
}
