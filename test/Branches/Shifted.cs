// Programs at random with six variables, once as they are and once behind thousands of others: the window of the registers, 12 bits of a cell, ends in the middle of them. Both give the same.
using System;
using System.Collections.Generic;
using PocketWasm;
using static Build;

sealed class Shifted
{
    readonly Random random;

    // How many variables stand between the parameter and the others.
    readonly int by;

    Shifted(int seed, int by)
    {
        random = new Random(seed);
        this.by = by;
    }

    int Below(int n)
    {
        return random.Next(n);
    }

    // 0 to 3 have 32 bits, 4 and 5 have 64.
    byte[] Variable(int i)
    {
        return U(i == 0 ? 0 : i + by);
    }

    byte[] Any(bool isLong)
    {
        return Variable(isLong ? 4 + Below(2) : Below(4));
    }

    byte[] Value(bool isLong, int deep)
    {
        byte[] number(long[] all) => Join(isLong ? 0x42 : 0x41, S(all[Below(all.Length)]));
        byte[] one(bool type) => Value(type, deep - 1);
        // A place in the memory.
        byte[] place() => Join(one(false), 0x41, S(0xFFF0), 0x71);
        switch (Below(deep > 0 ? 9 : 2))
        {
            case 0:
                return isLong
                    ? number(new[] { Below(200) - 100, 0, 1, (long)random.Next() << 32, 5L << 32 | 3 })
                    : number(new long[] { Below(200) - 100, 0, 1, random.Next(), 65536, -1, 32767, 32768 });
            case 1:
                return Join(0x20, Any(isLong));
            case 2:
                return Join(one(isLong), 0x22, Any(isLong));
            case 3 when !isLong:
                return Join(one(false), one(false), 0x46 + Below(10));
            case 4 when !isLong:
                return Join(one(true), one(true), 0x51 + Below(10));
            case 5:
                return Join(place(), isLong ? 0x29 : 0x28, 2, Below(9));
            case 6:
                return Join(one(isLong), one(isLong), one(false), 0x1B);
            case 7 when isLong:
                return Join(one(false), 0xAC + Below(2));
            case 7:
                return Below(2) == 0 ? Join(one(false), 0x45) : Join(one(true), 0x50);
            default:
                int[] operations = isLong
                    ? new[] { 0x7C, 0x7D, 0x7E, 0x83, 0x84, 0x85, 0x86, 0x87, 0x88 }
                    : new[] { 0x6A, 0x6B, 0x6C, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76 };
                return Join(one(isLong), one(isLong), operations[Below(9)]);
        }
    }

    byte[] Statement(int deep)
    {
        switch (Below(deep > 0 ? 9 : 3))
        {
            case 0:
                return Join(Value(false, 2), 0x21, Any(false));
            case 1:
                return Join(Value(true, 2), 0x21, Any(true));
            case 2:
                return Join(Value(false, 1), 0x41, S(0xFFF0), 0x71, Value(false, 2), 0x36, 2, Below(9));
            case 3:
                return Join(Value(false, 2), 0x04, 0x40, Some(deep - 1), 0x05, Some(deep - 1), 0x0B);
            case 4:
                return Join(0x02, 0x40, Some(deep - 1), Value(false, 2), 0x0D, 0, Some(deep - 1), 0x0B);
            // A loop that ends when the global is used up.
            case 5:
                return Join(
                    Join(0x03, 0x40, Some(deep - 1), 0x23, 0, 0x41, 1, 0x6B, 0x24, 0),
                    Join(0x23, 0, 0x41, 0, 0x4A, Value(false, 1), 0x71, 0x0D, 0, 0x0B)
                );
            case 6:
                return Join(
                    0x02,
                    I32,
                    Value(false, 2),
                    Value(false, 2),
                    0x0D,
                    0,
                    0x1A,
                    Value(false, 1),
                    0x0B,
                    0x21,
                    Any(false)
                );
            case 7:
                return Join(0x23, 0, Value(false, 1), 0x6A, 0x24, 0);
            default:
                return Join(Value(false, 1), 0x20, Any(false), 0x10, 1, 0x21, Any(false));
        }
    }

    byte[] Some(int deep)
    {
        var all = new List<byte>();
        for (int i = Below(4); i >= 0; i--)
            all.AddRange(Statement(deep));
        return all.ToArray();
    }

    // What the program of this seed gives for three numbers, or how it ends.
    public static string Run(int seed, int by)
    {
        var made = new Shifted(seed, by);
        byte[] result = Join(0x20, made.Variable(1), 0x20, made.Variable(2), 0x6A, 0x20, made.Variable(4), 0xA7, 0x6A);
        byte[] module = new Build()
            .Type("i", "i")
            .Type("ii", "i")
            .Add(5, 0, 2)
            .Add(6, I32, 1, 0x41, S(40), 0x0B)
            .Function(0, Join(3, U(by), I32, 3, I32, 2, I64), made.Some(3), result)
            .Function(1, null, 0x20, 0, 0x20, 1, 0x6B)
            .Export("f", 0, 0)
            .Bytes();
        var one = new Instance(new Module(module), null, new Store(new Limits { Fuel = 300000 }));
        string all = "";
        try
        {
            foreach (int x in new[] { 0, 7, -3 })
                all += (int)one.Call("f", x) + " ";
            return all;
        }
        catch (WasmTrap e)
        {
            return e.Kind + ": " + e.Message;
        }
    }
}
