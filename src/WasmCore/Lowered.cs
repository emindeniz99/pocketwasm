#if WASM_LOWERED
using System;

namespace WasmCore
{
    /// <summary>What a module needs from the game that tools/lower has made of one with garbage collection.</summary>
    public static class Lowered
    {
        /// <summary>Its collector asks what the running functions hold. They cannot tell in WebAssembly itself, and here all their variables stand in one array.</summary>
        public static Imports AddTo(Imports imports)
        {
            return imports.Add("lower", "roots", "iiiii:i", c => c.Roots());
        }
    }

    public readonly partial struct Call
    {
        // The places from..to of the heap, where the numbers go that may be references to there, room for how many with the 0 behind them, and which register is next. Gives the next one, or 0 after the last.
        internal int Roots()
        {
            uint from = (uint)Int(0),
                size = (uint)Int(1) - from;
            int to = Int(2),
                end = to + 4 * Int(3) - 4,
                i = Int(4);
            Memory memory = Memory;
            for (; i < at && to < end; i++)
            {
                int x = (int)store.Stack[i];
                if ((uint)x - from < size && (x & 7) == 7)
                {
                    memory.WriteInt(to, x);
                    to += 4;
                }
            }
            memory.WriteInt(to, 0);
            return i < at ? i : 0;
        }
    }
}
#endif
