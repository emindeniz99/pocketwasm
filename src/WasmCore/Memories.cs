#if !WASM_NO_MEMORIES
using System.Runtime.CompilerServices;

namespace WasmCore
{
    // Several memories in a module, memories and tables with addresses of 64 bits, pages of 1 byte, memory.discard: docs/memory.md. The loads and stores are the usual ones. An instruction before them
    // makes 32 bits of an address of 64, compares a place with a size at which no piece ends, or gives the main loop the words of another memory; a last one brings those of memory 0 back.
    partial class Compiler
    {
        // An access of so many bytes to memory M: its address is in register a, and its offset in X. Gives the register that it is in then.
        int Reach(int a, int bytes)
        {
            var one = (Memory)home.Items[2][M];
            if (one.Wide)
            {
                a = Narrow(a, X);
                X = 0;
            }
            if (one.PageLog != 16)
            {
                if (M >= 1 << 20)
                    Fail.Limit("too many memories");
                Emit(Op.CheckPlace, M << 8 | bytes, a, X);
            }
            if (M != 0)
                Emit(Op.UseMemory, M, 0, 0);
            return a;
        }

        void Reached()
        {
            if (M != 0)
                Emit(Op.UseMemory, 0, 0, 0);
        }

        // The register behind the operands gets the 32 bits.
        int Narrow(int a, int offset)
        {
            Emit(Op.Narrow, L + n, a, offset);
            return L + n;
        }

        int Index(int table, int a)
        {
            return ((Table)home.Items[1][table]).Wide ? Narrow(a, 0) : a;
        }

        // For operations on ranges: the operands stand in the registers from L + n on.
        void Narrow(int op)
        {
            bool x = false,
                y = false,
                both = false;
            switch (op)
            {
                case Op.MemoryFill:
                    x = both = Wide(2, X);
                    break;
                case Op.MemoryDiscard:
                    x = y = Wide(2, X);
                    break;
#if WASM_PROPOSALS && !WASM_NO_GC
                case Op.FuncNew:
                    x = y = Wide(2, X);
                    break;
#endif
                case Op.MemoryCopy:
                    x = Wide(2, X);
                    y = Wide(2, Y);
                    both = x && y;
                    break;
                case Op.MemoryInit:
                    x = Wide(2, Y);
                    break;
                case Op.TableFill:
                    x = both = Wide(1, X);
                    break;
                case Op.TableCopy:
                    x = Wide(1, X);
                    y = Wide(1, Y);
                    both = x && y;
                    break;
                case Op.TableInit:
                    x = Wide(1, Y);
                    break;
                case Op.TableGrow:
                    y = Wide(1, X);
                    break;
            }
            if (x)
                Emit(Op.Narrow, L + n, L + n, 0);
            if (y)
                Emit(Op.Narrow, L + n + 1, L + n + 1, 0);
            if (both)
                Emit(Op.Narrow, L + n + 2, L + n + 2, 0);
        }

        bool Wide(int kind, int i)
        {
            Extern one = home.Items[kind][i];
            return kind == 1 ? ((Table)one).Wide : ((Memory)one).Wide;
        }
    }

    partial class Store
    {
        // An address that no memory and no table has: they are smaller.
        internal static long Narrow(long address, int offset = 0)
        {
            ulong a = (ulong)address,
                e = a + (uint)offset;
            return e < a || e > uint.MaxValue ? uint.MaxValue : (long)e;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void CheckPlace(ref Ins i, int fp, Instance home)
        {
            Within(
                (uint)Stack[fp + i.A] + (long)(uint)i.B,
                i.D & 255,
                ((Memory)home.Items[2][i.D >> 8]).Size,
                "out of bounds memory access"
            );
        }
    }
}
#endif
