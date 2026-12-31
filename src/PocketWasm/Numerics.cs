using System;

namespace PocketWasm
{
    // What C# has no operator for, or another result than WebAssembly.
    static class Numerics
    {
        public static double Min(double x, double y)
        {
            return double.IsNaN(x) || double.IsNaN(y) ? double.NaN
                : x == y ? (Bits.Of(x) < 0 ? x : y)
                : x < y ? x
                : y;
        }

        public static double Max(double x, double y)
        {
            return double.IsNaN(x) || double.IsNaN(y) ? double.NaN
                : x == y ? (Bits.Of(x) < 0 ? y : x)
                : x > y ? x
                : y;
        }

        // The nearest whole number, the even one of two. Math.Round of Unity's il2cpp gives 0 for -0, 1 for the number just below 0.5 and other numbers for large ones.
        public static double Nearest(double x)
        {
            const double large = 4503599627370496.0; // 2^52: from here on all are whole, and adding it to less rounds
            double most = Math.Abs(x);
            if (!(most < large))
                return Quiet(x);
            most = most + large - large;
            return Bits.Of(x) < 0 ? -most : most;
        }

        // Math.Truncate of il2cpp calls modf of the system. That of iOS and Android gives a NaN back as it is.
        public static double Truncate(double x)
        {
            return Quiet(Math.Truncate(x));
        }

        // Any calculation makes a signalling NaN a quiet one, but x + 0.0 is no calculation for clang where it knows that x is not 0.
        public static double Quiet(double x)
        {
            return double.IsNaN(x) ? Bits.Double(Bits.Of(x) | 0x8000000000000) : x;
        }

        public static int LeadingZeros(ulong x)
        {
            if (x == 0)
                return 64;
            int r = 0;
            for (int s = 32; s > 0; s >>= 1)
                if (x >> (64 - s) == 0)
                {
                    r += s;
                    x <<= s;
                }
            return r;
        }

        public static int TrailingZeros(ulong x)
        {
            return x == 0 ? 64 : 63 - LeadingZeros(x & (~x + 1));
        }

        public static int Ones(ulong x)
        {
            x -= x >> 1 & 0x5555555555555555;
            x = (x & 0x3333333333333333) + (x >> 2 & 0x3333333333333333);
            return (int)((x + (x >> 4) & 0x0F0F0F0F0F0F0F0F) * 0x0101010101010101 >> 56);
        }

        // From 64 bits without sign. C#'s own conversion goes over double, and rounds twice for a float.
        public static float ToFloat(long x)
        {
            return x >= 0 ? (float)x : (float)(x >> 1 & long.MaxValue | x & 1) * 2f;
        }

        public static double ToDouble(long x)
        {
            return x >= 0 ? (double)x : (double)(x >> 1 & long.MaxValue | x & 1) * 2.0;
        }

        // The whole number of x. kind: 0 and 1 for 32 bits with and without sign, 2 and 3 for 64.
        public static long Whole(double x, int kind, bool saturate)
        {
            double low =
                kind == 0 ? -2147483649.0
                : kind == 2 ? -9223372036854777856.0
                : -1.0;
            double high =
                kind == 0 ? 2147483648.0
                : kind == 1 ? 4294967296.0
                : kind == 2 ? 9223372036854775808.0
                : 18446744073709551616.0;
            if (x > low && x < high)
            {
                if (x >= 9223372036854775808.0)
                    return (long)(x - 9223372036854775808.0) ^ long.MinValue;
                return (long)x;
            }
            if (!saturate)
                Fail.Trap(double.IsNaN(x) ? "invalid conversion to integer" : "integer overflow");
            if (double.IsNaN(x))
                return 0;
            if (x < 0)
                return kind == 0 ? int.MinValue
                    : kind == 2 ? long.MinValue
                    : 0;
            return kind == 0 ? int.MaxValue
                : kind == 2 ? long.MaxValue
                : -1;
        }

        // All eight divisions: 32 bits from 0x6D on, 64 bits from 0x7F on; quotient and remainder, with sign and without.
        public static long Divide(int op, long x, long y)
        {
            bool small = op < 0x7F;
            op -= small ? 0x6D : 0x7F;
            if ((op & 1) != 0)
            {
                if (small)
                {
                    x = (uint)x;
                    y = (uint)y;
                }
            }
            else if (small)
            {
                x = (int)x;
                y = (int)y;
            }
            if (y == 0)
                Fail.Trap("integer divide by zero");
            if (op == 1)
            {
                ulong q = (ulong)x / (ulong)y;
                return (long)q;
            }
            if (op == 3)
            {
                ulong q = (ulong)x % (ulong)y;
                return (long)q;
            }
            if (y == -1)
            {
                if (op == 2)
                    return 0;
                if (x == (small ? int.MinValue : long.MinValue))
                    Fail.Trap("integer overflow");
                return -x;
            }
            return op == 0 ? x / y : x % y;
        }

        // Operations that few programs need often. An operation of one operand gets anything as y.
        public static long Rare(long cell, long x, long y)
        {
            int op = (byte)cell;
            // The conversions that saturate stand in the order: to 32 bits of a float, of a double, to 64 bits of a float, of a double; each with sign and without.
            if (op >= Op.Saturated)
                return Whole((op & 2) == 0 ? Bits.Float(x) : Bits.Double(x), (op & 4) >> 1 | op & 1, true);
            switch (op)
            {
                case 0x67:
                    return LeadingZeros((uint)x) - 32;
                case 0x68:
                    return TrailingZeros((uint)x | 1UL << 32);
                case 0x69:
                    return Ones((uint)x);
                case 0x79:
                    return LeadingZeros((ulong)x);
                case 0x7A:
                    return TrailingZeros((ulong)x);
                case 0x7B:
                    return Ones((ulong)x);
                case 0x6D:
                case 0x6E:
                case 0x6F:
                case 0x70:
                case 0x7F:
                case 0x80:
                case 0x81:
                case 0x82:
                    return Divide(op, x, y);
                case 0x78:
                {
                    uint u = (uint)x;
                    int k = (int)y & 31;
                    return (int)(u >> k | u << (32 - k & 31));
                }
                case 0x8A:
                {
                    ulong u = (ulong)x;
                    int k = (int)y & 63;
                    return (long)(u >> k | u << (64 - k & 63));
                }
                case 0x98:
                    return (int)x & int.MaxValue | (int)y & int.MinValue;
                case 0xA6:
                    return x & long.MaxValue | y & long.MinValue;
                case 0xA8:
                case 0xA9:
                    return Whole(Bits.Float(x), op - 0xA8, false);
                case 0xAA:
                case 0xAB:
                    return Whole(Bits.Double(x), op - 0xAA, false);
                case 0xAE:
                case 0xAF:
                    return Whole(Bits.Float(x), op - 0xAC, false);
                case 0xB0:
                case 0xB1:
                    return Whole(Bits.Double(x), op - 0xAE, false);
                case 0xB4:
                    return Bits.Of((float)x);
                case 0xB5:
                    return Bits.Of(ToFloat(x));
                case 0xB9:
                    return Bits.Of((double)x);
                case 0xBA:
                    return Bits.Of(ToDouble(x));
            }
            // What is left gives a whole number or one of its operands, which is the same in float and in double.
            bool small = op < 0x99;
            double p = small ? Bits.Float(x) : Bits.Double(x),
                q = small ? Bits.Float(y) : Bits.Double(y);
            switch (small ? op : op - 0x0E)
            {
                case 0x8D:
                    p = Math.Ceiling(p);
                    break;
                case 0x8E:
                    p = Math.Floor(p);
                    break;
                case 0x8F:
                    p = Truncate(p);
                    break;
                case 0x90:
                    p = Nearest(p);
                    break;
                case 0x96:
                    p = Min(p, q);
                    break;
                default:
                    p = Max(p, q);
                    break;
            }
            return small ? Bits.Of((float)p) : Bits.Of(p);
        }
    }

    // Math of .NET has static fields, so il2cpp asks at each call of Math.Min whether they are there. These are smaller and faster.
    static class Ints
    {
        public static int Min(int a, int b)
        {
            return a < b ? a : b;
        }

        public static int Max(int a, int b)
        {
            return a > b ? a : b;
        }

        public static long Min(long a, long b)
        {
            return a < b ? a : b;
        }

        public static long Max(long a, long b)
        {
            return a > b ? a : b;
        }
    }
}
