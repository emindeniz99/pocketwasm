using System;

namespace WasmCore
{
	// What C# has no operator for, or another result than WebAssembly.
	static class Numerics
	{
		public static double Min(double x, double y) { return double.IsNaN(x) || double.IsNaN(y) ? double.NaN : x == y ? (Bits.Of(x) < 0 ? x : y) : x < y ? x : y; }
		public static double Max(double x, double y) { return double.IsNaN(x) || double.IsNaN(y) ? double.NaN : x == y ? (Bits.Of(x) < 0 ? y : x) : x > y ? x : y; }

		// The nearest whole number, the even one of two. Math.Round of Unity's il2cpp gives 0 for -0, 1 for the number just below 0.5 and other numbers for large ones.
		public static double Nearest(double x)
		{
			const double large = 4503599627370496.0; // 2^52: from here on all are whole, and adding it to less rounds
			double most = Math.Abs(x);
			if (!(most < large)) return x + 0.0;
			most = most + large - large;
			return Bits.Of(x) < 0 ? -most : most;
		}

		public static int LeadingZeros(ulong x)
		{
			if (x == 0) return 64;
			int r = 0;
			for (int s = 32; s > 0; s >>= 1) if (x >> (64 - s) == 0) { r += s; x <<= s; }
			return r;
		}

		public static int TrailingZeros(ulong x) { return x == 0 ? 64 : 63 - LeadingZeros(x & (~x + 1)); }

		public static int Ones(ulong x)
		{
			x -= x >> 1 & 0x5555555555555555;
			x = (x & 0x3333333333333333) + (x >> 2 & 0x3333333333333333);
			return (int)((x + (x >> 4) & 0x0F0F0F0F0F0F0F0F) * 0x0101010101010101 >> 56);
		}

		// From 64 bits without sign. C#'s own conversion goes over double, and rounds twice for a float.
		public static float ToFloat(long x) { return x >= 0 ? (float)x : (float)(x >> 1 & long.MaxValue | x & 1) * 2f; }
		public static double ToDouble(long x) { return x >= 0 ? (double)x : (double)(x >> 1 & long.MaxValue | x & 1) * 2.0; }

		// The whole number of x. kind: 0 and 1 for 32 bits with and without sign, 2 and 3 for 64.
		public static long Whole(double x, int kind, bool saturate)
		{
			double low = kind == 0 ? -2147483649.0 : kind == 2 ? -9223372036854777856.0 : -1.0;
			double high = kind == 0 ? 2147483648.0 : kind == 1 ? 4294967296.0 : kind == 2 ? 9223372036854775808.0 : 18446744073709551616.0;
			if (x > low && x < high)
			{
				if (x >= 9223372036854775808.0) return (long)(x - 9223372036854775808.0) ^ long.MinValue;
				return (long)x;
			}
			if (!saturate) Fail.Trap(double.IsNaN(x) ? "invalid conversion to integer" : "integer overflow");
			if (double.IsNaN(x)) return 0;
			if (x < 0) return kind == 0 ? int.MinValue : kind == 2 ? long.MinValue : 0;
			return kind == 0 ? int.MaxValue : kind == 2 ? long.MaxValue : -1;
		}

		// All eight divisions: 32 bits from 0x6D on, 64 bits from 0x7F on; quotient and remainder, with sign and without.
		public static long Divide(int op, long x, long y)
		{
			bool small = op < 0x7F;
			op -= small ? 0x6D : 0x7F;
			if ((op & 1) != 0) { if (small) { x = (uint)x; y = (uint)y; } }
			else if (small) { x = (int)x; y = (int)y; }
			if (y == 0) Fail.Trap("integer divide by zero");
			if (op == 1) { ulong q = (ulong)x / (ulong)y; return (long)q; }
			if (op == 3) { ulong q = (ulong)x % (ulong)y; return (long)q; }
			if (y == -1)
			{
				if (op == 2) return 0;
				if (x == (small ? int.MinValue : long.MinValue)) Fail.Trap("integer overflow");
				return -x;
			}
			return op == 0 ? x / y : x % y;
		}

		// ---- memory, where the bytes are not in one word. e: the place of the first byte. The highest word comes first, so that nothing changes when it does not exist.

		public static int Load(int[] m, long e)
		{
			int at = (int)(e >> 2), k = (int)e << 3 & 31;
			if (k == 0) return m[at];
			uint high = (uint)m[at + 1];
			return (int)((uint)m[at] >> k | high << 32 - k);
		}

		public static long LoadLong(int[] m, long e)
		{
			long high = Load(m, e + 4);
			return high << 32 | (uint)Load(m, e);
		}

		// Two bytes, the second one in the next word.
		public static int LoadShort(int[] m, long e)
		{
			int at = (int)(e >> 2);
			return m[at + 1] << 8 & 0xFF00 | (int)((uint)m[at] >> 24);
		}

		public static void Store(int[] m, long e, int x)
		{
			int at = (int)(e >> 2), k = (int)e << 3 & 31;
			if (k == 0) { m[at] = x; return; }
			int above = -1 << k;
			m[at + 1] = m[at + 1] & above | (int)((uint)x >> 32 - k);
			m[at] = m[at] & ~above | x << k;
		}

		public static void StoreLong(int[] m, long e, long x)
		{
			// The last byte exists, or nothing changes.
			if (m[(int)(e + 7 >> 2)] == 0) { }
			Store(m, e, (int)x);
			Store(m, e + 4, (int)(x >> 32));
		}

		public static void StoreShort(int[] m, long e, int x)
		{
			int at = (int)(e >> 2);
			m[at + 1] = m[at + 1] & ~0xFF | x >> 8 & 0xFF;
			m[at] = m[at] & 0xFFFFFF | x << 24;
		}
	}
}
