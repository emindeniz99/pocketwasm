// Times the ways to hold objects of WebAssembly's garbage collection, for docs/objects.md: a small loop over register code as Interpreter.cs has, once for each way. shapes.sh builds and runs it.
//   arrays: a second array of references beside the registers; an object of a module is an object of C# with an array for its numbers and one for its references.
//   fields: the same, but the first four numbers and references are fields of the object.
//   checked: as fields, but the second array is an object[], whose stores .NET checks for their type.
//   heap: registers hold whole numbers; objects live in one int[] of the store with a collector of its own, which marks what is reachable and puts new objects into the gaps.
//   Registers count as references when they look like one. A number of 32 bits and a reference take one word, 64 bits two.
using System;
using System.Diagnostics;

struct I { public int Op, D, A, B; public I(int op, int d, int a, int b) { Op = op; D = d; A = a; B = b; } }
struct Slot { public object O; }
sealed class Kind { public int Depth; public Kind[] Supers; public int Words, Mask, Id; }
abstract class Any { public Kind Kind; }
sealed class S1 : Any { public long[] N; public Slot[] R; }
sealed class S2 : Any { public long N0, N1, N2, N3; public object R0, R1, R2, R3; public long[] N; public Slot[] R; }
sealed class Longs : Any { public long[] Items; }

static class Program
{
	// new: a node of one number and two references, of which A is the first. getn, getr, setn: a field. test: whether it is of kind B. The rest as in the core.
	const int Const = 0, Copy = 1, Add = 2, Less = 3, BrIf = 4, Br = 5, New = 6, GetN = 7, GetR = 8, SetN = 9, Test = 10, BrNull = 11, NewArray = 12, LoadA = 13, StoreA = 14, Ret = 15, CopyR = 16, NullR = 17;

	static readonly Kind Base = new Kind { Depth = 0, Words = 4, Mask = 12, Id = 0 }, Node = new Kind { Depth = 1, Words = 4, Mask = 12, Id = 1 };
	static readonly Kind[] Kinds = { Base, Node };

	static long Arrays(I[] c, long[] s, Slot[] r)
	{
		int pc = 0, fp = 8;
		for (; ; )
		{
			ref I i = ref c[pc++];
			switch (i.Op)
			{
				case Const: s[fp + i.D] = i.A; break;
				case Copy: s[fp + i.D] = s[fp + i.A]; break;
				case CopyR: r[fp + i.D].O = r[fp + i.A].O; break;
				case NullR: r[fp + i.D].O = null; break;
				case Add: s[fp + i.D] = (int)s[fp + i.A] + (int)s[fp + i.B]; break;
				case Less: s[fp + i.D] = (int)s[fp + i.A] < (int)s[fp + i.B] ? 1 : 0; break;
				case BrIf: if ((int)s[fp + i.A] != 0) pc = i.D; break;
				case Br: pc = i.D; break;
				case BrNull: if (r[fp + i.A].O == null) pc = i.D; break;
				case New: { var o = new S1 { Kind = Node, N = new long[1], R = new Slot[2] }; o.N[0] = s[fp + i.B]; o.R[0].O = r[fp + i.A].O; r[fp + i.D].O = o; } break;
				case GetN: s[fp + i.D] = ((S1)r[fp + i.A].O).N[i.B]; break;
				case SetN: ((S1)r[fp + i.A].O).N[i.B] = s[fp + i.D]; break;
				case GetR: r[fp + i.D].O = ((S1)r[fp + i.A].O).R[i.B].O; break;
				case Test: s[fp + i.D] = Is((r[fp + i.A].O as S1)?.Kind, Kinds[i.B]) ? 1 : 0; break;
				case NewArray: r[fp + i.D].O = new Longs { Items = new long[i.A] }; break;
				case LoadA: s[fp + i.D] = ((Longs)r[fp + i.A].O).Items[(int)s[fp + i.B]]; break;
				case StoreA: ((Longs)r[fp + i.A].O).Items[(int)s[fp + i.B]] = s[fp + i.D]; break;
				default: return s[fp + i.A];
			}
		}
	}

	static bool Is(Kind k, Kind want) { return k == want || k != null && k.Depth > want.Depth && k.Supers[want.Depth] == want; }

	static long GetNumber(S2 o, int i) { switch (i) { case 0: return o.N0; case 1: return o.N1; case 2: return o.N2; case 3: return o.N3; default: return o.N[i - 4]; } }
	static void SetNumber(S2 o, int i, long x) { switch (i) { case 0: o.N0 = x; break; case 1: o.N1 = x; break; case 2: o.N2 = x; break; case 3: o.N3 = x; break; default: o.N[i - 4] = x; break; } }
	static object GetObject(S2 o, int i) { switch (i) { case 0: return o.R0; case 1: return o.R1; case 2: return o.R2; case 3: return o.R3; default: return o.R[i - 4].O; } }

	static long Fields(I[] c, long[] s, Slot[] r)
	{
		int pc = 0, fp = 8;
		for (; ; )
		{
			ref I i = ref c[pc++];
			switch (i.Op)
			{
				case Const: s[fp + i.D] = i.A; break;
				case Copy: s[fp + i.D] = s[fp + i.A]; break;
				case CopyR: r[fp + i.D].O = r[fp + i.A].O; break;
				case NullR: r[fp + i.D].O = null; break;
				case Add: s[fp + i.D] = (int)s[fp + i.A] + (int)s[fp + i.B]; break;
				case Less: s[fp + i.D] = (int)s[fp + i.A] < (int)s[fp + i.B] ? 1 : 0; break;
				case BrIf: if ((int)s[fp + i.A] != 0) pc = i.D; break;
				case Br: pc = i.D; break;
				case BrNull: if (r[fp + i.A].O == null) pc = i.D; break;
				case New: r[fp + i.D].O = new S2 { Kind = Node, N0 = s[fp + i.B], R0 = r[fp + i.A].O }; break;
				case GetN: s[fp + i.D] = GetNumber((S2)r[fp + i.A].O, i.B); break;
				case SetN: SetNumber((S2)r[fp + i.A].O, i.B, s[fp + i.D]); break;
				case GetR: r[fp + i.D].O = GetObject((S2)r[fp + i.A].O, i.B); break;
				case Test: s[fp + i.D] = Is((r[fp + i.A].O as S2)?.Kind, Kinds[i.B]) ? 1 : 0; break;
				case NewArray: r[fp + i.D].O = new Longs { Items = new long[i.A] }; break;
				case LoadA: s[fp + i.D] = ((Longs)r[fp + i.A].O).Items[(int)s[fp + i.B]]; break;
				case StoreA: ((Longs)r[fp + i.A].O).Items[(int)s[fp + i.B]] = s[fp + i.D]; break;
				default: return s[fp + i.A];
			}
		}
	}

	static long Checked(I[] c, long[] s, object[] r)
	{
		int pc = 0, fp = 8;
		for (; ; )
		{
			ref I i = ref c[pc++];
			switch (i.Op)
			{
				case Const: s[fp + i.D] = i.A; break;
				case Copy: s[fp + i.D] = s[fp + i.A]; break;
				case CopyR: r[fp + i.D] = r[fp + i.A]; break;
				case NullR: r[fp + i.D] = null; break;
				case Add: s[fp + i.D] = (int)s[fp + i.A] + (int)s[fp + i.B]; break;
				case Less: s[fp + i.D] = (int)s[fp + i.A] < (int)s[fp + i.B] ? 1 : 0; break;
				case BrIf: if ((int)s[fp + i.A] != 0) pc = i.D; break;
				case Br: pc = i.D; break;
				case BrNull: if (r[fp + i.A] == null) pc = i.D; break;
				case New: r[fp + i.D] = new S2 { Kind = Node, N0 = s[fp + i.B], R0 = r[fp + i.A] }; break;
				case GetN: s[fp + i.D] = GetNumber((S2)r[fp + i.A], i.B); break;
				case SetN: SetNumber((S2)r[fp + i.A], i.B, s[fp + i.D]); break;
				case GetR: r[fp + i.D] = GetObject((S2)r[fp + i.A], i.B); break;
				case Test: s[fp + i.D] = Is((r[fp + i.A] as S2)?.Kind, Kinds[i.B]) ? 1 : 0; break;
				case NewArray: r[fp + i.D] = new Longs { Items = new long[i.A] }; break;
				case LoadA: s[fp + i.D] = ((Longs)r[fp + i.A]).Items[(int)s[fp + i.B]]; break;
				case StoreA: ((Longs)r[fp + i.A]).Items[(int)s[fp + i.B]] = s[fp + i.D]; break;
				default: return s[fp + i.A];
			}
		}
	}

	// ---- the heap. An object starts at an even word: its kind, then its fields; an array: its kind and its length. starts: a bit for each two words, whether an object starts there.
	// New objects go into gaps between those that lived at the last collection; gap: from cursor to end.
	static int[] h, starts, marks, work;
	static int cursor, end, live;

	static void Reset() { h = new int[1 << 16]; starts = new int[h.Length >> 6]; marks = new int[h.Length >> 6]; work = new int[1024]; cursor = end = 2; live = 0; }

	static int Words(int p) { return h[p] == 255 ? 2 + h[p + 1] * 2 : Kinds[h[p]].Words; }

	static int Allocate(int words, long[] s)
	{
		words = words + 1 & ~1;
		if (cursor + words > end) Gap(words, s);
		int p = cursor;
		cursor += words;
		starts[p >> 6] |= 1 << (p >> 1);
		return p;
	}

	static void Gap(int words, long[] s)
	{
		for (bool collected = false; ;)
		{
			// The next object behind the gap ends it.
			while (end < h.Length)
			{
				if ((starts[end >> 6] & 1 << (end >> 1)) != 0) { end += Words(end) + 1 & ~1; cursor = end; continue; }
				int k = end >> 6, bits = starts[k] & -1 << (end >> 1);
				while (bits == 0 && ++k < starts.Length) bits = starts[k];
				if (bits == 0) end = h.Length;
				else { int low = 0; while ((bits & 1 << low) == 0) low++; end = k * 64 + low * 2; }
				if (end - cursor >= words) return;
			}
			if (!collected) { Collect(s); collected = true; }
			if (live + words > h.Length / 2)
			{
				int more = Math.Max(h.Length * 2, (live + words) * 2 + 63 & ~63);
				Array.Resize(ref h, more); Array.Resize(ref starts, more >> 6); marks = new int[more >> 6];
			}
			cursor = end = 2;
		}
	}

	static void Mark(int p, ref int n)
	{
		if ((p & 1) != 0 || p <= 0 || p >= h.Length || (starts[p >> 6] & 1 << (p >> 1)) == 0 || (marks[p >> 6] & 1 << (p >> 1)) != 0) return;
		marks[p >> 6] |= 1 << (p >> 1);
		if (n == work.Length) Array.Resize(ref work, n * 2);
		work[n++] = p;
	}

	static void Collect(long[] s)
	{
		int n = 0;
		live = 0;
		for (int i = 0; i < 128; i++) Mark((int)s[i], ref n);
		while (n > 0)
		{
			int p = work[--n];
			live += Words(p) + 1 & ~1;
			if (h[p] == 255) continue;
			int mask = Kinds[h[p]].Mask;
			for (int k = 1; mask >> k != 0; k++) if ((mask >> k & 1) != 0) Mark(h[p + k], ref n);
		}
		int[] old = starts; starts = marks; marks = old;
		Array.Clear(old, 0, old.Length);
	}

	static int Object(long x) { if ((int)x == 0) throw new Exception("null"); return (int)x; }

	static long Heap(I[] c, long[] s)
	{
		int pc = 0, fp = 8;
		for (; ; )
		{
			ref I i = ref c[pc++];
			switch (i.Op)
			{
				case Const: s[fp + i.D] = i.A; break;
				case CopyR: case Copy: s[fp + i.D] = s[fp + i.A]; break;
				case NullR: s[fp + i.D] = 0; break;
				case Add: s[fp + i.D] = (int)s[fp + i.A] + (int)s[fp + i.B]; break;
				case Less: s[fp + i.D] = (int)s[fp + i.A] < (int)s[fp + i.B] ? 1 : 0; break;
				case BrIf: if ((int)s[fp + i.A] != 0) pc = i.D; break;
				case Br: pc = i.D; break;
				case BrNull: if ((int)s[fp + i.A] == 0) pc = i.D; break;
				case New: { int p = Allocate(4, s); h[p] = 1; h[p + 1] = (int)s[fp + i.B]; h[p + 2] = (int)s[fp + i.A]; h[p + 3] = 0; s[fp + i.D] = p; } break;
				case GetN: s[fp + i.D] = h[Object(s[fp + i.A]) + 1 + i.B]; break;
				case SetN: h[Object(s[fp + i.A]) + 1 + i.B] = (int)s[fp + i.D]; break;
				case GetR: s[fp + i.D] = h[Object(s[fp + i.A]) + 2 + i.B]; break;
				case Test: { int p = (int)s[fp + i.A]; s[fp + i.D] = p > 0 && (p & 1) == 0 && Is(Kinds[h[p]], Kinds[i.B]) ? 1 : 0; } break;
				case NewArray: { int p = Allocate(i.A * 2 + 2, s); h[p] = 255; h[p + 1] = i.A; Array.Clear(h, p + 2, i.A * 2); s[fp + i.D] = p; } break;
				case LoadA: { int p = Object(s[fp + i.A]); uint k = (uint)s[fp + i.B]; if (k >= (uint)h[p + 1]) throw new Exception("bounds"); p += 2 + (int)k * 2; s[fp + i.D] = (uint)h[p] | (long)h[p + 1] << 32; } break;
				case StoreA: { int p = Object(s[fp + i.A]); uint k = (uint)s[fp + i.B]; if (k >= (uint)h[p + 1]) throw new Exception("bounds"); p += 2 + (int)k * 2; long x = s[fp + i.D]; h[p] = (int)x; h[p + 1] = (int)(x >> 32); } break;
				default: return s[fp + i.A];
			}
		}
	}

	// ---- programs. Registers: 0 the count of rounds, 1 i, 2 one, 3 the condition, 4 sum, 5 the length of a list, 6 its count; references from 10 on.
	// Makes lists of LENGTH nodes, each forgotten when the next begins; a list of LIVE nodes stays.
	static I[] Make(int rounds, int length, int live)
	{
		return new[] {
			new I(Const, 2, 1, 0), new I(NullR, 11, 0, 0), new I(Const, 1, 0, 0), new I(Const, 0, live, 0),
			new I(New, 11, 11, 1), new I(Add, 1, 1, 2), new I(Less, 3, 1, 0), new I(BrIf, 4, 3, 0),
			new I(Const, 0, rounds, 0), new I(Const, 1, 0, 0), new I(Const, 5, length, 0),
			new I(NullR, 10, 0, 0), new I(Const, 6, 0, 0),
			new I(New, 10, 10, 6), new I(Add, 6, 6, 2), new I(Less, 3, 6, 5), new I(BrIf, 13, 3, 0),
			new I(Add, 1, 1, 2), new I(Less, 3, 1, 0), new I(BrIf, 11, 3, 0),
			new I(GetN, 4, 10, 0), new I(Ret, 0, 4, 0) };
	}

	// Goes through a list and adds its numbers; with test, asks each node for its kind.
	static I[] Walk(int rounds, int length, bool test)
	{
		return new[] {
			new I(Const, 2, 1, 0), new I(NullR, 11, 0, 0), new I(Const, 6, 0, 0), new I(Const, 5, length, 0), new I(Const, 4, 0, 0),
			new I(New, 11, 11, 6), new I(Add, 6, 6, 2), new I(Less, 3, 6, 5), new I(BrIf, 5, 3, 0),
			new I(Const, 0, rounds, 0), new I(Const, 1, 0, 0),
			new I(CopyR, 10, 11, 0),
			new I(BrNull, 18, 10, 0), test ? new I(Test, 7, 10, 0) : new I(GetN, 7, 10, 0), new I(Add, 4, 4, 7), new I(GetR, 10, 10, 0), new I(Br, 12, 0, 0), new I(Br, 12, 0, 0),
			new I(Add, 1, 1, 2), new I(Less, 3, 1, 0), new I(BrIf, 11, 3, 0), new I(Ret, 0, 4, 0) };
	}

	static I[] Array_(int rounds, int length)
	{
		return new[] {
			new I(Const, 2, 1, 0), new I(NewArray, 11, length, 0), new I(Const, 5, length, 0), new I(Const, 4, 0, 0), new I(Const, 0, rounds, 0), new I(Const, 1, 0, 0),
			new I(Const, 6, 0, 0),
			new I(LoadA, 7, 11, 6), new I(Add, 7, 7, 6), new I(StoreA, 7, 11, 6), new I(Add, 4, 4, 7), new I(Add, 6, 6, 2), new I(Less, 3, 6, 5), new I(BrIf, 7, 3, 0),
			new I(Add, 1, 1, 2), new I(Less, 3, 1, 0), new I(BrIf, 6, 3, 0), new I(Ret, 0, 4, 0) };
	}

	static int Main(string[] a)
	{
		Node.Supers = new[] { Base, Node }; Base.Supers = new[] { Base };
		var programs = new (string, I[], double)[] {
			("new", Make(2000, 1000, 1), 2e6), ("new, 300,000 live", Make(2000, 1000, 300000), 2.3e6), ("walk", Walk(5000, 1000, false), 5e6), ("test", Walk(5000, 1000, true), 5e6), ("array", Array_(5000, 1000), 5e6) };
		int stack = 1 << 17;
		foreach (string way in new[] { "arrays", "fields", "checked", "heap" })
			foreach (var p in programs)
			{
				double best = 1e9; long result = 0;
				for (int round = 0; round < 5; round++)
				{
					var s = new long[stack]; var r = way == "arrays" || way == "fields" ? new Slot[stack] : null; var o = way == "checked" ? new object[stack] : null;
					Reset(); GC.Collect();
					var w = Stopwatch.StartNew();
					result = way == "arrays" ? Arrays(p.Item2, s, r) : way == "fields" ? Fields(p.Item2, s, r) : way == "checked" ? Checked(p.Item2, s, o) : Heap(p.Item2, s);
					best = Math.Min(best, w.Elapsed.TotalMilliseconds);
				}
				Console.WriteLine(way + "\t" + p.Item1 + "\t" + (best * 1e6 / p.Item3).ToString("F1") + " ns\t" + result);
			}
		// What an object takes.
		foreach (string way in new[] { "arrays", "fields" })
		{
			var keep = new object[200000]; GC.Collect(); long before = GC.GetTotalMemory(true);
			for (int i = 0; i < keep.Length; i++) keep[i] = way == "arrays" ? (object)new S1 { N = new long[1], R = new Slot[2] } : new S2();
			Console.WriteLine(way + "\tbytes for each\t" + (GC.GetTotalMemory(true) - before) / keep.Length + "\t" + keep.Length);
		}
		// How long a collection takes with so many objects alive, in a list whose nodes stand in a row and in one whose nodes stand anywhere.
		foreach (int count in new[] { 10000, 300000 })
			foreach (bool row in new[] { true, false })
			{
				var order = new int[count];
				for (int i = 0; i < count; i++) order[i] = i;
				var random = new Random(1);
				for (int i = count - 1; i > 0 && !row; i--) { int k = random.Next(i + 1), x = order[i]; order[i] = order[k]; order[k] = x; }
				var nodes = new S2[count]; var numbers = new int[count];
				for (int i = 0; i < count; i++) nodes[i] = new S2 { Kind = Node };
				for (int i = 1; i < count; i++) nodes[order[i - 1]].R0 = nodes[order[i]];
				var root = nodes[order[0]]; nodes = null;
				Reset(); var s = new long[stack]; s[0] = 0;
				for (int i = 0; i < count; i++) { int p = Allocate(4, s); h[p] = 1; h[p + 2] = i > 0 ? numbers[i - 1] : 0; numbers[i] = p; s[0] = p; }
				for (int i = 1; i < count; i++) h[numbers[order[i - 1]] + 2] = numbers[order[i]];
				h[numbers[order[count - 1]] + 2] = 0; s[0] = numbers[order[0]]; numbers = null;
				GC.Collect();
				double own = 1e9, theirs = 1e9;
				for (int k = 0; k < 7; k++)
				{
					var w = Stopwatch.StartNew(); Collect(s); own = Math.Min(own, w.Elapsed.TotalMilliseconds);
					w.Restart(); GC.Collect(); theirs = Math.Min(theirs, w.Elapsed.TotalMilliseconds);
				}
				Console.WriteLine("a collection, " + count + " alive, " + (row ? "in a row" : "anywhere") + ": heap " + own.ToString("F2") + " ms, IL2CPP's collector " + theirs.ToString("F2") + " ms" + (root.R0 == null || live == 0 ? "?" : ""));
				root = null;
			}
		return 0;
	}
}
