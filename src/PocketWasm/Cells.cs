using System;
using System.Runtime.CompilerServices;

namespace PocketWasm
{
    // The register code is a list of cells, numbers of 64 bits. From the lowest bit: the operation (8), D (12), A (12), C (32). D is the register of the result, A one that is read, and C a second one, a constant, an offset, a function or the length of a jump.
    // The main loop sees the registers of a function through a window of 4096. A register of 12 bits is always in it, so no code compares anything: clang and .NET see that themselves.
    static class Cell
    {
        public const int Window = 4096,
            Most = Window - 1,
            // A function with more registers than that copies those from FarEnd on in and out. The four between them are for that.
            Far = Window - 8,
            FarEnd = Far + 4;

        // The next cell. IL2CPP does not compare pc here, for Run has: whenever pc changes by more than 1, and whenever it takes other code, it looks whether pc is in the array. A cell alone moves it by 1, and the last cell of each function does not go on. So whatever the compiler does wrong, nothing is read outside of the array.
        [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
        [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long At(long[] code, int pc)
        {
            return code[pc];
        }

        // The registers that a cell names: D, A, the one in C, and a second one there.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int D(long cell)
        {
            return (int)(cell >> 8) & Most;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int A(long cell)
        {
            return (int)(cell >> 20) & Most;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int B(long cell)
        {
            return (int)(cell >> 32) & Most;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int E(long cell)
        {
            return (int)(cell >> 44) & Most;
        }

        // An operation of two cells, the first of them before pc.
        public static Ins Read(long[] c, int pc)
        {
            long x = c[pc - 1],
                y = c[pc];
            return new Ins
            {
                Op = (int)(x >> 8) & Most,
                D = (int)(x >> 32),
                A = (int)y,
                B = (int)(y >> 32),
            };
        }

#if !WASM_NO_SIMD || !WASM_NO_GC
        // What stands behind it, if anything does.
        public static Ins More(long[] c, int pc)
        {
            if (pc + 1 >= c.Length)
                return default;
            return new Ins
            {
                Op = (int)c[pc],
                D = (int)(c[pc] >> 32),
                A = (int)c[pc + 1],
                B = (int)(c[pc + 1] >> 32),
            };
        }
#endif
    }

    partial class Compiler
    {
        long[] code = new long[256];

        // For a jump whose place is not known yet: the one before it that goes there too, or -1.
        int[] links = new int[256];

        // How many cells; the last instruction if it gives a value and nothing jumps behind it, or -1, and its register.
        int cn,
            last,
            gives;

        // How many cells just before the last instruction are such ones too, of one cell each. Another cell there can be the number of a constant, which looks like anything.
        int row;

        // The last place that a jump comes to.
        int target;

        // The last copy that is alone.
        int copyAt;

        // The last addition of a constant to a variable.
        int sumAt;

        // The last cell that adds a constant to a global variable, or gives it such a sum.
        int movedAt;

#if !WASM_NO_GC
        // The last jump that casts.
        int leaped;
#endif

        // Where a constant of 32 bits was just put into a register, and into which.
        int constantAt,
            constantIn;

        // What Compile finds out on its way, and begins again with: there are more registers than the window shows, and until then none from Cell.FarEnd on is in a cell that stays; a jump is longer than 16 bits.
        bool far,
            distant,
            again;

        void Put(long cell)
        {
            if (cn == code.Length)
            {
                store.Room(cn * 24L);
                Array.Resize(ref code, cn * 2);
                Array.Resize(ref links, cn * 2);
#if !WASM_NO_TRACES
                if (places != null)
                    Array.Resize(ref places, cn * 2);
#endif
            }
#if !WASM_NO_TRACES
            if (places != null)
                places[cn] = here;
#endif
            code[cn++] = cell;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Put(int op, int d, int a, int c)
        {
            Put((uint)(op | d << 8 | a << 20) | (long)c << 32);
            last = -1;
        }

        // A register that an instruction reads: itself, or one of three that gets its value.
        int In(int register, int which)
        {
            if (register < Cell.FarEnd)
                return register;
            Put(Op.CopyIn, Cell.Far + which, 0, register);
            return Cell.Far + which;
        }

        // An instruction that writes register d.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void To(int op, int d, int a, int c)
        {
            if (d >= Cell.FarEnd)
            {
                Put(op, Cell.Far, a, c);
                Put(Op.CopyOut, 0, Cell.Far, d);
            }
            else
                Put(op, d, a, c);
        }

        // An operation that is not in the main loop: two cells with four whole numbers.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Emit(int op, int d, int x, int y)
        {
            Put(Op.Rare | op << 8, 0, 0, d);
            Put((uint)x | (long)y << 32);
        }

#if !WASM_NO_SIMD || !WASM_NO_GC
        // Four numbers more for it.
        void More(int p, int q, int r, int s)
        {
            Put((uint)p | (long)q << 32);
            Put((uint)r | (long)s << 32);
        }
#endif

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Copy(int to, int from)
        {
#if !WASM_NO_SIMD
            if (wide)
            {
                Emit(Op.CopyWide, to, from, 0);
                return;
            }
#endif
            // Two in a row are one: C is the second one.
            if (copyAt == cn - 1 && target != cn && !far)
            {
                code[copyAt] = (uint)code[copyAt] ^ Op.Copy ^ Op.CopyTwo | (long)(from | to << 12) << 32;
                copyAt = -1;
                return;
            }
            To(Op.Copy, to, In(from, 0), 0);
            copyAt = cn - 1;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Fixed(int to, long value)
        {
            int low = (int)value;
            if (value == low)
            {
                To(Op.Const, to, 0, low);
                constantAt = cn - 1;
                constantIn = to;
            }
            else if (low == 0)
                To(Op.ConstHigh, to, 0, (int)(value >> 32));
            else
            {
                bool isFar = to >= Cell.FarEnd;
                Put(Op.ConstLong, isFar ? Cell.Far : to, 0, 0);
                Put(value);
                if (isFar)
                    Put(Op.CopyOut, 0, Cell.Far, to);
            }
        }

        // An instruction whose result is a new operand. x is a register, y a constant or, from Binary, a register.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Give(int op, int x, int y)
        {
            int d = L + n,
                at = cn;
            row = last >= 0 && last == cn - 1 ? row + 1 : 0;
            Push(d, 0);
            if (op > 255)
                Emit(op, d, x, y);
            else
            {
                x = In(x, 0);
                at = cn;
                To(op, d, x, y);
            }
            if (far)
                return;
            last = at;
            gives = d;
        }

        // The last instruction writes another register.
        void Retarget(int register)
        {
            long x = code[last];
            code[last] =
                (byte)x == Op.Rare ? (uint)x | (long)register << 32 : x & ~((long)Cell.Most << 8) | (long)register << 8;
            if ((byte)x == Op.AddConst && Cell.A(x) == register)
                sumAt = last;
            last = -1;
        }

        // Whether that cell is the one just before, and has this operation.
        bool IsMoved(int op)
        {
            return movedAt == cn - 1 && target != cn && (byte)code[movedAt] == op;
        }

        // ---- jumps

        // A jump without a place, and where it stands. x and y: registers, or a register and a constant.
        [MethodImpl(MethodImplOptions.NoInlining)]
        int Leap(int op, int x, int y)
        {
            int at = cn;
#if !WASM_NO_GC
            if (op > 255)
            {
                leaped = at;
                Emit(op, 0, x, y);
            }
            else
#endif
            {
                x = In(x, 0);
                if (IsShort(op))
                    Put(op, 0, x, y & 0xFFFF);
                else if (op >= Op.BrIfCompare && op < Op.BrIfLong)
                    Put(op, x, In(y, 1), 0);
                else
                    Put(op, 0, x, 0);
                at = cn - 1;
            }
            links[at] = -1;
            return at;
        }

        // A jump with a constant has 16 bits for each of the two.
        static bool IsShort(int op)
        {
            return op >= Op.BrIfCompareConst && op < Op.AddConst || (op & ~1) == Op.BrIfAndConst;
        }

        // Gives the jump at a place its length, which counts from the cell behind it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Aim(int jump, int to)
        {
            to -= jump + 1;
            long x = code[jump];
            int op = (byte)x;
            if (IsShort(op))
            {
                if ((short)to != to)
                    distant = again = true;
                code[jump] = x & 0xFFFFFFFFFFFF | (long)to << 48;
            }
            else
                code[jump] = (uint)x | (long)to << 32;
        }

        // Gives the jumps of a chain the place after the last instruction.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Patch(ref int chain)
        {
            if (chain < 0)
                return;
            for (; chain >= 0; chain = links[chain])
                Aim(chain, cn);
            last = -1;
            target = cn;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Jump(int op, int x, int y, Label l)
        {
            // i += c just before becomes part of the jump.
            if (op == Op.Br && sumAt == cn - 1 && target != cn && !distant)
            {
                long sum = code[--cn];
                int c = (int)(sum >> 32);
                if ((short)c == c)
                {
                    op = Op.AddBr;
                    x = Cell.A(sum);
                    y = c;
                    // This place has the jump now, and the next one must not take it for a sum.
                    sumAt = -3;
                }
                else
                    cn++;
            }
            int at = Leap(op, x, y);
            if (l.Kind == Op.Loop)
            {
                Aim(at, l.Start);
                return;
            }
            links[at] = l.Chain;
            l.Chain = at;
        }
    }
}
