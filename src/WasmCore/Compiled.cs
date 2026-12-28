#if WASM_COMPILED
using System;
using System.Runtime.CompilerServices;

namespace WasmCore
{
    /// <summary>Functions of a module that tools/to-csharp wrote as C#. One object for each instance.
    /// Their variables lie on the stack of C#, where the collector of the core does not look, so none of them holds a reference to an object.</summary>
    public abstract class Compiled
    {
        // The form of what tools/to-csharp writes. Another form has another name: then a file of before is an error of the compiler, and no wrong number in a game. tools/forms.py asks for it.
        internal const int Form2 = 2;

        internal readonly Store S;
        internal readonly Instance I;
        internal readonly Memory M;

        // The number in the store of function 0 and of global 0, if the module did not import any.
        internal readonly int F0,
            G0;

        // How many results of a function there are at most.
        internal readonly int Most;

        // What the Enter of these functions takes of the stack beside Store.Change: clang gives it room for the arguments of the widest one, 984 bytes for 60 on ARM64.
        internal readonly int Wide;

        // shapes: for each function of the module itself 0, or 1 and the number of its type when something outside of the compiled code can call it.
        internal Compiled(Instance instance, string shapes, int most)
        {
            I = instance;
            S = instance.Store;
            M = instance.Main;
            Most = most;
            Extern[] functions = I.Items[0],
                globals = I.Items[3];
            int f = I.Module.Imported[0],
                g = I.Module.Imported[3];
            if (f < functions.Length)
                F0 = functions[f].Address - f;
            if (g < globals.Length)
                G0 = globals[g].Address - g;
            for (int i = 0; i < shapes.Length; i++)
            {
                if (shapes[i] == 0)
                    continue;
                var one = (Function)functions[f + i];
                one.Native = this;
                one.Shape = shapes[i] - 1;
                Wide = Ints.Max(Wide, one.Type.Params.Length * Word);
                one.Host = Store.Native;
            }
        }

        // What an argument of a change takes on the stack: some 16 bytes in Enter, and 8 where the function gets it.
        internal const int Word = 24;

        // What a function pays for each parameter beside its frame, and what a call through a table pays for the function that finds the target.
        // Browsers give a frame of WebAssembly a place for each variable, 16 bytes in Safari, before they optimize it. Measured with test/AttackAround/web-stack.mjs.
#if UNITY_WEBGL && !UNITY_EDITOR
        internal const int Argument = 16,
            Way = 256;
#else
        internal const int Argument = 0,
            Way = 0;
#endif

        // Calls a function with the arguments that stand in the registers from at on. Its first result goes there, the others to those from Top on.
        internal abstract void Enter(int shape, int address, int at, int o);

        // Its number: Instance.Link can put another function in the place of an imported one.
        internal int Import(int i)
        {
            return I.Items[0][i].Address;
        }

        internal Table Table(int i)
        {
            return I.Table(i);
        }

        internal int GlobalAt(int i)
        {
            return I.Items[3][i].Address;
        }

        internal int TypeId(int i)
        {
            return I.Types[i].Id;
        }

        // For the file that the functions were made from, and no other: with it, instances of the module use them.
        // They take as given what the validator found in that file: which types there are, that the module has a memory, a table, and so many variables and segments of its own. In another file they would write to the variables of other modules. So a sum that somebody can forge is not enough.
        internal static bool Use(Module module, int length, string mark, Func<Instance, Compiled> make)
        {
            if (module.Bytes.Length != length || Mark(module.Bytes) != mark)
                return false;
            module.IsKnown = true;
            if (HasLargeFrames)
                return false;
            module.Native = make;
            return true;
        }

        // Where a function takes many times as much of the stack as the writer can know, no limit would hold: in a build that clang did not optimize up to 100 times, and on Mono more than 16 times. There an endless recursion ended Unity's editor.
        internal static bool HasLargeFrames
        {
#if UNITY_EDITOR || ENABLE_MONO
            get { return true; }
#elif ENABLE_IL2CPP
            get { return Frame.IsLarge; }
#else
            get { return false; }
#endif
        }

        // The first half of its SHA-512, a letter for each byte. Nobody can make another file with the same.
        internal static string Mark(byte[] file)
        {
            var h = new Sha512();
            h.Add(file, 0, file.Length);
            byte[] all = h.Done();
            var r = new char[32];
            for (int i = 0; i < r.Length; i++)
                r[i] = (char)all[i];
            return new string(r);
        }
    }

    public sealed partial class Store
    {
        // Stands in Function.Host of a compiled function, so that the interpreter has to ask only once.
        internal static readonly HostFunction Native = call => 0;

        // How many compiled functions that something else called are running. While there is one, nothing can pause: their variables are on the stack of C#.
        int compiled;

        // About how many bytes of the thread's stack compiled functions may still take. They hand the number on from call to call; here it stands while something else runs.
        int room;
        // What a change between compiled and interpreted code or C# takes. Out and back again is 816 bytes of clang on x64, and pays twice this. .NET takes more before it optimizes, and would end the process.
        // In a browser each way back goes through JavaScript, unless the game was built with exceptions of WebAssembly itself.
#if UNITY_WEBGL && !UNITY_EDITOR
        const int Change = 832;
#elif ENABLE_IL2CPP
        const int Change = 416;
#else
        const int Change = 1024;
#endif

        // No function takes less, so as many calls fit as Limits.Depth says.
        internal const int Least = 128;

        internal int Top
        {
            get { return top; }
        }

        int Room()
        {
            return (int)Ints.Min(limits.NativeStack, limits.Depth * (long)Least);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Deep()
        {
            Fail.Limit("call stack exhausted");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Dry()
        {
            Fail.Limit(Fail.NoFuel);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Unreachable()
        {
            Fail.Trap(Dead());
        }

        // From outside into a compiled function. An exception of a module goes through it, and what changes here comes back also then.
        void Enter(Function f, int at)
        {
            int was = room,
                left = room - Change - f.Native.Wide,
                results = f.Type.Results.Length,
                end = at + Ints.Max(f.Type.Params.Length, results);
            if (end + f.Native.Most + 3 >= limits.Registers || left < 0)
                Deep();
#if !WASM_NO_PAUSE
            long slice = Fuel,
                all = 0;
            bool inside = CanStop;
            if (inside)
            {
                all = Fuel = Ints.Min(Fuel + reserve, MostFuel);
                reserve = 0;
            }
#endif
            top = end;
            compiled++;
            bool ended = false;
#if !WASM_NO_TRACES
            int bottom = depth,
                hadWhere = where,
                hadPlace = place;
            where = 0;
#endif
            try
            {
                f.Native.Enter(f.Shape, f.Address, at, left);
                ended = true;
            }
#if !WASM_NO_TRACES
            catch (WasmTrap e) when (Note(e, bottom, f) || Below(hadWhere, hadPlace))
            {
                throw;
            }
            catch (Exception e) when (!inHost && !(e is WasmTrap))
            {
                WasmTrap trap = Converted(e, true);
                Note(trap, bottom, f);
                throw trap;
            }
#endif
            finally
            {
#if !WASM_NO_TRACES
                where = hadWhere;
                place = hadPlace;
#endif
                // As in Call: an interpreted function that it called may have stopped with too much.
                if (!ended)
                    Fuel -= Longest;
                compiled--;
                room = was;
#if !WASM_NO_PAUSE
                if (inside && Fuel > 0)
                    Keep(slice, all);
#endif
            }
            for (int i = 1; i < results; i++)
                Stack[at + i] = Stack[end + i];
        }

        // From a compiled function to a function that is not: the arguments stand in the registers from Top on, and the results go there.
        internal void Out(Function f, int o, Instance home)
        {
            int at = top;
            if ((room = o - Change - f.Type.Params.Length * Compiled.Word) < 0)
                Deep();
            if (f.Host != null)
                CallHost(f, at, home);
            else
                Turns(f, at);
            top = at;
        }

        // The registers for so many arguments or results.
        internal long[] Registers(int count)
        {
            if (top + count >= limits.Registers)
                Deep();
            return Stack;
        }

        // ---- operations that few functions need

        internal int Item(Table table, int i)
        {
            int[] items = table.Items;
            if ((uint)i >= (uint)items.Length)
                Fail.Trap("undefined element");
            return items[i];
        }

        internal Function Callee(int address, int type)
        {
            Function f = Functions[address];
            if (f == null)
                Fail.Trap("uninitialized element");
#if !WASM_NO_GC
            if (f.TypeId != type && !TypeList.Is(f.Type, List.All[type]))
                Fail.Trap("indirect call type mismatch");
#else
            if (f.TypeId != type)
                Fail.Trap("indirect call type mismatch");
#endif
            return f;
        }

        internal int Get(Table table, int i)
        {
            return table.Items[Element((uint)i, table.Items)];
        }

        internal void Set(Table table, int i, int value)
        {
            table.Items[Element((uint)i, table.Items)] = value;
        }

        internal int Grow(Instance home, int pages)
        {
            return (int)Grow(home, 0, pages);
        }

        internal int Bulk(int op, int x, int y, int p, int q, int r, Instance home)
        {
            long[] s = Registers(3);
            s[top] = p;
            s[top + 1] = q;
            s[top + 2] = r;
            Range(op, x, top, y, home);
            return (int)s[top];
        }
    }

    // What compiled functions do at each step. il2cpp writes these in the place where they are used. Everything that they read through was looked at when the instance was made, so it is never null.
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    static class N
    {
        const MethodImplOptions Inline = MethodImplOptions.AggressiveInlining;

        // ---- the pieces. Memory.Make makes all of them with 16,384 words, and the place in one is less than that, so C#'s check of it is left out. The check of the list stays: it is the check of the standard.
#if !WASM_NO_PIECES
        const Unity.IL2CPP.CompilerServices.Option Bounds = Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks;

        [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Bounds, false)]
        [MethodImpl(Inline)]
        static ref int In(int[] piece, long e)
        {
            return ref piece[(int)e >> 2 & 16383];
        }

        // Writing to a piece that nobody wrote to makes it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int[] Make(Memory m, long e)
        {
            Memory.To(m.Words, e) = 0;
            return m.Words[(int)(e >> 16)];
        }

        [MethodImpl(Inline)]
        static int At(Memory m, long e)
        {
            int[] q = m.Words[(int)(e >> 16)];
            return q != null ? In(q, e) : 0;
        }

        [MethodImpl(Inline)]
        static ref int To(Memory m, long e)
        {
            int[] q = m.Words[(int)(e >> 16)];
            if (q == null)
                q = Make(m, e);
            return ref In(q, e);
        }

        [MethodImpl(Inline)]
        static long AtLong(Memory m, long e)
        {
            if ((e & 7) != 0)
                return Memory.Get(m.Words, e, 8);
            int[] q = m.Words[(int)(e >> 16)];
            return q != null ? (uint)In(q, e) | (long)In(q, e + 4) << 32 : 0;
        }

        [MethodImpl(Inline)]
        static void ToLong(Memory m, long e, long x)
        {
            if ((e & 7) != 0)
            {
                Memory.Set(m.Words, e, 8, x);
                return;
            }
            int[] q = m.Words[(int)(e >> 16)];
            if (q == null)
                q = Make(m, e);
            In(q, e + 4) = (int)(x >> 32);
            In(q, e) = (int)x;
        }
#else
        [MethodImpl(Inline)]
        static int At(Memory m, long e)
        {
            return Memory.At(m.Words, e);
        }

        [MethodImpl(Inline)]
        static ref int To(Memory m, long e)
        {
            return ref Memory.To(m.Words, e);
        }

        [MethodImpl(Inline)]
        static long AtLong(Memory m, long e)
        {
            return Memory.AtLong(m.Words, e);
        }

        [MethodImpl(Inline)]
        static void ToLong(Memory m, long e, long x)
        {
            Memory.ToLong(m.Words, e, x);
        }
#endif

        // ---- memory, as the interpreter does it. a: the place, o: the offset.
        [MethodImpl(Inline)]
        public static int L(Memory m, int a, uint o)
        {
            long e = (uint)a + (long)o;
            return (e & 3) == 0 ? At(m, e) : Load(m, e);
        }

        [MethodImpl(Inline)]
        public static long LL(Memory m, int a, uint o)
        {
            return AtLong(m, (uint)a + (long)o);
        }

        [MethodImpl(Inline)]
        public static int B(Memory m, int a, uint o)
        {
            long e = (uint)a + (long)o;
            return (byte)(At(m, e) >> ((int)e << 3));
        }

        [MethodImpl(Inline)]
        public static int SB(Memory m, int a, uint o)
        {
            long e = (uint)a + (long)o;
            return (sbyte)(At(m, e) >> ((int)e << 3));
        }

        [MethodImpl(Inline)]
        public static int H(Memory m, int a, uint o)
        {
            long e = (uint)a + (long)o;
            return (ushort)((e & 3) == 3 ? LoadShort(m, e) : At(m, e) >> ((int)e << 3));
        }

        [MethodImpl(Inline)]
        public static int SH(Memory m, int a, uint o)
        {
            long e = (uint)a + (long)o;
            return (short)((e & 3) == 3 ? LoadShort(m, e) : At(m, e) >> ((int)e << 3));
        }

        [MethodImpl(Inline)]
        public static void PL(Memory m, int a, uint o, int x)
        {
            long e = (uint)a + (long)o;
            if ((e & 3) == 0)
                To(m, e) = x;
            else
                Store(m, e, x);
        }

        [MethodImpl(Inline)]
        public static void PLL(Memory m, int a, uint o, long x)
        {
            ToLong(m, (uint)a + (long)o, x);
        }

        [MethodImpl(Inline)]
        public static void PB(Memory m, int a, uint o, int x)
        {
            long e = (uint)a + (long)o;
            int k = (int)e << 3 & 31;
            ref int w = ref To(m, e);
            w = w & ~(0xFF << k) | (x & 0xFF) << k;
        }

        [MethodImpl(Inline)]
        public static void PH(Memory m, int a, uint o, int x)
        {
            long e = (uint)a + (long)o;
            int k = (int)e << 3 & 31;
            if (k == 24)
            {
                StoreShort(m, e, x);
                return;
            }
            ref int w = ref To(m, e);
            w = w & ~(0xFFFF << k) | (x & 0xFFFF) << k;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Load(Memory m, long e)
        {
            return (int)Memory.Get(m.Words, e, 4);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static int LoadShort(Memory m, long e)
        {
            return (int)Memory.Get(m.Words, e, 2);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Store(Memory m, long e, int x)
        {
            Memory.Set(m.Words, e, 4, x);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void StoreShort(Memory m, long e, int x)
        {
            Memory.Set(m.Words, e, 2, x);
        }

        // ---- floating point as bits
        [MethodImpl(Inline)]
        public static float F(int x)
        {
            return BitConverter.Int32BitsToSingle(x);
        }

        [MethodImpl(Inline)]
        public static double D(long x)
        {
            return BitConverter.Int64BitsToDouble(x);
        }

        [MethodImpl(Inline)]
        public static int I(float x)
        {
            return BitConverter.SingleToInt32Bits(x);
        }

        [MethodImpl(Inline)]
        public static long I(double x)
        {
            return BitConverter.DoubleToInt64Bits(x);
        }

        // ---- whole numbers
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Zero()
        {
            Fail.Trap("integer divide by zero");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Overflow()
        {
            Fail.Trap("integer overflow");
        }

        [MethodImpl(Inline)]
        public static int Div(int x, int y)
        {
            if (y == 0)
            {
                Zero();
                return 0;
            }
            if (y == -1)
            {
                if (x == int.MinValue)
                    Overflow();
                return -x;
            }
            return x / y;
        }

        [MethodImpl(Inline)]
        public static int DivU(int x, int y)
        {
            if (y == 0)
            {
                Zero();
                return 0;
            }
            return (int)((uint)x / (uint)y);
        }

        [MethodImpl(Inline)]
        public static int Rem(int x, int y)
        {
            if (y == 0)
            {
                Zero();
                return 0;
            }
            return y == -1 ? 0 : x % y;
        }

        [MethodImpl(Inline)]
        public static int RemU(int x, int y)
        {
            if (y == 0)
            {
                Zero();
                return 0;
            }
            return (int)((uint)x % (uint)y);
        }

        [MethodImpl(Inline)]
        public static long Div(long x, long y)
        {
            if (y == 0)
            {
                Zero();
                return 0;
            }
            if (y == -1)
            {
                if (x == long.MinValue)
                    Overflow();
                return -x;
            }
            return x / y;
        }

        [MethodImpl(Inline)]
        public static long DivU(long x, long y)
        {
            if (y == 0)
            {
                Zero();
                return 0;
            }
            return (long)((ulong)x / (ulong)y);
        }

        [MethodImpl(Inline)]
        public static long Rem(long x, long y)
        {
            if (y == 0)
            {
                Zero();
                return 0;
            }
            return y == -1 ? 0 : x % y;
        }

        [MethodImpl(Inline)]
        public static long RemU(long x, long y)
        {
            if (y == 0)
            {
                Zero();
                return 0;
            }
            return (long)((ulong)x % (ulong)y);
        }

        [MethodImpl(Inline)]
        public static int Rotl(int x, int k)
        {
            return (int)((uint)x << k | (uint)x >> -k);
        }

        [MethodImpl(Inline)]
        public static int Rotr(int x, int k)
        {
            return (int)((uint)x >> k | (uint)x << -k);
        }

        [MethodImpl(Inline)]
        public static long Rotl(long x, long k)
        {
            return (long)((ulong)x << (int)k | (ulong)x >> -(int)k);
        }

        [MethodImpl(Inline)]
        public static long Rotr(long x, long k)
        {
            return (long)((ulong)x >> (int)k | (ulong)x << -(int)k);
        }

        // The exponent of a double is the place of the highest bit.
        public static int Clz(int x)
        {
            return x == 0 ? 32 : 1054 - (int)(I((double)(uint)x) >> 52);
        }

        public static int Ctz(int x)
        {
            return x == 0 ? 32 : 31 - Clz(x & -x);
        }

        public static long Clz(long x)
        {
            return x >> 32 != 0 ? Clz((int)(x >> 32)) : 32 + Clz((int)x);
        }

        public static long Ctz(long x)
        {
            return (int)x != 0 ? Ctz((int)x) : 32 + Ctz((int)(x >> 32));
        }

        public static int Ones(int x)
        {
            return Numerics.Ones((uint)x);
        }

        public static long Ones(long x)
        {
            return Numerics.Ones((ulong)x);
        }

        // ---- between the two
        public static int Int(double x)
        {
            return x > -2147483649.0 && x < 2147483648.0 ? (int)x : (int)Numerics.Whole(x, 0, false);
        }

        public static int IntU(double x)
        {
            return x > -1.0 && x < 4294967296.0 ? (int)(long)x : (int)Numerics.Whole(x, 1, false);
        }

        public static long Long(double x)
        {
            return x >= -9223372036854775808.0 && x < 9223372036854775808.0 ? (long)x : Numerics.Whole(x, 2, false);
        }

        public static long LongU(double x)
        {
            return x > -1.0 && x < 9223372036854775808.0 ? (long)x : Numerics.Whole(x, 3, false);
        }

        public static int IntSat(double x)
        {
            return x > -2147483649.0 && x < 2147483648.0 ? (int)x : (int)Numerics.Whole(x, 0, true);
        }

        public static int IntUSat(double x)
        {
            return x > -1.0 && x < 4294967296.0 ? (int)(long)x : (int)Numerics.Whole(x, 1, true);
        }

        public static long LongSat(double x)
        {
            return x >= -9223372036854775808.0 && x < 9223372036854775808.0 ? (long)x : Numerics.Whole(x, 2, true);
        }

        public static long LongUSat(double x)
        {
            return x > -1.0 && x < 9223372036854775808.0 ? (long)x : Numerics.Whole(x, 3, true);
        }

        // Compilers leave out a float that becomes a double and a float again, and with it that a signalling NaN becomes a quiet one.
        [MethodImpl(Inline)]
        public static float Demote(double x)
        {
            return Quiet((float)x);
        }

        [MethodImpl(Inline)]
        public static float Quiet(float x)
        {
            return float.IsNaN(x) ? F(I(x) | 0x400000) : x;
        }

        [MethodImpl(Inline)]
        public static double Quiet(double x)
        {
            return Numerics.Quiet(x);
        }

        // The value itself: see Assign in Writer.cs.
        [MethodImpl(Inline)]
        public static int Keep(int x)
        {
            return x;
        }

        [MethodImpl(Inline)]
        public static long Keep(long x)
        {
            return x;
        }

        [MethodImpl(Inline)]
        public static float Keep(float x)
        {
            return x;
        }

        [MethodImpl(Inline)]
        public static double Keep(double x)
        {
            return x;
        }

        public static float CopySign(float x, float y)
        {
            return F(I(x) & int.MaxValue | I(y) & int.MinValue);
        }

        public static double CopySign(double x, double y)
        {
            return D(I(x) & long.MaxValue | I(y) & long.MinValue);
        }

        [MethodImpl(Inline)]
        public static float Neg(float x)
        {
            return F(I(x) ^ int.MinValue);
        }

        [MethodImpl(Inline)]
        public static double Neg(double x)
        {
            return D(I(x) ^ long.MinValue);
        }

        [MethodImpl(Inline)]
        public static float Abs(float x)
        {
            return F(I(x) & int.MaxValue);
        }

        [MethodImpl(Inline)]
        public static double Abs(double x)
        {
            return D(I(x) & long.MaxValue);
        }
    }
}
#endif
