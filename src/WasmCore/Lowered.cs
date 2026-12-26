#if WASM_LOWERED
using System;

namespace WasmCore
{
    /// <summary>What a module wants from the game that tools/lower has made of one with garbage collection. Its objects are numbers: a game that remembers one between two calls keeps it alive with <see cref="Store.Hold"/>.</summary>
    public static class Lowered
    {
        /// <summary>A call from C# into the module is never paused, so its collector works in one: "whole". It asks what the running functions and C# hold. The module cannot tell in WebAssembly, and here all variables of all calls of a store stand in one array, also of those that are paused. So a module sees numbers of the others in its store when they look like places in its own memory: modules of strangers get a store each, as always.</summary>
        public static Imports AddTo(Imports imports)
        {
            return imports
                .Add("lower", "roots", "iiiii:i", c => c.Store.Roots(c))
                .Add("lower", "whole", "ii:i", c => Whole(c))
                .Add("lower", "box", "i:e", c => c.Store.Box(c.Int(0)))
                .Add("lower", "unbox", "e:l", c => c.Store.Unbox(c.Long(0)));
        }

        static long Whole(Call c)
        {
            Function f = c.Caller.Function("lower.slow");
            if (f.Signature != "ii:i")
                throw new WasmTrap(TrapKind.Unlinkable, "lower.slow has another type");
            return f.Call(c.Int(0), c.Int(1));
        }
    }

    public sealed partial class Store
    {
        // The places from..to of the heap, where the numbers go that may be references to there, room for how many with the 0 behind them, and which value is next. Gives the next one, or 0 after the last.
        internal int Roots(Call c)
        {
            uint from = (uint)c.Int(0),
                size = (uint)c.Int(1) - from;
            int to = c.Int(2),
                end = to + 4 * c.Int(3) - 4,
                i = c.Int(4),
                registers = c.At,
                all = registers + heldCount;
            Memory memory = c.Memory;
            // A module of strangers may ask for anything.
            if (i < 0)
                i = all;
            Spend(Math.Max(0, all - i) >> 3);
            for (; i < all && to < end; i++)
            {
                int x =
                    i < registers ? (int)Stack[i]
                    : held[i - registers].Target is Held one ? (int)one.Reference
                    : 0;
                if ((uint)x - from < size && (x & 7) == 7)
                {
                    memory.WriteInt(to, x);
                    to += 4;
                }
            }
            memory.WriteInt(to, 0);
            return i < all ? i : 0;
        }

#if !WASM_NO_GC
        // An object of a module on its way through C#, as an externref. It lives as long as something has the reference.
        sealed class Boxed
        {
            public Held Held;
        }

        internal long Box(int x)
        {
            return Reference(new Boxed { Held = Hold(x) });
        }

        internal long Unbox(long x)
        {
            return Object(x) is Boxed one ? 1L << 32 | (uint)one.Held.Reference : 0;
        }
#else
        // Without objects a reference of C# is any number, and nobody says when it is gone. So such an object lives as long as the store, and the lowest numbers of all are for them.
        Held[] boxes = new Held[0];
        int boxCount;

        internal long Box(int x)
        {
            Spend(boxCount >> 2);
            int i = 0;
            while (i < boxCount && boxes[i].Reference != x)
                i++;
            if (i == boxCount)
            {
                if (boxCount == boxes.Length)
                    Array.Resize(ref boxes, Math.Max(16, boxCount * 2));
                boxes[boxCount++] = Hold(x);
            }
            return int.MinValue + i;
        }

        internal long Unbox(long x)
        {
            int i = (int)x - int.MinValue;
            return (uint)i < (uint)boxCount ? 1L << 32 | (uint)boxes[i].Reference : 0;
        }
#endif
    }
}
#endif
