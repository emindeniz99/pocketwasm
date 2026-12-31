// Two functions of hand.wat as a tool would write them, in several ways, against the interpreter. hand.sh builds it with il2cpp. app hand.wasm
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using PocketWasm;

sealed class Hand
{
    // What a real one would take from the store.
    public long Fuel = long.MaxValue / 2;
    public int[] Words;

    public int[] Memory()
    {
        return Words;
    }

    static void Stop(string why)
    {
        throw new WasmTrap(TrapKind.Limit, why);
    }

    // ---- fib
    public int FibBare(int a)
    {
        return a < 2 ? a : FibBare(a - 1) + FibBare(a - 2);
    }

    // The stack as a number that each call hands on, the fuel as a field.
    public int FibChecked(int room, int a)
    {
        if ((room -= 128) < 0)
            Stop("call stack exhausted");
        if ((Fuel -= 6) < 0)
            Stop("out of fuel");
        if (a >= 2)
            goto L1;
        return a;
        L1:
        int s0 = FibChecked(room, a - 1);
        return s0 + FibChecked(room, a - 2);
    }

    // Depth as a field too: down at the start, up at the end.
    int left = 1 << 20;

    public int FibField(int a)
    {
        if ((left -= 128) < 0)
            Stop("call stack exhausted");
        if ((Fuel -= 6) < 0)
            Stop("out of fuel");
        int r = a < 2 ? a : FibField(a - 1) + FibField(a - 2);
        left += 128;
        return r;
    }

    // ---- memory
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Slow(int[] m, long e)
    {
        int at = (int)(e >> 2),
            k = (int)e << 3 & 31;
        if (k == 0)
            return m[at];
        uint high = (uint)m[at + 1];
        return (int)((uint)m[at] >> k | high << 32 - k);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Slow(int[] m, long e, int x)
    {
        int at = (int)(e >> 2),
            k = (int)e << 3 & 31;
        if (k == 0)
        {
            m[at] = x;
            return;
        }
        int above = -1 << k;
        m[at + 1] = m[at + 1] & above | (int)((uint)x >> 32 - k);
        m[at] = m[at] & ~above | x << k;
    }

    // As the core does it: whether it is a whole word, and then .NET's check.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static int Load(int[] m, int a, uint o)
    {
        long e = (uint)a + (long)o;
        return (e & 3) == 0 ? m[(int)(e >> 2)] : Slow(m, e);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static void Store(int[] m, int a, uint o, int x)
    {
        long e = (uint)a + (long)o;
        if ((e & 3) == 0)
            m[(int)(e >> 2)] = x;
        else
            Slow(m, e, x);
    }

    // One check: the two lowest bits go to the top, so a place that is no whole word is far outside too.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static int Load1(int[] m, int a, uint o)
    {
        long e = (uint)a + (long)o;
        ulong k = (ulong)e >> 2 | (ulong)e << 62;
        return k < (uint)m.Length ? m[(int)k] : Slow(m, e);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static void Store1(int[] m, int a, uint o, int x)
    {
        long e = (uint)a + (long)o;
        ulong k = (ulong)e >> 2 | (ulong)e << 62;
        if (k < (uint)m.Length)
            m[(int)k] = x;
        else
            Slow(m, e, x);
    }

    public int WalkBare(int n)
    {
        int p,
            s = 0;
        int[] m = Words;
        L0:
        p = 65532;
        L1:
        m[p >> 2] = m[p >> 2] * 5 + n;
        s += m[p >> 2];
        p -= 4;
        if (p != 0)
            goto L1;
        n -= 1;
        if (n != 0)
            goto L0;
        return s;
    }

    public int WalkCore(int n)
    {
        int p,
            s = 0;
        int[] m = Words;
        L0:
        if ((Fuel -= 3) < 0)
            Stop("out of fuel");
        p = 65532;
        L1:
        if ((Fuel -= 8) < 0)
            Stop("out of fuel");
        Store(m, p, 0, Load(m, p, 0) * 5 + n);
        s += Load(m, p, 0);
        p -= 4;
        if (p != 0)
            goto L1;
        n -= 1;
        if (n != 0)
            goto L0;
        return s;
    }

    public int WalkOne(int n)
    {
        int p,
            s = 0;
        int[] m = Words;
        L0:
        if ((Fuel -= 3) < 0)
            Stop("out of fuel");
        p = 65532;
        L1:
        if ((Fuel -= 8) < 0)
            Stop("out of fuel");
        Store1(m, p, 0, Load1(m, p, 0) * 5 + n);
        s += Load1(m, p, 0);
        p -= 4;
        if (p != 0)
            goto L1;
        n -= 1;
        if (n != 0)
            goto L0;
        return s;
    }

    // Fuel in portions: a local counts one down, and only a new portion touches the field.
    [MethodImpl(MethodImplOptions.NoInlining)]
    int More(int k)
    {
        Fuel += k;
        if (Fuel <= 0)
            Stop("out of fuel");
        int x = (int)Math.Min(Fuel, 4096);
        Fuel -= x;
        return x;
    }

    public int WalkPortions(int n)
    {
        int p,
            s = 0,
            k = 0;
        int[] m = Words;
        L0:
        if ((k -= 3) < 0)
            k = More(k);
        p = 65532;
        L1:
        if ((k -= 8) < 0)
            k = More(k);
        Store1(m, p, 0, Load1(m, p, 0) * 5 + n);
        s += Load1(m, p, 0);
        p -= 4;
        if (p != 0)
            goto L1;
        n -= 1;
        if (n != 0)
            goto L0;
        Fuel += k;
        return s;
    }
}

static class Program
{
    static void Time(string what, Func<long> f)
    {
        double best = 1e9;
        long r = 0;
        for (int i = 0; i < 15; i++)
        {
            var w = Stopwatch.StartNew();
            r = f();
            best = Math.Min(best, w.Elapsed.TotalMilliseconds);
        }
        Console.WriteLine(what + "\t" + best.ToString("F3") + "\t" + r);
    }

    static int Main(string[] a)
    {
        var i = new Instance(new Module(File.ReadAllBytes(a[0])));
        Function fib = i.Function("fib"),
            walk = i.Function("walk");
        var h = new Hand { Words = new int[16 << 14] };
        void Clear()
        {
            i.Memory.Bytes.Clear();
            Array.Clear(h.Words, 0, h.Words.Length);
        }
        Time("fib(27) interpreted", () => fib.Call(27));
        Time("fib(27) bare", () => h.FibBare(27));
        Time("fib(27) room as an argument, fuel", () => h.FibChecked(1 << 20, 27));
        Time("fib(27) room as a field, fuel", () => h.FibField(27));
        Time("walk(100) interpreted", () =>
        {
            Clear();
            return walk.Call(100);
        });
        Time("walk(100) bare", () =>
        {
            Clear();
            return h.WalkBare(100);
        });
        Time("walk(100) checks of the core", () =>
        {
            Clear();
            return h.WalkCore(100);
        });
        Time("walk(100) one check", () =>
        {
            Clear();
            return h.WalkOne(100);
        });
        Time("walk(100) one check, fuel in portions", () =>
        {
            Clear();
            return h.WalkPortions(100);
        });
        return 0;
    }
}
