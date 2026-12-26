using System;
using System.Runtime.InteropServices;
using System.Text;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace WasmCore
{
	/// <summary>A function, table, memory, global or tag that exists: an export of an <see cref="Instance"/>, or made in C#.</summary>
	public abstract class Extern
	{
		internal readonly Store Store;
		// The number of a function, table or global in the store. A reference to a function is its number: 0 is null, so variables and tables start with null by themselves.
		internal int Address;
		internal Extern(Store store) { Store = store ?? throw new ArgumentNullException(nameof(store)); }

		public abstract ExternKind Kind { get; }

		// Whether this can stand for what a module asks for, which is of the same kind.
		internal abstract bool Fits(Item wanted);

		internal static bool Inside(long min, long max, Item wanted) { return min >= wanted.Min && max <= wanted.Max; }
	}

	/// <summary>A function of a module, or one of C# that modules can call.</summary>
	public sealed partial class Function : Extern
	{
		public override ExternKind Kind { get { return ExternKind.Function; } }
		internal readonly FuncType Type;
		internal readonly HostFunction Host;
		// A function of C# that was added without a signature: it does not know that the module takes what it gives for a reference.
		internal bool Loose;
		// The instance whose memory it uses. Null for a function of C#.
		internal readonly Instance Home;
		internal readonly int TypeId;
		// Where its code stands in the file.
		internal int Start, End;
		// After the first call: the code, how many of its registers are variables, how many it needs, what a call costs.
		internal Ins[] Code;
		internal int Locals, Frame, Cost;
#if !WASM_NO_SIMD
		internal bool Wide;
#endif
#if !WASM_NO_EXCEPTIONS
		internal Region[] Regions;
#endif

		internal Function(Store store, FuncType type, Instance home, HostFunction host) : base(store) { Type = type; TypeId = type.Id; Home = home; Host = host; store.Add(this); }

#if !WASM_NO_FUNCTION_REFERENCES
		internal override bool Fits(Item wanted) { return TypeList.Is(Type, wanted.Function); }
#else
		internal override bool Fits(Item wanted) { return Type.Key == wanted.Function.Key; }
#endif

		/// <summary>The type as <see cref="Imports.Add(string, string, string, HostFunction)"/> takes it, such as "il:d".</summary>
		public string Signature { get { return Letters.Show(Type); } }

		/// <summary>Calls the function.</summary>
		/// <param name="arguments">One for each parameter. Floating point: <see cref="Bits"/>.</param>
		/// <returns>The first result, or 0.</returns>
		public long Call(params long[] arguments) { return Store.Call(this, arguments, null); }

#if !WASM_NO_PAUSE
		/// <summary>A call that can stop in the middle, such as at the end of a frame. Nothing runs before <see cref="Execution.Run"/>.</summary>
		public Execution Begin(params long[] arguments) { Store.Check(this, arguments); return new Execution(this, arguments); }
#endif

		/// <summary>Calls the function without making garbage, and gives all results.</summary>
		public void Call(long[] arguments, long[] results) { Store.Call(this, arguments, results); }
	}

	/// <summary>A table: references to functions, or numbers that C# gave out.</summary>
	public sealed class Table : Extern
	{
		public override ExternKind Kind { get { return ExternKind.Table; } }
		internal readonly ValType Type;
		internal readonly long Max;
		internal int[] Items = new int[0];

		/// <summary>A table for modules to import.</summary>
		/// <param name="type">r: functions. e: numbers that C# gives out, where 0 is null.</param>
		public Table(Store store, char type, int length, int maxLength = int.MaxValue) : this(store, Letters.Of(type), length, maxLength) { }

		internal Table(Store store, ValType type, long min, long max) : base(store)
		{
			Type = type; Max = max; Address = store.AddTable(this);
			if (Grow(min, 0) < 0) Fail.Limit("table too large");
		}

		internal override bool Fits(Item wanted) { return Type == wanted.Type && Inside(Items.Length, Max, wanted); }

		// The size before, or -1. pay: whether a module asked. It pays for the copy, when there is one.
		internal int Grow(long by, int value, bool pay = false)
		{
			int was = Items.Length;
			if (was + by > Math.Min(Max, int.MaxValue / 8) || !Store.Has(by * 4)) return -1;
			if (pay) Store.Spend(was + by >> 2);
			Array.Resize(ref Items, was + (int)by);
			Store.Take(by * 4);
			for (int i = was; value != 0 && i < Items.Length; i++) Items[i] = value;
			return was;
		}

		/// <summary>How many elements it has.</summary>
		public int Length { get { return Items.Length; } }

		/// <summary>An element: the function there, or null.</summary>
#if !WASM_NO_FUNCTION_REFERENCES
		public Function this[int i] { get { return WasmCore.Type.Family(Type) == WasmCore.Type.Func ? Store.Functions[Items[i]] : null; } }
#else
		public Function this[int i] { get { return Type == WasmCore.Type.Func ? Store.Functions[Items[i]] : null; } }
#endif
	}

	/// <summary>A memory. A page has 65,536 bytes.</summary>
	public sealed class Memory : Extern
	{
		public override ExternKind Kind { get { return ExternKind.Memory; } }
		internal static readonly int[] None = new int[0];
		// Whole words, because an access to one is a single check for .NET. The bytes stand as WebAssembly wants them, the lowest first, on each processor that Unity supports.
		internal int[] Words = None;
		internal readonly long Max;

		/// <summary>A memory for modules to import.</summary>
		public Memory(Store store, int pages, int maxPages = 65536) : this(store, (long)pages, maxPages) { }

		internal Memory(Store store, long min, long max) : base(store)
		{
			Max = max;
			if (min < 0 || Grow(min) < 0) Fail.Limit("memory too large");
		}

		internal override bool Fits(Item wanted) { return Inside(Pages, Max, wanted); }

		// The size before in pages, or -1. An array of C# has less than 2^31 bytes here.
		internal int Grow(long by, bool pay = false)
		{
			int was = Pages;
			if (was + by > Math.Min(Max, 32767) || !Store.Has(by << 16)) return -1;
			if (by == 0) return was;
			if (pay) Store.Spend(was + by << 10);
			try { Array.Resize(ref Words, (int)(was + by) << 14); }
			catch (OutOfMemoryException) { return -1; }
			Store.Take(by << 16);
			return was;
		}

		/// <summary>The size in pages.</summary>
		public int Pages { get { return Words.Length >> 14; } }

		/// <summary>The bytes. A call into a module can make them move, so ask again after one.</summary>
		public Span<byte> Bytes { get { return MemoryMarshal.AsBytes(new Span<int>(Words)); } }

		/// <summary>A part of the bytes. When a module names a place that does not exist, that is its fault: a <see cref="WasmTrap"/>, not an exception of .NET.</summary>
		public Span<byte> Slice(int at, int length)
		{
			if ((uint)at + (long)(uint)length > Words.Length * 4L) Fail.Trap("out of bounds memory access");
			return Bytes.Slice(at, length);
		}

		/// <summary>Text as UTF-8, from its place and length.</summary>
		public string Text(int at, int length) { return Encoding.UTF8.GetString(Slice(at, length)); }
	}

	/// <summary>A variable of a module that others can see.</summary>
	public sealed class Global : Extern
	{
		public override ExternKind Kind { get { return ExternKind.Global; } }
		internal readonly ValType Type;
		internal readonly bool Mutable;

		internal Global(Store store, ValType type, bool mutable, long value) : base(store) { Type = type; Mutable = mutable; Address = store.AddGlobal(value); }

		/// <summary>A global for modules to import.</summary>
		/// <param name="type">i, l, f or d: 32 or 64 bits, float or double. r or e: a reference to a function or a number that C# gives out, where 0 is null.</param>
#if !WASM_NO_FUNCTION_REFERENCES
		// One that is not null and stays so fits where a module wants a reference that is never null.
		public Global(Store store, char type, long value, bool mutable = false) : this(store, Letters.Of(type) | (!mutable && value != 0 && WasmCore.Type.IsReference(Letters.Of(type)) ? WasmCore.Type.NotNull : 0), mutable, value) { if (WasmCore.Type.IsReference(Type)) store.Admit(value, Type); }
#else
		public Global(Store store, char type, long value, bool mutable = false) : this(store, Letters.Of(type), mutable, value) { }
#endif

#if !WASM_NO_FUNCTION_REFERENCES
		internal override bool Fits(Item wanted) { return Mutable == wanted.Mutable && (Mutable ? Type == wanted.Type : Store.List.Fits(Type, wanted.Type)); }
#else
		internal override bool Fits(Item wanted) { return Type == wanted.Type && Mutable == wanted.Mutable; }
#endif

		/// <summary>The type: i, l, f, d, r or e.</summary>
		public char TypeName { get { return Letters.Show(Type); } }

		/// <summary>The value. Floating point: <see cref="Bits"/>.</summary>
		public long Value
		{
			get { return Bits.Clean(Store.Globals[Address], Type); }
			set
			{
				if (!Mutable) throw new InvalidOperationException("the global cannot be changed");
#if !WASM_NO_FUNCTION_REFERENCES
				if (WasmCore.Type.IsReference(Type)) Store.Admit(value, Type);
#endif
				Store.Globals[Address] = value;
			}
		}
	}

#if !WASM_NO_EXCEPTIONS
	/// <summary>A kind of exception.</summary>
	public sealed class Tag : Extern
	{
		public override ExternKind Kind { get { return ExternKind.Tag; } }
		internal readonly FuncType Type;

		/// <summary>A tag for modules to import.</summary>
		/// <param name="signature">What an exception of this kind has with it, such as "il:" for a number of 32 bits and one of 64.</param>
		public Tag(Store store, string signature) : this(store, store.Intern(Letters.Parse(signature))) { }

		internal Tag(Store store, FuncType type) : base(store) { Type = type; store.Take(64, "tags"); }

#if !WASM_NO_FUNCTION_REFERENCES
		internal override bool Fits(Item wanted) { return Type == wanted.Function; }
#else
		internal override bool Fits(Item wanted) { return Type.Key == wanted.Function.Key; }
#endif
	}
#endif

	/// <summary>Floating point as the bits that calls and globals take.</summary>
	public static class Bits
	{
		public static long Of(float x) { return BitConverter.SingleToInt32Bits(x); }
		public static long Of(double x) { return BitConverter.DoubleToInt64Bits(x); }
		public static float Float(long bits) { return BitConverter.Int32BitsToSingle((int)bits); }
		public static double Double(long bits) { return BitConverter.Int64BitsToDouble(bits); }

		// A register of 32 bits can have anything in its upper half.
		internal static long Clean(long x, ValType type) { return type == Type.I64 || type == Type.F64 || type == Type.V128 ? x : (int)x; }
	}

	static class Letters
	{
		// "il:d" is a function that takes 32 and 64 bits and gives a double.
		public static FuncType Parse(string text)
		{
			int colon = text.IndexOf(':');
			if (colon < 0) throw new ArgumentException("a signature is like \"ii:i\": " + text);
			return new FuncType(Of(text, 0, colon), Of(text, colon + 1, text.Length));
		}

		static ValType[] Of(string text, int from, int to)
		{
			var r = new ValType[to - from];
			for (int i = from; i < to; i++) r[i - from] = Of(text[i]);
			return r;
		}

		// Letters and the types that they mean.
#if !WASM_NO_GC
		const string Names = "ilfdvrexa", Types = "\x7F\x7E\x7D\x7C\x7B\x70\x6F\x69\x6E";
#else
		const string Names = "ilfdvrex", Types = "\x7F\x7E\x7D\x7C\x7B\x70\x6F\x69";
#endif

		public static ValType Of(char c)
		{
			int i = Names.IndexOf(c);
			if (i < 0) throw new ArgumentException("no type is called " + c);
			return (ValType)Types[i];
		}

		public static char Show(ValType type)
		{
#if !WASM_NO_FUNCTION_REFERENCES
			type = Type.Family(type);
#endif
			return Names[Types.IndexOf((char)type)];
		}

		public static string Show(FuncType type)
		{
			var r = new char[type.Key.Length];
			for (int i = 0; i < r.Length; i++) r[i] = type.Key[i] == ':' ? ':' : Show((ValType)type.Key[i]);
			return new string(r);
		}
	}
}
