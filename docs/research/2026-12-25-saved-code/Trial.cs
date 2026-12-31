using System.Collections.Generic;
namespace PocketWasm
{
	public static class Trial
	{
		internal sealed class One { public byte[] Code; public int At, Length, Locals, Frame, Cost; public Region[] Regions; public bool Wide; }
		public static bool Read, Write, Honest;
		public static byte[] File;
		public static void WriteFile(string path)
		{
			int n = 4; foreach (One k in Kept.Values) { k.At = n; n += k.Length; }
			var b = new byte[n]; foreach (One k in Kept.Values) k.Code.CopyTo(b, k.At);
			System.BitConverter.GetBytes(Reader.Sum(b, 0)).CopyTo(b, 0); System.IO.File.WriteAllBytes(path, b);
		}
		public static int Sum(byte[] b) { return Reader.Sum(b, b.Length); }
		public static int Wrong, Shown;
		// What each operation has: 1, 2, 4: D, A, B are registers. 8: D is a jump, whose target has to be a Loop when it goes back. 16: D is a function, 32: a global.
		static readonly byte[] kinds = Make();
		static byte[] Make()
		{
			var r = new byte[0x800];
			for (int i = 0; i < r.Length; i++) r[i] = 7;
			for (int i = 0x28; i < 0x36; i++) r[i] = 3;
			for (int i = 0x36; i < 0x3F; i++) r[i] = 6;
			foreach (int i in new[] { 0, 1, 3 }) r[i] = 0;
			r[0x0C] = 8; r[0x0D] = r[0x05] = 10; r[0x0E] = 2; r[0x0F] = 2; r[0x10] = 18; r[0x11] = 6; r[0x20] = 3; r[0x21] = 3; r[0x41] = 1; r[0x23] = 1; r[0x24] = 34; r[0x3F] = 1; r[0x40] = 3; r[0x26] = 6; r[0x25] = 3;
			for (int i = 0x120; i < 0x12A; i++) r[i] = 14;
			for (int i = 0x12A; i < 0x134; i++) r[i] = 10;
			for (int i = 0x134; i < 0x139; i++) r[i] = 3;
			for (int i = 0x108; i < 0x112; i++) r[i] = 0;
			return r;
		}
		internal static void Check(Ins[] c, int frame, int globals, int functions)
		{
			byte[] kinds = Trial.kinds; bool good = true; int h = 0;
			for (int i = 0; i < c.Length; i++)
			{
				ref Ins x = ref c[i];
				h = (h ^ x.Op ^ x.D << 9) * 0x01000193 + (x.A ^ x.B << 16) * 0x5bd1e995;
				int k = kinds[x.Op & 0x7FF];
				if ((k & 1) != 0 && (uint)x.D >= (uint)frame) good = false;
				if ((k & 2) != 0 && (uint)x.A >= (uint)frame) good = false;
				if ((k & 4) != 0 && (uint)x.B >= (uint)frame) good = false;
				if ((k & 56) != 0)
				{
					if ((k & 8) != 0 && ((uint)x.D >= (uint)c.Length || x.D <= i && c[x.D].Op != Op.Loop)) good = false;
					if ((k & 16) != 0 && (uint)x.D >= (uint)functions) good = false;
					if ((k & 32) != 0 && (uint)x.D >= (uint)globals) good = false;
				}
			}
			if (!good) Wrong++; Shown ^= h;
		}
		public static long Ticks, Count, Ins, Bytes;
		internal static readonly Dictionary<int, One> Kept = new Dictionary<int, One>();
		public static void Clear() { Kept.Clear(); }
		public static void Zero() { Ticks = Count = Ins = Bytes = 0; }
	}
}
