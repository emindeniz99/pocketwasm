// Writes modules byte by byte, valid ones and others.
using System;
using System.Collections.Generic;
using System.Text;

sealed class Build
{
    public const byte I32 = 0x7F,
        I64 = 0x7E,
        F64 = 0x7C,
        Func = 0x70,
        Extern = 0x6F,
        Any = 0x6E,
        Exn = 0x69;

    readonly SortedDictionary<int, List<byte[]>> sections = new SortedDictionary<int, List<byte[]>>();

    public static byte[] U(long n)
    {
        var r = new List<byte>();
        do
        {
            int b = (int)(n & 127);
            n >>= 7;
            r.Add((byte)(n != 0 ? b | 128 : b));
        } while (n != 0);
        return r.ToArray();
    }

    public static byte[] S(long n)
    {
        for (var r = new List<byte>(); ; )
        {
            int b = (int)(n & 127);
            n >>= 7;
            if (n == 0 && (b & 64) == 0 || n == -1 && (b & 64) != 0)
            {
                r.Add((byte)b);
                return r.ToArray();
            }
            r.Add((byte)(b | 128));
        }
    }

    // int: a byte. byte[]: as it is. string: a name.
    public static byte[] Join(params object[] parts)
    {
        var r = new List<byte>();
        foreach (object p in parts)
            if (p is int i)
                r.Add((byte)i);
            else if (p is byte x)
                r.Add(x);
            else if (p is byte[] b)
                r.AddRange(b);
            else
            {
                byte[] t = Encoding.UTF8.GetBytes((string)p);
                r.AddRange(U(t.Length));
                r.AddRange(t);
            }
        return r.ToArray();
    }

    public static byte[] Repeat(int count, params object[] parts)
    {
        byte[] one = Join(parts);
        var r = new byte[one.Length * count];
        for (int i = 0; i < count; i++)
            Array.Copy(one, 0, r, i * one.Length, one.Length);
        return r;
    }

    public static byte[] Types(int count, byte type)
    {
        return Join(U(count), Repeat(count, type));
    }

    // An entry of a section. The order of the sections is by the rank that the format wants.
    public Build Add(int section, params object[] parts)
    {
        if (!sections.TryGetValue(section, out List<byte[]> list))
            sections.Add(section, list = new List<byte[]>());
        list.Add(Join(parts));
        return this;
    }

    // Parameters and results as lists of types.
    public Build Type(byte[] takes, byte[] gives)
    {
        return Add(1, 0x60, takes, gives);
    }

    public Build Type(string takes = "", string gives = "")
    {
        return Type(Letters(takes), Letters(gives));
    }

    static byte[] Letters(string s)
    {
        var r = new byte[s.Length];
        for (int i = 0; i < r.Length; i++)
            r[i] =
                s[i] == 'i' ? I32
                : s[i] == 'l' ? I64
                : s[i] == 'd' ? F64
                : s[i] == 'f' ? (byte)0x7D
                : s[i] == 'r' ? Func
                : s[i] == 'x' ? Exn
                : s[i] == 'a' ? Any
                : Extern;
        return Join(U(r.Length), r);
    }

    // A function of type i with this code, without its end. locals: groups, each a count and a type.
    public Build Function(int type, byte[] locals, params object[] code)
    {
        Add(3, U(type));
        byte[] body = Join(locals ?? new byte[] { 0 }, Join(code), 0x0B);
        return Add(10, U(body.Length), body);
    }

    public Build Export(string name, int kind, int index)
    {
        return Add(7, name, kind, U(index));
    }

    public byte[] Bytes()
    {
        var r = new List<byte> { 0, 0x61, 0x73, 0x6D, 1, 0, 0, 0 };
        foreach (int id in new[] { 1, 2, 3, 4, 5, 13, 6, 7, 8, 9, 12, 10, 11 })
        {
            if (!sections.TryGetValue(id, out List<byte[]> list))
                continue;
            int size = 0;
            foreach (byte[] one in list)
                size += one.Length;
            // The start function and the count of data segments are numbers, not lists.
            byte[] count = id == 8 || id == 12 ? new byte[0] : U(list.Count);
            r.Add((byte)id);
            r.AddRange(U(size + count.Length));
            r.AddRange(count);
            foreach (byte[] one in list)
                r.AddRange(one);
        }
        return r.ToArray();
    }
}

// A clock for "a module may not take longer than this". .NET says how long the processor worked for this process, which other programs on the machine do not change. Mono and IL2CPP have only the clock on the wall.
sealed class Watch
{
    readonly System.Diagnostics.Stopwatch wall = System.Diagnostics.Stopwatch.StartNew();
    long from;

    public static Watch StartNew()
    {
        var one = new Watch();
        one.Restart();
        return one;
    }

    static long Work(Watch one)
    {
#if NET
        return (long)Environment.CpuUsage.TotalTime.TotalMilliseconds;
#else
        return one.wall.ElapsedMilliseconds;
#endif
    }

    public void Restart()
    {
        from = Work(this);
    }

    public long ElapsedMilliseconds
    {
        get { return Work(this) - from; }
    }
}
