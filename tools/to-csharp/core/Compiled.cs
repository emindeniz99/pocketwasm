using System;
using System.Runtime.CompilerServices;

namespace Unity.IL2CPP.CompilerServices
{
	// il2cpp looks for an attribute with this name. Everything that compiled code reads through was looked at when the instance was made, so it is never null.
	enum Option { NullChecks = 1, ArrayBoundsChecks = 2, DivideByZeroChecks = 3 }

	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
	sealed class Il2CppSetOptionAttribute : Attribute
	{
		public Option Option { get; }
		public object Value { get; }
		public Il2CppSetOptionAttribute(Option option, object value) { Option = option; Value = value; }
	}
}

namespace WasmCore
{
	/// <summary>Functions of a module that tools/to-csharp wrote as C#. One object for each instance.</summary>
	public abstract class Compiled
	{
		internal readonly Store S;
		internal readonly Instance I;
		internal readonly Memory M;
		// The number in the store of function 0 and of global 0, if the module did not import any.
		internal readonly int F0, G0;
		// How many results of a function there are at most.
		internal readonly int Most;

		// shapes: for each function of the module itself 0, or 1 and the number of its type when something outside of the compiled code can call it.
		internal Compiled(Instance instance, string shapes, int most)
		{
			I = instance; S = instance.Store; M = instance.Main; Most = most;
			Extern[] functions = I.Items[0], globals = I.Items[3];
			int f = I.Module.Imported[0], g = I.Module.Imported[3];
			if (f < functions.Length) F0 = functions[f].Address - f;
			if (g < globals.Length) G0 = globals[g].Address - g;
			for (int i = 0; i < shapes.Length; i++)
			{
				if (shapes[i] == 0) continue;
				var one = (Function)functions[f + i];
				one.Native = this; one.Shape = shapes[i] - 1; one.Host = Store.Native;
			}
		}

		// Calls a function with the arguments that stand in the registers from at on. Its first result goes there, the others to those from Top on.
		internal abstract void Enter(int shape, int address, int at, int o);

		internal Function Import(int i) { return (Function)I.Items[0][i]; }
		internal Table Table(int i) { return I.Table(i); }
		internal int GlobalAt(int i) { return I.Items[3][i].Address; }
		internal int TypeId(int i) { return I.Types[i].Id; }

		// For the file that the functions were made from, and no other: with it, instances of the module use them.
		internal static bool Use(Module module, int length, ulong sum, Func<Instance, Compiled> make)
		{
			if (module.Bytes.Length != length || Sum(module.Bytes) != sum) return false;
			module.Native = make;
			return true;
		}

		// Against mistakes, not against attacks: a module that has the sum of another one gets wrong results, and nothing worse.
		internal static ulong Sum(byte[] bytes)
		{
			ulong h = 0xCBF29CE484222325;
			foreach (byte b in bytes) h = (h ^ b) * 0x100000001B3;
			return h;
		}
	}

#if WASM_EXCEPTIONS
	// An exception of a module on its way through compiled functions, which lie on the stack of C#.
	sealed class Passing : Exception
	{
		public readonly Thrown Thrown;
		public Passing(Thrown thrown) { Thrown = thrown; }
	}
#endif

	public sealed partial class Store
	{
		// Stands in Function.Host of a compiled function, so that the interpreter has to ask only once.
		internal static readonly HostFunction Native = call => 0;

		// About how many bytes of the thread's stack compiled functions may still take. They hand the number on from call to call; here it stands while something else runs.
		int room;
		// What a change between compiled and interpreted code or C# takes: 576 bytes of clang on x64, by bench/stack.py.
		const int Change = 768;
		// No function takes less, so as many calls fit as Limits.Depth says.
		internal const int Least = 128;

		internal int Top { get { return top; } }

		int Room() { return (int)Math.Min(limits.NativeStack, limits.Depth * (long)Least); }

		[MethodImpl(MethodImplOptions.NoInlining)] internal void Deep() { Fail.Limit("call stack exhausted"); }
		[MethodImpl(MethodImplOptions.NoInlining)] internal void Dry() { Fail.Limit("out of fuel"); }
		[MethodImpl(MethodImplOptions.NoInlining)] internal void Unreachable() { Fail.Trap("unreachable"); }

		// From outside into a compiled function.
		void Enter(Function f, int at)
		{
			int was = room, results = f.Type.Results.Length, end = at + Math.Max(f.Type.Params.Length, results);
			if (end + f.Native.Most + 3 >= Stack.Length || room < Change) Deep();
			top = end;
			f.Native.Enter(f.Shape, f.Address, at, room - Change);
			for (int i = 1; i < results; i++) Stack[at + i] = Stack[end + i];
			room = was;
		}

#if WASM_EXCEPTIONS
		// The same as CallHost, for the interpreter: an exception of a module that came through compiled code goes on in it.
		Thrown CallOutside(Function f, int at, Instance caller)
		{
			int was = room;
			try { CallHost(f, at, caller); return null; }
			catch (Passing e) { room = was; return e.Thrown; }
		}
#endif

		// From a compiled function to a function that is not: the arguments stand in the registers from Top on, and the results go there.
		internal void Out(Function f, int o, Instance home)
		{
			int at = top;
			if ((room = o - Change) < 0) Deep();
			if (f.Host != null) CallHost(f, at, home); else Run(f, at);
			top = at;
		}

		// The registers for so many arguments or results.
		internal long[] Registers(int count)
		{
			if (top + count >= Stack.Length) Deep();
			return Stack;
		}

		// ---- operations that few functions need

		internal int Item(Table table, int i)
		{
			int[] items = table.Items;
			if ((uint)i >= (uint)items.Length) Fail.Trap("undefined element");
			return items[i];
		}

		internal Function Callee(int address, int type)
		{
			Function f = Functions[address];
			if (f == null) Fail.Trap("uninitialized element");
			if (f.TypeId != type) Fail.Trap("indirect call type mismatch");
			return f;
		}

		internal int Get(Table table, int i) { return table.Items[Element((uint)i, table.Items)]; }
		internal void Set(Table table, int i, int value) { table.Items[Element((uint)i, table.Items)] = value; }
		internal int Grow(Memory memory, int pages) { return (int)Grow(memory, (uint)pages); }

		internal int Bulk(int op, int x, int y, int p, int q, int r, Instance home)
		{
			long[] s = Registers(3);
			s[top] = p; s[top + 1] = q; s[top + 2] = r;
			Range(op, x, top, y, home);
			return (int)s[top];
		}
	}

#if WASM_PROFILE
	// Which functions are worth compiling: play the game with this, and give the list to to-csharp.
	public sealed partial class Store
	{
		Function counted;
		long before;

		void Count(Function f, long left)
		{
			if (counted != null) counted.Steps += before - left;
			counted = f; before = left;
			if (f != null) f.Steps += 10;
		}
	}

	public sealed partial class Instance
	{
		/// <summary>For each function that ran interpreted a line: its number in the module, and about how many steps ran in it.</summary>
		public string Profile()
		{
			var r = new System.Text.StringBuilder();
			for (int i = Module.Imported[0]; i < Items[0].Length; i++) { long n = ((Function)Items[0][i]).Steps; if (n > 0) r.Append(i).Append(' ').Append(n).Append('\n'); }
			return r.ToString();
		}
	}
#endif

	// What compiled functions do at each step. il2cpp writes these in the place where they are used.
	[Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
	static class N
	{
		const MethodImplOptions Inline = MethodImplOptions.AggressiveInlining;

		// ---- memory, as the interpreter does it. a: the place, o: the offset.
		[MethodImpl(Inline)] public static int L(int[] m, int a, uint o) { long e = (uint)a + (long)o; return (e & 3) == 0 ? m[(int)(e >> 2)] : Load(m, e); }
		[MethodImpl(Inline)] public static long LL(int[] m, int a, uint o)
		{
			long e = (uint)a + (long)o;
			if ((e & 3) != 0) return LoadLong(m, e);
			int k = (int)(e >> 2);
			return (uint)m[k] | (long)m[k + 1] << 32;
		}
		[MethodImpl(Inline)] public static int B(int[] m, int a, uint o) { long e = (uint)a + (long)o; return (byte)(m[(int)(e >> 2)] >> ((int)e << 3)); }
		[MethodImpl(Inline)] public static int SB(int[] m, int a, uint o) { long e = (uint)a + (long)o; return (sbyte)(m[(int)(e >> 2)] >> ((int)e << 3)); }
		[MethodImpl(Inline)] public static int H(int[] m, int a, uint o) { long e = (uint)a + (long)o; return (ushort)((e & 3) == 3 ? LoadShort(m, e) : m[(int)(e >> 2)] >> ((int)e << 3)); }
		[MethodImpl(Inline)] public static int SH(int[] m, int a, uint o) { long e = (uint)a + (long)o; return (short)((e & 3) == 3 ? LoadShort(m, e) : m[(int)(e >> 2)] >> ((int)e << 3)); }

		[MethodImpl(Inline)] public static void PL(int[] m, int a, uint o, int x) { long e = (uint)a + (long)o; if ((e & 3) == 0) m[(int)(e >> 2)] = x; else Store(m, e, x); }
		[MethodImpl(Inline)] public static void PLL(int[] m, int a, uint o, long x)
		{
			long e = (uint)a + (long)o;
			if ((e & 3) != 0) { StoreLong(m, e, x); return; }
			int k = (int)(e >> 2);
			m[k + 1] = (int)(x >> 32); m[k] = (int)x;
		}
		[MethodImpl(Inline)] public static void PB(int[] m, int a, uint o, int x) { long e = (uint)a + (long)o; int k = (int)e << 3 & 31, i = (int)(e >> 2); m[i] = m[i] & ~(0xFF << k) | (x & 0xFF) << k; }
		[MethodImpl(Inline)] public static void PH(int[] m, int a, uint o, int x)
		{
			long e = (uint)a + (long)o;
			int k = (int)e << 3 & 31, i = (int)(e >> 2);
			if (k == 24) { StoreShort(m, e, x); return; }
			m[i] = m[i] & ~(0xFFFF << k) | (x & 0xFFFF) << k;
		}

		[MethodImpl(MethodImplOptions.NoInlining)] static int Load(int[] m, long e) { return Numerics.Load(m, e); }
		[MethodImpl(MethodImplOptions.NoInlining)] static long LoadLong(int[] m, long e) { return Numerics.LoadLong(m, e); }
		[MethodImpl(MethodImplOptions.NoInlining)] static int LoadShort(int[] m, long e) { return Numerics.LoadShort(m, e); }
		[MethodImpl(MethodImplOptions.NoInlining)] static void Store(int[] m, long e, int x) { Numerics.Store(m, e, x); }
		[MethodImpl(MethodImplOptions.NoInlining)] static void StoreLong(int[] m, long e, long x) { Numerics.StoreLong(m, e, x); }
		[MethodImpl(MethodImplOptions.NoInlining)] static void StoreShort(int[] m, long e, int x) { Numerics.StoreShort(m, e, x); }

		// ---- floating point as bits
		[MethodImpl(Inline)] public static float F(int x) { return BitConverter.Int32BitsToSingle(x); }
		[MethodImpl(Inline)] public static double D(long x) { return BitConverter.Int64BitsToDouble(x); }
		[MethodImpl(Inline)] public static int I(float x) { return BitConverter.SingleToInt32Bits(x); }
		[MethodImpl(Inline)] public static long I(double x) { return BitConverter.DoubleToInt64Bits(x); }

		// ---- whole numbers
		[MethodImpl(MethodImplOptions.NoInlining)] static void Zero() { Fail.Trap("integer divide by zero"); }
		[MethodImpl(MethodImplOptions.NoInlining)] static void Overflow() { Fail.Trap("integer overflow"); }
		[MethodImpl(Inline)] public static int Div(int x, int y) { if (y == 0) { Zero(); return 0; } if (y == -1) { if (x == int.MinValue) Overflow(); return -x; } return x / y; }
		[MethodImpl(Inline)] public static int DivU(int x, int y) { if (y == 0) { Zero(); return 0; } return (int)((uint)x / (uint)y); }
		[MethodImpl(Inline)] public static int Rem(int x, int y) { if (y == 0) { Zero(); return 0; } return y == -1 ? 0 : x % y; }
		[MethodImpl(Inline)] public static int RemU(int x, int y) { if (y == 0) { Zero(); return 0; } return (int)((uint)x % (uint)y); }
		[MethodImpl(Inline)] public static long Div(long x, long y) { if (y == 0) { Zero(); return 0; } if (y == -1) { if (x == long.MinValue) Overflow(); return -x; } return x / y; }
		[MethodImpl(Inline)] public static long DivU(long x, long y) { if (y == 0) { Zero(); return 0; } return (long)((ulong)x / (ulong)y); }
		[MethodImpl(Inline)] public static long Rem(long x, long y) { if (y == 0) { Zero(); return 0; } return y == -1 ? 0 : x % y; }
		[MethodImpl(Inline)] public static long RemU(long x, long y) { if (y == 0) { Zero(); return 0; } return (long)((ulong)x % (ulong)y); }
		[MethodImpl(Inline)] public static int Rotl(int x, int k) { return (int)((uint)x << k | (uint)x >> -k); }
		[MethodImpl(Inline)] public static int Rotr(int x, int k) { return (int)((uint)x >> k | (uint)x << -k); }
		[MethodImpl(Inline)] public static long Rotl(long x, long k) { return (long)((ulong)x << (int)k | (ulong)x >> -(int)k); }
		[MethodImpl(Inline)] public static long Rotr(long x, long k) { return (long)((ulong)x >> (int)k | (ulong)x << -(int)k); }
		// The exponent of a double is the place of the highest bit.
		public static int Clz(int x) { return x == 0 ? 32 : 1054 - (int)(I((double)(uint)x) >> 52); }
		public static int Ctz(int x) { return x == 0 ? 32 : 31 - Clz(x & -x); }
		public static long Clz(long x) { return x >> 32 != 0 ? Clz((int)(x >> 32)) : 32 + Clz((int)x); }
		public static long Ctz(long x) { return (int)x != 0 ? Ctz((int)x) : 32 + Ctz((int)(x >> 32)); }
		public static int Ones(int x) { return Numerics.Ones((uint)x); }
		public static long Ones(long x) { return Numerics.Ones((ulong)x); }

		// ---- between the two
		public static int Int(double x) { return x > -2147483649.0 && x < 2147483648.0 ? (int)x : (int)Numerics.Whole(x, 0, false); }
		public static int IntU(double x) { return x > -1.0 && x < 4294967296.0 ? (int)(long)x : (int)Numerics.Whole(x, 1, false); }
		public static long Long(double x) { return x >= -9223372036854775808.0 && x < 9223372036854775808.0 ? (long)x : Numerics.Whole(x, 2, false); }
		public static long LongU(double x) { return x > -1.0 && x < 9223372036854775808.0 ? (long)x : Numerics.Whole(x, 3, false); }
		public static int IntSat(double x) { return x > -2147483649.0 && x < 2147483648.0 ? (int)x : (int)Numerics.Whole(x, 0, true); }
		public static int IntUSat(double x) { return x > -1.0 && x < 4294967296.0 ? (int)(long)x : (int)Numerics.Whole(x, 1, true); }
		public static long LongSat(double x) { return x >= -9223372036854775808.0 && x < 9223372036854775808.0 ? (long)x : Numerics.Whole(x, 2, true); }
		public static long LongUSat(double x) { return x > -1.0 && x < 9223372036854775808.0 ? (long)x : Numerics.Whole(x, 3, true); }
		// Compilers leave out a float that becomes a double and a float again, and with it that a signalling NaN becomes a quiet one.
		[MethodImpl(Inline)] public static float Demote(double x) { return Quiet((float)x); }
		[MethodImpl(Inline)] public static float Quiet(float x) { return x == x ? x : F(I(x) | 0x400000); }
		[MethodImpl(Inline)] public static double Quiet(double x) { return x == x ? x : D(I(x) | 0x8000000000000); }
		// The value itself: see Assign in Writer.cs.
		[MethodImpl(Inline)] public static int Keep(int x) { return x; }
		[MethodImpl(Inline)] public static long Keep(long x) { return x; }
		[MethodImpl(Inline)] public static float Keep(float x) { return x; }
		[MethodImpl(Inline)] public static double Keep(double x) { return x; }
		public static float CopySign(float x, float y) { return F(I(x) & int.MaxValue | I(y) & int.MinValue); }
		public static double CopySign(double x, double y) { return D(I(x) & long.MaxValue | I(y) & long.MinValue); }
		[MethodImpl(Inline)] public static float Neg(float x) { return F(I(x) ^ int.MinValue); }
		[MethodImpl(Inline)] public static double Neg(double x) { return D(I(x) ^ long.MinValue); }
		[MethodImpl(Inline)] public static float Abs(float x) { return F(I(x) & int.MaxValue); }
		[MethodImpl(Inline)] public static double Abs(double x) { return D(I(x) & long.MaxValue); }
	}
}
