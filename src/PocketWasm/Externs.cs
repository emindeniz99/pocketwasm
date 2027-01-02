using System;
using System.Runtime.CompilerServices;
#if !WASM_NO_FUNCTION_REFERENCES
using ValType = System.Int32;
#else
using ValType = System.Byte;
#endif

namespace PocketWasm
{
    /// <summary>A function, table, memory, global or tag that exists: an export of an <see cref="Instance"/>, or made in C#.</summary>
    public abstract class Extern
    {
        internal readonly Store Store;

        // The number of a function, table or global in the store. A reference to a function is its number: 0 is null, so variables and tables start with null by themselves.
        internal int Address;

        internal Extern(Store store, ExternKind kind)
        {
            Fail.IfNull(store, nameof(store));
            Store = store;
            Kind = kind;
        }

        public readonly ExternKind Kind;

#if !WASM_NO_SNAPSHOTS
        // Whose state it belongs to: the instance that made it, or the only one that has what the game made. What the game made and nobody has yet: null. What several have: itself.
        internal object Holder;

        // Whether the game made what an instance holds.
        internal bool IsLent;
#endif

        // Whether this can stand for what a module asks for, which is of the same kind.
        internal abstract bool Fits(Item wanted);

        internal static bool Inside(long min, long max, Item wanted)
        {
            return min >= wanted.Min && max <= wanted.Max;
        }
    }

    /// <summary>A function of a module, or one of C# that modules can call.</summary>
    public sealed partial class Function : Extern
    {
        internal readonly FuncType Type;
#if WASM_COMPILED || WASM_BROWSER
        internal HostFunction Host;
#else
        internal readonly HostFunction Host;
#endif
#if WASM_COMPILED
        // Made C# when the game was built: its object, and the number of its type there. Host is Store.Native then.
        internal Compiled Native;
        internal int Shape;
#endif

        // A function of C# that was added without a signature: it does not know that the module takes what it gives for a reference.
        internal bool Loose;
#if WASM_PROFILE
        // The steps that ran in it, and some for each time that it began or went on.
        internal long Steps;
#endif

        // The instance whose memory it uses. Null for a function of C#.
        internal readonly Instance Home;
        internal readonly int TypeId;

        // Where its code stands in the file.
        internal int Start,
            End;

        // Which one it is of those that the file has code for.
        internal int Number;

        // After the first call: the code, how many of its registers are variables, how many it needs, what a call costs.
        internal long[] Code;

        // What the last 8 registers of the variables hold from the start on, or null. Those that it has no constant for get 0 as a variable does, and not what an earlier call left there: a collector would take that for an object.
        internal long[] Constants;
        internal int Locals,
            Frame = Unmade,
            Cost;

        // The size of a function without code: too large for any stack, so one comparison at a call finds that too.
        internal const int Unmade = 1 << 30;

        // What each call reads, here because the way over the type and the instance is longer: how many parameters, and memory 0.
        internal int Given;
        internal Memory Main;
#if !WASM_NO_SIMD
        internal bool Wide;
#endif
#if !WASM_NO_EXCEPTIONS
        internal Region[] Regions;
#endif

        internal Function(Store store, FuncType type, Instance home, HostFunction host)
            : base(store, ExternKind.Function)
        {
            Type = type;
            TypeId = type.Id;
            Home = home;
            Host = host;
            store.Add(this);
        }

#if !WASM_NO_FUNCTION_REFERENCES
        internal override bool Fits(Item wanted)
        {
            return TypeList.Is(Type, wanted.Function);
        }
#else
        internal override bool Fits(Item wanted)
        {
            return Type.Key == wanted.Function.Key;
        }
#endif

        /// <summary>The type as <see cref="Imports.Add(string, string, string, HostFunction)"/> takes it, such as "il:d".</summary>
        public string Signature
        {
            get { return Letters.Show(Type); }
        }

        /// <summary>Calls the function.</summary>
        /// <param name="arguments">One for each parameter. Floating point: <see cref="Bits"/>. Too few, too many or one that is too large are a <see cref="WasmTrap"/>, because the module says what its functions take.</param>
        /// <returns>The first result, or 0.</returns>
        public long Call(params long[] arguments)
        {
            Store.Watches();
            return Store.Call(this, arguments, null);
        }

        // Lets functions that wait go on: a function with that one instruction, so that the main loop has only one way in, for each further one costs every instruction there. Fuel++ pays for it. The store does not list it.
        internal Function(Store store, Instance home, FuncType type)
            : base(store, ExternKind.Function)
        {
            Type = type;
            Home = home;
            Code = new long[] { Op.GoOn };
            Frame = 0;
            Main = home.Main;
        }

#if !WASM_NO_PAUSE
        /// <summary>A call that can stop in the middle, such as at the end of a frame. Nothing runs before <see cref="Execution.Run"/>, and until then nobody sees references among the arguments: let no other call run before it.</summary>
        public Execution Begin(params long[] arguments)
        {
            Store.Check(this, arguments);
            return new Execution(this, arguments);
        }
#endif

        /// <summary>Calls the function without making garbage, and gives all results.</summary>
        public void Call(long[] arguments, long[] results)
        {
            Store.Watches();
            Store.Call(this, arguments, results);
        }
    }

    /// <summary>A table: references to functions, or numbers that C# gave out.</summary>
    public sealed partial class Table : Extern
    {
        internal readonly ValType Type;
        internal readonly long Max;

        // How many elements it had at the start. No module can take one away.
        internal long Least;
        internal int[] Items = new int[0];

        /// <summary>A table for modules to import.</summary>
        /// <param name="type">r: functions. e: numbers that C# gives out, where 0 is null.</param>
        public Table(Store store, char type, int length, int maxLength = int.MaxValue)
            : this(store, Letters.Of(type), length, maxLength) { }

#if !WASM_NO_MEMORIES
        // Whether places in it have 64 bits.
        internal readonly bool Wide;

        internal Table(Store store, ValType type, long min, long max, bool wide = false)
            : base(store, ExternKind.Table)
        {
            Wide = wide;
#else
        internal Table(Store store, ValType type, long min, long max)
            : base(store, ExternKind.Table)
        {
#endif
            Type = type;
            Max = max;
            Least = min;
            Address = store.AddTable(this);
            if (Grow(min, 0) < 0)
                Fail.Limit("table too large");
        }

#if !WASM_NO_MEMORIES
        internal override bool Fits(Item wanted)
        {
            Stays();
            return Type == wanted.Type && Wide == wanted.Wide && Inside(Items.Length, Max, wanted);
        }
#else
        internal override bool Fits(Item wanted)
        {
            Stays();
            return Type == wanted.Type && Inside(Items.Length, Max, wanted);
        }
#endif

        // The size before, or -1. pay: whether a module asked. It pays for the copy, when there is one.
        internal int Grow(long by, int value, bool pay = false)
        {
            int was = Items.Length;
            if (by > int.MaxValue / 8 || was + by > Ints.Min(Max, int.MaxValue / 8) || !Store.Has(by * 4))
                return -1;
            if (pay)
                Store.Spend(was + by >> 2);
            Store.Drops(was * 4L);
            Array.Resize(ref Items, was + (int)by);
            Store.Charge(by * 4);
            for (int i = was; value != 0 && i < Items.Length; i++)
                Items[i] = value;
            return was;
        }

        // As Memory.Stays: for a table in the browser, which nobody here can see.
        partial void Stays();

        /// <summary>How many elements it has.</summary>
        public int Length
        {
            get
            {
                Stays();
                return Items.Length;
            }
        }

        // The module says how long the table is, so a place that is not there is no mistake of the game.
        int At(int i)
        {
            Stays();
            if ((uint)i >= (uint)Items.Length)
                Fail.Trap("undefined element");
            return Items[i];
        }

        /// <summary>An element: the function there, or null. A place that is not there is a <see cref="WasmTrap"/>.</summary>
#if !WASM_NO_FUNCTION_REFERENCES
        public Function this[int i]
        {
            get
            {
                int one = At(i);
                return PocketWasm.Type.Family(Type) == PocketWasm.Type.Func ? Store.Functions[one] : null;
            }
        }
#else
        public Function this[int i]
        {
            get
            {
                int one = At(i);
                return Type == PocketWasm.Type.Func ? Store.Functions[one] : null;
            }
        }
#endif
    }

    /// <summary>A variable of a module that others can see.</summary>
    public sealed class Global : Extern
    {
        internal readonly ValType Type;
        internal readonly bool Mutable;

        internal Global(Store store, ValType type, bool mutable, long value)
            : base(store, ExternKind.Global)
        {
            Type = type;
            Mutable = mutable;
            Address = store.AddGlobal(value);
        }

        /// <summary>A global for modules to import.</summary>
        /// <param name="type">i, l, f or d: 32 or 64 bits, float or double. r or e: a reference to a function or a number that C# gives out, where 0 is null.</param>
#if !WASM_NO_FUNCTION_REFERENCES
        // One that is not null and stays so fits where a module wants a reference that is never null.
        public Global(Store store, char type, long value, bool mutable = false)
            : this(
                store,
                Letters.Of(type)
                    | (
                        !mutable && value != 0 && PocketWasm.Type.IsReference(Letters.Of(type))
                            ? PocketWasm.Type.NotNull
                            : 0
                    ),
                mutable,
                value
            )
        {
            if (PocketWasm.Type.IsReference(Type))
                store.Admit(value, Type);
        }
#else
        public Global(Store store, char type, long value, bool mutable = false)
            : this(store, Letters.Of(type), mutable, value) { }
#endif

#if !WASM_NO_FUNCTION_REFERENCES
        internal override bool Fits(Item wanted)
        {
            return Mutable == wanted.Mutable && (Mutable ? Type == wanted.Type : Store.List.Fits(Type, wanted.Type));
        }
#else
        internal override bool Fits(Item wanted)
        {
            return Type == wanted.Type && Mutable == wanted.Mutable;
        }
#endif

        /// <summary>The type: i, l, f, d, r or e.</summary>
        public char TypeName
        {
            get { return Letters.Show(Type); }
        }

        /// <summary>The value. Floating point: <see cref="Bits"/>.</summary>
        public long Value
        {
            get { return Bits.Clean(Store.Globals[Address], Type); }
            set
            {
                if (!Mutable)
                    Fail.Trap("the global cannot be changed");
#if !WASM_NO_FUNCTION_REFERENCES
                if (PocketWasm.Type.IsReference(Type))
                    Store.Admit(value, Type);
#endif
                if (!Bits.Fits(value, Type))
                    Fail.Trap(value + " is more than the 32 bits of the global");
                Store.Globals[Address] = value;
            }
        }
    }

#if !WASM_NO_EXCEPTIONS
    /// <summary>A kind of exception.</summary>
    public sealed class Tag : Extern
    {
        internal readonly FuncType Type;

        /// <summary>A tag for modules to import.</summary>
        /// <param name="signature">What an exception of this kind has with it, such as "il:" for a number of 32 bits and one of 64.</param>
        public Tag(Store store, string signature)
            : this(store, store.Intern(Letters.Parse(signature))) { }

        internal Tag(Store store, FuncType type)
            : base(store, ExternKind.Tag)
        {
            Type = type;
            store.Charge(64, "tags");
#if !WASM_NO_JOIN
            store.Making(64L);
#endif
        }

#if !WASM_NO_FUNCTION_REFERENCES
        internal override bool Fits(Item wanted)
        {
            return Type == wanted.Function;
        }
#else
        internal override bool Fits(Item wanted)
        {
            return Type.Key == wanted.Function.Key;
        }
#endif
    }
#endif

    /// <summary>Floating point as the bits that calls and globals take.</summary>
    public static class Bits
    {
        // Without the attribute each is a call for IL2CPP, and calls in the main loop also cost the instructions beside them.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long Of(float x)
        {
            return BitConverter.SingleToInt32Bits(x);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long Of(double x)
        {
            return BitConverter.DoubleToInt64Bits(x);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Float(long bits)
        {
            return BitConverter.Int32BitsToSingle((int)bits);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Double(long bits)
        {
            return BitConverter.Int64BitsToDouble(bits);
        }

        // A register of 32 bits can have anything in its upper half.
        internal static long Clean(long x, ValType type)
        {
            return type == Type.I64 || type == Type.F64 || type == Type.V128 ? x : (int)x;
        }

        // Whether C# gave a number that a type has room for: an int or a uint where it has 32 bits.
        internal static bool Fits(long x, ValType type)
        {
            long clean = Clean(x, type);
            return x == clean || x == (uint)clean;
        }

        internal static void TooLarge(long x)
        {
            Fail.Trap("a C# function gave " + x + ", and the module takes 32 bits");
        }
    }

    static class Letters
    {
        // "il:d" is a function that takes 32 and 64 bits and gives a double.
        public static FuncType Parse(string text)
        {
            int colon = text.IndexOf(':');
            if (colon < 0)
                Fail.Argument("a signature is like \"ii:i\": " + text);
            return new FuncType(Of(text, 0, colon), Of(text, colon + 1, text.Length));
        }

        static ValType[] Of(string text, int from, int to)
        {
            var r = new ValType[to - from];
            for (int i = from; i < to; i++)
                r[i - from] = Of(text[i]);
            return r;
        }

        // Letters and the types that they mean.
#if !WASM_NO_GC
        const string Names = "ilfdvrexa",
            Types = "\x7F\x7E\x7D\x7C\x7B\x70\x6F\x69\x6E";
#else
        const string Names = "ilfdvrex",
            Types = "\x7F\x7E\x7D\x7C\x7B\x70\x6F\x69";
#endif

        public static ValType Of(char c)
        {
            int i = Names.IndexOf(c);
            if (i < 0)
                Fail.Argument("no type is called " + c + ". Take i, l, f or d");
            return (ValType)Types[i];
        }

        public static char Show(ValType type)
        {
#if !WASM_NO_FUNCTION_REFERENCES
            type = Type.Family(type);
#if WASM_SWITCHING
            // C# can only hand it on.
            if (type == Type.Cont)
                type = Type.Any;
#endif
#endif
            return Names[Types.IndexOf((char)type)];
        }

        public static string Show(FuncType type)
        {
            var r = new char[type.Key.Length];
            for (int i = 0; i < r.Length; i++)
                r[i] = type.Key[i] == ':' ? ':' : Show((ValType)type.Key[i]);
            return new string(r);
        }
    }
}
