#if !WASM_NO_SIMD
using System;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace PocketWasm
{
    // 128-bit SIMD. A vector takes one register: the lower half is in Stack, the upper half at the same place in a second array, which only stores have that use it.
    // Written to be small: most operations go lane by lane through one loop.

    static class Vector
    {
        // A letter for each operation. u, b, t: one, two, three vectors. s: a vector and a count. q: a vector, gives i32. p: a number for all lanes. e, r: one lane out, in.
        // l, w: load and store. m, n: load and store of one lane. c: a constant. h: a shuffle. -: there is none. tools/tables.py writes the text.
#if !WASM_NO_RELAXED_SIMD
        // With letters for the six relaxed operations that are like no other one. They stand where the standard has no operation.
        const string Signatures =
            "lllllllllllwchbppppppeereerererererbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbubbbbtqmmmmnnnnlluuuuuqqbbuuuusssbbbbbbuubbbbubuuuuuubqqbbuuuusssbbbbbbubbbbb-bbbbbuutqqttuuuusssbtbbt--bbbbbb-bbbbuu-qq--uuuusssb--b---bbbbbbbbbbbuu-ubbbbbbbbuu-ubbbbbbbbuuuuuuuu";
#else
        const string Signatures =
            "lllllllllllwchbppppppeereerererererbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbubbbbtqmmmmnnnnlluuuuuqqbbuuuusssbbbbbbuubbbbubuuuuuubqqbbuuuusssbbbbbbubbbbb-bbbbbuu-qq--uuuusssb--b---bbbbbb-bbbbuu-qq--uuuusssb--b---bbbbbbbbbbbuu-ubbbbbbbbuu-ubbbbbbbbuuuuuuuu";
#endif

        public static char Signature(int op)
        {
            return Signatures[op - Op.FirstSimd];
        }

        // The logarithm of the bytes that an operation on memory reads or writes.
        public static int Access(int op)
        {
            op -= Op.FirstSimd;
            return op == 0 || op == 11 ? 4
                : op < 7 ? 3
                : op < 11 ? op - 7
                : op >= 92 ? op - 90
                : op - 84 & 3;
        }

        // The type of one lane, for operations with letters p, e and r; and how many lanes there are.
        public static ValType Lane(int op, out int count)
        {
            op -= Op.FirstSimd;
            int shape =
                op < 21 ? op - 15
                : op < 24 ? 0
                : op < 27 ? 1
                : (op - 23) / 2;
            count = shape < 4 ? 16 >> shape : 8 >> shape - 3;
            return shape < 3 ? Type.I32 : (ValType)(Type.I32 - (shape - 2));
        }

        public static long Get(long low, long high, int bits, int lane, bool unsigned)
        {
            int at = lane * bits;
            long x = (at < 64 ? low : high) << 64 - bits - (at & 63);
            return unsigned ? (long)((ulong)x >> 64 - bits) : x >> 64 - bits;
        }

        public static void Put(ref long low, ref long high, int bits, int lane, long x)
        {
            int at = lane * bits;
            long mask = bits < 64 ? (1L << bits) - 1 : -1;
            if (at < 64)
                low = low & ~(mask << at) | (x & mask) << at;
            else
                high = high & ~(mask << at) | (x & mask) << at;
        }

        // The nearest number of so many bits.
        public static long Clamp(long x, int bits, bool unsigned)
        {
            long most = unsigned ? (1L << bits) - 1 : (1L << bits - 1) - 1,
                least = unsigned ? 0 : -most - 1;
            return x < least ? least
                : x > most ? most
                : x;
        }
    }

    partial class Reader
    {
        // Lane: X, or Y when X is the offset of a memory operation, whose alignment is W then.
        int Simd(Module m)
        {
            int op = U();
#if !WASM_NO_RELAXED_SIMD
            // The relaxed operations from 0x100 on may do different things at the edges, one of which is what an old operation does: that one stands here.
            const string relaxed =
                    "\x000E\x00F8\x00F9\x00FC\x00FD\x00A2\x00A5\x00A6\x00AF\x0052\x0052\x0052\x0052\x00E8\x00E9\x00F4\x00F5\x0082\x00B0\x00B2",
                own = "\x00A2\x00A5\x00A6\x00AF\x00B0\x00B2";
            if (op >= 0x100 && op < 0x100 + relaxed.Length)
                op = relaxed[op - 0x100];
            else if (own.IndexOf((char)op) >= 0)
                Fail.Malformed("illegal opcode");
#else
            if (op >= 0x100 && op < 0x114)
                Without("WASM_NO_RELAXED_SIMD");
#endif
            if ((uint)op > 255)
                Fail.Malformed("illegal opcode");
            op += Op.FirstSimd;
            switch (Vector.Signature(op))
            {
                case '-':
                    Fail.Malformed("illegal opcode");
                    break;
                case 'l':
                case 'w':
                    Address(m);
                    W = Y;
                    break;
                case 'm':
                case 'n':
                    Address(m);
                    W = Y;
                    Y = Byte();
                    break;
                case 'c':
                case 'h':
                    W = Fixed(8);
                    High = Fixed(8);
                    break;
                case 'e':
                case 'r':
                    X = Byte();
                    break;
            }
            return op;
        }
    }

#if !WASM_NO_VALIDATOR
    partial class Validator
    {
        void Simd(int op)
        {
            char s = Vector.Signature(op);
            switch (s)
            {
                case 'l':
                case 'w':
                case 'm':
                case 'n':
                    ValType at = Address();
                    if (W > Vector.Access(op))
                        Fail.Invalid("alignment must not be larger than natural");
                    if ((s == 'm' || s == 'n') && Y >= 16 >> Vector.Access(op))
                        Fail.Invalid("invalid lane index");
                    if (s != 'l')
                        Pop(Type.V128);
                    Pop(at);
                    if (s == 'l' || s == 'm')
                        Push(Type.V128);
                    break;
                case 'p':
                case 'e':
                case 'r':
                    {
                        ValType lane = Vector.Lane(op, out int count);
                        if (s != 'p' && X >= count)
                            Fail.Invalid("invalid lane index");
                        if (s != 'e')
                            Pop(lane);
                        if (s != 'p')
                            Pop(Type.V128);
                        Push(s == 'e' ? lane : Type.V128);
                    }
                    break;
                case 'h':
                    if (((W | High) & unchecked((long)0xE0E0E0E0E0E0E0E0)) != 0)
                        Fail.Invalid("invalid lane index");
                    goto case 'b';
                case 'q':
                    Pop(Type.V128);
                    Push(Type.I32);
                    break;
                case 'c':
                    Push(Type.V128);
                    break;
                case 's':
                    Pop(Type.I32);
                    Pop(Type.V128);
                    Push(Type.V128);
                    break;
                case 't':
                    Pop(Type.V128);
                    goto case 'b';
                case 'b':
                    Pop(Type.V128);
                    goto case 'u';
                case 'u':
                    Pop(Type.V128);
                    Push(Type.V128);
                    break;
            }
        }
    }
#endif

    partial class Compiler
    {
        // Whether vectors came up in this function. From then on every copy is of both halves.
        bool wide;

        // An operation that needs more than three numbers: they stand behind it.
        void Pair(int op, int d, int x, int y, int p, int q, int r, int s)
        {
            Emit(op | Op.TwoInstructions, d, x, y);
            More(p, q, r, s);
        }

        void Simd(int op)
        {
            wide = true;
            int d,
                y;
            switch (Vector.Signature(op))
            {
                case 'l':
                case 'w':
                case 'm':
                case 'n':
                    {
                        char kind = Vector.Signature(op);
                        y = kind == 'l' ? 0 : Pop();
                        int at = Pop();
#if !WASM_NO_MEMORIES
                        // The first one takes 16 bytes. Those that make each lane larger take 8.
                        at = Reach(
                            at,
                            kind == 'l' && op == Op.FirstSimd || kind == 'w' ? 16
                                : kind == 'l' && op < Op.FirstSimd + 7 ? 8
                                : 1 << Vector.Access(op)
                        );
#endif
                        d = L + n;
                        if (kind == 'l')
                            Give(op, at, X);
                        else if (kind == 'w')
                            Emit(op, X, at, y);
                        else if (kind == 'm')
                        {
                            Push(d, 0);
                            Pair(op, d, at, X, Op.Nop, 0, y, Y);
                        }
                        else
                            Pair(op, X, at, y, Op.Nop, 0, 0, Y);
#if !WASM_NO_MEMORIES
                        Reached();
#endif
                    }
                    break;
                case 'c':
                    d = L + n;
                    Push(d, 0);
                    Pair(op, d, (int)W, (int)(W >> 32), Op.Nop, 0, (int)High, (int)(High >> 32));
                    break;
                case 'h':
                    y = Pop();

                    {
                        int x = Pop();
                        d = L + n;
                        Push(d, 0);
                        Pair(op, d, x, y, (int)W, (int)(W >> 32), (int)High, (int)(High >> 32));
                    }
                    break;
                case 'e':
                    Give(op, Pop(), X);
                    break;
                case 'r':
                    y = Pop();

                    {
                        int x = Pop();
                        d = L + n;
                        Push(d, 0);
                        Pair(op, d, x, y, Op.Nop, 0, 0, X);
                    }
                    break;
                case 't':
                    {
                        int z = Pop();
                        y = Pop();
                        int x = Pop();
                        d = L + n;
                        Push(d, 0);
                        Pair(op, d, x, y, Op.Nop, 0, z, 0);
                    }
                    break;
                case 'b':
                case 's':
                    y = Pop();
                    Give(op, Pop(), y);
                    break;
                default:
                    Give(op, Pop(), 0);
                    break;
            }
        }
    }

    partial class Store
    {
        long[] high;

        // The upper halves of the registers.
        internal long[] High()
        {
            if (high == null)
            {
                var made = new long[Stack.Length];
                Charge(Ints.Max(0, Stack.Length - Cell.Window - 1024) * 8L, "registers");
                high = made;
            }
            return high;
        }

#if !WASM_NO_PIECES
        void Simd(ref Ins i, int fp, int[][] m, ref Ins more)
#else
        void Simd(ref Ins i, int fp, int[] m, ref Ins more)
#endif
        {
            long[] s = Stack,
                h = High();
            int op = i.Op & ~Op.TwoInstructions;
            switch (op)
            {
                case Op.CopyWide:
                    s[fp + i.D] = s[fp + i.A];
                    h[fp + i.D] = h[fp + i.A];
                    return;
                case Op.CopyRangeWide:
                    Array.Copy(s, fp + i.A, s, fp + i.D, i.B);
                    Array.Copy(h, fp + i.A, h, fp + i.D, i.B);
                    Fuel -= i.B >> 1;
                    return;
                case Op.SelectWide:
                    {
                        int from = fp + ((int)s[fp + more.A] != 0 ? i.A : i.B);
                        s[fp + i.D] = s[from];
                        h[fp + i.D] = h[from];
                    }
                    return;
                case Op.GlobalGetWide:
                    s[fp + i.D] = Globals[i.A];
                    h[fp + i.D] = GlobalsHigh[i.A];
                    return;
                case Op.GlobalSetWide:
                    Globals[i.D] = s[fp + i.A];
                    GlobalsHigh[i.D] = h[fp + i.A];
                    return;
            }
            // Up to 16 lanes, one after the other: some 100 ns.
            Fuel -= 8;
            long low = 0,
                up = 0;
            char kind = Vector.Signature(op);
            int log = Vector.Access(op);
            op -= Op.FirstSimd;
            switch (kind)
            {
                case 'l':
                    {
                        long e = (uint)s[fp + i.A] + (long)(uint)i.B;
                        if (op == 0)
                        {
                            up = Memory.AtLong(m, e + 8);
                            low = Memory.AtLong(m, e);
                            break;
                        }
                        long x = Memory.Get(m, e, 1 << log);
                        if (op < 7)
                            Extend(x, 8 << (op - 1 >> 1), (op & 1) == 0, out low, out up);
                        else if (op < 11)
                            Splat(x, 8 << log, out low, out up);
                        else
                            low = op == 92 ? (uint)x : x;
                    }
                    break;
                case 'w':
                    {
                        long e = (uint)s[fp + i.A] + (long)(uint)i.D;
                        // The last byte exists, or nothing changes.
                        if (Memory.At(m, e + 15) == 0) { }
                        Memory.ToLong(m, e, s[fp + i.B]);
                        Memory.ToLong(m, e + 8, h[fp + i.B]);
                    }
                    return;
                case 'm':
                    low = s[fp + more.A];
                    up = h[fp + more.A];
                    Vector.Put(
                        ref low,
                        ref up,
                        8 << log,
                        more.B,
                        Memory.Get(m, (uint)s[fp + i.A] + (long)(uint)i.B, 1 << log)
                    );
                    break;
                case 'n':
                    Memory.Set(
                        m,
                        (uint)s[fp + i.A] + (long)(uint)i.D,
                        1 << log,
                        Vector.Get(s[fp + i.B], h[fp + i.B], 8 << log, more.B, false)
                    );
                    return;
                case 'c':
                    low = (long)i.B << 32 | (uint)i.A;
                    up = (long)more.B << 32 | (uint)more.A;
                    break;
                default:
                    Compute(op, kind, ref i, fp, ref more, out low, out up);
                    break;
            }
            s[fp + i.D] = low;
            h[fp + i.D] = up;
        }

        static void Splat(long x, int bits, out long low, out long up)
        {
            low = up = 0;
            for (int k = 0; k < 128 / bits; k++)
                Vector.Put(ref low, ref up, bits, k, x);
        }

        // Lanes of 8 bytes, twice as wide.
        static void Extend(long half, int bits, bool unsigned, out long low, out long up)
        {
            low = up = 0;
            for (int k = 0; k < 64 / bits; k++)
                Vector.Put(ref low, ref up, bits * 2, k, Vector.Get(half, 0, bits, k, unsigned));
        }

        void Compute(int op, char kind, ref Ins i, int fp, ref Ins more, out long low, out long up)
        {
            long a = Stack[fp + i.A],
                b = high[fp + i.A],
                c = 0,
                d = 0;
            if (kind == 'b' || kind == 't' || kind == 'h')
            {
                c = Stack[fp + i.B];
                d = high[fp + i.B];
            }
            if (Often(op, a, b, c, d, out low, out up))
                return;
            if (op == 13)
            {
                long want = (long)more.D << 32 | (uint)more.Op,
                    wantUp = (long)more.B << 32 | (uint)more.A;
                for (int k = 0; k < 16; k++)
                {
                    int from = (int)Vector.Get(want, wantUp, 8, k, true);
                    Vector.Put(
                        ref low,
                        ref up,
                        8,
                        k,
                        from < 16 ? Vector.Get(a, b, 8, from, true) : Vector.Get(c, d, 8, from & 15, true)
                    );
                }
                return;
            }
            if (op == 14)
            {
                for (int k = 0; k < 16; k++)
                {
                    int from = (int)Vector.Get(c, d, 8, k, true);
                    Vector.Put(ref low, ref up, 8, k, from < 16 ? Vector.Get(a, b, 8, from, true) : 0);
                }
                return;
            }
            if (op < 21)
            {
                Splat(
                    a,
                    op < 18 ? 8 << op - 15
                        : op == 19 ? 32
                        : 64,
                    out low,
                    out up
                );
                return;
            }
            if (op < 35)
            {
                Vector.Lane(op + Op.FirstSimd, out int count);
                if (kind == 'e')
                {
                    low = Vector.Get(a, b, 128 / count, i.B, op == 22 || op == 25);
                    return;
                }
                low = a;
                up = b;
                Vector.Put(ref low, ref up, 128 / count, more.B, Stack[fp + i.B]);
                return;
            }
            if (op < 65)
            {
                Compare((op - 35) % 10, 8 << (op - 35) / 10, a, b, c, d, out low, out up);
                return;
            }
            switch (op)
            {
                case 77:
                    low = ~a;
                    up = ~b;
                    return;
                case 78:
                    low = a & c;
                    up = b & d;
                    return;
                case 79:
                    low = a & ~c;
                    up = b & ~d;
                    return;
                case 80:
                    low = a | c;
                    up = b | d;
                    return;
                case 81:
                    low = a ^ c;
                    up = b ^ d;
                    return;
                case 82:
                    {
                        long m = Stack[fp + more.A],
                            n = high[fp + more.A];
                        low = a & m | c & ~m;
                        up = b & n | d & ~n;
                    }
                    return;
                case 83:
                    low = (a | b) != 0 ? 1 : 0;
                    return;
#if !WASM_NO_RELAXED_SIMD
                case 162:
                case 165:
                case 166:
                case 175:
                    Multiply(op, a, b, c, d, Stack[fp + more.A], high[fp + more.A], out low, out up);
                    return;
                case 176:
                case 178:
                    Dot(op == 178, a, b, c, d, Stack[fp + more.A], high[fp + more.A], out low, out up);
                    return;
#endif
                case 124:
                case 125:
                case 126:
                case 127:
                    {
                        int bits = op < 126 ? 8 : 16;
                        bool unsigned = (op & 1) != 0;
                        for (int k = 0; k < 64 / bits; k++)
                            Vector.Put(
                                ref low,
                                ref up,
                                bits * 2,
                                k,
                                Vector.Get(a, b, bits, k * 2, unsigned) + Vector.Get(a, b, bits, k * 2 + 1, unsigned)
                            );
                    }
                    return;
            }
            if (op >= 214 && op < 220)
            {
                op -= 214;
                Compare(op < 2 ? op : op * 2 - 2, 64, a, b, c, d, out low, out up);
                return;
            }
            if (op < 96 || op >= 224 || op >= 103 && op < 107 || op == 116 || op == 117 || op == 122 || op == 148)
            {
                Floats(op, a, b, c, d, out low, out up);
                return;
            }
            Whole(op - 96 & 31, 8 << (op - 96 >> 5), a, b, c, d, (int)Stack[fp + i.B], out low, out up);
        }

        // The two lanes of 32 bits in half a vector.
        static long Two(int x, int y)
        {
            return (uint)x | (long)y << 32;
        }

        static long Two(float x, float y)
        {
            return (uint)Bits.Of(x) | Bits.Of(y) << 32;
        }

        // The operations that loops have most, on half a vector at once: up to four times as fast as lane by lane.
        static bool Often(int op, long a, long b, long c, long d, out long low, out long up)
        {
            // The highest bit of each lane, and the lowest one.
            long top = long.MinValue,
                one = 0x0101010101010101;
            switch (op)
            {
                case 110:
                case 113:
                    top = one << 7;
                    break;
                case 142:
                case 145:
                    top = unchecked((long)0x8000800080008000);
                    break;
                case 174:
                case 177:
                    top = unchecked((long)0x8000000080000000);
                    break;
                case 155:
                    one = 0x0001000100010001;
                    break;
            }
            switch (op)
            {
                case 110:
                case 142:
                case 174:
                case 206:
                    low = (a & ~top) + (c & ~top) ^ (a ^ c) & top;
                    up = (b & ~top) + (d & ~top) ^ (b ^ d) & top;
                    return true;
                case 113:
                case 145:
                case 177:
                case 209:
                    low = (a | top) - (c & ~top) ^ (a ^ ~c) & top;
                    up = (b | top) - (d & ~top) ^ (b ^ ~d) & top;
                    return true;
                case 123:
                case 155:
                    low = (a | c) - (long)((ulong)((a ^ c) & ~one) >> 1);
                    up = (b | d) - (long)((ulong)((b ^ d) & ~one) >> 1);
                    return true;
                case 181:
                    low = Two((int)a * (int)c, (int)(a >> 32) * (int)(c >> 32));
                    up = Two((int)b * (int)d, (int)(b >> 32) * (int)(d >> 32));
                    return true;
                case 182:
                    low = Two(Ints.Min((int)a, (int)c), Ints.Min((int)(a >> 32), (int)(c >> 32)));
                    up = Two(Ints.Min((int)b, (int)d), Ints.Min((int)(b >> 32), (int)(d >> 32)));
                    return true;
                case 184:
                    low = Two(Ints.Max((int)a, (int)c), Ints.Max((int)(a >> 32), (int)(c >> 32)));
                    up = Two(Ints.Max((int)b, (int)d), Ints.Max((int)(b >> 32), (int)(d >> 32)));
                    return true;
                case 228:
                    low = Two(
                        (float)(Bits.Float(a) + Bits.Float(c)),
                        (float)(Bits.Float(a >> 32) + Bits.Float(c >> 32))
                    );
                    up = Two(
                        (float)(Bits.Float(b) + Bits.Float(d)),
                        (float)(Bits.Float(b >> 32) + Bits.Float(d >> 32))
                    );
                    return true;
                case 229:
                    low = Two(
                        (float)(Bits.Float(a) - Bits.Float(c)),
                        (float)(Bits.Float(a >> 32) - Bits.Float(c >> 32))
                    );
                    up = Two(
                        (float)(Bits.Float(b) - Bits.Float(d)),
                        (float)(Bits.Float(b >> 32) - Bits.Float(d >> 32))
                    );
                    return true;
                case 230:
                    low = Two(
                        (float)(Bits.Float(a) * Bits.Float(c)),
                        (float)(Bits.Float(a >> 32) * Bits.Float(c >> 32))
                    );
                    up = Two(
                        (float)(Bits.Float(b) * Bits.Float(d)),
                        (float)(Bits.Float(b >> 32) * Bits.Float(d >> 32))
                    );
                    return true;
                case 240:
                    low = Bits.Of(Bits.Double(a) + Bits.Double(c));
                    up = Bits.Of(Bits.Double(b) + Bits.Double(d));
                    return true;
                case 241:
                    low = Bits.Of(Bits.Double(a) - Bits.Double(c));
                    up = Bits.Of(Bits.Double(b) - Bits.Double(d));
                    return true;
                case 242:
                    low = Bits.Of(Bits.Double(a) * Bits.Double(c));
                    up = Bits.Of(Bits.Double(b) * Bits.Double(d));
                    return true;
                default:
                    low = up = 0;
                    return false;
            }
        }

#if !WASM_NO_RELAXED_SIMD
        // Two factors, the first one with the other sign for 165 and 175, and what is added. It rounds twice, which gives the same on each device.
        static void Multiply(int op, long a, long b, long c, long d, long e, long f, out long low, out long up)
        {
            low = up = 0;
            bool small = op < 166,
                minus = op == 165 || op == 175;
            for (int k = 0; k < (small ? 4 : 2); k++)
            {
                int bits = small ? 32 : 64;
                long x = Vector.Get(a, b, bits, k, false),
                    y = Vector.Get(c, d, bits, k, false),
                    z = Vector.Get(e, f, bits, k, false);
                if (small)
                {
                    float r = (float)(Bits.Float(x) * Bits.Float(y));
                    r = (float)((minus ? -r : r) + Bits.Float(z));
                    x = Bits.Of(r);
                }
                else
                {
                    double r = (double)(Bits.Double(x) * Bits.Double(y));
                    r = (double)((minus ? -r : r) + Bits.Double(z));
                    x = Bits.Of(r);
                }
                Vector.Put(ref low, ref up, bits, k, x);
            }
        }

        // Products of 8 bits, two of them added to 16 bits; or four of them to 32 bits, and a number of 32 bits.
        static void Dot(bool wide, long a, long b, long c, long d, long e, long f, out long low, out long up)
        {
            low = up = 0;
            int each = wide ? 4 : 2;
            for (int k = 0; k < 16 / each; k++)
            {
                long sum = wide ? Vector.Get(e, f, 32, k, false) : 0;
                for (int i = k * each; i < (k + 1) * each; i += 2)
                    sum += (short)(
                        Vector.Get(a, b, 8, i, false) * Vector.Get(c, d, 8, i, false)
                        + Vector.Get(a, b, 8, i + 1, false) * Vector.Get(c, d, 8, i + 1, false)
                    );
                Vector.Put(ref low, ref up, each * 8, k, sum);
            }
        }
#endif

        // The kinds are in the order eq ne lt_s lt_u gt_s gt_u le_s le_u ge_s ge_u.
        static void Compare(int kind, int bits, long a, long b, long c, long d, out long low, out long up)
        {
            low = up = 0;
            for (int k = 0; k < 128 / bits; k++)
            {
                bool unsigned = kind > 1 && (kind & 1) != 0;
                long x = Vector.Get(a, b, bits, k, unsigned),
                    y = Vector.Get(c, d, bits, k, unsigned);
                bool yes =
                    kind == 0 ? x == y
                    : kind == 1 ? x != y
                    : kind < 4 ? x < y
                    : kind < 6 ? x > y
                    : kind < 8 ? x <= y
                    : x >= y;
                if (yes)
                    Vector.Put(ref low, ref up, bits, k, -1);
            }
        }

        // Whole numbers. The operations stand in the same order for each width.
        static void Whole(int op, int bits, long a, long b, long c, long d, int count, out long low, out long up)
        {
            low = up = 0;
            int lanes = 128 / bits;
            if (op == 5 || op == 6)
            {
                for (int k = 0; k < lanes; k++)
                {
                    long x =
                        k * 2 < lanes
                            ? Vector.Get(a, b, bits * 2, k, false)
                            : Vector.Get(c, d, bits * 2, k - lanes / 2, false);
                    Vector.Put(ref low, ref up, bits, k, Vector.Clamp(x, bits, op == 6));
                }
                return;
            }
            if (op >= 7 && op <= 10)
            {
                Extend((op & 1) != 0 ? a : b, bits / 2, op > 8, out low, out up);
                return;
            }
            if (op == 3)
                low = 1;
            for (int k = 0; k < lanes; k++)
            {
                long r;
                if (op >= 28 || op == 26)
                {
                    int half = bits / 2,
                        at = op == 26 ? k * 2
                        : (op & 1) != 0 ? k + lanes
                        : k;
                    bool narrow = op >= 30;
                    r = Vector.Get(a, b, half, at, narrow) * Vector.Get(c, d, half, at, narrow);
                    if (op == 26)
                        r += Vector.Get(a, b, half, at + 1, false) * Vector.Get(c, d, half, at + 1, false);
                    Vector.Put(ref low, ref up, bits, k, r);
                    continue;
                }
                bool unsigned =
                    op == 13 || op == 16 || op == 19 || op == 23 || op == 25 || op == 27 || op == 2 && bits == 8;
                long x = Vector.Get(a, b, bits, k, unsigned),
                    y = Vector.Get(c, d, bits, k, unsigned);
                switch (op)
                {
                    case 0:
                        r = x < 0 ? -x : x;
                        break;
                    case 1:
                        r = -x;
                        break;
                    case 2:
                        r = bits == 8 ? Numerics.Ones((ulong)x) : Vector.Clamp(x * y + 0x4000 >> 15, 16, false);
                        break;
                    case 3:
                        if (x == 0)
                            low = 0;
                        continue;
                    case 4:
                        if (x < 0)
                            low |= 1L << k;
                        continue;
                    case 11:
                        r = x << (count & bits - 1);
                        break;
                    case 12:
                        r = x >> (count & bits - 1);
                        break;
                    case 13:
                        r = (long)((ulong)x >> (count & bits - 1));
                        break;
                    case 14:
                        r = x + y;
                        break;
                    case 15:
                    case 16:
                        r = Vector.Clamp(x + y, bits, unsigned);
                        break;
                    case 17:
                        r = x - y;
                        break;
                    case 18:
                    case 19:
                        r = Vector.Clamp(x - y, bits, unsigned);
                        break;
                    case 21:
                        r = x * y;
                        break;
                    case 22:
                    case 23:
                        r = x < y ? x : y;
                        break;
                    case 24:
                    case 25:
                        r = x > y ? x : y;
                        break;
                    default:
                        r = x + y + 1 >> 1;
                        break;
                }
                Vector.Put(ref low, ref up, bits, k, r);
            }
        }

        static void Floats(int op, long a, long b, long c, long d, out long low, out long up)
        {
            low = up = 0;
            switch (op)
            {
                case 94:
                    Vector.Put(ref low, ref up, 32, 0, Bits.Of((float)Bits.Double(a)));
                    Vector.Put(ref low, ref up, 32, 1, Bits.Of((float)Bits.Double(b)));
                    return;
                case 95:
                    low = Bits.Of((double)Bits.Float(a));
                    up = Bits.Of((double)Bits.Float(a >> 32));
                    return;
                case 254:
                    low = Bits.Of((double)(int)a);
                    up = Bits.Of((double)(int)(a >> 32));
                    return;
                case 255:
                    low = Bits.Of((double)(uint)a);
                    up = Bits.Of((double)(uint)(a >> 32));
                    return;
                case 252:
                case 253:
                    Vector.Put(ref low, ref up, 32, 0, Numerics.Whole(Bits.Double(a), op - 252, true));
                    Vector.Put(ref low, ref up, 32, 1, Numerics.Whole(Bits.Double(b), op - 252, true));
                    return;
            }
            bool small = op < 71 || op >= 103 && op < 107 || op >= 224 && op < 236 || op >= 248;
            int bits = small ? 32 : 64;
            for (int k = 0; k < 128 / bits; k++)
            {
                long p = Vector.Get(a, b, bits, k, false),
                    q = Vector.Get(c, d, bits, k, false),
                    r;
                double x = small ? Bits.Float(p) : Bits.Double(p),
                    y = small ? Bits.Float(q) : Bits.Double(q),
                    z;
                if (op < 77)
                {
                    int kind = (op - 65) % 6;
                    bool yes =
                        kind == 0 ? x == y
                        : kind == 1 ? x != y
                        : kind == 2 ? x < y
                        : kind == 3 ? x > y
                        : kind == 4 ? x <= y
                        : x >= y;
                    Vector.Put(ref low, ref up, bits, k, yes ? -1 : 0);
                    continue;
                }
                switch (op >= 224 && op < 248 ? (op - 224) % 12 : op)
                {
                    case 0:
                        Vector.Put(ref low, ref up, bits, k, small ? p & 0x7FFFFFFF : p & long.MaxValue);
                        continue;
                    case 1:
                        Vector.Put(ref low, ref up, bits, k, small ? p ^ 0x80000000 : p ^ long.MinValue);
                        continue;
                    case 10:
                        Vector.Put(ref low, ref up, bits, k, y < x ? q : p);
                        continue;
                    case 11:
                        Vector.Put(ref low, ref up, bits, k, x < y ? q : p);
                        continue;
                    case 248:
                    case 249:
                        Vector.Put(ref low, ref up, bits, k, Numerics.Whole(x, op - 248, true));
                        continue;
                    case 250:
                        Vector.Put(ref low, ref up, bits, k, Bits.Of((float)(int)p));
                        continue;
                    case 251:
                        Vector.Put(ref low, ref up, bits, k, Bits.Of((float)(p & 0xFFFFFFFF)));
                        continue;
                    case 3:
                        z = Math.Sqrt(x);
                        break;
                    case 4:
                        z = x + y;
                        break;
                    case 5:
                        z = x - y;
                        break;
                    case 6:
                        z = x * y;
                        break;
                    case 7:
                        z = x / y;
                        break;
                    case 8:
                        z = Numerics.Min(x, y);
                        break;
                    case 9:
                        z = Numerics.Max(x, y);
                        break;
                    case 103:
                    case 116:
                        z = Math.Ceiling(x);
                        break;
                    case 104:
                    case 117:
                        z = Math.Floor(x);
                        break;
                    case 105:
                    case 122:
                        z = Numerics.Truncate(x);
                        break;
                    default:
                        z = Numerics.Nearest(x);
                        break;
                }
                // A float in double: rounding twice gives the same for these.
                r = small ? Bits.Of((float)z) : Bits.Of(z);
                Vector.Put(ref low, ref up, bits, k, r);
            }
        }
    }
}
#endif
